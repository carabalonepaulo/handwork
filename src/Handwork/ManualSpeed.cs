using System.Reflection;
using HarmonyLib;
using Handwork.Solver;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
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
        }
        else
        {
            try
            {
                harmony.Patch(method, prefix: new HarmonyMethod(typeof(ManualClientPatches), nameof(BuildRepeatDelayPrefix)));
            }
            catch (Exception e)
            {
                api.Logger.Warning("[Handwork] Could not patch BuildRepeatDelay: {0}", e.Message);
            }
        }

        PanningPacing.Patch(harmony, api);
    }

    private static bool BuildRepeatDelayPrefix(ref float __result)
    {
        var capi = HandworkModSystem.ClientApi;
        BlockSelection? sel = capi?.World?.Player?.CurrentBlockSelection;
        if (capi == null || sel?.Position == null) return true;

        BlockEntity? be = capi.World.BlockAccessor.GetBlockEntity(sel.Position);
        var cfg = HandworkModSystem.ClientConfig;
        if (be is BlockEntityChisel &&
            capi.World?.Player?.InventoryManager?.ActiveHotbarSlot?.Itemstack?.Collectible is ItemChisel)
        {
            __result = Math.Clamp(cfg.Chiseling.IntervalMilliseconds, HandworkLimits.IntervalMinMs, HandworkLimits.IntervalMaxMs) / 1000f;
            return false;
        }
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
    private sealed class RateState
    {
        public double Tokens = BurstCapacity;
        public long LastMs;
    }

    private const double BurstCapacity = 4.0;
    private static readonly Dictionary<string, RateState> RateStates = new();
    private static int _suppressRateLimit;

    public static void Apply(Harmony harmony, ICoreServerAPI api)
    {
        PatchOnUseOver(harmony, api, typeof(BlockEntityKnappingSurface), "knap");
        PatchOnUseOver(harmony, api, typeof(BlockEntityClayForm), "clay");
        PatchOnUseOver(harmony, api, typeof(BlockEntityAnvil), "anvil");
        PatchChiselRateLimit(harmony, api);
        PanningPacing.Patch(harmony, api);
    }

    internal static void BeginAutoStep() => _suppressRateLimit++;

    internal static void EndAutoStep()
    {
        if (_suppressRateLimit > 0) _suppressRateLimit--;
    }

    private static void PatchOnUseOver(Harmony harmony, ICoreServerAPI api, Type type, string kind)
    {
        try
        {
            KindByType[type] = kind;
            MethodInfo? method = type == typeof(BlockEntityAnvil)
                ? AccessTools.Method(type, "OnUseOver", new[] { typeof(IPlayer), typeof(Vec3i), typeof(BlockSelection) })
                : AccessTools.Method(type, "OnUseOver", new[] { typeof(IPlayer), typeof(Vec3i), typeof(BlockFacing), typeof(bool) });
            if (method == null)
            {
                api.Logger.Warning("[Handwork] {0}.OnUseOver not found; manual rate limit disabled for it.", type.Name);
                return;
            }
            MethodInfo prefix = typeof(ManualServerPatches).GetMethod(nameof(OnUseOverPrefix), BindingFlags.Static | BindingFlags.NonPublic)!;
            harmony.Patch(method, prefix: new HarmonyMethod(prefix));
        }
        catch (Exception e)
        {
            api.Logger.Warning("[Handwork] Could not patch {0}: {1}", type.Name, e.Message);
        }
    }

    private static void PatchChiselRateLimit(Harmony harmony, ICoreServerAPI api)
    {
        try
        {
            MethodInfo? method = AccessTools.Method(typeof(BlockEntityChisel), "UpdateVoxel",
                new[] { typeof(IPlayer), typeof(ItemSlot), typeof(Vec3i), typeof(BlockFacing), typeof(bool) });
            if (method == null)
            {
                api.Logger.Warning("[Handwork] BlockEntityChisel.UpdateVoxel not found; chisel rate limit disabled.");
                return;
            }
            MethodInfo prefix = typeof(ManualServerPatches).GetMethod(nameof(ChiselPrefix), BindingFlags.Static | BindingFlags.NonPublic)!;
            harmony.Patch(method, prefix: new HarmonyMethod(prefix));
        }
        catch (Exception e)
        {
            api.Logger.Warning("[Handwork] Could not patch BlockEntityChisel: {0}", e.Message);
        }
    }

    private static readonly Dictionary<Type, string> KindByType = new();

    private static bool OnUseOverPrefix(object __instance, IPlayer byPlayer)
    {
        if (_suppressRateLimit > 0 || byPlayer == null) return true;
        // Harmony patches are process-global: in singleplayer/LAN host the client world runs in
        // the same process and also calls OnUseOver for local prediction. Never rate limit that.
        if (__instance is BlockEntity be && be.Api != null && be.Api.Side != EnumAppSide.Server) return true;
        string kind = KindByType.TryGetValue(__instance.GetType(), out var k) ? k : "other";
        double intervalMs = kind switch
        {
            "knap" => HandworkModSystem.ServerConfig.Knapping.ManualIntervalMilliseconds,
            "clay" => HandworkModSystem.ServerConfig.ClayForming.ManualIntervalMilliseconds,
            "anvil" => HandworkModSystem.ServerConfig.Smithing.ManualIntervalMilliseconds,
            _ => 0
        };
        return RateLimit(byPlayer, kind, intervalMs);
    }

    private static bool ChiselPrefix(object __instance, IPlayer byPlayer)
    {
        if (_suppressRateLimit > 0 || byPlayer == null) return true;
        if (__instance is BlockEntity be && be.Api != null && be.Api.Side != EnumAppSide.Server) return true;
        double intervalMs = HandworkModSystem.ServerConfig.Chiseling.IntervalMilliseconds;
        return RateLimit(byPlayer, "chisel", intervalMs);
    }

    private static bool RateLimit(IPlayer player, string kind, double intervalMs)
    {
        if (intervalMs <= 0) return true;
        string uid = player.PlayerUID ?? player.PlayerName ?? "?";
        string key = uid + "|" + kind;
        long now = Environment.TickCount64;
        if (!RateStates.TryGetValue(key, out var state))
        {
            state = new RateState { LastMs = now };
            RateStates[key] = state;
        }
        // Token bucket: average rate is one action per configured interval, with a small
        // burst allowance so network jitter or server tick batching does not reject
        // legitimate client actions (which would desync client-side prediction).
        double elapsed = Math.Max(0, now - state.LastMs);
        state.LastMs = now;
        state.Tokens = Math.Min(BurstCapacity, state.Tokens + elapsed / intervalMs);
        if (state.Tokens < 1.0) return false;
        state.Tokens -= 1.0;
        return true;
    }

    public static void ResetPlayer(string? uid)
    {
        if (uid == null) return;
        foreach (var key in RateStates.Keys.Where(k => k.StartsWith(uid + "|", StringComparison.Ordinal)).ToList())
            RateStates.Remove(key);
    }

    public static void ResetAll() => RateStates.Clear();
}

internal static class PanningPacing
{
    public const float VanillaDurationMs = 4000f;
    private static bool _patched;

    public static float ScaleFor(float configuredMs) =>
        VanillaDurationMs / Math.Clamp(configuredMs, HandworkLimits.IntervalMinMs, HandworkLimits.IntervalMaxMs);

    public static void Reset() => _patched = false;

    public static void Patch(Harmony harmony, ICoreAPI api)
    {
        if (_patched) return;
        var args = new[]
        {
            typeof(float), typeof(ItemSlot), typeof(EntityAgent), typeof(BlockSelection), typeof(EntitySelection)
        };
        MethodInfo? step = AccessTools.Method(typeof(BlockPan), "OnHeldInteractStep", args);
        MethodInfo? stop = AccessTools.Method(typeof(BlockPan), "OnHeldInteractStop", args);
        if (step == null || stop == null)
        {
            api.Logger.Warning("[Handwork] BlockPan held-use methods not found; panning pace control disabled.");
            return;
        }
        try
        {
            harmony.Patch(step, prefix: new HarmonyMethod(typeof(PanningPacing), nameof(StepPrefix)));
            harmony.Patch(stop, prefix: new HarmonyMethod(typeof(PanningPacing), nameof(StopPrefix)));
            _patched = true;
        }
        catch (Exception e)
        {
            api.Logger.Warning("[Handwork] Could not patch BlockPan held-use methods: {0}", e.Message);
        }
    }

    // Vanilla panning lasts 4s (client stops held use at 4s, drop threshold 3.4s, effects from
    // 0.5s). Passing secondsUsed scaled by 4000/configured makes every threshold and the
    // panning animation/particles run on the configured duration instead. Applied once per
    // process, choosing the config for the world side making the call.
    private static bool StepPrefix(ref float secondsUsed, EntityAgent byEntity)
    {
        secondsUsed *= ScaleFor(ConfigFor(byEntity).Panning.IntervalMilliseconds);
        return true;
    }

    private static bool StopPrefix(ref float secondsUsed, EntityAgent byEntity)
    {
        secondsUsed *= ScaleFor(ConfigFor(byEntity).Panning.IntervalMilliseconds);
        return true;
    }

    private static HandworkConfig ConfigFor(EntityAgent? byEntity) =>
        byEntity?.World?.Side == EnumAppSide.Server
            ? HandworkModSystem.ServerConfig
            : HandworkModSystem.ClientConfig;
}