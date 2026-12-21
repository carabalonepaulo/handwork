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
    private static MethodInfo? _handleHandInteraction;

    public static void Apply(Harmony harmony, ICoreClientAPI api)
    {
        Type? type = AccessTools.TypeByName("Vintagestory.Client.NoObf.SystemMouseInWorldInteractions");
        MethodInfo? mouseTick = type == null ? null : AccessTools.Method(type, "OnGameTick");
        MethodInfo? handleInteraction = type == null ? null : AccessTools.Method(type, "HandleHandInteraction", new[] { typeof(float) });
        if (mouseTick != null && handleInteraction != null)
        {
            _handleHandInteraction = handleInteraction;
            try
            {
                harmony.Patch(mouseTick, postfix: new HarmonyMethod(typeof(ManualClientPatches), nameof(MouseTickPostfix)));
            }
            catch (Exception e)
            {
                api.Logger.Warning("[Handwork] Could not patch SystemMouseInWorldInteractions.OnGameTick: {0}", e.Message);
            }
        }
        else
        {
            api.Logger.Warning("[Handwork] SystemMouseInWorldInteractions.OnGameTick/HandleHandInteraction not found; scythe GUI cancel disabled.");
        }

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
        HoePacing.Patch(harmony, api);
        ScythePacing.Patch(harmony, api);
    }

    // When a GUI/menu opens while the scythe attack is active, cancel the held attack
    // immediately instead of letting it finish its swing after the menu closes.
    private static void MouseTickPostfix(object __instance, float dt)
    {
        try
        {
            var capi = HandworkModSystem.ClientApi;
            if (capi == null || _handleHandInteraction == null) return;
            if (capi.Input == null || capi.Input.MouseGrabbed || capi.Input.MouseWorldInteractAnyway) return;

            var entity = capi.World?.Player?.Entity as EntityPlayer;
            var controls = entity?.Controls;
            if (entity == null || controls == null) return;
            var handUse = controls.HandUse;
            if (handUse != EnumHandInteract.HeldItemAttack && handUse != EnumHandInteract.HeldItemInteract) return;

            var slot = capi.World?.Player?.InventoryManager?.ActiveHotbarSlot;
            if (slot?.Itemstack?.Collectible is not ItemScythe) return;

            capi.Input.InWorldMouseButton?.Clear();
            controls.LeftMouseDown = false;
            controls.RightMouseDown = false;
            ScythePacing.MarkGuiCancel(entity.EntityId);
            try
            {
                _handleHandInteraction.Invoke(__instance, new object[] { dt });
            }
            finally
            {
                ScythePacing.ClearGuiCancel(entity.EntityId);
            }
        }
        catch
        {
            // Never let menu cancellation break client ticking.
        }
    }

    private static bool BuildRepeatDelayPrefix(ref float __result)
    {
        var capi = HandworkModSystem.ClientApi;
        if (capi == null) return true;
        BlockSelection? sel = capi.World?.Player?.CurrentBlockSelection;

        // Holding right click with a hoe must not wait for the vanilla 250 ms repeat delay
        // between held-use cycles; otherwise hoe intervals below 250 ms saturate at 4 blocks/s
        // and sweeping across soil blocks leaves gaps.
        var held = capi.World?.Player?.InventoryManager?.ActiveHotbarSlot?.Itemstack?.Collectible;
        if (held is ItemHoe && capi.Input?.InWorldMouseButton?.Right == true &&
            sel?.Position != null &&
            capi.World?.BlockAccessor?.GetBlock(sel.Position)?.Code?.PathStartsWith("soil") == true)
        {
            __result = 0f;
            return false;
        }
        if (sel?.Position == null) return true;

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

    private sealed class RateState
    {
        public double Tokens = BurstCapacity;
        public long LastMs;
    }

    private const double BurstCapacity = 4.0;
    private static readonly Dictionary<string, RateState> RateStates = new();

    public static void Apply(Harmony harmony, ICoreServerAPI api)
    {
        PatchType(harmony, api, typeof(BlockEntityKnappingSurface), "knap");
        PatchType(harmony, api, typeof(BlockEntityClayForm), "clay");
        PatchType(harmony, api, typeof(BlockEntityAnvil), "anvil");
        PatchChiselRateLimit(harmony, api);
        PanningPacing.Patch(harmony, api);
        HoePacing.Patch(harmony, api);
        ScythePacing.Patch(harmony, api);
    }

    private const int ChiselUseOverPacketId = 1010;

    private static void PatchChiselRateLimit(Harmony harmony, ICoreServerAPI api)
    {
        try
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
        catch (Exception e)
        {
            api.Logger.Warning("[Handwork] Could not patch BlockEntityChisel.OnReceivedClientPacket: {0}", e.Message);
        }
    }

    private static bool ChiselPrefix(IPlayer player, int packetid)
    {
        if (packetid != ChiselUseOverPacketId || player == null) return true;
        double intervalMs = HandworkModSystem.ServerConfig.Chiseling.IntervalMilliseconds;
        return RateLimit(player, "chisel", intervalMs);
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

        try
        {
            MethodInfo prefix = typeof(ManualServerPatches).GetMethod(nameof(Prefix), BindingFlags.Static | BindingFlags.NonPublic)!;
            harmony.Patch(method, prefix: new HarmonyMethod(prefix));
        }
        catch (Exception e)
        {
            api.Logger.Warning("[Handwork] Could not patch {0}: {1}", type.Name, e.Message);
        }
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
        return RateLimit(player, kind, intervalMs);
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

internal static class HoePacing
{
    public const float VanillaDurationMs = 1000f;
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
        MethodInfo? step = AccessTools.Method(typeof(ItemHoe), "OnHeldInteractStep", args);
        if (step == null)
        {
            api.Logger.Warning("[Handwork] ItemHoe.OnHeldInteractStep not found; hoe pace control disabled.");
            return;
        }
        try
        {
            harmony.Patch(step, prefix: new HarmonyMethod(typeof(HoePacing), nameof(StepPrefix)));
            _patched = true;
        }
        catch (Exception e)
        {
            api.Logger.Warning("[Handwork] Could not patch ItemHoe.OnHeldInteractStep: {0}", e.Message);
        }
    }

    // Vanilla hoe takes 1s (tills at 0.6s, particles from 0.35s). Scaling secondsUsed by
    // 1000/configured makes the whole till cycle complete at the configured duration on
    // both client and server, which stay in sync through their synced configs.
    private static void StepPrefix(ref float secondsUsed, EntityAgent byEntity)
    {
        secondsUsed *= ScaleFor(ConfigFor(byEntity).Hoe.IntervalMilliseconds);
    }

    private static HandworkConfig ConfigFor(EntityAgent? byEntity) =>
        byEntity?.World?.Side == EnumAppSide.Server
            ? HandworkModSystem.ServerConfig
            : HandworkModSystem.ClientConfig;
}

internal static class ScythePacing
{
    // Vintage Story 1.22 ItemScythe uses secondsPassed thresholds: sound at 0.75s, block break
    // at 1.05s, client OnHeldAttackStep ends at 2s. Scaling secondsPassed by 2000/configured
    // scales the whole swing cycle (sound, hit and end) to the configured interval on both
    // sides; a click/release finishes the current cycle only (max one mow).
    public const float VanillaCycleMs = 2000f;
    private static bool _patched;
    private static FieldInfo? _entityField;

    public static float ScaleFor(float configuredMs) =>
        VanillaCycleMs / Math.Clamp(configuredMs, HandworkLimits.ScytheMinMs, HandworkLimits.IntervalMaxMs);

    public static void Reset()
    {
        _patched = false;
        ForceCancels.Clear();
    }

    internal static void MarkGuiCancel(long entityId) => ForceCancels.Add(entityId);
    internal static void ClearGuiCancel(long entityId) => ForceCancels.Remove(entityId);

    private static readonly HashSet<long> ForceCancels = new();

    public static void Patch(Harmony harmony, ICoreAPI api)
    {
        if (_patched) return;
        var args = new[]
        {
            typeof(float), typeof(ItemSlot), typeof(EntityAgent), typeof(BlockSelection), typeof(EntitySelection)
        };
        MethodInfo? step = AccessTools.Method(typeof(ItemScythe), "OnHeldAttackStep", args);
        MethodInfo? stop = AccessTools.Method(typeof(ItemScythe), "OnHeldAttackStop", args);
        if (step == null || stop == null)
        {
            api.Logger.Warning("[Handwork] ItemScythe held-attack methods not found; scythe pace control disabled.");
            return;
        }
        try
        {
            harmony.Patch(step,
                prefix: new HarmonyMethod(typeof(ScythePacing), nameof(AttackStepPrefix)),
                postfix: new HarmonyMethod(typeof(ScythePacing), nameof(AttackStepPostfix)));
            harmony.Patch(stop, prefix: new HarmonyMethod(typeof(ScythePacing), nameof(AttackStopPrefix)));
        }
        catch (Exception e)
        {
            api.Logger.Warning("[Handwork] Could not patch ItemScythe held-attack methods: {0}", e.Message);
            return;
        }

        // Server-side animation speed scaling so observers also see the paced swing.
        MethodInfo? startHeldHit = AccessTools.Method(typeof(PlayerAnimationManager), "StartHeldHitAnim", new[] { typeof(string) });
        _entityField = AccessTools.Field(typeof(AnimationManager), "entity");
        if (startHeldHit != null && _entityField != null)
        {
            try
            {
                harmony.Patch(startHeldHit, postfix: new HarmonyMethod(typeof(ScythePacing), nameof(StartHeldHitAnimPostfix)));
            }
            catch (Exception e)
            {
                api.Logger.Warning("[Handwork] Could not patch PlayerAnimationManager.StartHeldHitAnim: {0}", e.Message);
            }
        }
        _patched = true;
    }

    // Opt-in non-vanilla behaviour: when StopOnRelease is enabled, releasing the left mouse
    // button ends the active swing immediately (like the GUI cancel path) instead of letting
    // the swing finish. Only reads input/controls state; never clears or rewrites mouse state.
    private static bool ShouldStopImmediatelyOnRelease(EntityAgent byEntity)
    {
        var controls = byEntity.Controls;
        if (controls == null) return false;
        if (!HandworkModSystem.ClientConfig.Scythe.StopOnRelease) return false;
        if (controls.LeftMouseDown) return false;
        var buttons = HandworkModSystem.ClientApi?.Input?.InWorldMouseButton;
        if (buttons == null) return false;
        if (buttons.Left) return false;
        return true;
    }

    private static bool AttackStepPrefix(ref float secondsPassed, EntityAgent byEntity, ref bool __result)
    {
        if (byEntity?.World?.Side == EnumAppSide.Client)
        {
            if (ForceCancels.Contains(byEntity.EntityId))
            {
                __result = false;
                return false;
            }
            if (ShouldStopImmediatelyOnRelease(byEntity))
            {
                __result = false;
                return false;
            }
        }
        else if (byEntity?.World?.Side == EnumAppSide.Server && TryClampEarlyServerRelease(ref secondsPassed, byEntity))
        {
            return true;
        }
        secondsPassed *= ScaleFor(ConfigFor(byEntity).Scythe.IntervalMilliseconds);
        return true;
    }

    private static void AttackStepPostfix(EntityAgent byEntity, ref bool __result)
    {
        if (byEntity?.World?.Side == EnumAppSide.Client && ForceCancels.Remove(byEntity.EntityId))
        {
            __result = false;
        }
    }

    private static void AttackStopPrefix(ref float secondsPassed, EntityAgent byEntity)
    {
        if (byEntity?.World?.Side == EnumAppSide.Server && TryClampEarlyServerRelease(ref secondsPassed, byEntity))
        {
            return;
        }
        secondsPassed *= ScaleFor(ConfigFor(byEntity).Scythe.IntervalMilliseconds);
    }

    private const float VanillaMowSeconds = 1.05f;

    // On the server, StopHeldItemUse replays all client ticks up to the release point and adds
    // 0.02s to secondsPassed per replayed step. With StopOnRelease that inflated value could
    // cross the mow threshold after a release that actually happened earlier. While the real
    // swing elapsed time is below the configured mow moment, keep secondsPassed at zero so
    // neither the mow nor a duplicate sound cue runs server-side. Returns true when capped.
    private static bool TryClampEarlyServerRelease(ref float secondsPassed, EntityAgent? byEntity)
    {
        if (byEntity == null) return false;
        var cfg = HandworkModSystem.ServerConfig.Scythe;
        if (!cfg.StopOnRelease) return false;
        double realMs = ServerRealSwingMs(byEntity);
        if (realMs < 0) return false;
        float configuredMs = Math.Clamp(cfg.IntervalMilliseconds, HandworkLimits.ScytheMinMs, HandworkLimits.IntervalMaxMs);
        double mowRealMs = VanillaMowSeconds * configuredMs / VanillaCycleMs * 1000.0;
        if (realMs >= mowRealMs) return false;
        secondsPassed = 0f;
        return true;
    }

    private static double ServerRealSwingMs(EntityAgent byEntity)
    {
        var api = HandworkModSystem.ServerApi;
        var controls = byEntity.Controls;
        if (api == null || controls == null) return -1;
        long begin = controls.UsingBeginMS;
        if (begin <= 0) return -1;
        long now = api.World.ElapsedMilliseconds;
        if (now < begin) return -1;
        return now - begin;
    }

    private static HandworkConfig ConfigFor(EntityAgent? byEntity) =>
        byEntity?.World?.Side == EnumAppSide.Server
            ? HandworkModSystem.ServerConfig
            : HandworkModSystem.ClientConfig;

    private static readonly List<string> ScaleKeys = new();

    private static void StartHeldHitAnimPostfix(PlayerAnimationManager __instance, string animCode)
    {
        try
        {
            Entity? entity = _entityField?.GetValue(__instance) as Entity;
            if (entity?.World?.Side != EnumAppSide.Server) return;
            EntityPlayer? player = entity as EntityPlayer;
            bool isScytheHit =
                (!string.IsNullOrEmpty(animCode) && IsScytheHitAnim(animCode)) ||
                player?.RightHandItemSlot?.Itemstack?.Collectible is ItemScythe;
            if (!isScytheHit) return;

            float scale = ScaleFor(HandworkModSystem.ServerConfig.Scythe.IntervalMilliseconds);
            if (Math.Abs(scale - 1f) < 0.001f) return;

            var active = __instance.ActiveAnimationsByAnimCode;
            ScaleKeys.Clear();
            foreach (var kv in active)
            {
                string? code = kv.Value?.Code;
                string? anim = kv.Value?.Animation;
                if ((code != null && IsScytheHitAnim(code)) || (anim != null && IsScytheHitAnim(anim)))
                    ScaleKeys.Add(kv.Key);
            }
            foreach (string key in ScaleKeys)
            {
                if (!active.TryGetValue(key, out AnimationMetaData? old) || old == null) continue;
                AnimationMetaData clone = old.Clone();
                clone.AnimationSpeed = old.AnimationSpeed * scale;
                active[key] = clone;
                RunningAnimation? run = __instance.Animator?.GetAnimationState(clone.Animation);
                if (run != null && run.Active) run.meta = clone;
            }
            if (ScaleKeys.Count > 0) __instance.AnimationsDirty = true;
            ScaleKeys.Clear();
        }
        catch
        {
            // Cosmetic animation pacing only; never break held-item handling.
        }
    }

    // "scythe", "scythe-fp", "scythe-ifp"; excludes scytheIdle/scytheReady.
    private static bool IsScytheHitAnim(string codeOrAnim) =>
        codeOrAnim.Equals("scythe", StringComparison.OrdinalIgnoreCase) ||
        codeOrAnim.StartsWith("scythe-", StringComparison.OrdinalIgnoreCase);
}