namespace PROG7312_PART1_ST10443021.Models
{
    /// <summary>
    /// A user-registered / simulated sensor attached to the Micro-Grid mesh.
    /// Media/log attachments are stored as encrypted file references (see FileUploadService).
    /// </summary>
    public sealed class SensorProfile
    {
        public Guid SensorId { get; init; } = Guid.NewGuid();
        public required string DeviceMacAddress { get; init; }
        public required string DeploymentLocation { get; init; } // e.g. "Sub-Zone B / Inverter Array 01"
        public required SensorCategory Category { get; init; }
        public DateTimeOffset RegisteredUtc { get; init; } = DateTimeOffset.UtcNow;
        public List<AttachedFile> Attachments { get; init; } = new();
    }

    public sealed class AttachedFile
    {
        public Guid FileId { get; init; } = Guid.NewGuid();
        public required string OriginalFileName { get; init; }
        public required string StoredFileName { get; init; } // encrypted-on-disk name
        public required string ContentType { get; init; }
        public long SizeBytes { get; init; }
        public DateTimeOffset UploadedUtc { get; init; } = DateTimeOffset.UtcNow;
    }

    /// <summary>
    /// A single node in the electrical deployment hierarchy, e.g.
    /// Substation A -> Main DB -> Inverter Array 01 -> MPPT Tracker 04.
    /// Used by DeploymentTreeValidator to recursively confirm that no downstream
    /// node's load exceeds its upstream breaker capacity.
    /// </summary>
    public sealed class DeploymentNode
    {
        public required string Name { get; init; }
        public required int BreakerCapacityWatts { get; init; }
        public required int CurrentLoadWatts { get; init; }
        public List<DeploymentNode> Children { get; init; } = new();
    }
}