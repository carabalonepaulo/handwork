using ProtoBuf;

namespace Handwork;

[ProtoContract]
public sealed class ConfigSnapshotPacket
{
    [ProtoMember(1)] public long Revision { get; set; }
    [ProtoMember(2)] public float KnappingManualMs { get; set; }
    [ProtoMember(3)] public float KnappingAutoMs { get; set; }
    [ProtoMember(4)] public bool KnappingAuto { get; set; }
    [ProtoMember(5)] public float ClayFormingManualMs { get; set; }
    [ProtoMember(6)] public float ClayFormingAutoMs { get; set; }
    [ProtoMember(7)] public bool ClayFormingAuto { get; set; }
    [ProtoMember(8)] public float SmithingManualMs { get; set; }
    [ProtoMember(9)] public float SmithingAutoMs { get; set; }
    [ProtoMember(10)] public bool SmithingAuto { get; set; }
}

[ProtoContract]
public sealed class ConfigChangeRequestPacket
{
    [ProtoMember(1)] public float KnappingManualMs { get; set; }
    [ProtoMember(2)] public float KnappingAutoMs { get; set; }
    [ProtoMember(3)] public bool KnappingAuto { get; set; }
    [ProtoMember(4)] public float ClayFormingManualMs { get; set; }
    [ProtoMember(5)] public float ClayFormingAutoMs { get; set; }
    [ProtoMember(6)] public bool ClayFormingAuto { get; set; }
    [ProtoMember(7)] public float SmithingManualMs { get; set; }
    [ProtoMember(8)] public float SmithingAutoMs { get; set; }
    [ProtoMember(9)] public bool SmithingAuto { get; set; }
}

[ProtoContract]
public sealed class AnvilPlanStepPacket
{
    [ProtoMember(1)] public int Kind { get; set; }
    [ProtoMember(2)] public int X { get; set; }
    [ProtoMember(3)] public int Y { get; set; }
    [ProtoMember(4)] public int Z { get; set; }
    [ProtoMember(5)] public int Face { get; set; }
}

[ProtoContract]
public sealed class AutoStartPacket
{
    [ProtoMember(1)] public int X { get; set; }
    [ProtoMember(2)] public int Y { get; set; }
    [ProtoMember(3)] public int Z { get; set; }
    [ProtoMember(4)] public int HotbarSlot { get; set; }

    // Client-solved anvil plan (server validates by replaying AnvilRules).
    [ProtoMember(5)] public int RecipeId { get; set; }
    [ProtoMember(6)] public ulong StartStateHash { get; set; }
    [ProtoMember(7)] public bool HasAnvilPlan { get; set; }
    [ProtoMember(8)] public List<AnvilPlanStepPacket> AnvilPlan { get; set; } = new();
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
