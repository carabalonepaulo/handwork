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
            harmony.Patch(method, prefix: new HarmonyMethod(typeof(ManualClientPatches), nameof(BuildRepeatDelayPrefix)));
        }

        PanningPacing.Patch(harmony, api,
            typeof(ManualClientPatches).GetMethod(nameof(BlockPanStepPrefix), BindingFlags.Static | BindingFlags.Public)!,
            typeof(ManualClientPatches).GetMethod(nameof(BlockPanStopPrefix), BindingFlags.Static | BindingFlags.Public)!);
    }

    // Vanilla panning lasts 4s (client stops held use at 4s, drop threshold 3.4s, effects from
    // 0.5s). Passing secondsUsed scaled by 4000/configured makes every threshold and the
    // panning animation/particles run on the configured duration instead.
    public static void BlockPanStepPrefix(ref float secondsUsed)
    {
        secondsUsed *= PanningPacing.ScaleFor(HandworkModSystem.ClientConfig.Panning.IntervalMilliseconds);
    }

    public static void BlockPanStopPrefix(ref float secondsUsed)
    {
        secondsUsed *= PanningPacing.ScaleFor(HandworkModSystem.ClientConfig.Panning.IntervalMilliseconds);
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
    private const int OnUserOverPacketId = 1002;
    private static readonly Dictionary<string, long> LastActionMs = new();

    public static void Apply(Harmony harmony, ICoreServerAPI api)
    {
        PatchType(harmony, api, typeof(BlockEntityKnappingSurface), "knap");
        PatchType(harmony, api, typeof(BlockEntityClayForm), "clay");
        PatchType(harmony, api, typeof(BlockEntityAnvil), "anvil");
        PatchChiselRateLimit(harmony, api);
        PanningPacing.Patch(harmony, api,
            typeof(ManualServerPatches).GetMethod(nameof(BlockPanStepPrefix), BindingFlags.Static | BindingFlags.NonPublic)!,
            typeof(ManualServerPatches).GetMethod(nameof(BlockPanStopPrefix), BindingFlags.Static | BindingFlags.NonPublic)!);
#if DEBUG
        PatchAnvilTrace(harmony, api);
#endif
    }

    private const int ChiselUseOverPacketId = 1010;

    private static void PatchChiselRateLimit(Harmony harmony, ICoreServerAPI api)
    {
        MethodInfo? method = AccessTools.Method(typeof(BlockEntityChisel), "OnReceivedClientPacket",
            new[] { typeof(IPlayer), typeof(int), typeof(byte[]) });
        if (method == null)
        {
            api.Logger.Warning("[Handwork] BlockEntityChisel.OnReceivedClientPacket not found; chisel rate limit disabled.");
            return;
        }
        harmony.Patch(method, prefix: new HarmonyMethod(typeof(ManualServerPatches), nameof(ChiselPrefix)));
    }

    private static bool ChiselPrefix(IPlayer player, int packetid)
    {
        if (packetid != ChiselUseOverPacketId || player == null) return true;
        double intervalMs = HandworkModSystem.ServerConfig.Chiseling.IntervalMilliseconds;
        if (intervalMs <= 0) return true;

        string uid = player.PlayerUID ?? player.PlayerName ?? "?";
        string key = uid + "|chisel";
        long now = Environment.TickCount64;
        long minGap = (long)Math.Max(0, intervalMs * 0.80 - Math.Min(10.0, intervalMs * 0.20));
        if (LastActionMs.TryGetValue(key, out long last) && now - last < minGap)
            return false;
        LastActionMs[key] = now;
        return true;
    }

    private static void BlockPanStepPrefix(ref float secondsUsed)
    {
        secondsUsed *= PanningPacing.ScaleFor(HandworkModSystem.ServerConfig.Panning.IntervalMilliseconds);
    }

    private static void BlockPanStopPrefix(ref float secondsUsed)
    {
        secondsUsed *= PanningPacing.ScaleFor(HandworkModSystem.ServerConfig.Panning.IntervalMilliseconds);
    }

#if DEBUG
    private sealed class AnvilTraceCall
    {
        public string Time = "";
        public string PlayerName = "";
        public string PlayerUid = "";
        public string Pos = "";
        public int RecipeId;
        public string RecipeCode = "";
        public string RecipeName = "";
        public int Rotation;
        public int ToolMode;
        public string Voxel = "";
        public float Yaw;
        public string Before = "";
    }

    // Server-side dev trace (Debug builds only): read back what the player actually forged
    // on the anvil to guide solver work. Output: <dataPath>/Logs/handwork-anvil-trace.log
    // TSV columns: time, player, uid, blockPos, recipeId, recipeCode, recipeName, rotation,
    // toolMode, voxel, yaw, metalAfter, slagAfter, stateBefore(base64), stateAfter(base64).
    private static AnvilTraceCall? _anvilTraceCall;
    private static string? _anvilTraceError;

    private static void PatchAnvilTrace(Harmony harmony, ICoreServerAPI api)
    {
        MethodInfo? method = AccessTools.Method(typeof(BlockEntityAnvil), "OnUseOver",
            new[] { typeof(IPlayer), typeof(Vec3i), typeof(BlockSelection) });
        if (method == null)
        {
            api.Logger.Warning("[Handwork] Anvil trace: OnUseOver not found.");
            return;
        }
        harmony.Patch(method,
            prefix: new HarmonyMethod(typeof(ManualServerPatches), nameof(AnvilTracePrefix)),
            postfix: new HarmonyMethod(typeof(ManualServerPatches), nameof(AnvilTracePostfix)));
    }

    private static void AnvilTracePrefix(BlockEntityAnvil __instance, IPlayer byPlayer, Vec3i voxelPos, BlockSelection blockSel)
    {
        try
        {
            if (__instance == null || byPlayer == null || voxelPos == null)
            {
                _anvilTraceCall = null;
                return;
            }
            var rec = __instance.SelectedRecipe;
            var state = AnvilState.FromArray(__instance.Voxels);
            int toolMode = 0;
            try
            {
                var slot = byPlayer.InventoryManager?.ActiveHotbarSlot;
                if (slot?.Itemstack != null)
                {
                    toolMode = slot.Itemstack.Collectible.GetToolMode(slot, byPlayer,
                        blockSel ?? new BlockSelection { Position = __instance.Pos });
                }
            }
            catch { }
            _anvilTraceCall = new AnvilTraceCall
            {
                Time = DateTime.UtcNow.ToString("o"),
                PlayerName = byPlayer.PlayerName ?? "",
                PlayerUid = byPlayer.PlayerUID ?? "",
                Pos = $"{__instance.Pos.X},{__instance.Pos.Y},{__instance.Pos.Z}",
                RecipeId = rec?.RecipeId ?? -1,
                RecipeCode = rec?.Code?.ToString() ?? "",
                RecipeName = rec?.Name ?? "",
                Rotation = __instance.rotation,
                ToolMode = toolMode,
                Voxel = $"{voxelPos.X},{voxelPos.Y},{voxelPos.Z}",
                Yaw = byPlayer.Entity?.Pos?.Yaw ?? 0f,
                Before = Convert.ToBase64String(state.RawCellViewUnsafe())
            };
        }
        catch
        {
            _anvilTraceCall = null;
        }
    }

    private static void AnvilTracePostfix(BlockEntityAnvil __instance, IPlayer byPlayer, Vec3i voxelPos, BlockSelection blockSel)
    {
        var call = _anvilTraceCall;
        _anvilTraceCall = null;
        if (call == null || __instance == null) return;
        try
        {
            var api = HandworkModSystem.ServerApi;
            if (api == null) return;
            var afterState = AnvilState.FromArray(__instance.Voxels);
            string after = Convert.ToBase64String(afterState.RawCellViewUnsafe());
            string yaw = call.Yaw.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
            string line = string.Join("\t", new[]
            {
                call.Time,
                call.PlayerName,
                call.PlayerUid,
                call.Pos,
                call.RecipeId.ToString(),
                call.RecipeCode,
                call.RecipeName,
                call.Rotation.ToString(),
                call.ToolMode.ToString(),
                call.Voxel,
                yaw,
                afterState.CountMetal().ToString(),
                afterState.CountSlag().ToString(),
                call.Before,
                after
            });
            string logDir = Path.Combine(api.DataBasePath, "Logs");
            Directory.CreateDirectory(logDir);
            File.AppendAllText(Path.Combine(logDir, "handwork-anvil-trace.log"), line + "\n");
        }
        catch (Exception e)
        {
            if (_anvilTraceError != e.Message)
            {
                _anvilTraceError = e.Message;
                HandworkModSystem.ServerApi?.Logger.Warning("[Handwork] Anvil trace failed: {0}", e.Message);
            }
        }
    }
#endif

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

internal static class PanningPacing
{
    public const float VanillaDurationMs = 4000f;

    public static float ScaleFor(float configuredMs) =>
        VanillaDurationMs / Math.Clamp(configuredMs, HandworkLimits.IntervalMinMs, HandworkLimits.IntervalMaxMs);

    public static void Patch(Harmony harmony, ICoreAPI api, MethodInfo stepPrefix, MethodInfo stopPrefix)
    {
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
        harmony.Patch(step, prefix: new HarmonyMethod(stepPrefix));
        harmony.Patch(stop, prefix: new HarmonyMethod(stopPrefix));
    }
}





