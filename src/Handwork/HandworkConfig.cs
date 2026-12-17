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
    [Description("Delay in milliseconds between knapping actions (manual repeats and auto steps).")]
    [DefaultValue(25f)]
    public float IntervalMilliseconds { get; set; } = 25f;

    [Description("Allow the auto hotkey to perform knapping.")]
    [DefaultValue(false)]
    public bool AutoEnabled { get; set; } = false;
}

public sealed class ClayFormingConfig
{
    [Description("Delay in milliseconds between clay forming actions (manual repeats and auto steps).")]
    [DefaultValue(25f)]
    public float IntervalMilliseconds { get; set; } = 25f;

    [Description("Allow the auto hotkey to perform clay forming.")]
    [DefaultValue(false)]
    public bool AutoEnabled { get; set; } = false;
}

public sealed class SmithingConfig
{
    [Description("Delay in milliseconds between anvil hammer strikes (manual repeats and auto steps).")]
    [DefaultValue(75f)]
    public float IntervalMilliseconds { get; set; } = 75f;

    [Description("Allow the auto hotkey to perform anvil smithing.")]
    [DefaultValue(false)]
    public bool AutoEnabled { get; set; } = false;
}

/// <summary>
/// Flat settings object for ConfigLib: ConfigLib 1.13's managed-config schema only reflects
/// top-level primitive members (nested section objects are ignored and show an empty screen).
/// ConfigKit uses the nested HandworkConfig directly.
/// </summary>
public sealed class HandworkConfigFlat
{
    [Description("Delay in milliseconds between knapping actions (manual repeats and auto steps).")]
    [DefaultValue(25f)]
    public float KnappingIntervalMilliseconds { get; set; } = 25f;

    [Description("Allow the auto hotkey to perform knapping.")]
    [DefaultValue(false)]
    public bool KnappingAutoEnabled { get; set; } = false;

    [Description("Delay in milliseconds between clay forming actions (manual repeats and auto steps).")]
    [DefaultValue(25f)]
    public float ClayFormingIntervalMilliseconds { get; set; } = 25f;

    [Description("Allow the auto hotkey to perform clay forming.")]
    [DefaultValue(false)]
    public bool ClayFormingAutoEnabled { get; set; } = false;

    [Description("Delay in milliseconds between anvil hammer strikes (manual repeats and auto steps).")]
    [DefaultValue(75f)]
    public float SmithingIntervalMilliseconds { get; set; } = 75f;

    [Description("Allow the auto hotkey to perform anvil smithing.")]
    [DefaultValue(false)]
    public bool SmithingAutoEnabled { get; set; } = false;

    public static HandworkConfigFlat FromNested(HandworkConfig c) => new()
    {
        KnappingIntervalMilliseconds = c.Knapping.IntervalMilliseconds,
        KnappingAutoEnabled = c.Knapping.AutoEnabled,
        ClayFormingIntervalMilliseconds = c.ClayForming.IntervalMilliseconds,
        ClayFormingAutoEnabled = c.ClayForming.AutoEnabled,
        SmithingIntervalMilliseconds = c.Smithing.IntervalMilliseconds,
        SmithingAutoEnabled = c.Smithing.AutoEnabled
    };

    public void CopyFromNested(HandworkConfig c)
    {
        KnappingIntervalMilliseconds = c.Knapping.IntervalMilliseconds;
        KnappingAutoEnabled = c.Knapping.AutoEnabled;
        ClayFormingIntervalMilliseconds = c.ClayForming.IntervalMilliseconds;
        ClayFormingAutoEnabled = c.ClayForming.AutoEnabled;
        SmithingIntervalMilliseconds = c.Smithing.IntervalMilliseconds;
        SmithingAutoEnabled = c.Smithing.AutoEnabled;
    }

    public HandworkConfig ToNested() => new()
    {
        Knapping = new KnappingConfig { IntervalMilliseconds = KnappingIntervalMilliseconds, AutoEnabled = KnappingAutoEnabled },
        ClayForming = new ClayFormingConfig { IntervalMilliseconds = ClayFormingIntervalMilliseconds, AutoEnabled = ClayFormingAutoEnabled },
        Smithing = new SmithingConfig { IntervalMilliseconds = SmithingIntervalMilliseconds, AutoEnabled = SmithingAutoEnabled }
    };
}

public sealed class HandworkConfig
{
    public KnappingConfig Knapping { get; set; } = new();
    public ClayFormingConfig ClayForming { get; set; } = new();
    public SmithingConfig Smithing { get; set; } = new();

    public HandworkConfig Clone() => new()
    {
        Knapping = new KnappingConfig { IntervalMilliseconds = Knapping.IntervalMilliseconds, AutoEnabled = Knapping.AutoEnabled },
        ClayForming = new ClayFormingConfig { IntervalMilliseconds = ClayForming.IntervalMilliseconds, AutoEnabled = ClayForming.AutoEnabled },
        Smithing = new SmithingConfig { IntervalMilliseconds = Smithing.IntervalMilliseconds, AutoEnabled = Smithing.AutoEnabled }
    };

    public void CopyFrom(HandworkConfig other)
    {
        Knapping.IntervalMilliseconds = other.Knapping.IntervalMilliseconds;
        Knapping.AutoEnabled = other.Knapping.AutoEnabled;
        ClayForming.IntervalMilliseconds = other.ClayForming.IntervalMilliseconds;
        ClayForming.AutoEnabled = other.ClayForming.AutoEnabled;
        Smithing.IntervalMilliseconds = other.Smithing.IntervalMilliseconds;
        Smithing.AutoEnabled = other.Smithing.AutoEnabled;
    }

    /// <summary>Clamp invalid values loaded from disk/old/malformed config. Returns true if anything changed.</summary>
    public bool Normalize()
    {
        bool changed = false;
        if (Knapping == null) { Knapping = new(); changed = true; }
        if (ClayForming == null) { ClayForming = new(); changed = true; }
        if (Smithing == null) { Smithing = new(); changed = true; }

        float v = Knapping.IntervalMilliseconds;
        if (ClampMs(ref v, 25f)) { Knapping.IntervalMilliseconds = v; changed = true; }
        float c = ClayForming.IntervalMilliseconds;
        if (ClampMs(ref c, 25f)) { ClayForming.IntervalMilliseconds = c; changed = true; }
        float s = Smithing.IntervalMilliseconds;
        if (ClampMs(ref s, 75f)) { Smithing.IntervalMilliseconds = s; changed = true; }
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
