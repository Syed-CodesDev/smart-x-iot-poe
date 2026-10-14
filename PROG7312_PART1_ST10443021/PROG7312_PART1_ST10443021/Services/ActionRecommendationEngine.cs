using PROG7312_PART1_ST10443021.Models;

namespace PROG7312_PART1_ST10443021.Services;

/// <summary>
/// Automated Action Engine for the Real-Time Command Stream page. It produces
/// three kinds of suggestion and ranks them together:
///
/// 1. <b>Pattern-based suggestions (Markov-style transition table).</b> Every
///    operator search, issued command and system alert becomes an event token
///    (for example "Alert:SoilMoisture", "Search:pump a",
///    "Cmd:TogglePump@3A:..."). When a new event arrives, the engine links up to
///    <see cref="ContextDepth"/> earlier events inside <see cref="ContextWindow"/>
///    to it in a Dictionary-of-Dictionaries, weighting nearer events more
///    (1/distance). This is a weighted, higher-order n-gram transition model,
///    the same principle used for next-token prediction (Jurafsky and Martin,
///    2024) and for "people who did X also did Y" recommenders (Linden, Smith
///    and York, 2003). The engine's context is the operator's last few events
///    PLUS the alerts currently active on the fleet, so it can model the brief's
///    example: a moisture sensor dropping below 20% is followed by a search for
///    Pump A. Once that has been seen a few times, the suggestion appears the
///    moment the moisture alert fires, before the operator searches.
/// 2. <b>Trend forecasts.</b> For each device metric the registry keeps a rolling
///    window of numeric readings. An ordinary least-squares line is fitted
///    (Montgomery, Peck and Vining, 2021); if the slope heads toward a critical
///    threshold with a good fit (R-squared at least <see cref="MinRSquared"/>), the engine
///    projects how many minutes remain, so a draining battery is flagged
///    before it is critical.
/// 3. <b>Automated insights.</b> Devices already Warning, Anomaly or
///    Disconnected are surfaced proactively from the registry's live state.
///
/// All candidates are scored, pushed into a
/// <see cref="PriorityQueue{TElement,TPriority}"/> keyed on negated score (the
/// built-in queue is a min-heap) and popped to give a confidence-ranked top list
/// (Microsoft, 2026h).
///
/// Memory is bounded (recent events capped, windows capped by the registry), and
/// every public member takes a private lock because the HTTP threads and the
/// background pipeline both call in (Microsoft, 2026m).
/// </summary>
public sealed class ActionRecommendationEngine
{
    private const int MaxEvents = 200;
    private const int ContextDepth = 3;
    private const int MaxSuggestions = 16;
    private const double MinSupport = 1.5;       // weighted observations needed before a pattern is trusted
    private const double MinRSquared = 0.6;
    private const int MinTrendPoints = 6;
    private const double MaxForecastMinutes = 30;

    private static readonly TimeSpan ContextWindow = TimeSpan.FromMinutes(10);

    private readonly object _sync = new();
    private readonly List<InteractionEvent> _events = new();

    /// <summary>previous event token -> (following event token -> weighted count).</summary>
    private readonly Dictionary<string, Dictionary<string, double>> _transitions = new(StringComparer.OrdinalIgnoreCase);

    // ------------------------------------------------------------------
    // Recording
    // ------------------------------------------------------------------

    public void RecordSearch(string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return;
        Learn("Search:" + query.Trim().ToLowerInvariant());
    }

    public void RecordCommand(string deviceMacAddress, CommandType type) =>
        Learn($"Cmd:{type}@{deviceMacAddress}");

    public void RecordAlert(string? metricName)
    {
        if (string.IsNullOrWhiteSpace(metricName)) return;
        Learn("Alert:" + metricName.Trim());
    }

    /// <summary>
    /// Replays a short demo pattern (alert, search, command) several times so the
    /// moisture-then-Pump-A example from the brief can be demonstrated on demand.
    /// </summary>
    public void TrainDemoPattern(int repetitions = 4)
    {
        for (int i = 0; i < repetitions; i++)
        {
            Learn("Alert:SoilMoisture");
            Learn("Search:pump a");
            Learn($"Cmd:{CommandType.TogglePump}@{DeviceFleet.PumpMac}");
        }

        // End on the alert, exactly as in real life (the alert fires first, THEN the operator reacts).
        // Without this the most recent event is the command itself, and GetSuggestions deliberately
        // hides a suggestion equal to the most recent event, so "Run TogglePump on Pump A" (and its
        // Prefill command button) vanished whenever the pipeline had already de-duplicated the alert.
        Learn("Alert:SoilMoisture");
    }

    private void Learn(string token)
    {
        lock (_sync)
        {
            var now = DateTimeOffset.UtcNow;

            for (int distance = 1; distance <= ContextDepth && distance <= _events.Count; distance++)
            {
                var prior = _events[_events.Count - distance];
                if (now - prior.AtUtc > ContextWindow) break;
                // Searching the same text again is a repeat, not a new step in the pattern: ignoring
                // the A -> A link stops a repeated search from diluting the real "search -> command" link.
                if (prior.Token.Equals(token, StringComparison.OrdinalIgnoreCase)) continue;

                if (!_transitions.TryGetValue(prior.Token, out var row))
                {
                    row = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
                    _transitions[prior.Token] = row;
                }
                row[token] = row.GetValueOrDefault(token) + 1.0 / distance;
            }

            _events.Add(new InteractionEvent(token, now));
            if (_events.Count > MaxEvents) _events.RemoveAt(0);
        }
    }

    // ------------------------------------------------------------------
    // Suggestions
    // ------------------------------------------------------------------

    public IReadOnlyList<RecommendationItem> GetSuggestions(DeviceRegistryService registry)
    {
        var devices = registry.All();
        var windows = registry.NumericWindows();

        // Ranked output: PriorityQueue is a min-heap, so priority = -score.
        var ranked = new PriorityQueue<RecommendationItem, double>();

        AddPatternSuggestions(ranked, devices);
        AddTrendForecasts(ranked, windows);
        AddAutomatedInsights(ranked, devices);

        var result = new List<RecommendationItem>();
        while (result.Count < MaxSuggestions && ranked.TryDequeue(out var item, out _))
            result.Add(item);
        return result;
    }

    private sealed class Candidate
    {
        public double Score;
        public string BestContext = "";
        public double BestContribution;
    }

    private void AddPatternSuggestions(PriorityQueue<RecommendationItem, double> ranked, IReadOnlyList<DeviceState> devices)
    {
        // Context = the operator's latest events + alerts currently active on the fleet.
        var context = new List<(string Token, double Weight)>();
        string? lastToken = null;

        lock (_sync)
        {
            var now = DateTimeOffset.UtcNow;
            for (int distance = 1; distance <= ContextDepth && distance <= _events.Count; distance++)
            {
                var evt = _events[_events.Count - distance];
                if (now - evt.AtUtc > ContextWindow) break;
                if (distance == 1) lastToken = evt.Token;
                context.Add((evt.Token, 1.0 / distance));
            }

            foreach (var metric in devices
                         .Where(d => d.Status == DeviceStatus.Anomaly)
                         .Select(d => d.LastMetricName)
                         .Distinct(StringComparer.OrdinalIgnoreCase))
            {
                context.Add(("Alert:" + metric, 1.0));
            }

            if (context.Count == 0) return;

            double totalWeight = context.Sum(c => c.Weight);
            var candidates = new Dictionary<string, Candidate>(StringComparer.OrdinalIgnoreCase);

            foreach (var (ctxToken, weight) in context)
            {
                if (!_transitions.TryGetValue(ctxToken, out var row)) continue;
                double rowTotal = row.Values.Sum();
                if (rowTotal < MinSupport) continue;

                foreach (var (next, count) in row)
                {
                    bool actionable = next.StartsWith("Search:", StringComparison.OrdinalIgnoreCase) ||
                                      next.StartsWith("Cmd:", StringComparison.OrdinalIgnoreCase);
                    if (!actionable) continue;
                    if (lastToken is not null && next.Equals(lastToken, StringComparison.OrdinalIgnoreCase)) continue;

                    double contribution = weight * count / rowTotal;
                    if (!candidates.TryGetValue(next, out var cand))
                    {
                        cand = new Candidate();
                        candidates[next] = cand;
                    }
                    cand.Score += contribution;
                    if (contribution > cand.BestContribution)
                    {
                        cand.BestContribution = contribution;
                        cand.BestContext = ctxToken;
                    }
                }
            }

            foreach (var (token, cand) in candidates)
            {
                double confidence = Math.Round(Math.Min(1.0, cand.Score / totalWeight), 2);
                if (confidence <= 0) continue;

                string because = Explain(cand.BestContext);
                RecommendationItem item;

                if (token.StartsWith("Search:", StringComparison.OrdinalIgnoreCase))
                {
                    string query = token.Substring("Search:".Length);
                    item = new RecommendationItem(
                        RecommendationKind.PatternBased,
                        $"Search for \"{query}\"",
                        $"Learned pattern: {because}, operators then searched this ({confidence:P0} confidence).",
                        confidence, SuggestedActionType.Search, null, null, query);
                }
                else
                {
                    string body = token.Substring("Cmd:".Length);
                    int at = body.IndexOf('@');
                    string cmd = at >= 0 ? body[..at] : body;
                    string mac = at >= 0 ? body[(at + 1)..] : "*";
                    var device = devices.FirstOrDefault(d => d.MacAddress.Equals(mac, StringComparison.OrdinalIgnoreCase));
                    string place = device is null ? mac : $"{device.DeploymentLocation} ({mac})";
                    item = new RecommendationItem(
                        RecommendationKind.PatternBased,
                        $"Run {cmd} on {place}",
                        $"Learned pattern: {because}, operators then ran this ({confidence:P0} confidence).",
                        confidence, SuggestedActionType.Command, mac, cmd, null);
                }

                ranked.Enqueue(item, -(0.5 + confidence * 0.5));   // learned patterns rank by confidence
            }
        }
    }

    private static string Explain(string contextToken)
    {
        if (contextToken.StartsWith("Alert:", StringComparison.OrdinalIgnoreCase))
            return $"after a critical {contextToken["Alert:".Length..]} alert";
        if (contextToken.StartsWith("Search:", StringComparison.OrdinalIgnoreCase))
            return $"after searching \"{contextToken["Search:".Length..]}\"";
        if (contextToken.StartsWith("Cmd:", StringComparison.OrdinalIgnoreCase))
            return $"after running {contextToken["Cmd:".Length..]}";
        return $"after {contextToken}";
    }

    private static void AddTrendForecasts(PriorityQueue<RecommendationItem, double> ranked, IReadOnlyList<NumericWindow> windows)
    {
        foreach (var w in windows)
        {
            if (w.Points.Count < MinTrendPoints) continue;
            var profile = MetricProfiles.Resolve(w.MetricName, w.Unit);
            if (profile is null) continue;

            var (slopePerMinute, rSquared) = FitLine(w.Points);
            if (rSquared < MinRSquared) continue;

            double last = w.Points[w.Points.Count - 1].Value;
            double? threshold = null;
            double minutes = double.MaxValue;

            if (slopePerMinute < -0.01 && profile.CritLow.HasValue && last > profile.CritLow.Value)
            {
                threshold = profile.CritLow.Value;
                minutes = (last - threshold.Value) / -slopePerMinute;
            }
            else if (slopePerMinute > 0.01 && profile.CritHigh.HasValue && last < profile.CritHigh.Value)
            {
                threshold = profile.CritHigh.Value;
                minutes = (threshold.Value - last) / slopePerMinute;
            }

            if (threshold is null || minutes > MaxForecastMinutes) continue;

            double urgency = 1.0 - Math.Min(minutes / MaxForecastMinutes, 1.0);        // sooner = more urgent
            double confidence = Math.Round(Math.Min(0.99, rSquared), 2);
            var item = new RecommendationItem(
                RecommendationKind.TrendForecast,
                $"{w.MetricName} on {w.DeploymentLocation} is heading for critical",
                $"Trend {slopePerMinute:+0.0;-0.0}{w.Unit}/min over {w.Points.Count} readings (R²={rSquared:0.00}); " +
                $"projected to reach {threshold.Value:0.#}{w.Unit} in about {minutes:0.#} min.",
                confidence, SuggestedActionType.Inspect, w.MacAddress);

            ranked.Enqueue(item, -(0.7 + 0.25 * urgency * confidence));
        }
    }

    /// <summary>Ordinary least-squares fit of value against elapsed minutes. Returns (slope per minute, R-squared).</summary>
    private static (double Slope, double RSquared) FitLine(IReadOnlyList<(DateTimeOffset At, double Value)> points)
    {
        int n = points.Count;
        var t0 = points[0].At;
        double sumX = 0, sumY = 0, sumXY = 0, sumXX = 0, sumYY = 0;
        foreach (var (at, value) in points)
        {
            double x = (at - t0).TotalMinutes;
            sumX += x; sumY += value; sumXY += x * value; sumXX += x * x; sumYY += value * value;
        }

        double denominator = n * sumXX - sumX * sumX;
        if (Math.Abs(denominator) < 1e-9) return (0, 0);

        double slope = (n * sumXY - sumX * sumY) / denominator;
        double ssTotal = sumYY - sumY * sumY / n;
        if (ssTotal < 1e-9) return (slope, 0);

        double intercept = (sumY - slope * sumX) / n;
        double ssResidual = 0;
        foreach (var (at, value) in points)
        {
            double predicted = intercept + slope * (at - t0).TotalMinutes;
            ssResidual += (value - predicted) * (value - predicted);
        }
        return (slope, Math.Max(0, 1 - ssResidual / ssTotal));
    }

    private static void AddAutomatedInsights(PriorityQueue<RecommendationItem, double> ranked, IReadOnlyList<DeviceState> devices)
    {
        foreach (var device in devices.Where(d => d.Status != DeviceStatus.Normal))
        {
            double confidence = device.Status switch
            {
                DeviceStatus.Disconnected => 1.0,
                DeviceStatus.Anomaly => 0.95,
                _ => 0.6
            };
            double score = device.Status switch
            {
                DeviceStatus.Anomaly => 2.0,        // anomalies always outrank forecasts and patterns
                DeviceStatus.Disconnected => 1.9,
                _ => 0.4
            };

            ranked.Enqueue(new RecommendationItem(
                RecommendationKind.AutomatedInsight,
                $"Investigate {device.DeploymentLocation} ({device.MacAddress})",
                $"Status: {device.Status}. Last reading {device.LastMetricName} = {device.LastValueDisplay} at {device.LastSeenUtc:HH:mm:ss} UTC.",
                confidence, SuggestedActionType.Inspect, device.MacAddress), -score);
        }
    }
}
