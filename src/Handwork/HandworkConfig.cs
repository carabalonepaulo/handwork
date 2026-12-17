using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Handwork;

public static class HandworkLimits
{
    public const int IntervalMinMs = 10;
    public const int IntervalMaxMs = 5000;
}

public sealed class KnappingConfig
{
    [Description("Delay in milliseconds between knapping actions (manual repeats and auto steps).")]
    [Range(HandworkLimits.IntervalMinMs, HandworkLimits.IntervalMaxMs)]
    [DefaultValue(25)]
    public int IntervalMilliseconds { get; set; } = 25;

    [Description("Allow the auto hotkey to perform knapping.")]
    [DefaultValue(false)]
    public bool AutoEnabled { get; set; } = false;
}

public sealed class ClayFormingConfig
{
    [Description("Delay in milliseconds between clay forming actions (manual repeats and auto steps).")]
    [Range(HandworkLimits.IntervalMinMs, HandworkLimits.IntervalMaxMs)]
    [DefaultValue(25)]
    public int IntervalMilliseconds { get; set; } = 25;

    [Description("Allow the auto hotkey to perform clay forming.")]
    [DefaultValue(false)]
    public bool AutoEnabled { get; set; } = false;
}

public sealed class SmithingConfig
{
    [Description("Delay in milliseconds between anvil hammer strikes (manual repeats and auto steps).")]
    [Range(HandworkLimits.IntervalMinMs, HandworkLimits.IntervalMaxMs)]
    [DefaultValue(75)]
    public int IntervalMilliseconds { get; set; } = 75;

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
    [Range(HandworkLimits.IntervalMinMs, HandworkLimits.IntervalMaxMs)]
    [DefaultValue(25)]
    public int KnappingIntervalMilliseconds { get; set; } = 25;

    [Description("Allow the auto hotkey to perform knapping.")]
    [DefaultValue(false)]
    public bool KnappingAutoEnabled { get; set; } = false;

    [Description("Delay in milliseconds between clay forming actions (manual repeats and auto steps).")]
    [Range(HandworkLimits.IntervalMinMs, HandworkLimits.IntervalMaxMs)]
    [DefaultValue(25)]
    public int ClayFormingIntervalMilliseconds { get; set; } = 25;

    [Description("Allow the auto hotkey to perform clay forming.")]
    [DefaultValue(false)]
    public bool ClayFormingAutoEnabled { get; set; } = false;

    [Description("Delay in milliseconds between anvil hammer strikes (manual repeats and auto steps).")]
    [Range(HandworkLimits.IntervalMinMs, HandworkLimits.IntervalMaxMs)]
    [DefaultValue(75)]
    public int SmithingIntervalMilliseconds { get; set; } = 75;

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

        int v = Knapping.IntervalMilliseconds;
        if (ClampMs(v, out v)) { Knapping.IntervalMilliseconds = v; changed = true; }
        int c = ClayForming.IntervalMilliseconds;
        if (ClampMs(c, out c)) { ClayForming.IntervalMilliseconds = c; changed = true; }
        int s = Smithing.IntervalMilliseconds;
        if (ClampMs(s, out s)) { Smithing.IntervalMilliseconds = s; changed = true; }
        return changed;
    }

    private static bool ClampMs(int value, out int clamped)
    {
        clamped = Math.Clamp(value, HandworkLimits.IntervalMinMs, HandworkLimits.IntervalMaxMs);
        return clamped != value;
    }
}

