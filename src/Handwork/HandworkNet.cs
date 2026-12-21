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
    [ProtoMember(11)] public float PanningMs { get; set; }
    [ProtoMember(12)] public float ChiselingMs { get; set; }
    [ProtoMember(13)] public float HoeMs { get; set; }
    [ProtoMember(14)] public float ScytheMs { get; set; }
    [ProtoMember(15)] public bool ScytheStopOnRelease { get; set; }
    [ProtoMember(16)] public float IgnitionTimeScaleMs { get; set; }
    [ProtoMember(17)] public float IgnitionFirestarterRollChanceMs { get; set; }
    [ProtoMember(18)] public float IgnitionTorchActionMillisecondsMs { get; set; }
    [ProtoMember(19)] public float IgnitionFirestarterFirepitMillisecondsMs { get; set; }
    [ProtoMember(20)] public float IgnitionFirestarterCharcoalPitMillisecondsMs { get; set; }
    [ProtoMember(21)] public float IgnitionFirestarterPitKilnMillisecondsMs { get; set; }
    [ProtoMember(22)] public float IgnitionFirestarterClayOvenMillisecondsMs { get; set; }
    [ProtoMember(23)] public float IgnitionFirestarterBloomeryMillisecondsMs { get; set; }
    [ProtoMember(24)] public float IgnitionFirestarterVerticalBoilerMillisecondsMs { get; set; }
    [ProtoMember(25)] public float IgnitionFirestarterCoalPileMillisecondsMs { get; set; }
    [ProtoMember(26)] public float IgnitionFirestarterGroundStorageMillisecondsMs { get; set; }
    [ProtoMember(27)] public float IgnitionFirestarterForgeMillisecondsMs { get; set; }
    [ProtoMember(28)] public float IgnitionFirestarterBombMillisecondsMs { get; set; }
    [ProtoMember(29)] public float IgnitionFirestarterGasifierMillisecondsMs { get; set; }
    [ProtoMember(30)] public float IgnitionFirestarterExtinctTorchMillisecondsMs { get; set; }
    [ProtoMember(31)] public float IgnitionLightTorchFromFirepitMillisecondsMs { get; set; }
    [ProtoMember(32)] public float IgnitionLightTorchFromCharcoalPitMillisecondsMs { get; set; }
    [ProtoMember(33)] public float IgnitionLightTorchFromPitKilnMillisecondsMs { get; set; }
    [ProtoMember(34)] public float IgnitionLightTorchFromClayOvenMillisecondsMs { get; set; }
    [ProtoMember(35)] public float IgnitionLightTorchFromCoalPileMillisecondsMs { get; set; }
    [ProtoMember(36)] public float IgnitionLightTorchFromForgeMillisecondsMs { get; set; }
    [ProtoMember(37)] public float IgnitionLightTorchFromBoilerMillisecondsMs { get; set; }
    [ProtoMember(38)] public float IgnitionLightTorchFromGasifierMillisecondsMs { get; set; }
    [ProtoMember(39)] public float IgnitionLightTorchFromTorchMillisecondsMs { get; set; }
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
    [ProtoMember(10)] public float PanningMs { get; set; }
    [ProtoMember(11)] public float ChiselingMs { get; set; }
    [ProtoMember(12)] public float HoeMs { get; set; }
    [ProtoMember(13)] public float ScytheMs { get; set; }
    [ProtoMember(14)] public bool ScytheStopOnRelease { get; set; }
    [ProtoMember(15)] public float IgnitionTimeScaleMs { get; set; }
    [ProtoMember(16)] public float IgnitionFirestarterRollChanceMs { get; set; }
    [ProtoMember(17)] public float IgnitionTorchActionMillisecondsMs { get; set; }
    [ProtoMember(18)] public float IgnitionFirestarterFirepitMillisecondsMs { get; set; }
    [ProtoMember(19)] public float IgnitionFirestarterCharcoalPitMillisecondsMs { get; set; }
    [ProtoMember(20)] public float IgnitionFirestarterPitKilnMillisecondsMs { get; set; }
    [ProtoMember(21)] public float IgnitionFirestarterClayOvenMillisecondsMs { get; set; }
    [ProtoMember(22)] public float IgnitionFirestarterBloomeryMillisecondsMs { get; set; }
    [ProtoMember(23)] public float IgnitionFirestarterVerticalBoilerMillisecondsMs { get; set; }
    [ProtoMember(24)] public float IgnitionFirestarterCoalPileMillisecondsMs { get; set; }
    [ProtoMember(25)] public float IgnitionFirestarterGroundStorageMillisecondsMs { get; set; }
    [ProtoMember(26)] public float IgnitionFirestarterForgeMillisecondsMs { get; set; }
    [ProtoMember(27)] public float IgnitionFirestarterBombMillisecondsMs { get; set; }
    [ProtoMember(28)] public float IgnitionFirestarterGasifierMillisecondsMs { get; set; }
    [ProtoMember(29)] public float IgnitionFirestarterExtinctTorchMillisecondsMs { get; set; }
    [ProtoMember(30)] public float IgnitionLightTorchFromFirepitMillisecondsMs { get; set; }
    [ProtoMember(31)] public float IgnitionLightTorchFromCharcoalPitMillisecondsMs { get; set; }
    [ProtoMember(32)] public float IgnitionLightTorchFromPitKilnMillisecondsMs { get; set; }
    [ProtoMember(33)] public float IgnitionLightTorchFromClayOvenMillisecondsMs { get; set; }
    [ProtoMember(34)] public float IgnitionLightTorchFromCoalPileMillisecondsMs { get; set; }
    [ProtoMember(35)] public float IgnitionLightTorchFromForgeMillisecondsMs { get; set; }
    [ProtoMember(36)] public float IgnitionLightTorchFromBoilerMillisecondsMs { get; set; }
    [ProtoMember(37)] public float IgnitionLightTorchFromGasifierMillisecondsMs { get; set; }
    [ProtoMember(38)] public float IgnitionLightTorchFromTorchMillisecondsMs { get; set; }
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
public sealed class AutoFxPacket
{
    [ProtoMember(1)] public int Kind { get; set; } // 0 knapping, 1 clayforming, 2 smithing
    [ProtoMember(2)] public long PlayerEntityId { get; set; }
    [ProtoMember(3)] public int X { get; set; }
    [ProtoMember(4)] public int Y { get; set; }
    [ProtoMember(5)] public int Z { get; set; }
    [ProtoMember(6)] public int VoxelX { get; set; }
    [ProtoMember(7)] public int VoxelY { get; set; }
    [ProtoMember(8)] public int VoxelZ { get; set; }
    [ProtoMember(9)] public int Material { get; set; }
    [ProtoMember(10)] public bool Hot { get; set; }
    [ProtoMember(11)] public bool Stop { get; set; }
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
