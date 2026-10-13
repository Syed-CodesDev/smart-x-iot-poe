namespace PROG7312_PART1_ST10443021.Models;

/// <summary>
/// Severity of a telemetry alert. The underlying int values double as the
/// first half of the priority passed to
/// <see cref="System.Collections.Generic.PriorityQueue{TElement,TPriority}"/>,
/// which is a min-heap: the smallest priority value is dequeued first
/// (Microsoft, 2026h). Critical is therefore given the lowest number so a
/// severe power spike or a critical moisture drop is always dequeued ahead of
/// routine Low-severity alerts, bypassing standard FIFO ordering entirely.
/// </summary>
public enum AlertSeverity
{
    Critical = 0,
    High = 1,
    Medium = 2,
    Low = 3
}

/// <summary>Who raised an alert: the ingestion pipeline itself, or an operator from the dashboard.</summary>
public enum AlertSource
{
    Automatic,
    Manual
}

/// <summary>
/// A single alert raised against a device. Alerts live in the
/// <see cref="Collections.CriticalAlertQueue"/> priority queue instead of the
/// standard FIFO <see cref="Collections.TelemetryMessageQueue{T}"/>, so they
/// are never stuck behind routine packets (Microsoft, 2026h).
/// </summary>
/// <param name="AlertId">Unique id of this alert.</param>
/// <param name="DeviceMacAddress">Device the alert concerns.</param>
/// <param name="Severity">Severity (also the priority-queue priority).</param>
/// <param name="Message">Human readable reason, e.g. "Critical moisture drop: 14% (below 20%)".</param>
/// <param name="RaisedUtc">When the alert was raised.</param>
/// <param name="Source">Automatic (raised by the ingestion pipeline) or Manual (raised by an operator).</param>
/// <param name="MetricName">Metric that triggered the alert, if known. Used to de-duplicate automatic alerts.</param>
public sealed record TelemetryAlert(
    Guid AlertId,
    string DeviceMacAddress,
    AlertSeverity Severity,
    string Message,
    DateTimeOffset RaisedUtc,
    AlertSource Source = AlertSource.Manual,
    string? MetricName = null);
