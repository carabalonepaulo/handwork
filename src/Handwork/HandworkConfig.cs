using System.ComponentModel;

namespace Handwork;

public static class HandworkLimits
{
    // Fine-grained milliseconds (fractional allowed); UI shows a plain number field for precision.
    public const float IntervalMinMs = 0.1f;
    public const float IntervalMaxMs = 5000f;
    public const float ScytheMinMs = 150f;
}

public sealed class KnappingConfig
{
    [Description("Delay in milliseconds between manual knapping actions (holding left click). Vanilla: 250 ms.")]
    [DefaultValue(250f)]
    public float ManualIntervalMilliseconds { get; set; } = 250f;

    [Description("Delay in milliseconds between automatic knapping steps while the auto hotkey is held.")]
    [DefaultValue(250f)]
    public float AutoIntervalMilliseconds { get; set; } = 250f;

    [Description("Allow the auto hotkey to perform knapping.")]
    [DefaultValue(false)]
    public bool AutoEnabled { get; set; } = false;
}

public sealed class ClayFormingConfig
{
    [Description("Delay in milliseconds between manual clay forming actions (holding mouse button). Vanilla: 250 ms.")]
    [DefaultValue(250f)]
    public float ManualIntervalMilliseconds { get; set; } = 250f;

    [Description("Delay in milliseconds between automatic clay forming steps while the auto hotkey is held.")]
    [DefaultValue(250f)]
    public float AutoIntervalMilliseconds { get; set; } = 250f;

    [Description("Allow the auto hotkey to perform clay forming.")]
    [DefaultValue(false)]
    public bool AutoEnabled { get; set; } = false;
}

public sealed class SmithingConfig
{
    [Description("Delay in milliseconds between manual anvil hammer strikes (holding left click). Vanilla: ~750 ms (hammer swing animation).")]
    [DefaultValue(750f)]
    public float ManualIntervalMilliseconds { get; set; } = 750f;

    [Description("Delay in milliseconds between automatic anvil hammer strikes while the auto hotkey is held.")]
    [DefaultValue(750f)]
    public float AutoIntervalMilliseconds { get; set; } = 750f;

    [Description("Allow the auto hotkey to perform anvil smithing.")]
    [DefaultValue(false)]
    public bool AutoEnabled { get; set; } = false;
}

public sealed class PanningConfig
{
    [Description("Time in milliseconds to hold the pan to finish panning. Vanilla: 4000 ms.")]
    [DefaultValue(4000f)]
    public float IntervalMilliseconds { get; set; } = 4000f;
}

public sealed class ChiselingConfig
{
    [Description("Interval in milliseconds between chisel voxel operations while holding a mouse button. Vanilla: 250 ms.")]
    [DefaultValue(250f)]
    public float IntervalMilliseconds { get; set; } = 250f;
}

public sealed class HoeConfig
{
    [Description("Time in milliseconds to hold the hoe to till one soil block. Vanilla: 1000 ms.")]
    [DefaultValue(1000f)]
    public float IntervalMilliseconds { get; set; } = 1000f;
}

public sealed class ScytheConfig
{
    [Description("Time in milliseconds for one scythe swing while holding left click (one mowing action per swing). Vanilla: ~1733 ms. Minimum 150 ms.")]
    [DefaultValue(1733f)]
    public float IntervalMilliseconds { get; set; } = 1733f;

    [Description("Stop the scythe swing immediately when the left mouse button is released instead of finishing the swing animation. Vanilla: false (the swing finishes).")]
    [DefaultValue(false)]
    public bool StopOnRelease { get; set; } = false;
}

public sealed class IgnitionConfig
{
    [Description("Global multiplier applied to every ignition time (effective time = individual value * TimeScale; 0.5 = twice as fast, 1.0 = vanilla, 2.0 = twice as slow).")]
    [DefaultValue(1.0f)]
    public float TimeScale { get; set; } = 1.0f;

    [Description("Chance (0.1-1.0) that a firestarter attempt succeeds on each stop. Vanilla: 0.25. Set 1.0 to always ignite on the first attempt.")]
    [DefaultValue(0.25f)]
    public float FirestarterRollChance { get; set; } = 0.25f;

    [Description("Time in milliseconds holding a lit torch on a block to ignite it or place fire on a generic block. Vanilla: ~3200 ms (stop threshold 3000 ms).")]
    [DefaultValue(3200f)]
    public float TorchActionMilliseconds { get; set; } = 3200f;

    [Description("Firestarter time per attempt in milliseconds for firepit. Vanilla: 3000 ms.")]
    [DefaultValue(3000f)]
    public float FirestarterFirepitMilliseconds { get; set; } = 3000f;

    [Description("Firestarter time per attempt in milliseconds for charcoal pit. Vanilla: 3000 ms.")]
    [DefaultValue(3000f)]
    public float FirestarterCharcoalPitMilliseconds { get; set; } = 3000f;

    [Description("Firestarter time per attempt in milliseconds for pit kiln. Vanilla: 4000 ms.")]
    [DefaultValue(4000f)]
    public float FirestarterPitKilnMilliseconds { get; set; } = 4000f;

    [Description("Firestarter time per attempt in milliseconds for clay oven. Vanilla: 4000 ms.")]
    [DefaultValue(4000f)]
    public float FirestarterClayOvenMilliseconds { get; set; } = 4000f;

    [Description("Firestarter time per attempt in milliseconds for bloomery. Vanilla: 4000 ms.")]
    [DefaultValue(4000f)]
    public float FirestarterBloomeryMilliseconds { get; set; } = 4000f;

    [Description("Firestarter time per attempt in milliseconds for vertical boiler. Vanilla: 4000 ms.")]
    [DefaultValue(4000f)]
    public float FirestarterVerticalBoilerMilliseconds { get; set; } = 4000f;

    [Description("Firestarter time per attempt in milliseconds for coal pile (beehive kiln). Vanilla: 1500 ms.")]
    [DefaultValue(1500f)]
    public float FirestarterCoalPileMilliseconds { get; set; } = 1500f;

    [Description("Firestarter time per attempt in milliseconds for ignitable ground storage piles. Vanilla: 1500 ms.")]
    [DefaultValue(1500f)]
    public float FirestarterGroundStorageMilliseconds { get; set; } = 1500f;

    [Description("Firestarter time per attempt in milliseconds for stone forge. Vanilla: 1500 ms.")]
    [DefaultValue(1500f)]
    public float FirestarterForgeMilliseconds { get; set; } = 1500f;

    [Description("Firestarter time per attempt in milliseconds for bomb. Vanilla: 750 ms.")]
    [DefaultValue(750f)]
    public float FirestarterBombMilliseconds { get; set; } = 750f;

    [Description("Firestarter time per attempt in milliseconds for gasifier. Vanilla: 2000 ms.")]
    [DefaultValue(2000f)]
    public float FirestarterGasifierMilliseconds { get; set; } = 2000f;

    [Description("Firestarter time per attempt in milliseconds for an extinct torch placed in the world. Vanilla: 1000 ms.")]
    [DefaultValue(1000f)]
    public float FirestarterExtinctTorchMilliseconds { get; set; } = 1000f;

    [Description("Time in milliseconds holding an extinct torch on a lit firepit to light it. Vanilla: 2000 ms.")]
    [DefaultValue(2000f)]
    public float LightTorchFromFirepitMilliseconds { get; set; } = 2000f;

    [Description("Time in milliseconds holding an extinct torch on a lit charcoal pit to light it. Vanilla: 2000 ms.")]
    [DefaultValue(2000f)]
    public float LightTorchFromCharcoalPitMilliseconds { get; set; } = 2000f;

    [Description("Time in milliseconds holding an extinct torch on a lit pit kiln to light it. Vanilla: 2000 ms.")]
    [DefaultValue(2000f)]
    public float LightTorchFromPitKilnMilliseconds { get; set; } = 2000f;

    [Description("Time in milliseconds holding an extinct torch on a burning clay oven to light it. Vanilla: 2000 ms.")]
    [DefaultValue(2000f)]
    public float LightTorchFromClayOvenMilliseconds { get; set; } = 2000f;

    [Description("Time in milliseconds holding an extinct torch on a burning coal pile to light it. Vanilla: 2000 ms.")]
    [DefaultValue(2000f)]
    public float LightTorchFromCoalPileMilliseconds { get; set; } = 2000f;

    [Description("Time in milliseconds holding an extinct torch on a burning stone forge to light it. Vanilla: 2000 ms.")]
    [DefaultValue(2000f)]
    public float LightTorchFromForgeMilliseconds { get; set; } = 2000f;

    [Description("Time in milliseconds holding an extinct torch on a burning vertical boiler to light it. Vanilla: 3000 ms.")]
    [DefaultValue(3000f)]
    public float LightTorchFromBoilerMilliseconds { get; set; } = 3000f;

    [Description("Time in milliseconds holding an extinct torch on a lit gasifier to light it. Vanilla: 3000 ms.")]
    [DefaultValue(3000f)]
    public float LightTorchFromGasifierMilliseconds { get; set; } = 3000f;

    [Description("Time in milliseconds holding an extinct torch on a placed lit torch to light it. Vanilla: 2000 ms.")]
    [DefaultValue(2000f)]
    public float LightTorchFromTorchMilliseconds { get; set; } = 2000f;
}
/// <summary>
/// Flat settings object for ConfigLib: ConfigLib 1.13's managed-config schema only reflects
/// top-level primitive members (nested section objects are ignored and show an empty screen).
/// ConfigKit uses the nested HandworkConfig directly.
/// </summary>
public sealed class HandworkConfigFlat
{
    [Description("Delay in milliseconds between manual knapping actions (holding left click). Vanilla: 250 ms.")]
    [DefaultValue(250f)]
    public float KnappingManualIntervalMilliseconds { get; set; } = 250f;

    [Description("Delay in milliseconds between automatic knapping steps while the auto hotkey is held.")]
    [DefaultValue(250f)]
    public float KnappingAutoIntervalMilliseconds { get; set; } = 250f;

    [Description("Allow the auto hotkey to perform knapping.")]
    [DefaultValue(false)]
    public bool KnappingAutoEnabled { get; set; } = false;

    [Description("Delay in milliseconds between manual clay forming actions (holding mouse button). Vanilla: 250 ms.")]
    [DefaultValue(250f)]
    public float ClayFormingManualIntervalMilliseconds { get; set; } = 250f;

    [Description("Delay in milliseconds between automatic clay forming steps while the auto hotkey is held.")]
    [DefaultValue(250f)]
    public float ClayFormingAutoIntervalMilliseconds { get; set; } = 250f;

    [Description("Allow the auto hotkey to perform clay forming.")]
    [DefaultValue(false)]
    public bool ClayFormingAutoEnabled { get; set; } = false;

    [Description("Delay in milliseconds between manual anvil hammer strikes (holding left click). Vanilla: ~750 ms (hammer swing animation).")]
    [DefaultValue(750f)]
    public float SmithingManualIntervalMilliseconds { get; set; } = 750f;

    [Description("Delay in milliseconds between automatic anvil hammer strikes while the auto hotkey is held.")]
    [DefaultValue(750f)]
    public float SmithingAutoIntervalMilliseconds { get; set; } = 750f;

    [Description("Allow the auto hotkey to perform anvil smithing.")]
    [DefaultValue(false)]
    public bool SmithingAutoEnabled { get; set; } = false;

    [Description("Time in milliseconds to hold the pan to finish panning. Vanilla: 4000 ms.")]
    [DefaultValue(4000f)]
    public float PanningIntervalMilliseconds { get; set; } = 4000f;

    [Description("Interval in milliseconds between chisel voxel operations while holding a mouse button. Vanilla: 250 ms.")]
    [DefaultValue(250f)]
    public float ChiselingIntervalMilliseconds { get; set; } = 250f;

    [Description("Time in milliseconds to hold the hoe to till one soil block. Vanilla: 1000 ms.")]
    [DefaultValue(1000f)]
    public float HoeIntervalMilliseconds { get; set; } = 1000f;

    [Description("Time in milliseconds for one scythe swing while holding left click (one mowing action per swing). Vanilla: ~1733 ms. Minimum 150 ms.")]
    [DefaultValue(1733f)]
    public float ScytheIntervalMilliseconds { get; set; } = 1733f;

    [Description("Stop the scythe swing immediately when the left mouse button is released instead of finishing the swing animation. Vanilla: false (the swing finishes).")]
    [DefaultValue(false)]
    public bool ScytheStopOnRelease { get; set; } = false;

    [Description("Global multiplier applied to every ignition time (effective time = individual value * TimeScale; 0.5 = twice as fast, 1.0 = vanilla, 2.0 = twice as slow).")]
    [DefaultValue(1.0f)]
    public float IgnitionTimeScale { get; set; } = 1.0f;

    [Description("Chance (0.1-1.0) that a firestarter attempt succeeds on each stop. Vanilla: 0.25. Set 1.0 to always ignite on the first attempt.")]
    [DefaultValue(0.25f)]
    public float IgnitionFirestarterRollChance { get; set; } = 0.25f;

    [Description("Time in milliseconds holding a lit torch on a block to ignite it or place fire on a generic block. Vanilla: ~3200 ms (stop threshold 3000 ms).")]
    [DefaultValue(3200f)]
    public float IgnitionTorchActionMilliseconds { get; set; } = 3200f;

    [Description("Firestarter time per attempt in milliseconds for firepit. Vanilla: 3000 ms.")]
    [DefaultValue(3000f)]
    public float IgnitionFirestarterFirepitMilliseconds { get; set; } = 3000f;

    [Description("Firestarter time per attempt in milliseconds for charcoal pit. Vanilla: 3000 ms.")]
    [DefaultValue(3000f)]
    public float IgnitionFirestarterCharcoalPitMilliseconds { get; set; } = 3000f;

    [Description("Firestarter time per attempt in milliseconds for pit kiln. Vanilla: 4000 ms.")]
    [DefaultValue(4000f)]
    public float IgnitionFirestarterPitKilnMilliseconds { get; set; } = 4000f;

    [Description("Firestarter time per attempt in milliseconds for clay oven. Vanilla: 4000 ms.")]
    [DefaultValue(4000f)]
    public float IgnitionFirestarterClayOvenMilliseconds { get; set; } = 4000f;

    [Description("Firestarter time per attempt in milliseconds for bloomery. Vanilla: 4000 ms.")]
    [DefaultValue(4000f)]
    public float IgnitionFirestarterBloomeryMilliseconds { get; set; } = 4000f;

    [Description("Firestarter time per attempt in milliseconds for vertical boiler. Vanilla: 4000 ms.")]
    [DefaultValue(4000f)]
    public float IgnitionFirestarterVerticalBoilerMilliseconds { get; set; } = 4000f;

    [Description("Firestarter time per attempt in milliseconds for coal pile (beehive kiln). Vanilla: 1500 ms.")]
    [DefaultValue(1500f)]
    public float IgnitionFirestarterCoalPileMilliseconds { get; set; } = 1500f;

    [Description("Firestarter time per attempt in milliseconds for ignitable ground storage piles. Vanilla: 1500 ms.")]
    [DefaultValue(1500f)]
    public float IgnitionFirestarterGroundStorageMilliseconds { get; set; } = 1500f;

    [Description("Firestarter time per attempt in milliseconds for stone forge. Vanilla: 1500 ms.")]
    [DefaultValue(1500f)]
    public float IgnitionFirestarterForgeMilliseconds { get; set; } = 1500f;

    [Description("Firestarter time per attempt in milliseconds for bomb. Vanilla: 750 ms.")]
    [DefaultValue(750f)]
    public float IgnitionFirestarterBombMilliseconds { get; set; } = 750f;

    [Description("Firestarter time per attempt in milliseconds for gasifier. Vanilla: 2000 ms.")]
    [DefaultValue(2000f)]
    public float IgnitionFirestarterGasifierMilliseconds { get; set; } = 2000f;

    [Description("Firestarter time per attempt in milliseconds for an extinct torch placed in the world. Vanilla: 1000 ms.")]
    [DefaultValue(1000f)]
    public float IgnitionFirestarterExtinctTorchMilliseconds { get; set; } = 1000f;

    [Description("Time in milliseconds holding an extinct torch on a lit firepit to light it. Vanilla: 2000 ms.")]
    [DefaultValue(2000f)]
    public float IgnitionLightTorchFromFirepitMilliseconds { get; set; } = 2000f;

    [Description("Time in milliseconds holding an extinct torch on a lit charcoal pit to light it. Vanilla: 2000 ms.")]
    [DefaultValue(2000f)]
    public float IgnitionLightTorchFromCharcoalPitMilliseconds { get; set; } = 2000f;

    [Description("Time in milliseconds holding an extinct torch on a lit pit kiln to light it. Vanilla: 2000 ms.")]
    [DefaultValue(2000f)]
    public float IgnitionLightTorchFromPitKilnMilliseconds { get; set; } = 2000f;

    [Description("Time in milliseconds holding an extinct torch on a burning clay oven to light it. Vanilla: 2000 ms.")]
    [DefaultValue(2000f)]
    public float IgnitionLightTorchFromClayOvenMilliseconds { get; set; } = 2000f;

    [Description("Time in milliseconds holding an extinct torch on a burning coal pile to light it. Vanilla: 2000 ms.")]
    [DefaultValue(2000f)]
    public float IgnitionLightTorchFromCoalPileMilliseconds { get; set; } = 2000f;

    [Description("Time in milliseconds holding an extinct torch on a burning stone forge to light it. Vanilla: 2000 ms.")]
    [DefaultValue(2000f)]
    public float IgnitionLightTorchFromForgeMilliseconds { get; set; } = 2000f;

    [Description("Time in milliseconds holding an extinct torch on a burning vertical boiler to light it. Vanilla: 3000 ms.")]
    [DefaultValue(3000f)]
    public float IgnitionLightTorchFromBoilerMilliseconds { get; set; } = 3000f;

    [Description("Time in milliseconds holding an extinct torch on a lit gasifier to light it. Vanilla: 3000 ms.")]
    [DefaultValue(3000f)]
    public float IgnitionLightTorchFromGasifierMilliseconds { get; set; } = 3000f;

    [Description("Time in milliseconds holding an extinct torch on a placed lit torch to light it. Vanilla: 2000 ms.")]
    [DefaultValue(2000f)]
    public float IgnitionLightTorchFromTorchMilliseconds { get; set; } = 2000f;
    public static HandworkConfigFlat FromNested(HandworkConfig c) => new()
    {
        KnappingManualIntervalMilliseconds = c.Knapping.ManualIntervalMilliseconds,
        KnappingAutoIntervalMilliseconds = c.Knapping.AutoIntervalMilliseconds,
        KnappingAutoEnabled = c.Knapping.AutoEnabled,
        ClayFormingManualIntervalMilliseconds = c.ClayForming.ManualIntervalMilliseconds,
        ClayFormingAutoIntervalMilliseconds = c.ClayForming.AutoIntervalMilliseconds,
        ClayFormingAutoEnabled = c.ClayForming.AutoEnabled,
        SmithingManualIntervalMilliseconds = c.Smithing.ManualIntervalMilliseconds,
        SmithingAutoIntervalMilliseconds = c.Smithing.AutoIntervalMilliseconds,
        SmithingAutoEnabled = c.Smithing.AutoEnabled,
        PanningIntervalMilliseconds = c.Panning.IntervalMilliseconds,
        ChiselingIntervalMilliseconds = c.Chiseling.IntervalMilliseconds,
        HoeIntervalMilliseconds = c.Hoe.IntervalMilliseconds,
        ScytheIntervalMilliseconds = c.Scythe.IntervalMilliseconds,
        ScytheStopOnRelease = c.Scythe.StopOnRelease,
        IgnitionTimeScale = c.Ignition.TimeScale,
        IgnitionFirestarterRollChance = c.Ignition.FirestarterRollChance,
        IgnitionTorchActionMilliseconds = c.Ignition.TorchActionMilliseconds,
        IgnitionFirestarterFirepitMilliseconds = c.Ignition.FirestarterFirepitMilliseconds,
        IgnitionFirestarterCharcoalPitMilliseconds = c.Ignition.FirestarterCharcoalPitMilliseconds,
        IgnitionFirestarterPitKilnMilliseconds = c.Ignition.FirestarterPitKilnMilliseconds,
        IgnitionFirestarterClayOvenMilliseconds = c.Ignition.FirestarterClayOvenMilliseconds,
        IgnitionFirestarterBloomeryMilliseconds = c.Ignition.FirestarterBloomeryMilliseconds,
        IgnitionFirestarterVerticalBoilerMilliseconds = c.Ignition.FirestarterVerticalBoilerMilliseconds,
        IgnitionFirestarterCoalPileMilliseconds = c.Ignition.FirestarterCoalPileMilliseconds,
        IgnitionFirestarterGroundStorageMilliseconds = c.Ignition.FirestarterGroundStorageMilliseconds,
        IgnitionFirestarterForgeMilliseconds = c.Ignition.FirestarterForgeMilliseconds,
        IgnitionFirestarterBombMilliseconds = c.Ignition.FirestarterBombMilliseconds,
        IgnitionFirestarterGasifierMilliseconds = c.Ignition.FirestarterGasifierMilliseconds,
        IgnitionFirestarterExtinctTorchMilliseconds = c.Ignition.FirestarterExtinctTorchMilliseconds,
        IgnitionLightTorchFromFirepitMilliseconds = c.Ignition.LightTorchFromFirepitMilliseconds,
        IgnitionLightTorchFromCharcoalPitMilliseconds = c.Ignition.LightTorchFromCharcoalPitMilliseconds,
        IgnitionLightTorchFromPitKilnMilliseconds = c.Ignition.LightTorchFromPitKilnMilliseconds,
        IgnitionLightTorchFromClayOvenMilliseconds = c.Ignition.LightTorchFromClayOvenMilliseconds,
        IgnitionLightTorchFromCoalPileMilliseconds = c.Ignition.LightTorchFromCoalPileMilliseconds,
        IgnitionLightTorchFromForgeMilliseconds = c.Ignition.LightTorchFromForgeMilliseconds,
        IgnitionLightTorchFromBoilerMilliseconds = c.Ignition.LightTorchFromBoilerMilliseconds,
        IgnitionLightTorchFromGasifierMilliseconds = c.Ignition.LightTorchFromGasifierMilliseconds,
        IgnitionLightTorchFromTorchMilliseconds = c.Ignition.LightTorchFromTorchMilliseconds
    };

    public void CopyFromNested(HandworkConfig c)
    {
        KnappingManualIntervalMilliseconds = c.Knapping.ManualIntervalMilliseconds;
        KnappingAutoIntervalMilliseconds = c.Knapping.AutoIntervalMilliseconds;
        KnappingAutoEnabled = c.Knapping.AutoEnabled;
        ClayFormingManualIntervalMilliseconds = c.ClayForming.ManualIntervalMilliseconds;
        ClayFormingAutoIntervalMilliseconds = c.ClayForming.AutoIntervalMilliseconds;
        ClayFormingAutoEnabled = c.ClayForming.AutoEnabled;
        SmithingManualIntervalMilliseconds = c.Smithing.ManualIntervalMilliseconds;
        SmithingAutoIntervalMilliseconds = c.Smithing.AutoIntervalMilliseconds;
        SmithingAutoEnabled = c.Smithing.AutoEnabled;
        PanningIntervalMilliseconds = c.Panning.IntervalMilliseconds;
        ChiselingIntervalMilliseconds = c.Chiseling.IntervalMilliseconds;
        HoeIntervalMilliseconds = c.Hoe.IntervalMilliseconds;
        ScytheIntervalMilliseconds = c.Scythe.IntervalMilliseconds;
        ScytheStopOnRelease = c.Scythe.StopOnRelease;
        IgnitionTimeScale = c.Ignition.TimeScale;
        IgnitionFirestarterRollChance = c.Ignition.FirestarterRollChance;
        IgnitionTorchActionMilliseconds = c.Ignition.TorchActionMilliseconds;
        IgnitionFirestarterFirepitMilliseconds = c.Ignition.FirestarterFirepitMilliseconds;
        IgnitionFirestarterCharcoalPitMilliseconds = c.Ignition.FirestarterCharcoalPitMilliseconds;
        IgnitionFirestarterPitKilnMilliseconds = c.Ignition.FirestarterPitKilnMilliseconds;
        IgnitionFirestarterClayOvenMilliseconds = c.Ignition.FirestarterClayOvenMilliseconds;
        IgnitionFirestarterBloomeryMilliseconds = c.Ignition.FirestarterBloomeryMilliseconds;
        IgnitionFirestarterVerticalBoilerMilliseconds = c.Ignition.FirestarterVerticalBoilerMilliseconds;
        IgnitionFirestarterCoalPileMilliseconds = c.Ignition.FirestarterCoalPileMilliseconds;
        IgnitionFirestarterGroundStorageMilliseconds = c.Ignition.FirestarterGroundStorageMilliseconds;
        IgnitionFirestarterForgeMilliseconds = c.Ignition.FirestarterForgeMilliseconds;
        IgnitionFirestarterBombMilliseconds = c.Ignition.FirestarterBombMilliseconds;
        IgnitionFirestarterGasifierMilliseconds = c.Ignition.FirestarterGasifierMilliseconds;
        IgnitionFirestarterExtinctTorchMilliseconds = c.Ignition.FirestarterExtinctTorchMilliseconds;
        IgnitionLightTorchFromFirepitMilliseconds = c.Ignition.LightTorchFromFirepitMilliseconds;
        IgnitionLightTorchFromCharcoalPitMilliseconds = c.Ignition.LightTorchFromCharcoalPitMilliseconds;
        IgnitionLightTorchFromPitKilnMilliseconds = c.Ignition.LightTorchFromPitKilnMilliseconds;
        IgnitionLightTorchFromClayOvenMilliseconds = c.Ignition.LightTorchFromClayOvenMilliseconds;
        IgnitionLightTorchFromCoalPileMilliseconds = c.Ignition.LightTorchFromCoalPileMilliseconds;
        IgnitionLightTorchFromForgeMilliseconds = c.Ignition.LightTorchFromForgeMilliseconds;
        IgnitionLightTorchFromBoilerMilliseconds = c.Ignition.LightTorchFromBoilerMilliseconds;
        IgnitionLightTorchFromGasifierMilliseconds = c.Ignition.LightTorchFromGasifierMilliseconds;
        IgnitionLightTorchFromTorchMilliseconds = c.Ignition.LightTorchFromTorchMilliseconds;
    }

    public HandworkConfig ToNested() => new()
    {
        Knapping = new KnappingConfig
        {
            ManualIntervalMilliseconds = KnappingManualIntervalMilliseconds,
            AutoIntervalMilliseconds = KnappingAutoIntervalMilliseconds,
            AutoEnabled = KnappingAutoEnabled
        },
        ClayForming = new ClayFormingConfig
        {
            ManualIntervalMilliseconds = ClayFormingManualIntervalMilliseconds,
            AutoIntervalMilliseconds = ClayFormingAutoIntervalMilliseconds,
            AutoEnabled = ClayFormingAutoEnabled
        },
        Smithing = new SmithingConfig
        {
            ManualIntervalMilliseconds = SmithingManualIntervalMilliseconds,
            AutoIntervalMilliseconds = SmithingAutoIntervalMilliseconds,
            AutoEnabled = SmithingAutoEnabled
        },
        Panning = new PanningConfig
        {
            IntervalMilliseconds = PanningIntervalMilliseconds
        },
        Chiseling = new ChiselingConfig
        {
            IntervalMilliseconds = ChiselingIntervalMilliseconds
        },
        Hoe = new HoeConfig
        {
            IntervalMilliseconds = HoeIntervalMilliseconds
        },
        Scythe = new ScytheConfig
        {
            IntervalMilliseconds = ScytheIntervalMilliseconds,
            StopOnRelease = ScytheStopOnRelease
        },
        Ignition = new IgnitionConfig
        {
            TimeScale = IgnitionTimeScale,
            FirestarterRollChance = IgnitionFirestarterRollChance,
            TorchActionMilliseconds = IgnitionTorchActionMilliseconds,
            FirestarterFirepitMilliseconds = IgnitionFirestarterFirepitMilliseconds,
            FirestarterCharcoalPitMilliseconds = IgnitionFirestarterCharcoalPitMilliseconds,
            FirestarterPitKilnMilliseconds = IgnitionFirestarterPitKilnMilliseconds,
            FirestarterClayOvenMilliseconds = IgnitionFirestarterClayOvenMilliseconds,
            FirestarterBloomeryMilliseconds = IgnitionFirestarterBloomeryMilliseconds,
            FirestarterVerticalBoilerMilliseconds = IgnitionFirestarterVerticalBoilerMilliseconds,
            FirestarterCoalPileMilliseconds = IgnitionFirestarterCoalPileMilliseconds,
            FirestarterGroundStorageMilliseconds = IgnitionFirestarterGroundStorageMilliseconds,
            FirestarterForgeMilliseconds = IgnitionFirestarterForgeMilliseconds,
            FirestarterBombMilliseconds = IgnitionFirestarterBombMilliseconds,
            FirestarterGasifierMilliseconds = IgnitionFirestarterGasifierMilliseconds,
            FirestarterExtinctTorchMilliseconds = IgnitionFirestarterExtinctTorchMilliseconds,
            LightTorchFromFirepitMilliseconds = IgnitionLightTorchFromFirepitMilliseconds,
            LightTorchFromCharcoalPitMilliseconds = IgnitionLightTorchFromCharcoalPitMilliseconds,
            LightTorchFromPitKilnMilliseconds = IgnitionLightTorchFromPitKilnMilliseconds,
            LightTorchFromClayOvenMilliseconds = IgnitionLightTorchFromClayOvenMilliseconds,
            LightTorchFromCoalPileMilliseconds = IgnitionLightTorchFromCoalPileMilliseconds,
            LightTorchFromForgeMilliseconds = IgnitionLightTorchFromForgeMilliseconds,
            LightTorchFromBoilerMilliseconds = IgnitionLightTorchFromBoilerMilliseconds,
            LightTorchFromGasifierMilliseconds = IgnitionLightTorchFromGasifierMilliseconds,
            LightTorchFromTorchMilliseconds = IgnitionLightTorchFromTorchMilliseconds
        }
    };
}

public sealed class HandworkConfig
{
    public KnappingConfig Knapping { get; set; } = new();
    public ClayFormingConfig ClayForming { get; set; } = new();
    public SmithingConfig Smithing { get; set; } = new();
    public PanningConfig Panning { get; set; } = new();
    public ChiselingConfig Chiseling { get; set; } = new();
    public HoeConfig Hoe { get; set; } = new();
    public ScytheConfig Scythe { get; set; } = new();
    public IgnitionConfig Ignition { get; set; } = new();

    public HandworkConfig Clone() => new()
    {
        Knapping = new KnappingConfig
        {
            ManualIntervalMilliseconds = Knapping.ManualIntervalMilliseconds,
            AutoIntervalMilliseconds = Knapping.AutoIntervalMilliseconds,
            AutoEnabled = Knapping.AutoEnabled
        },
        ClayForming = new ClayFormingConfig
        {
            ManualIntervalMilliseconds = ClayForming.ManualIntervalMilliseconds,
            AutoIntervalMilliseconds = ClayForming.AutoIntervalMilliseconds,
            AutoEnabled = ClayForming.AutoEnabled
        },
        Smithing = new SmithingConfig
        {
            ManualIntervalMilliseconds = Smithing.ManualIntervalMilliseconds,
            AutoIntervalMilliseconds = Smithing.AutoIntervalMilliseconds,
            AutoEnabled = Smithing.AutoEnabled
        },
        Panning = new PanningConfig
        {
            IntervalMilliseconds = Panning.IntervalMilliseconds
        },
        Chiseling = new ChiselingConfig
        {
            IntervalMilliseconds = Chiseling.IntervalMilliseconds
        },
        Hoe = new HoeConfig
        {
            IntervalMilliseconds = Hoe.IntervalMilliseconds
        },
        Scythe = new ScytheConfig
        {
            IntervalMilliseconds = Scythe.IntervalMilliseconds,
            StopOnRelease = Scythe.StopOnRelease
        },
        Ignition = new IgnitionConfig
        {
            TimeScale = Ignition.TimeScale,
            FirestarterRollChance = Ignition.FirestarterRollChance,
            TorchActionMilliseconds = Ignition.TorchActionMilliseconds,
            FirestarterFirepitMilliseconds = Ignition.FirestarterFirepitMilliseconds,
            FirestarterCharcoalPitMilliseconds = Ignition.FirestarterCharcoalPitMilliseconds,
            FirestarterPitKilnMilliseconds = Ignition.FirestarterPitKilnMilliseconds,
            FirestarterClayOvenMilliseconds = Ignition.FirestarterClayOvenMilliseconds,
            FirestarterBloomeryMilliseconds = Ignition.FirestarterBloomeryMilliseconds,
            FirestarterVerticalBoilerMilliseconds = Ignition.FirestarterVerticalBoilerMilliseconds,
            FirestarterCoalPileMilliseconds = Ignition.FirestarterCoalPileMilliseconds,
            FirestarterGroundStorageMilliseconds = Ignition.FirestarterGroundStorageMilliseconds,
            FirestarterForgeMilliseconds = Ignition.FirestarterForgeMilliseconds,
            FirestarterBombMilliseconds = Ignition.FirestarterBombMilliseconds,
            FirestarterGasifierMilliseconds = Ignition.FirestarterGasifierMilliseconds,
            FirestarterExtinctTorchMilliseconds = Ignition.FirestarterExtinctTorchMilliseconds,
            LightTorchFromFirepitMilliseconds = Ignition.LightTorchFromFirepitMilliseconds,
            LightTorchFromCharcoalPitMilliseconds = Ignition.LightTorchFromCharcoalPitMilliseconds,
            LightTorchFromPitKilnMilliseconds = Ignition.LightTorchFromPitKilnMilliseconds,
            LightTorchFromClayOvenMilliseconds = Ignition.LightTorchFromClayOvenMilliseconds,
            LightTorchFromCoalPileMilliseconds = Ignition.LightTorchFromCoalPileMilliseconds,
            LightTorchFromForgeMilliseconds = Ignition.LightTorchFromForgeMilliseconds,
            LightTorchFromBoilerMilliseconds = Ignition.LightTorchFromBoilerMilliseconds,
            LightTorchFromGasifierMilliseconds = Ignition.LightTorchFromGasifierMilliseconds,
            LightTorchFromTorchMilliseconds = Ignition.LightTorchFromTorchMilliseconds
        }
    };

    public void CopyFrom(HandworkConfig other)
    {
        Knapping.ManualIntervalMilliseconds = other.Knapping.ManualIntervalMilliseconds;
        Knapping.AutoIntervalMilliseconds = other.Knapping.AutoIntervalMilliseconds;
        Knapping.AutoEnabled = other.Knapping.AutoEnabled;
        ClayForming.ManualIntervalMilliseconds = other.ClayForming.ManualIntervalMilliseconds;
        ClayForming.AutoIntervalMilliseconds = other.ClayForming.AutoIntervalMilliseconds;
        ClayForming.AutoEnabled = other.ClayForming.AutoEnabled;
        Smithing.ManualIntervalMilliseconds = other.Smithing.ManualIntervalMilliseconds;
        Smithing.AutoIntervalMilliseconds = other.Smithing.AutoIntervalMilliseconds;
        Smithing.AutoEnabled = other.Smithing.AutoEnabled;
        Panning.IntervalMilliseconds = other.Panning.IntervalMilliseconds;
        Chiseling.IntervalMilliseconds = other.Chiseling.IntervalMilliseconds;
        Hoe.IntervalMilliseconds = other.Hoe.IntervalMilliseconds;
        Scythe.IntervalMilliseconds = other.Scythe.IntervalMilliseconds;
        Scythe.StopOnRelease = other.Scythe.StopOnRelease;
        Ignition.TimeScale = other.Ignition.TimeScale;
        Ignition.FirestarterRollChance = other.Ignition.FirestarterRollChance;
        Ignition.TorchActionMilliseconds = other.Ignition.TorchActionMilliseconds;
        Ignition.FirestarterFirepitMilliseconds = other.Ignition.FirestarterFirepitMilliseconds;
        Ignition.FirestarterCharcoalPitMilliseconds = other.Ignition.FirestarterCharcoalPitMilliseconds;
        Ignition.FirestarterPitKilnMilliseconds = other.Ignition.FirestarterPitKilnMilliseconds;
        Ignition.FirestarterClayOvenMilliseconds = other.Ignition.FirestarterClayOvenMilliseconds;
        Ignition.FirestarterBloomeryMilliseconds = other.Ignition.FirestarterBloomeryMilliseconds;
        Ignition.FirestarterVerticalBoilerMilliseconds = other.Ignition.FirestarterVerticalBoilerMilliseconds;
        Ignition.FirestarterCoalPileMilliseconds = other.Ignition.FirestarterCoalPileMilliseconds;
        Ignition.FirestarterGroundStorageMilliseconds = other.Ignition.FirestarterGroundStorageMilliseconds;
        Ignition.FirestarterForgeMilliseconds = other.Ignition.FirestarterForgeMilliseconds;
        Ignition.FirestarterBombMilliseconds = other.Ignition.FirestarterBombMilliseconds;
        Ignition.FirestarterGasifierMilliseconds = other.Ignition.FirestarterGasifierMilliseconds;
        Ignition.FirestarterExtinctTorchMilliseconds = other.Ignition.FirestarterExtinctTorchMilliseconds;
        Ignition.LightTorchFromFirepitMilliseconds = other.Ignition.LightTorchFromFirepitMilliseconds;
        Ignition.LightTorchFromCharcoalPitMilliseconds = other.Ignition.LightTorchFromCharcoalPitMilliseconds;
        Ignition.LightTorchFromPitKilnMilliseconds = other.Ignition.LightTorchFromPitKilnMilliseconds;
        Ignition.LightTorchFromClayOvenMilliseconds = other.Ignition.LightTorchFromClayOvenMilliseconds;
        Ignition.LightTorchFromCoalPileMilliseconds = other.Ignition.LightTorchFromCoalPileMilliseconds;
        Ignition.LightTorchFromForgeMilliseconds = other.Ignition.LightTorchFromForgeMilliseconds;
        Ignition.LightTorchFromBoilerMilliseconds = other.Ignition.LightTorchFromBoilerMilliseconds;
        Ignition.LightTorchFromGasifierMilliseconds = other.Ignition.LightTorchFromGasifierMilliseconds;
        Ignition.LightTorchFromTorchMilliseconds = other.Ignition.LightTorchFromTorchMilliseconds;
    }

    /// <summary>Clamp invalid values loaded from disk/old/malformed config. Returns true if anything changed.</summary>
    public bool Normalize()
    {
        bool changed = false;
        if (Knapping == null) { Knapping = new(); changed = true; }
        if (ClayForming == null) { ClayForming = new(); changed = true; }
        if (Smithing == null) { Smithing = new(); changed = true; }
        if (Panning == null) { Panning = new(); changed = true; }
        if (Chiseling == null) { Chiseling = new(); changed = true; }
        if (Hoe == null) { Hoe = new(); changed = true; }
        if (Scythe == null) { Scythe = new(); changed = true; }
        if (Ignition == null) { Ignition = new(); changed = true; }

        changed |= NormalizePair(Knapping.ManualIntervalMilliseconds, Knapping.AutoIntervalMilliseconds, 250f, 250f,
            (m, a) => { Knapping.ManualIntervalMilliseconds = m; Knapping.AutoIntervalMilliseconds = a; });
        changed |= NormalizePair(ClayForming.ManualIntervalMilliseconds, ClayForming.AutoIntervalMilliseconds, 250f, 250f,
            (m, a) => { ClayForming.ManualIntervalMilliseconds = m; ClayForming.AutoIntervalMilliseconds = a; });
        changed |= NormalizePair(Smithing.ManualIntervalMilliseconds, Smithing.AutoIntervalMilliseconds, 750f, 750f,
            (m, a) => { Smithing.ManualIntervalMilliseconds = m; Smithing.AutoIntervalMilliseconds = a; });
        changed |= NormalizeSingle(Panning.IntervalMilliseconds, 4000f,
            v => Panning.IntervalMilliseconds = v);
        changed |= NormalizeSingle(Chiseling.IntervalMilliseconds, 250f,
            v => Chiseling.IntervalMilliseconds = v);
        changed |= NormalizeSingle(Hoe.IntervalMilliseconds, 1000f,
            v => Hoe.IntervalMilliseconds = v);
        changed |= NormalizeSingle(Scythe.IntervalMilliseconds, 1733f, HandworkLimits.ScytheMinMs,
            v => Scythe.IntervalMilliseconds = v);
        changed |= ClampFloat(Ignition.TimeScale, 1.0f, 0.1f, 10.0f, v => Ignition.TimeScale = v);
        changed |= ClampFloat(Ignition.FirestarterRollChance, 0.25f, 0.1f, 1.0f, v => Ignition.FirestarterRollChance = v);
        changed |= NormalizeSingle(Ignition.TorchActionMilliseconds, 3200f, v => Ignition.TorchActionMilliseconds = v);
        changed |= NormalizeSingle(Ignition.FirestarterFirepitMilliseconds, 3000f, v => Ignition.FirestarterFirepitMilliseconds = v);
        changed |= NormalizeSingle(Ignition.FirestarterCharcoalPitMilliseconds, 3000f, v => Ignition.FirestarterCharcoalPitMilliseconds = v);
        changed |= NormalizeSingle(Ignition.FirestarterPitKilnMilliseconds, 4000f, v => Ignition.FirestarterPitKilnMilliseconds = v);
        changed |= NormalizeSingle(Ignition.FirestarterClayOvenMilliseconds, 4000f, v => Ignition.FirestarterClayOvenMilliseconds = v);
        changed |= NormalizeSingle(Ignition.FirestarterBloomeryMilliseconds, 4000f, v => Ignition.FirestarterBloomeryMilliseconds = v);
        changed |= NormalizeSingle(Ignition.FirestarterVerticalBoilerMilliseconds, 4000f, v => Ignition.FirestarterVerticalBoilerMilliseconds = v);
        changed |= NormalizeSingle(Ignition.FirestarterCoalPileMilliseconds, 1500f, v => Ignition.FirestarterCoalPileMilliseconds = v);
        changed |= NormalizeSingle(Ignition.FirestarterGroundStorageMilliseconds, 1500f, v => Ignition.FirestarterGroundStorageMilliseconds = v);
        changed |= NormalizeSingle(Ignition.FirestarterForgeMilliseconds, 1500f, v => Ignition.FirestarterForgeMilliseconds = v);
        changed |= NormalizeSingle(Ignition.FirestarterBombMilliseconds, 750f, v => Ignition.FirestarterBombMilliseconds = v);
        changed |= NormalizeSingle(Ignition.FirestarterGasifierMilliseconds, 2000f, v => Ignition.FirestarterGasifierMilliseconds = v);
        changed |= NormalizeSingle(Ignition.FirestarterExtinctTorchMilliseconds, 1000f, v => Ignition.FirestarterExtinctTorchMilliseconds = v);
        changed |= NormalizeSingle(Ignition.LightTorchFromFirepitMilliseconds, 2000f, v => Ignition.LightTorchFromFirepitMilliseconds = v);
        changed |= NormalizeSingle(Ignition.LightTorchFromCharcoalPitMilliseconds, 2000f, v => Ignition.LightTorchFromCharcoalPitMilliseconds = v);
        changed |= NormalizeSingle(Ignition.LightTorchFromPitKilnMilliseconds, 2000f, v => Ignition.LightTorchFromPitKilnMilliseconds = v);
        changed |= NormalizeSingle(Ignition.LightTorchFromClayOvenMilliseconds, 2000f, v => Ignition.LightTorchFromClayOvenMilliseconds = v);
        changed |= NormalizeSingle(Ignition.LightTorchFromCoalPileMilliseconds, 2000f, v => Ignition.LightTorchFromCoalPileMilliseconds = v);
        changed |= NormalizeSingle(Ignition.LightTorchFromForgeMilliseconds, 2000f, v => Ignition.LightTorchFromForgeMilliseconds = v);
        changed |= NormalizeSingle(Ignition.LightTorchFromBoilerMilliseconds, 3000f, v => Ignition.LightTorchFromBoilerMilliseconds = v);
        changed |= NormalizeSingle(Ignition.LightTorchFromGasifierMilliseconds, 3000f, v => Ignition.LightTorchFromGasifierMilliseconds = v);
        changed |= NormalizeSingle(Ignition.LightTorchFromTorchMilliseconds, 2000f, v => Ignition.LightTorchFromTorchMilliseconds = v);
        return changed;
    }

    private static bool NormalizeSingle(float value, float defaultValue, Action<float> set) =>
        NormalizeSingle(value, defaultValue, HandworkLimits.IntervalMinMs, set);

    private static bool NormalizeSingle(float value, float defaultValue, float minMs, Action<float> set)
    {
        bool changed = ClampMs(ref value, defaultValue, minMs);
        if (changed) set(value);
        return changed;
    }

    private static bool NormalizePair(float manual, float auto, float manualDefault, float autoDefault, Action<float, float> set)
    {
        bool changed = false;
        if (ClampMs(ref manual, manualDefault)) changed = true;
        if (ClampMs(ref auto, autoDefault)) changed = true;
        if (changed) set(manual, auto);
        return changed;
    }

    private static bool ClampMs(ref float value, float defaultValue, float minMs = HandworkLimits.IntervalMinMs)
    {
        if (float.IsNaN(value) || float.IsInfinity(value))
        {
            value = defaultValue;
            return true;
        }
        if (value < minMs) { value = minMs; return true; }
        if (value > HandworkLimits.IntervalMaxMs) { value = HandworkLimits.IntervalMaxMs; return true; }
        return false;
    }

    private static bool ClampFloat(float value, float defaultValue, float min, float max, Action<float> set)
    {
        float result = value;
        bool changed = false;
        if (float.IsNaN(result) || float.IsInfinity(result)) { result = defaultValue; changed = true; }
        else if (result < min) { result = min; changed = true; }
        else if (result > max) { result = max; changed = true; }
        if (changed) set(result);
        return changed;
    }
}
