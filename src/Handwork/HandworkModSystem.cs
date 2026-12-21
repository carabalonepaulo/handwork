using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace Handwork;

public partial class HandworkModSystem : ModSystem
{
    public const string ModId = "handwork";
    public const string ConfigFileName = "handwork.json";
    public const string ChannelName = "handwork:net";

    internal static HandworkModSystem? Instance;
    public static ICoreServerAPI? ServerApi;
    public static ICoreClientAPI? ClientApi;
    public static HandworkConfig ServerConfig { get; internal set; } = new();
    public static HandworkConfig ClientConfig { get; internal set; } = new();

    internal ICoreAPI? Api;
    internal ConfigBackend Backend = ConfigBackend.FallbackOnly;
    internal HandworkConfig Config = new();
    private bool _applyingConfig;
    private bool _clientApplyingConfig;
    private bool _clientConfigSynced;
    private long _configRevision;
    private IServerNetworkChannel? _serverChannel;
    private IClientNetworkChannel? _clientChannel;

    public override double ExecuteOrder() => 1.0;

    public override void StartPre(ICoreAPI api)
    {
        Api = api;
        Instance = this;
        Backend = ConfigBackend.Detect(api);

        if (Backend.IsExternal)
        {
            bool ok = Backend.Register(api, Config, OnExternalSettingChanged, OnExternalConfigSaved);
            if (!ok)
            {
                Backend = ConfigBackend.FallbackOnly;
                api.Logger.Warning("[Handwork] Config manager registration failed; using fallback JSON config.");
            }
        }

        if (api.Side == EnumAppSide.Server)
        {
            if (!Backend.IsExternal)
            {
                try
                {
                    var loaded = api.LoadModConfig<HandworkConfig>(ConfigFileName);
                    if (loaded != null) Config = loaded;
                }
                catch (Exception e)
                {
                    api.Logger.Warning("[Handwork] Could not read {0}; using defaults. {1}", ConfigFileName, e.Message);
                    Config = new HandworkConfig();
                }
            }

            Config.Normalize();
            ServerConfig = Config;
            _configRevision = 1;

            if (!Backend.IsExternal)
            {
                try { api.StoreModConfig(Config, ConfigFileName); }
                catch (Exception e) { api.Logger.Warning("[Handwork] Could not write {0}: {1}", ConfigFileName, e.Message); }
            }
        }
        else
        {
            ClientConfig = new HandworkConfig();
        }
    }

    public override void Start(ICoreAPI api)
    {
        Api = api;
        if (api is ICoreServerAPI sapi)
        {
            ServerApi = sapi;
            _serverChannel = sapi.Network.RegisterChannel(ChannelName)
                .RegisterMessageType<ConfigSnapshotPacket>()
                .RegisterMessageType<AutoStartPacket>()
                .RegisterMessageType<AutoStopPacket>()
                .RegisterMessageType<AutoHeartbeatPacket>()
                .RegisterMessageType<AutoResultPacket>()
                .RegisterMessageType<ConfigChangeRequestPacket>()
                .RegisterMessageType<AutoFxPacket>()
                .SetMessageHandler<AutoStartPacket>(OnAutoStartPacket)
                .SetMessageHandler<AutoStopPacket>(OnAutoStopPacket)
                .SetMessageHandler<AutoHeartbeatPacket>(OnAutoHeartbeatPacket)
                .SetMessageHandler<ConfigChangeRequestPacket>(OnConfigChangeRequestPacket);
        }
        else if (api is ICoreClientAPI capi)
        {
            ClientApi = capi;
            _clientChannel = capi.Network.RegisterChannel(ChannelName)
                .RegisterMessageType<ConfigSnapshotPacket>()
                .RegisterMessageType<AutoStartPacket>()
                .RegisterMessageType<AutoStopPacket>()
                .RegisterMessageType<AutoHeartbeatPacket>()
                .RegisterMessageType<AutoResultPacket>()
                .RegisterMessageType<ConfigChangeRequestPacket>()
                .RegisterMessageType<AutoFxPacket>()
                .SetMessageHandler<ConfigSnapshotPacket>(OnConfigSnapshot)
                .SetMessageHandler<AutoResultPacket>(OnAutoResultPacket)
                .SetMessageHandler<AutoFxPacket>(OnAutoFxPacket);
        }
    }

    private void OnExternalSettingChanged(string code)
    {
        if (_applyingConfig || _clientApplyingConfig) return;
        Backend.PullExternalInto(Config);

        if (Api?.Side == EnumAppSide.Server)
        {
            bool changed = Config.Normalize();
            ServerConfig = Config;
            if (changed)
            {
                _applyingConfig = true;
                try { Backend.PushAndSave(Config); }
                finally { _applyingConfig = false; }
            }
            BumpAndBroadcast();
            return;
        }

        if (Api?.Side == EnumAppSide.Client)
        {
            // A settings-screen edit on the client only changes the local ConfigKit/ConfigLib
            // object. Forward it to the server (which enforces controlserver and remains the
            // single source of truth) so it takes effect like a command. Skip joins/syncs.
            if (!_clientConfigSynced || _clientChannel == null) return;
            if (ConfigMatchesClientRuntime()) return;
            try
            {
                _clientChannel.SendPacket(new ConfigChangeRequestPacket
                {
                    KnappingManualMs = Config.Knapping.ManualIntervalMilliseconds,
                    KnappingAutoMs = Config.Knapping.AutoIntervalMilliseconds,
                    KnappingAuto = Config.Knapping.AutoEnabled,
                    ClayFormingManualMs = Config.ClayForming.ManualIntervalMilliseconds,
                    ClayFormingAutoMs = Config.ClayForming.AutoIntervalMilliseconds,
                    ClayFormingAuto = Config.ClayForming.AutoEnabled,
                    SmithingManualMs = Config.Smithing.ManualIntervalMilliseconds,
                    SmithingAutoMs = Config.Smithing.AutoIntervalMilliseconds,
                    SmithingAuto = Config.Smithing.AutoEnabled,
                    PanningMs = Config.Panning.IntervalMilliseconds,
                    ChiselingMs = Config.Chiseling.IntervalMilliseconds,
                    HoeMs = Config.Hoe.IntervalMilliseconds,
                    ScytheMs = Config.Scythe.IntervalMilliseconds,
                    ScytheStopOnRelease = Config.Scythe.StopOnRelease
                });
            }
            catch (Exception e)
            {
                Api?.Logger.Warning("[Handwork] Could not send config change: {0}", e.Message);
            }
        }
    }

    private bool ConfigMatchesClientRuntime() =>
        Config.Knapping.ManualIntervalMilliseconds == ClientConfig.Knapping.ManualIntervalMilliseconds &&
        Config.Knapping.AutoIntervalMilliseconds == ClientConfig.Knapping.AutoIntervalMilliseconds &&
        Config.Knapping.AutoEnabled == ClientConfig.Knapping.AutoEnabled &&
        Config.ClayForming.ManualIntervalMilliseconds == ClientConfig.ClayForming.ManualIntervalMilliseconds &&
        Config.ClayForming.AutoIntervalMilliseconds == ClientConfig.ClayForming.AutoIntervalMilliseconds &&
        Config.ClayForming.AutoEnabled == ClientConfig.ClayForming.AutoEnabled &&
        Config.Smithing.ManualIntervalMilliseconds == ClientConfig.Smithing.ManualIntervalMilliseconds &&
        Config.Smithing.AutoIntervalMilliseconds == ClientConfig.Smithing.AutoIntervalMilliseconds &&
        Config.Smithing.AutoEnabled == ClientConfig.Smithing.AutoEnabled &&
        Config.Panning.IntervalMilliseconds == ClientConfig.Panning.IntervalMilliseconds &&
        Config.Chiseling.IntervalMilliseconds == ClientConfig.Chiseling.IntervalMilliseconds &&
        Config.Hoe.IntervalMilliseconds == ClientConfig.Hoe.IntervalMilliseconds &&
        Config.Scythe.IntervalMilliseconds == ClientConfig.Scythe.IntervalMilliseconds &&
        Config.Scythe.StopOnRelease == ClientConfig.Scythe.StopOnRelease;

    private void OnConfigChangeRequestPacket(IServerPlayer player, ConfigChangeRequestPacket packet)
    {
        if (player == null || packet == null) return;
        if (!player.HasPrivilege(Privilege.controlserver)) return;

        var incoming = new HandworkConfig
        {
            Knapping = new KnappingConfig
            {
                ManualIntervalMilliseconds = packet.KnappingManualMs,
                AutoIntervalMilliseconds = packet.KnappingAutoMs,
                AutoEnabled = packet.KnappingAuto
            },
            ClayForming = new ClayFormingConfig
            {
                ManualIntervalMilliseconds = packet.ClayFormingManualMs,
                AutoIntervalMilliseconds = packet.ClayFormingAutoMs,
                AutoEnabled = packet.ClayFormingAuto
            },
            Smithing = new SmithingConfig
            {
                ManualIntervalMilliseconds = packet.SmithingManualMs,
                AutoIntervalMilliseconds = packet.SmithingAutoMs,
                AutoEnabled = packet.SmithingAuto
            },
            Panning = new PanningConfig
            {
                IntervalMilliseconds = packet.PanningMs
            },
            Chiseling = new ChiselingConfig
            {
                IntervalMilliseconds = packet.ChiselingMs
            },
            Hoe = new HoeConfig
            {
                IntervalMilliseconds = packet.HoeMs
            },
            Scythe = new ScytheConfig
            {
                IntervalMilliseconds = packet.ScytheMs,
                StopOnRelease = packet.ScytheStopOnRelease
            }
        };
        incoming.Normalize();
        if (incoming.Knapping.ManualIntervalMilliseconds == ServerConfig.Knapping.ManualIntervalMilliseconds &&
            incoming.Knapping.AutoIntervalMilliseconds == ServerConfig.Knapping.AutoIntervalMilliseconds &&
            incoming.Knapping.AutoEnabled == ServerConfig.Knapping.AutoEnabled &&
            incoming.ClayForming.ManualIntervalMilliseconds == ServerConfig.ClayForming.ManualIntervalMilliseconds &&
            incoming.ClayForming.AutoIntervalMilliseconds == ServerConfig.ClayForming.AutoIntervalMilliseconds &&
            incoming.ClayForming.AutoEnabled == ServerConfig.ClayForming.AutoEnabled &&
            incoming.Smithing.ManualIntervalMilliseconds == ServerConfig.Smithing.ManualIntervalMilliseconds &&
            incoming.Smithing.AutoIntervalMilliseconds == ServerConfig.Smithing.AutoIntervalMilliseconds &&
            incoming.Smithing.AutoEnabled == ServerConfig.Smithing.AutoEnabled &&
            incoming.Panning.IntervalMilliseconds == ServerConfig.Panning.IntervalMilliseconds &&
            incoming.Chiseling.IntervalMilliseconds == ServerConfig.Chiseling.IntervalMilliseconds &&
            incoming.Hoe.IntervalMilliseconds == ServerConfig.Hoe.IntervalMilliseconds &&
            incoming.Scythe.IntervalMilliseconds == ServerConfig.Scythe.IntervalMilliseconds &&
            incoming.Scythe.StopOnRelease == ServerConfig.Scythe.StopOnRelease)
            return;

        ApplyServerConfigMutation(cfg => cfg.CopyFrom(incoming));
    }

    private void OnExternalConfigSaved()
    {
        // The change event already broadcast the new values.
    }

    internal ConfigSnapshotPacket BuildSnapshot() => new()
    {
        Revision = _configRevision,
        KnappingManualMs = ServerConfig.Knapping.ManualIntervalMilliseconds,
        KnappingAutoMs = ServerConfig.Knapping.AutoIntervalMilliseconds,
        KnappingAuto = ServerConfig.Knapping.AutoEnabled,
        ClayFormingManualMs = ServerConfig.ClayForming.ManualIntervalMilliseconds,
        ClayFormingAutoMs = ServerConfig.ClayForming.AutoIntervalMilliseconds,
        ClayFormingAuto = ServerConfig.ClayForming.AutoEnabled,
        SmithingManualMs = ServerConfig.Smithing.ManualIntervalMilliseconds,
        SmithingAutoMs = ServerConfig.Smithing.AutoIntervalMilliseconds,
        SmithingAuto = ServerConfig.Smithing.AutoEnabled,
        PanningMs = ServerConfig.Panning.IntervalMilliseconds,
        ChiselingMs = ServerConfig.Chiseling.IntervalMilliseconds,
        HoeMs = ServerConfig.Hoe.IntervalMilliseconds,
        ScytheMs = ServerConfig.Scythe.IntervalMilliseconds,
        ScytheStopOnRelease = ServerConfig.Scythe.StopOnRelease
    };

    private void BumpAndBroadcast()
    {
        _configRevision++;
        if (ServerApi == null) return;
        var snapshot = BuildSnapshot();
        foreach (var player in ServerApi.World.AllOnlinePlayers)
        {
            if (player is IServerPlayer sp)
                _serverChannel?.SendPacket(snapshot, sp);
        }
    }

    private void SendConfigTo(IServerPlayer player)
    {
        _serverChannel?.SendPacket(BuildSnapshot(), player);
    }

    private void OnConfigSnapshot(ConfigSnapshotPacket packet)
    {
        if (packet.Revision < _clientConfigRevision) return;
        _clientConfigRevision = packet.Revision;
        ClientConfig = new HandworkConfig
        {
            Knapping = new KnappingConfig
            {
                ManualIntervalMilliseconds = packet.KnappingManualMs,
                AutoIntervalMilliseconds = packet.KnappingAutoMs,
                AutoEnabled = packet.KnappingAuto
            },
            ClayForming = new ClayFormingConfig
            {
                ManualIntervalMilliseconds = packet.ClayFormingManualMs,
                AutoIntervalMilliseconds = packet.ClayFormingAutoMs,
                AutoEnabled = packet.ClayFormingAuto
            },
            Smithing = new SmithingConfig
            {
                ManualIntervalMilliseconds = packet.SmithingManualMs,
                AutoIntervalMilliseconds = packet.SmithingAutoMs,
                AutoEnabled = packet.SmithingAuto
            },
            Panning = new PanningConfig
            {
                IntervalMilliseconds = packet.PanningMs
            },
            Chiseling = new ChiselingConfig
            {
                IntervalMilliseconds = packet.ChiselingMs
            },
            Hoe = new HoeConfig
            {
                IntervalMilliseconds = packet.HoeMs
            },
            Scythe = new ScytheConfig
            {
                IntervalMilliseconds = packet.ScytheMs,
                StopOnRelease = packet.ScytheStopOnRelease
            }
        };
        ClientConfig.Normalize();

        _clientConfigSynced = true;
        // Keep the local ConfigKit/configlib settings screen in sync when the server value
        // changed from a command or another player (guard prevents echoing a request back).
        _clientApplyingConfig = true;
        try
        {
            Backend.ApplyValuesToExternal(ClientConfig);
            Config.CopyFrom(ClientConfig);
        }
        catch { }
        finally { _clientApplyingConfig = false; }
    }

    private long _clientConfigRevision;

    public override void Dispose()
    {
        DisposeServer();
        DisposeClient();
        PanningPacing.Reset();
        HoePacing.Reset();
        ScythePacing.Reset();
        if (Api?.Side == EnumAppSide.Server)
        {
            ServerApi = null;
        }
        else
        {
            ClientApi = null;
        }
        Instance = null;
        base.Dispose();
    }
}
