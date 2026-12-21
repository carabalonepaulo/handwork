using System.Globalization;
using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Server;

namespace Handwork;

public partial class HandworkModSystem
{
    private Harmony? _serverHarmony;
    private long _serverAutoTickId;

    public override void StartServerSide(ICoreServerAPI api)
    {
        ServerApi = api;
        _serverHarmony = new Harmony(Mod.Info.ModID + ".server");
        ManualServerPatches.Apply(_serverHarmony, api);
        RegisterCommands(api);
        api.Event.PlayerJoin += OnPlayerJoin;
        api.Event.PlayerDisconnect += OnPlayerDisconnect;
        _serverAutoTickId = api.Event.RegisterGameTickListener(OnServerAutoTick, 25);
    }

    private void OnPlayerJoin(IServerPlayer player)
    {
        SendConfigTo(player);
    }

    private void OnPlayerDisconnect(IServerPlayer player)
    {
        StopSessionForPlayer(player.PlayerUID);
        ManualServerPatches.ResetPlayer(player.PlayerUID);
    }

    private void DisposeServer()
    {
        if (ServerApi != null)
        {
            try { ServerApi.Event.PlayerJoin -= OnPlayerJoin; } catch { }
            try { ServerApi.Event.PlayerDisconnect -= OnPlayerDisconnect; } catch { }
            if (_serverAutoTickId != 0)
                ServerApi.Event.UnregisterGameTickListener(_serverAutoTickId);
        }
        _serverAutoTickId = 0;
        StopAllSessions();
        _serverHarmony?.UnpatchAll(Mod.Info.ModID + ".server");
        _serverHarmony = null;
        ManualServerPatches.ResetAll();
    }

    private void RegisterCommands(ICoreServerAPI api)
    {
        api.ChatCommands.Create("handwork")
            .WithDescription("Handwork configuration: /handwork config list|get|set|reload")
            .RequiresPrivilege(Privilege.controlserver)
            .WithArgs(
                api.ChatCommands.Parsers.Word("action"),
                api.ChatCommands.Parsers.OptionalWord("a"),
                api.ChatCommands.Parsers.OptionalWord("b"),
                api.ChatCommands.Parsers.OptionalWord("c"),
                api.ChatCommands.Parsers.OptionalWord("d"))
            .HandleWith(OnHandworkCommand);
    }

    private TextCommandResult OnHandworkCommand(TextCommandCallingArgs args)
    {
        string S(int i) => (i < args.Parsers.Count ? args[i] as string : null) ?? "";
        string action = S(0).ToLowerInvariant();
        if (action != "config")
            return TextCommandResult.Error("Usage: /handwork config list|get|set|reload");
        string sub = S(1).ToLowerInvariant();
        string a = S(2);
        string b = S(3);
        string c = S(4);

        if (sub == "list")
            return TextCommandResult.Success(DescribeConfig(ServerConfig));

        if (sub == "get")
        {
            if (string.IsNullOrEmpty(a))
                return TextCommandResult.Success(DescribeConfig(ServerConfig));
            return GetSystem(a.ToLowerInvariant()) switch
            {
                "knapping" => TextCommandResult.Success($"Knapping: manual={ServerConfig.Knapping.ManualIntervalMilliseconds:0.###}ms auto={ServerConfig.Knapping.AutoIntervalMilliseconds:0.###}ms autoEnabled={ServerConfig.Knapping.AutoEnabled}"),
                "clayforming" => TextCommandResult.Success($"ClayForming: manual={ServerConfig.ClayForming.ManualIntervalMilliseconds:0.###}ms auto={ServerConfig.ClayForming.AutoIntervalMilliseconds:0.###}ms autoEnabled={ServerConfig.ClayForming.AutoEnabled}"),
                "smithing" => TextCommandResult.Success($"Smithing: manual={ServerConfig.Smithing.ManualIntervalMilliseconds:0.###}ms auto={ServerConfig.Smithing.AutoIntervalMilliseconds:0.###}ms autoEnabled={ServerConfig.Smithing.AutoEnabled}"),
                "panning" => TextCommandResult.Success($"Panning: interval={ServerConfig.Panning.IntervalMilliseconds:0.###}ms"),
                "chiseling" => TextCommandResult.Success($"Chiseling: interval={ServerConfig.Chiseling.IntervalMilliseconds:0.###}ms"),
                "hoe" => TextCommandResult.Success($"Hoe: interval={ServerConfig.Hoe.IntervalMilliseconds:0.###}ms"),
                "scythe" => TextCommandResult.Success($"Scythe: interval={ServerConfig.Scythe.IntervalMilliseconds:0.###}ms stopOnRelease={ServerConfig.Scythe.StopOnRelease}"),
                _ => TextCommandResult.Error("Unknown system. Use knapping, clayforming, smithing, panning, chiseling, hoe or scythe.")
            };
        }

        if (sub == "reload")
        {
            if (Backend.IsExternal)
            {
                Backend.Reload(Config);
            }
            else
            {
                try
                {
                    var loaded = ServerApi!.LoadModConfig<HandworkConfig>(ConfigFileName);
                    if (loaded == null) return TextCommandResult.Error("Config file not found.");
                    Config.CopyFrom(loaded);
                }
                catch (Exception e)
                {
                    return TextCommandResult.Error("Could not reload config: " + e.Message);
                }
            }
            Config.Normalize();
            ServerConfig = Config;
            BumpAndBroadcast();
            return TextCommandResult.Success("Config reloaded.\n" + DescribeConfig(ServerConfig));
        }

        if (sub == "set")
        {
            string systemName;
            string key;
            string value;
            if (a.Contains('.') || a.Contains('/'))
            {
                var parts = a.Split('.', '/');
                if (parts.Length != 2) return TextCommandResult.Error("Usage: /handwork config set <system> <manual|autointerval|interval|auto|stoponrelease> <value>  (intervals in ms)");
                systemName = parts[0];
                key = parts[1];
                value = b;
            }
            else
            {
                systemName = a;
                key = b;
                value = c;
            }
            systemName = GetSystem(systemName.ToLowerInvariant());
            key = NormalizeKey(key);
            if (systemName == null || key == null || string.IsNullOrEmpty(value))
                return TextCommandResult.Error("Usage: /handwork config set <knapping|clayforming|smithing> <manual|autointerval|interval|auto> <value>  or  /handwork config set <panning|chiseling|hoe|scythe> interval <value>  or  /handwork config set scythe stoponrelease <true|false>");

            if (systemName is "panning" or "chiseling" or "hoe" or "scythe")
            {
                if (systemName == "scythe" && key == "stoponrelease")
                {
                    string lower = value.ToLowerInvariant();
                    bool flag;
                    if (lower is "true" or "1" or "on" or "yes") flag = true;
                    else if (lower is "false" or "0" or "off" or "no") flag = false;
                    else return TextCommandResult.Error("StopOnRelease must be true or false.");
                    ApplyServerConfigMutation(cfg => cfg.Scythe.StopOnRelease = flag);
                    return TextCommandResult.Success("Config updated.\n" + DescribeConfig(ServerConfig));
                }
                if (systemName == "scythe" && key != "interval")
                    return TextCommandResult.Error("scythe supports the 'interval' and 'stoponrelease' keys (e.g. /handwork config set scythe interval 800 or /handwork config set scythe stoponrelease true).");
                if (key != "interval")
                    return TextCommandResult.Error($"{systemName} only supports the 'interval' key (e.g. /handwork config set {systemName} interval 250).");
                if (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float singleMs) || float.IsNaN(singleMs) || float.IsInfinity(singleMs))
                    return TextCommandResult.Error("Interval must be a number of milliseconds (e.g. 4000 or 250).");
                singleMs = Math.Clamp(singleMs, HandworkLimits.IntervalMinMs, HandworkLimits.IntervalMaxMs);
                if (systemName == "panning")
                    ApplyServerConfigMutation(cfg => cfg.Panning.IntervalMilliseconds = singleMs);
                else if (systemName == "chiseling")
                    ApplyServerConfigMutation(cfg => cfg.Chiseling.IntervalMilliseconds = singleMs);
                else if (systemName == "hoe")
                    ApplyServerConfigMutation(cfg => cfg.Hoe.IntervalMilliseconds = singleMs);
                else
                    ApplyServerConfigMutation(cfg => cfg.Scythe.IntervalMilliseconds = singleMs);
                return TextCommandResult.Success("Config updated.\n" + DescribeConfig(ServerConfig));
            }

            if (key == "stoponrelease")
                return TextCommandResult.Error("stoponrelease is only supported for scythe.");

            if (key is "manual" or "autointerval" or "interval")
            {
                if (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float ms) || float.IsNaN(ms) || float.IsInfinity(ms))
                    return TextCommandResult.Error("Interval must be a number of milliseconds (e.g. 100 or 2.5).");
                ms = Math.Clamp(ms, HandworkLimits.IntervalMinMs, HandworkLimits.IntervalMaxMs);
                bool setManual = key is "manual" or "interval";
                bool setAuto = key is "autointerval" or "interval";
                ApplyServerConfigMutation(cfg =>
                {
                    switch (systemName)
                    {
                        case "knapping":
                            if (setManual) cfg.Knapping.ManualIntervalMilliseconds = ms;
                            if (setAuto) cfg.Knapping.AutoIntervalMilliseconds = ms;
                            break;
                        case "clayforming":
                            if (setManual) cfg.ClayForming.ManualIntervalMilliseconds = ms;
                            if (setAuto) cfg.ClayForming.AutoIntervalMilliseconds = ms;
                            break;
                        case "smithing":
                            if (setManual) cfg.Smithing.ManualIntervalMilliseconds = ms;
                            if (setAuto) cfg.Smithing.AutoIntervalMilliseconds = ms;
                            break;
                    }
                });
            }
            else
            {
                string lower = value.ToLowerInvariant();
                bool flag;
                if (lower is "true" or "1" or "on" or "yes") flag = true;
                else if (lower is "false" or "0" or "off" or "no") flag = false;
                else return TextCommandResult.Error("Auto must be true or false.");
                ApplyServerConfigMutation(cfg =>
                {
                    switch (systemName)
                    {
                        case "knapping": cfg.Knapping.AutoEnabled = flag; break;
                        case "clayforming": cfg.ClayForming.AutoEnabled = flag; break;
                        case "smithing": cfg.Smithing.AutoEnabled = flag; break;
                    }
                });
            }

            return TextCommandResult.Success("Config updated.\n" + DescribeConfig(ServerConfig));
        }

        return TextCommandResult.Error("Usage: /handwork config list|get|set|reload");
    }

    private static string? GetSystem(string name) => name switch
    {
        "knapping" or "knap" => "knapping",
        "clayforming" or "clay" => "clayforming",
        "smithing" or "smith" or "anvil" => "smithing",
        "panning" or "pan" => "panning",
        "chiseling" or "chisel" => "chiseling",
        "hoe" or "till" or "tilling" => "hoe",
        "scythe" or "mow" or "mowing" => "scythe",
        _ => null
    };

    private static string? NormalizeKey(string key) => key.ToLowerInvariant() switch
    {
        "interval" or "intervalms" or "intervalmilliseconds" or "delay" or "delayms" => "interval",
        "manual" or "manualinterval" or "manualms" or "manualmilliseconds" => "manual",
        "autointerval" or "autointervalms" or "autodelay" or "automs" => "autointerval",
        "auto" or "autoenabled" => "auto",
        "stoponrelease" or "stoponmouserelease" or "immediate" => "stoponrelease",
        _ => null
    };

    private static string DescribeConfig(HandworkConfig cfg) =>
        $"Knapping: manual={cfg.Knapping.ManualIntervalMilliseconds:0.###}ms auto={cfg.Knapping.AutoIntervalMilliseconds:0.###}ms autoEnabled={cfg.Knapping.AutoEnabled}\n" +
        $"ClayForming: manual={cfg.ClayForming.ManualIntervalMilliseconds:0.###}ms auto={cfg.ClayForming.AutoIntervalMilliseconds:0.###}ms autoEnabled={cfg.ClayForming.AutoEnabled}\n" +
        $"Smithing: manual={cfg.Smithing.ManualIntervalMilliseconds:0.###}ms auto={cfg.Smithing.AutoIntervalMilliseconds:0.###}ms autoEnabled={cfg.Smithing.AutoEnabled}\n" +
        $"Panning: interval={cfg.Panning.IntervalMilliseconds:0.###}ms\n" +
        $"Chiseling: interval={cfg.Chiseling.IntervalMilliseconds:0.###}ms\n" +
        $"Hoe: interval={cfg.Hoe.IntervalMilliseconds:0.###}ms\n" +
        $"Scythe: interval={cfg.Scythe.IntervalMilliseconds:0.###}ms stopOnRelease={cfg.Scythe.StopOnRelease}";

    private void ApplyServerConfigMutation(Action<HandworkConfig> mutate)
    {
        _applyingConfig = true;
        try
        {
            mutate(Config);
            Config.Normalize();
            ServerConfig = Config;
            if (Backend.IsExternal)
            {
                Backend.PushAndSave(Config);
            }
            else
            {
                try { ServerApi?.StoreModConfig(Config, ConfigFileName); }
                catch (Exception e) { Api?.Logger.Warning("[Handwork] Could not save config: {0}", e.Message); }
            }
            BumpAndBroadcast();
        }
        finally
        {
            _applyingConfig = false;
        }
    }
}
