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
                .SetMessageHandler<AutoStartPacket>(OnAutoStartPacket)
                .SetMessageHandler<AutoStopPacket>(OnAutoStopPacket)
                .SetMessageHandler<AutoHeartbeatPacket>(OnAutoHeartbeatPacket);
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
                .SetMessageHandler<ConfigSnapshotPacket>(OnConfigSnapshot)
                .SetMessageHandler<AutoResultPacket>(OnAutoResultPacket);
        }
    }

    private void OnExternalSettingChanged(string code)
    {
        if (Api?.Side != EnumAppSide.Server) return;
        if (_applyingConfig) return;

        bool changed = Config.Normalize();
        ServerConfig = Config;
        if (changed)
        {
            _applyingConfig = true;
            try { Backend.PushAndSave(Config); }
            finally { _applyingConfig = false; }
        }
        BumpAndBroadcast();
    }

    private void OnExternalConfigSaved()
    {
        // The change event already broadcast the new values.
    }

    internal ConfigSnapshotPacket BuildSnapshot() => new()
    {
        Revision = _configRevision,
        KnappingInterval = ServerConfig.Knapping.IntervalSeconds,
        KnappingAuto = ServerConfig.Knapping.AutoEnabled,
        ClayFormingInterval = ServerConfig.ClayForming.IntervalSeconds,
        ClayFormingAuto = ServerConfig.ClayForming.AutoEnabled,
        SmithingInterval = ServerConfig.Smithing.IntervalSeconds,
        SmithingAuto = ServerConfig.Smithing.AutoEnabled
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
            Knapping = new KnappingConfig { IntervalSeconds = packet.KnappingInterval, AutoEnabled = packet.KnappingAuto },
            ClayForming = new ClayFormingConfig { IntervalSeconds = packet.ClayFormingInterval, AutoEnabled = packet.ClayFormingAuto },
            Smithing = new SmithingConfig { IntervalSeconds = packet.SmithingInterval, AutoEnabled = packet.SmithingAuto }
        };
        ClientConfig.Normalize();
    }

    private long _clientConfigRevision;

    public override void Dispose()
    {
        DisposeServer();
        DisposeClient();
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
