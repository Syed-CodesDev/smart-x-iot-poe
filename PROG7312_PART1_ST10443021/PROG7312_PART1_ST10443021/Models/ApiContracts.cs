namespace PROG7312_PART1_ST10443021.Models;

/// <summary>Discriminator that lets one JSON DTO carry a float, int or bool payload (see TelemetryPacket&lt;T&gt;).</summary>
public enum TelemetryValueType { Float, Int, Bool }

public sealed record SensorRegistrationRequest(string DeviceMacAddress, string DeploymentLocation, SensorCategory Category);

public sealed record TelemetryIngestRequest(
    string DeviceMacAddress,
    string DeploymentLocation,
    SensorCategory Category,
    string MetricName,
    string Unit,
    TelemetryValueType ValueType,
    float? FloatValue,
    int? IntValue,
    bool? BoolValue,
    DateTimeOffset? TimestampUtc = null);

public sealed record CommandOverrideRequest(string DeviceMacAddress, CommandType Type, string? Parameter);

public sealed record CriticalAlertRequest(string DeviceMacAddress, AlertSeverity Severity, string Message);

public sealed record SearchRecordRequest(string Query);

public sealed record FaultRequest(string? DeviceMacAddress);
