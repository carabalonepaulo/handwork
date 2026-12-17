using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Handwork;

public sealed class KnappingConfig
{
    [Description("Delay in seconds between knapping actions (manual repeats and auto steps).")]
    [Range(0.01, 5.0)]
    [DefaultValue(0.025f)]
    public float IntervalSeconds { get; set; } = 0.025f;

    [Description("Allow the auto hotkey to perform knapping.")]
    [DefaultValue(false)]
    public bool AutoEnabled { get; set; } = false;
}

public sealed class ClayFormingConfig
{
    [Description("Delay in seconds between clay forming actions (manual repeats and auto steps).")]
    [Range(0.01, 5.0)]
    [DefaultValue(0.025f)]
    public float IntervalSeconds { get; set; } = 0.025f;

    [Description("Allow the auto hotkey to perform clay forming.")]
    [DefaultValue(false)]
    public bool AutoEnabled { get; set; } = false;
}

public sealed class SmithingConfig
{
    [Description("Delay in seconds between anvil hammer strikes (manual repeats and auto steps).")]
    [Range(0.01, 5.0)]
    [DefaultValue(0.075f)]
    public float IntervalSeconds { get; set; } = 0.075f;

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
    [Description("Delay in seconds between knapping actions (manual repeats and auto steps).")]
    [Range(0.01, 5.0)]
    [DefaultValue(0.025f)]
    public float KnappingIntervalSeconds { get; set; } = 0.025f;

    [Description("Allow the auto hotkey to perform knapping.")]
    [DefaultValue(false)]
    public bool KnappingAutoEnabled { get; set; } = false;

    [Description("Delay in seconds between clay forming actions (manual repeats and auto steps).")]
    [Range(0.01, 5.0)]
    [DefaultValue(0.025f)]
    public float ClayFormingIntervalSeconds { get; set; } = 0.025f;

    [Description("Allow the auto hotkey to perform clay forming.")]
    [DefaultValue(false)]
    public bool ClayFormingAutoEnabled { get; set; } = false;

    [Description("Delay in seconds between anvil hammer strikes (manual repeats and auto steps).")]
    [Range(0.01, 5.0)]
    [DefaultValue(0.075f)]
    public float SmithingIntervalSeconds { get; set; } = 0.075f;

    [Description("Allow the auto hotkey to perform anvil smithing.")]
    [DefaultValue(false)]
    public bool SmithingAutoEnabled { get; set; } = false;

    public static HandworkConfigFlat FromNested(HandworkConfig c) => new()
    {
        KnappingIntervalSeconds = c.Knapping.IntervalSeconds,
        KnappingAutoEnabled = c.Knapping.AutoEnabled,
        ClayFormingIntervalSeconds = c.ClayForming.IntervalSeconds,
        ClayFormingAutoEnabled = c.ClayForming.AutoEnabled,
        SmithingIntervalSeconds = c.Smithing.IntervalSeconds,
        SmithingAutoEnabled = c.Smithing.AutoEnabled
    };

    public void CopyFromNested(HandworkConfig c)
    {
        KnappingIntervalSeconds = c.Knapping.IntervalSeconds;
        KnappingAutoEnabled = c.Knapping.AutoEnabled;
        ClayFormingIntervalSeconds = c.ClayForming.IntervalSeconds;
        ClayFormingAutoEnabled = c.ClayForming.AutoEnabled;
        SmithingIntervalSeconds = c.Smithing.IntervalSeconds;
        SmithingAutoEnabled = c.Smithing.AutoEnabled;
    }

    public HandworkConfig ToNested() => new()
    {
        Knapping = new KnappingConfig { IntervalSeconds = KnappingIntervalSeconds, AutoEnabled = KnappingAutoEnabled },
        ClayForming = new ClayFormingConfig { IntervalSeconds = ClayFormingIntervalSeconds, AutoEnabled = ClayFormingAutoEnabled },
        Smithing = new SmithingConfig { IntervalSeconds = SmithingIntervalSeconds, AutoEnabled = SmithingAutoEnabled }
    };
}

public sealed class HandworkConfig
{
    public KnappingConfig Knapping { get; set; } = new();
    public ClayFormingConfig ClayForming { get; set; } = new();
    public SmithingConfig Smithing { get; set; } = new();

    public HandworkConfig Clone() => new()
    {
        Knapping = new KnappingConfig { IntervalSeconds = Knapping.IntervalSeconds, AutoEnabled = Knapping.AutoEnabled },
        ClayForming = new ClayFormingConfig { IntervalSeconds = ClayForming.IntervalSeconds, AutoEnabled = ClayForming.AutoEnabled },
        Smithing = new SmithingConfig { IntervalSeconds = Smithing.IntervalSeconds, AutoEnabled = Smithing.AutoEnabled }
    };

    public void CopyFrom(HandworkConfig other)
    {
        Knapping.IntervalSeconds = other.Knapping.IntervalSeconds;
        Knapping.AutoEnabled = other.Knapping.AutoEnabled;
        ClayForming.IntervalSeconds = other.ClayForming.IntervalSeconds;
        ClayForming.AutoEnabled = other.ClayForming.AutoEnabled;
        Smithing.IntervalSeconds = other.Smithing.IntervalSeconds;
        Smithing.AutoEnabled = other.Smithing.AutoEnabled;
    }

    /// <summary>Clamp invalid values loaded from disk/old/malformed config. Returns true if anything changed.</summary>
    public bool Normalize()
    {
        bool changed = false;
        if (Knapping == null) { Knapping = new(); changed = true; }
        if (ClayForming == null) { ClayForming = new(); changed = true; }
        if (Smithing == null) { Smithing = new(); changed = true; }

        float v = Knapping.IntervalSeconds;
        if (Clamp(ref v, 0.025f)) { Knapping.IntervalSeconds = v; changed = true; }
        v = ClayForming.IntervalSeconds;
        if (Clamp(ref v, 0.025f)) { ClayForming.IntervalSeconds = v; changed = true; }
        v = Smithing.IntervalSeconds;
        if (Clamp(ref v, 0.075f)) { Smithing.IntervalSeconds = v; changed = true; }
        return changed;
    }

    private static bool Clamp(ref float value, float defaultValue)
    {
        if (float.IsNaN(value) || float.IsInfinity(value))
        {
            value = defaultValue;
            return true;
        }
        if (value < 0.01f) { value = 0.01f; return true; }
        if (value > 5.0f) { value = 5.0f; return true; }
        return false;
    }
}


