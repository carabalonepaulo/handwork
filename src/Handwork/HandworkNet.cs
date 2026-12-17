using ProtoBuf;

namespace Handwork;

[ProtoContract]
public sealed class ConfigSnapshotPacket
{
    [ProtoMember(1)] public long Revision { get; set; }
    [ProtoMember(2)] public float KnappingIntervalMs { get; set; }
    [ProtoMember(3)] public bool KnappingAuto { get; set; }
    [ProtoMember(4)] public float ClayFormingIntervalMs { get; set; }
    [ProtoMember(5)] public bool ClayFormingAuto { get; set; }
    [ProtoMember(6)] public float SmithingIntervalMs { get; set; }
    [ProtoMember(7)] public bool SmithingAuto { get; set; }
}

[ProtoContract]
public sealed class ConfigChangeRequestPacket
{
    [ProtoMember(1)] public float KnappingIntervalMs { get; set; }
    [ProtoMember(2)] public bool KnappingAuto { get; set; }
    [ProtoMember(3)] public float ClayFormingIntervalMs { get; set; }
    [ProtoMember(4)] public bool ClayFormingAuto { get; set; }
    [ProtoMember(5)] public float SmithingIntervalMs { get; set; }
    [ProtoMember(6)] public bool SmithingAuto { get; set; }
}

[ProtoContract]
public sealed class AutoStartPacket
{
    [ProtoMember(1)] public int X { get; set; }
    [ProtoMember(2)] public int Y { get; set; }
    [ProtoMember(3)] public int Z { get; set; }
    [ProtoMember(4)] public int HotbarSlot { get; set; }
}

[ProtoContract]
public sealed class AutoStopPacket
{
    [ProtoMember(1)] public int SessionId { get; set; }
}

[ProtoContract]
public sealed class AutoHeartbeatPacket
{
    [ProtoMember(1)] public int SessionId { get; set; }
}

public static class AutoResultStatus
{
    public const byte Started = 1;
    public const byte Finished = 2;
    public const byte Stopped = 3;
    public const byte Rejected = 4;
}

[ProtoContract]
public sealed class AutoResultPacket
{
    [ProtoMember(1)] public int SessionId { get; set; }
    [ProtoMember(2)] public byte Status { get; set; }
}


