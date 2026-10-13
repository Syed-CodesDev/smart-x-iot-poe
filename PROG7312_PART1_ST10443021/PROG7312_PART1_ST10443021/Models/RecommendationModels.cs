namespace PROG7312_PART1_ST10443021.Models;

/// <summary>One thing the operator did or the system observed, remembered by the recommendation engine.</summary>
/// <param name="Token">Normalised event label, e.g. "Search:pump a", "Alert:SoilMoisture", "Cmd:TogglePump@3A:..".</param>
/// <param name="AtUtc">When it happened.</param>
public sealed record InteractionEvent(string Token, DateTimeOffset AtUtc);

/// <summary>How a suggestion was produced. Shown in the UI so operators can tell a learned pattern from a live anomaly flag or a forecast.</summary>
public enum RecommendationKind { PatternBased, AutomatedInsight, TrendForecast }

/// <summary>What the "Apply" button on a suggestion does.</summary>
public enum SuggestedActionType { None, Search, Command, Inspect }

/// <summary>A single "Suggested Action" or "Automated Insight" surfaced on the dashboard.</summary>
public sealed record RecommendationItem(
    RecommendationKind Kind,
    string Title,
    string Detail,
    double Confidence,
    SuggestedActionType ActionType = SuggestedActionType.None,
    string? TargetMac = null,
    string? Command = null,
    string? Query = null);
