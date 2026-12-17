using System.Reflection;
using HarmonyLib;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace Handwork;

internal static class ManualClientPatches
{
    public static void Apply(Harmony harmony, ICoreClientAPI api)
    {
        Type? type = AccessTools.TypeByName("Vintagestory.Client.NoObf.SystemMouseInWorldInteractions");
        MethodInfo? method = type == null ? null : AccessTools.Method(type, "BuildRepeatDelay");
        if (method == null)
        {
            api.Logger.Warning("[Handwork] SystemMouseInWorldInteractions.BuildRepeatDelay not found; manual pace control disabled.");
            return;
        }

        harmony.Patch(method, prefix: new HarmonyMethod(typeof(ManualClientPatches), nameof(BuildRepeatDelayPrefix)));
    }

    private static bool BuildRepeatDelayPrefix(ref float __result)
    {
        var capi = HandworkModSystem.ClientApi;
        BlockSelection? sel = capi?.World?.Player?.CurrentBlockSelection;
        if (capi == null || sel?.Position == null) return true;

        BlockEntity? be = capi.World.BlockAccessor.GetBlockEntity(sel.Position);
        var cfg = HandworkModSystem.ClientConfig;
        if (be is BlockEntityKnappingSurface)
        {
            __result = Math.Clamp(cfg.Knapping.ManualIntervalMilliseconds, HandworkLimits.IntervalMinMs, HandworkLimits.IntervalMaxMs) / 1000f;
            return false;
        }
        if (be is BlockEntityClayForm)
        {
            __result = Math.Clamp(cfg.ClayForming.ManualIntervalMilliseconds, HandworkLimits.IntervalMinMs, HandworkLimits.IntervalMaxMs) / 1000f;
            return false;
        }
        if (be is BlockEntityAnvil)
        {
            __result = Math.Clamp(cfg.Smithing.ManualIntervalMilliseconds, HandworkLimits.IntervalMinMs, HandworkLimits.IntervalMaxMs) / 1000f;
            return false;
        }
        return true;
    }
}

internal static class ManualServerPatches
{
    private const int OnUserOverPacketId = 1002;
    private static readonly Dictionary<string, long> LastActionMs = new();

    public static void Apply(Harmony harmony, ICoreServerAPI api)
    {
        PatchType(harmony, api, typeof(BlockEntityKnappingSurface), "knap");
        PatchType(harmony, api, typeof(BlockEntityClayForm), "clay");
        PatchType(harmony, api, typeof(BlockEntityAnvil), "anvil");
    }

    private static void PatchType(Harmony harmony, ICoreServerAPI api, Type type, string kind)
    {
        // Mark which kind each BE is via a wrapper prefix per type; use separate prefix methods
        // through a per-type patch data dictionary keyed by a generated type name.
        KindByType[type] = kind;
        MethodInfo? method = AccessTools.Method(type, "OnReceivedClientPacket",
            new[] { typeof(IPlayer), typeof(int), typeof(byte[]) });
        if (method == null)
        {
            api.Logger.Warning("[Handwork] {0}.OnReceivedClientPacket not found; manual rate limit disabled for it.", type.Name);
            return;
        }

        MethodInfo prefix = typeof(ManualServerPatches).GetMethod(nameof(Prefix), BindingFlags.Static | BindingFlags.NonPublic)!;
        harmony.Patch(method, prefix: new HarmonyMethod(prefix));
    }

    private static readonly Dictionary<Type, string> KindByType = new();

    private static bool Prefix(object __instance, IPlayer player, int packetid)
    {
        if (packetid != OnUserOverPacketId) return true;
        if (player == null) return true;

        string kind = KindByType.TryGetValue(__instance.GetType(), out var k) ? k : "other";
        double intervalMs = kind switch
        {
            "knap" => HandworkModSystem.ServerConfig.Knapping.ManualIntervalMilliseconds,
            "clay" => HandworkModSystem.ServerConfig.ClayForming.ManualIntervalMilliseconds,
            "anvil" => HandworkModSystem.ServerConfig.Smithing.ManualIntervalMilliseconds,
            _ => 0
        };
        if (intervalMs <= 0) return true;

        string uid = player.PlayerUID ?? player.PlayerName ?? "?";
        string key = uid + "|" + kind;
        long now = Environment.TickCount64;
        // Small tolerance for network/tick jitter; still rejects meaningful spam.
        long minGap = (long)Math.Max(0, intervalMs * 0.80 - Math.Min(10.0, intervalMs * 0.20));
        if (LastActionMs.TryGetValue(key, out long last) && now - last < minGap)
            return false;
        LastActionMs[key] = now;
        return true;
    }

    public static void ResetPlayer(string? uid)
    {
        if (uid == null) return;
        foreach (var key in LastActionMs.Keys.Where(k => k.StartsWith(uid + "|", StringComparison.Ordinal)).ToList())
            LastActionMs.Remove(key);
    }

    public static void ResetAll() => LastActionMs.Clear();
}





