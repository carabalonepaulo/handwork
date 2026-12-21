using System.Reflection;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace Handwork;

internal enum ConfigBackendKind
{
    Fallback,
    ConfigLib,
    ConfigKit
}

/// <summary>
/// Reflection adapter for the optional ConfigKit and ConfigLib config managers.
/// No compile-time reference to either library is needed; whichever is active owns
/// ModConfig/handwork.json, and our own fallback JSON backend is used otherwise.
/// </summary>
internal sealed class ConfigBackend
{
    public ConfigBackendKind Kind { get; }
    private readonly object? _system;
    private HandworkConfigFlat? _flat;

    private ConfigBackend(ConfigBackendKind kind, object? system)
    {
        Kind = kind;
        _system = system;
    }

    public bool IsExternal => Kind != ConfigBackendKind.Fallback;

    public static ConfigBackend FallbackOnly { get; } = new(ConfigBackendKind.Fallback, null);

    public static ConfigBackend Detect(ICoreAPI api)
    {
        try
        {
            // ConfigLib wins when both are installed because ConfigKit stands down for it.
            if (api.ModLoader.IsModEnabled("configlib"))
            {
                var lib = api.ModLoader.GetModSystem("ConfigLib.ConfigLibModSystem");
                if (lib != null) return new ConfigBackend(ConfigBackendKind.ConfigLib, lib);
            }

            if (api.ModLoader.IsModEnabled("configkit") && !api.ModLoader.IsModEnabled("autoconfiglib"))
            {
                var kit = api.ModLoader.GetModSystem("ConfigKit.ConfigKitModSystem");
                if (kit != null) return new ConfigBackend(ConfigBackendKind.ConfigKit, kit);
            }
        }
        catch (Exception e)
        {
            api.Logger.Warning("[Handwork] Config manager detection failed, using fallback JSON: {0}", e.Message);
        }
        return FallbackOnly;
    }

    public bool Register(ICoreAPI api, HandworkConfig config, Action<string> onSettingChanged, Action onConfigSaved)
    {
        if (_system == null) return false;
        try
        {
            MethodInfo? method = _system.GetType().GetMethod(
                "RegisterCustomManagedConfig",
                BindingFlags.Public | BindingFlags.Instance,
                null,
                new[]
                {
                    typeof(string), typeof(object), typeof(string),
                    typeof(Action), typeof(Action<string>), typeof(Action)
                },
                null);

            method ??= _system.GetType().GetMethod(
                "RegisterManagedConfig",
                BindingFlags.Public | BindingFlags.Instance,
                null,
                new[]
                {
                    typeof(string), typeof(object), typeof(string),
                    typeof(Action), typeof(Action<string>), typeof(Action)
                },
                null);

            if (method == null)
            {
                api.Logger.Warning("[Handwork] Config manager {0} has no RegisterCustomManagedConfig method.", Kind);
                return false;
            }

            object externalObject = config;
            if (Kind == ConfigBackendKind.ConfigLib)
            {
                _flat = HandworkConfigFlat.FromNested(config);
                externalObject = _flat;
            }

            method.Invoke(_system, new object?[]
            {
                HandworkModSystem.ModId,
                externalObject,
                HandworkModSystem.ConfigFileName,
                null,
                onSettingChanged,
                onConfigSaved
            });

            if (Kind == ConfigBackendKind.ConfigLib)
            {
                // ConfigLib does not assign parsed file values back onto a managed config object
                // (unlike ConfigKit); pull them through its AssignSettingsValues into our flat object.
                object? cfg = GetConfigObject();
                cfg?.GetType().GetMethod("AssignSettingsValues", new[] { typeof(object) })
                    ?.Invoke(cfg, new object[] { _flat });
                if (_flat != null) config.CopyFrom(_flat.ToNested());
            }
            return true;
        }
        catch (Exception e)
        {
            api.Logger.Warning("[Handwork] Could not register config with {0}: {1}", Kind, e.InnerException?.Message ?? e.Message);
            return false;
        }
    }

    private object? GetConfigObject()
    {
        if (_system == null) return null;
        try
        {
            MethodInfo? getConfig = _system.GetType().GetMethod("GetConfig", new[] { typeof(string) });
            return getConfig?.Invoke(_system, new object[] { HandworkModSystem.ModId });
        }
        catch
        {
            return null;
        }
    }

    private static object? GetSetting(object config, string code)
    {
        MethodInfo? getSetting = config.GetType().GetMethod("GetSetting", new[] { typeof(string) });
        if (getSetting == null) return null;

        foreach (var candidate in new[] { code, code.Replace('/', '.'), code.Replace('/', '-') })
        {
            try
            {
                var setting = getSetting.Invoke(config, new object[] { candidate });
                if (setting != null) return setting;
            }
            catch
            {
                // try next form
            }
        }
        return null;
    }

    private static bool SetSettingValue(object config, string code, object value)
    {
        var setting = GetSetting(config, code);
        if (setting == null) return false;
        try
        {
            PropertyInfo? valueProp = setting.GetType().GetProperty("Value");
            if (valueProp == null) return false;
            JToken token = value switch
            {
                bool b => new JValue(b),
                float f => new JValue(f),
                double d => new JValue((float)d),
                int i => new JValue(i),
                _ => new JValue(value.ToString())
            };
            valueProp.SetValue(setting, new JsonObject(token));
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Copy settings changed by the external config manager back into our nested config.
    /// ConfigKit assigns HandworkConfig directly; ConfigLib assigns our flat wrapper object.
    /// </summary>
    public void PullExternalInto(HandworkConfig target)
    {
        if (Kind == ConfigBackendKind.ConfigLib && _flat != null)
            target.CopyFrom(_flat.ToNested());
    }

    /// <summary>Update the config manager's in-memory settings from our canonical config.</summary>
    public void ApplyValuesToExternal(HandworkConfig config)
    {
        if (!IsExternal) return;
        object? cfg = GetConfigObject();
        if (cfg == null) return;

        if (Kind == ConfigBackendKind.ConfigLib)
        {
            _flat ??= HandworkConfigFlat.FromNested(config);
            _flat.CopyFromNested(config);
            SetSettingValue(cfg, "KnappingManualIntervalMilliseconds", config.Knapping.ManualIntervalMilliseconds);
            SetSettingValue(cfg, "KnappingAutoIntervalMilliseconds", config.Knapping.AutoIntervalMilliseconds);
            SetSettingValue(cfg, "KnappingAutoEnabled", config.Knapping.AutoEnabled);
            SetSettingValue(cfg, "ClayFormingManualIntervalMilliseconds", config.ClayForming.ManualIntervalMilliseconds);
            SetSettingValue(cfg, "ClayFormingAutoIntervalMilliseconds", config.ClayForming.AutoIntervalMilliseconds);
            SetSettingValue(cfg, "ClayFormingAutoEnabled", config.ClayForming.AutoEnabled);
            SetSettingValue(cfg, "SmithingManualIntervalMilliseconds", config.Smithing.ManualIntervalMilliseconds);
            SetSettingValue(cfg, "SmithingAutoIntervalMilliseconds", config.Smithing.AutoIntervalMilliseconds);
            SetSettingValue(cfg, "SmithingAutoEnabled", config.Smithing.AutoEnabled);
            SetSettingValue(cfg, "PanningIntervalMilliseconds", config.Panning.IntervalMilliseconds);
            SetSettingValue(cfg, "ChiselingIntervalMilliseconds", config.Chiseling.IntervalMilliseconds);
            SetSettingValue(cfg, "HoeIntervalMilliseconds", config.Hoe.IntervalMilliseconds);
            SetSettingValue(cfg, "ScytheIntervalMilliseconds", config.Scythe.IntervalMilliseconds);
            SetSettingValue(cfg, "ScytheStopOnRelease", config.Scythe.StopOnRelease);
            SetSettingValue(cfg, "IgnitionTimeScale", config.Ignition.TimeScale);
            SetSettingValue(cfg, "IgnitionFirestarterRollChance", config.Ignition.FirestarterRollChance);
            SetSettingValue(cfg, "IgnitionTorchActionMilliseconds", config.Ignition.TorchActionMilliseconds);
            SetSettingValue(cfg, "IgnitionFirestarterFirepitMilliseconds", config.Ignition.FirestarterFirepitMilliseconds);
            SetSettingValue(cfg, "IgnitionFirestarterCharcoalPitMilliseconds", config.Ignition.FirestarterCharcoalPitMilliseconds);
            SetSettingValue(cfg, "IgnitionFirestarterPitKilnMilliseconds", config.Ignition.FirestarterPitKilnMilliseconds);
            SetSettingValue(cfg, "IgnitionFirestarterClayOvenMilliseconds", config.Ignition.FirestarterClayOvenMilliseconds);
            SetSettingValue(cfg, "IgnitionFirestarterBloomeryMilliseconds", config.Ignition.FirestarterBloomeryMilliseconds);
            SetSettingValue(cfg, "IgnitionFirestarterVerticalBoilerMilliseconds", config.Ignition.FirestarterVerticalBoilerMilliseconds);
            SetSettingValue(cfg, "IgnitionFirestarterCoalPileMilliseconds", config.Ignition.FirestarterCoalPileMilliseconds);
            SetSettingValue(cfg, "IgnitionFirestarterGroundStorageMilliseconds", config.Ignition.FirestarterGroundStorageMilliseconds);
            SetSettingValue(cfg, "IgnitionFirestarterForgeMilliseconds", config.Ignition.FirestarterForgeMilliseconds);
            SetSettingValue(cfg, "IgnitionFirestarterBombMilliseconds", config.Ignition.FirestarterBombMilliseconds);
            SetSettingValue(cfg, "IgnitionFirestarterGasifierMilliseconds", config.Ignition.FirestarterGasifierMilliseconds);
            SetSettingValue(cfg, "IgnitionFirestarterExtinctTorchMilliseconds", config.Ignition.FirestarterExtinctTorchMilliseconds);
            SetSettingValue(cfg, "IgnitionLightTorchFromFirepitMilliseconds", config.Ignition.LightTorchFromFirepitMilliseconds);
            SetSettingValue(cfg, "IgnitionLightTorchFromCharcoalPitMilliseconds", config.Ignition.LightTorchFromCharcoalPitMilliseconds);
            SetSettingValue(cfg, "IgnitionLightTorchFromPitKilnMilliseconds", config.Ignition.LightTorchFromPitKilnMilliseconds);
            SetSettingValue(cfg, "IgnitionLightTorchFromClayOvenMilliseconds", config.Ignition.LightTorchFromClayOvenMilliseconds);
            SetSettingValue(cfg, "IgnitionLightTorchFromCoalPileMilliseconds", config.Ignition.LightTorchFromCoalPileMilliseconds);
            SetSettingValue(cfg, "IgnitionLightTorchFromForgeMilliseconds", config.Ignition.LightTorchFromForgeMilliseconds);
            SetSettingValue(cfg, "IgnitionLightTorchFromBoilerMilliseconds", config.Ignition.LightTorchFromBoilerMilliseconds);
            SetSettingValue(cfg, "IgnitionLightTorchFromGasifierMilliseconds", config.Ignition.LightTorchFromGasifierMilliseconds);
            SetSettingValue(cfg, "IgnitionLightTorchFromTorchMilliseconds", config.Ignition.LightTorchFromTorchMilliseconds);
            return;
        }

        SetSettingValue(cfg, "Knapping/ManualIntervalMilliseconds", config.Knapping.ManualIntervalMilliseconds);
        SetSettingValue(cfg, "Knapping/AutoIntervalMilliseconds", config.Knapping.AutoIntervalMilliseconds);
        SetSettingValue(cfg, "Knapping/AutoEnabled", config.Knapping.AutoEnabled);
        SetSettingValue(cfg, "ClayForming/ManualIntervalMilliseconds", config.ClayForming.ManualIntervalMilliseconds);
        SetSettingValue(cfg, "ClayForming/AutoIntervalMilliseconds", config.ClayForming.AutoIntervalMilliseconds);
        SetSettingValue(cfg, "ClayForming/AutoEnabled", config.ClayForming.AutoEnabled);
        SetSettingValue(cfg, "Smithing/ManualIntervalMilliseconds", config.Smithing.ManualIntervalMilliseconds);
        SetSettingValue(cfg, "Smithing/AutoIntervalMilliseconds", config.Smithing.AutoIntervalMilliseconds);
        SetSettingValue(cfg, "Smithing/AutoEnabled", config.Smithing.AutoEnabled);
        SetSettingValue(cfg, "Panning/IntervalMilliseconds", config.Panning.IntervalMilliseconds);
        SetSettingValue(cfg, "Chiseling/IntervalMilliseconds", config.Chiseling.IntervalMilliseconds);
        SetSettingValue(cfg, "Hoe/IntervalMilliseconds", config.Hoe.IntervalMilliseconds);
        SetSettingValue(cfg, "Scythe/IntervalMilliseconds", config.Scythe.IntervalMilliseconds);
        SetSettingValue(cfg, "Scythe/StopOnRelease", config.Scythe.StopOnRelease);
        SetSettingValue(cfg, "Ignition/TimeScale", config.Ignition.TimeScale);
        SetSettingValue(cfg, "Ignition/FirestarterRollChance", config.Ignition.FirestarterRollChance);
        SetSettingValue(cfg, "Ignition/TorchActionMilliseconds", config.Ignition.TorchActionMilliseconds);
        SetSettingValue(cfg, "Ignition/FirestarterFirepitMilliseconds", config.Ignition.FirestarterFirepitMilliseconds);
        SetSettingValue(cfg, "Ignition/FirestarterCharcoalPitMilliseconds", config.Ignition.FirestarterCharcoalPitMilliseconds);
        SetSettingValue(cfg, "Ignition/FirestarterPitKilnMilliseconds", config.Ignition.FirestarterPitKilnMilliseconds);
        SetSettingValue(cfg, "Ignition/FirestarterClayOvenMilliseconds", config.Ignition.FirestarterClayOvenMilliseconds);
        SetSettingValue(cfg, "Ignition/FirestarterBloomeryMilliseconds", config.Ignition.FirestarterBloomeryMilliseconds);
        SetSettingValue(cfg, "Ignition/FirestarterVerticalBoilerMilliseconds", config.Ignition.FirestarterVerticalBoilerMilliseconds);
        SetSettingValue(cfg, "Ignition/FirestarterCoalPileMilliseconds", config.Ignition.FirestarterCoalPileMilliseconds);
        SetSettingValue(cfg, "Ignition/FirestarterGroundStorageMilliseconds", config.Ignition.FirestarterGroundStorageMilliseconds);
        SetSettingValue(cfg, "Ignition/FirestarterForgeMilliseconds", config.Ignition.FirestarterForgeMilliseconds);
        SetSettingValue(cfg, "Ignition/FirestarterBombMilliseconds", config.Ignition.FirestarterBombMilliseconds);
        SetSettingValue(cfg, "Ignition/FirestarterGasifierMilliseconds", config.Ignition.FirestarterGasifierMilliseconds);
        SetSettingValue(cfg, "Ignition/FirestarterExtinctTorchMilliseconds", config.Ignition.FirestarterExtinctTorchMilliseconds);
        SetSettingValue(cfg, "Ignition/LightTorchFromFirepitMilliseconds", config.Ignition.LightTorchFromFirepitMilliseconds);
        SetSettingValue(cfg, "Ignition/LightTorchFromCharcoalPitMilliseconds", config.Ignition.LightTorchFromCharcoalPitMilliseconds);
        SetSettingValue(cfg, "Ignition/LightTorchFromPitKilnMilliseconds", config.Ignition.LightTorchFromPitKilnMilliseconds);
        SetSettingValue(cfg, "Ignition/LightTorchFromClayOvenMilliseconds", config.Ignition.LightTorchFromClayOvenMilliseconds);
        SetSettingValue(cfg, "Ignition/LightTorchFromCoalPileMilliseconds", config.Ignition.LightTorchFromCoalPileMilliseconds);
        SetSettingValue(cfg, "Ignition/LightTorchFromForgeMilliseconds", config.Ignition.LightTorchFromForgeMilliseconds);
        SetSettingValue(cfg, "Ignition/LightTorchFromBoilerMilliseconds", config.Ignition.LightTorchFromBoilerMilliseconds);
        SetSettingValue(cfg, "Ignition/LightTorchFromGasifierMilliseconds", config.Ignition.LightTorchFromGasifierMilliseconds);
        SetSettingValue(cfg, "Ignition/LightTorchFromTorchMilliseconds", config.Ignition.LightTorchFromTorchMilliseconds);
    }

    /// <summary>Update the config manager's settings from our canonical config and save its file.</summary>
    public void PushAndSave(HandworkConfig config)
    {
        if (!IsExternal) return;
        object? cfg = GetConfigObject();
        if (cfg == null) return;

        ApplyValuesToExternal(config);
        try
        {
            cfg.GetType().GetMethod("WriteToFile")?.Invoke(cfg, null);
        }
        catch
        {
            // Config manager will report its own errors; values are still updated in memory.
        }
    }

    /// <summary>Reload from disk through the config manager, assigning values back onto our object.</summary>
    public bool Reload(HandworkConfig target)
    {
        if (!IsExternal) return false;
        object? cfg = GetConfigObject();
        if (cfg == null) return false;
        try
        {
            var read = cfg.GetType().GetMethod("ReadFromFile", Type.EmptyTypes);
            read?.Invoke(cfg, null);
            var assign = cfg.GetType().GetMethod("AssignSettingsValues", new[] { typeof(object) });
            if (Kind == ConfigBackendKind.ConfigLib)
            {
                _flat ??= HandworkConfigFlat.FromNested(target);
                assign?.Invoke(cfg, new object[] { _flat });
                target.CopyFrom(_flat.ToNested());
            }
            else
            {
                assign?.Invoke(cfg, new object[] { target });
            }
            return true;
        }
        catch
        {
            return false;
        }
    }
}
