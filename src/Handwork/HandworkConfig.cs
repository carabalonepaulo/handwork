using System.ComponentModel;

namespace Handwork;

public static class HandworkLimits
{
    // Fine-grained milliseconds (fractional allowed); UI shows a plain number field for precision.
    public const float IntervalMinMs = 0.1f;
    public const float IntervalMaxMs = 5000f;
}

public sealed class KnappingConfig
{
    [Description("Delay in milliseconds between manual knapping actions (holding left click). Vanilla: 250 ms.")]
    [DefaultValue(100f)]
    public float ManualIntervalMilliseconds { get; set; } = 100f;

    [Description("Delay in milliseconds between automatic knapping steps while the auto hotkey is held. Vanilla has no auto mode (manual vanilla delay: 250 ms).")]
    [DefaultValue(200f)]
    public float AutoIntervalMilliseconds { get; set; } = 200f;

    [Description("Allow the auto hotkey to perform knapping. Vanilla has no auto mode.")]
    [DefaultValue(true)]
    public bool AutoEnabled { get; set; } = true;
}

public sealed class ClayFormingConfig
{
    [Description("Delay in milliseconds between manual clay forming actions (holding mouse button). Vanilla: 250 ms.")]
    [DefaultValue(100f)]
    public float ManualIntervalMilliseconds { get; set; } = 100f;

    [Description("Delay in milliseconds between automatic clay forming steps while the auto hotkey is held. Vanilla has no auto mode (manual vanilla delay: 250 ms).")]
    [DefaultValue(175f)]
    public float AutoIntervalMilliseconds { get; set; } = 175f;

    [Description("Allow the auto hotkey to perform clay forming. Vanilla has no auto mode.")]
    [DefaultValue(true)]
    public bool AutoEnabled { get; set; } = true;
}

public sealed class SmithingConfig
{
    [Description("Delay in milliseconds between manual anvil hammer strikes (holding left click). Vanilla: ~750 ms (hammer swing animation).")]
    [DefaultValue(200f)]
    public float ManualIntervalMilliseconds { get; set; } = 200f;

    [Description("Delay in milliseconds between automatic anvil hammer strikes while the auto hotkey is held. Vanilla has no auto mode (manual vanilla delay: ~750 ms).")]
    [DefaultValue(250f)]
    public float AutoIntervalMilliseconds { get; set; } = 250f;

    [Description("Allow the auto hotkey to perform anvil smithing. Vanilla has no auto mode.")]
    [DefaultValue(true)]
    public bool AutoEnabled { get; set; } = true;
}

public sealed class PanningConfig
{
    [Description("Time in milliseconds to hold the pan to finish panning. Vanilla: 4000 ms.")]
    [DefaultValue(1750f)]
    public float IntervalMilliseconds { get; set; } = 1750f;
}

public sealed class ChiselingConfig
{
    [Description("Interval in milliseconds between chisel voxel operations while holding a mouse button. Vanilla: 250 ms.")]
    [DefaultValue(200f)]
    public float IntervalMilliseconds { get; set; } = 200f;
}

/// <summary>
/// Flat settings object for ConfigLib: ConfigLib 1.13's managed-config schema only reflects
/// top-level primitive members (nested section objects are ignored and show an empty screen).
/// ConfigKit uses the nested HandworkConfig directly.
/// </summary>
public sealed class HandworkConfigFlat
{
    [Description("Delay in milliseconds between manual knapping actions (holding left click). Vanilla: 250 ms.")]
    [DefaultValue(100f)]
    public float KnappingManualIntervalMilliseconds { get; set; } = 100f;

    [Description("Delay in milliseconds between automatic knapping steps while the auto hotkey is held. Vanilla has no auto mode (manual vanilla delay: 250 ms).")]
    [DefaultValue(200f)]
    public float KnappingAutoIntervalMilliseconds { get; set; } = 200f;

    [Description("Allow the auto hotkey to perform knapping. Vanilla has no auto mode.")]
    [DefaultValue(true)]
    public bool KnappingAutoEnabled { get; set; } = true;

    [Description("Delay in milliseconds between manual clay forming actions (holding mouse button). Vanilla: 250 ms.")]
    [DefaultValue(100f)]
    public float ClayFormingManualIntervalMilliseconds { get; set; } = 100f;

    [Description("Delay in milliseconds between automatic clay forming steps while the auto hotkey is held. Vanilla has no auto mode (manual vanilla delay: 250 ms).")]
    [DefaultValue(175f)]
    public float ClayFormingAutoIntervalMilliseconds { get; set; } = 175f;

    [Description("Allow the auto hotkey to perform clay forming. Vanilla has no auto mode.")]
    [DefaultValue(true)]
    public bool ClayFormingAutoEnabled { get; set; } = true;

    [Description("Delay in milliseconds between manual anvil hammer strikes (holding left click). Vanilla: ~750 ms (hammer swing animation).")]
    [DefaultValue(200f)]
    public float SmithingManualIntervalMilliseconds { get; set; } = 200f;

    [Description("Delay in milliseconds between automatic anvil hammer strikes while the auto hotkey is held. Vanilla has no auto mode (manual vanilla delay: ~750 ms).")]
    [DefaultValue(250f)]
    public float SmithingAutoIntervalMilliseconds { get; set; } = 250f;

    [Description("Allow the auto hotkey to perform anvil smithing. Vanilla has no auto mode.")]
    [DefaultValue(true)]
    public bool SmithingAutoEnabled { get; set; } = true;

    [Description("Time in milliseconds to hold the pan to finish panning. Vanilla: 4000 ms.")]
    [DefaultValue(1750f)]
    public float PanningIntervalMilliseconds { get; set; } = 1750f;

    [Description("Interval in milliseconds between chisel voxel operations while holding a mouse button. Vanilla: 250 ms.")]
    [DefaultValue(200f)]
    public float ChiselingIntervalMilliseconds { get; set; } = 200f;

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
        ChiselingIntervalMilliseconds = c.Chiseling.IntervalMilliseconds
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

        changed |= NormalizePair(Knapping.ManualIntervalMilliseconds, Knapping.AutoIntervalMilliseconds, 100f, 200f,
            (m, a) => { Knapping.ManualIntervalMilliseconds = m; Knapping.AutoIntervalMilliseconds = a; });
        changed |= NormalizePair(ClayForming.ManualIntervalMilliseconds, ClayForming.AutoIntervalMilliseconds, 100f, 175f,
            (m, a) => { ClayForming.ManualIntervalMilliseconds = m; ClayForming.AutoIntervalMilliseconds = a; });
        changed |= NormalizePair(Smithing.ManualIntervalMilliseconds, Smithing.AutoIntervalMilliseconds, 200f, 250f,
            (m, a) => { Smithing.ManualIntervalMilliseconds = m; Smithing.AutoIntervalMilliseconds = a; });
        changed |= NormalizeSingle(Panning.IntervalMilliseconds, 1750f,
            v => Panning.IntervalMilliseconds = v);
        changed |= NormalizeSingle(Chiseling.IntervalMilliseconds, 200f,
            v => Chiseling.IntervalMilliseconds = v);
        return changed;
    }

    private static bool NormalizeSingle(float value, float defaultValue, Action<float> set)
    {
        bool changed = ClampMs(ref value, defaultValue);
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

    private static bool ClampMs(ref float value, float defaultValue)
    {
        if (float.IsNaN(value) || float.IsInfinity(value))
        {
            value = defaultValue;
            return true;
        }
        if (value < HandworkLimits.IntervalMinMs) { value = HandworkLimits.IntervalMinMs; return true; }
        if (value > HandworkLimits.IntervalMaxMs) { value = HandworkLimits.IntervalMaxMs; return true; }
        return false;
    }
}
