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
        ScytheStopOnRelease = c.Scythe.StopOnRelease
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
}
