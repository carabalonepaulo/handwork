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
                "knapping" => TextCommandResult.Success($"Knapping: interval={ServerConfig.Knapping.IntervalMilliseconds:0.###}ms auto={ServerConfig.Knapping.AutoEnabled}"),
                "clayforming" => TextCommandResult.Success($"ClayForming: interval={ServerConfig.ClayForming.IntervalMilliseconds:0.###}ms auto={ServerConfig.ClayForming.AutoEnabled}"),
                "smithing" => TextCommandResult.Success($"Smithing: interval={ServerConfig.Smithing.IntervalMilliseconds:0.###}ms auto={ServerConfig.Smithing.AutoEnabled}"),
                _ => TextCommandResult.Error("Unknown system. Use knapping, clayforming or smithing.")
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
                if (parts.Length != 2) return TextCommandResult.Error("Usage: /handwork config set <system> <interval|auto> <value>  (interval in milliseconds)");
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
                return TextCommandResult.Error("Usage: /handwork config set <knapping|clayforming|smithing> <interval|auto> <value>  (interval in milliseconds)");

            if (key == "interval")
            {
                if (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float ms) || float.IsNaN(ms) || float.IsInfinity(ms))
                    return TextCommandResult.Error("Interval must be a number of milliseconds (e.g. 100 or 2.5).");
                ms = Math.Clamp(ms, HandworkLimits.IntervalMinMs, HandworkLimits.IntervalMaxMs);
                ApplyServerConfigMutation(cfg =>
                {
                    switch (systemName)
                    {
                        case "knapping": cfg.Knapping.IntervalMilliseconds = ms; break;
                        case "clayforming": cfg.ClayForming.IntervalMilliseconds = ms; break;
                        case "smithing": cfg.Smithing.IntervalMilliseconds = ms; break;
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
        _ => null
    };

    private static string? NormalizeKey(string key) => key.ToLowerInvariant() switch
    {
        "interval" or "intervalms" or "intervalmilliseconds" or "delay" or "delayms" => "interval",
        "auto" or "autoenabled" => "auto",
        _ => null
    };

    private static string DescribeConfig(HandworkConfig cfg) =>
        $"Knapping: interval={cfg.Knapping.IntervalMilliseconds:0.###}ms auto={cfg.Knapping.AutoEnabled}\n" +
        $"ClayForming: interval={cfg.ClayForming.IntervalMilliseconds:0.###}ms auto={cfg.ClayForming.AutoEnabled}\n" +
        $"Smithing: interval={cfg.Smithing.IntervalMilliseconds:0.###}ms auto={cfg.Smithing.AutoEnabled}";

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




