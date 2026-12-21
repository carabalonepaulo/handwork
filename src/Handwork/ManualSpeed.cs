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
using Vintagestory.API.Util;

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
        IgnitionPacing.Patch(harmony, api);
        PatchKnappingHelpFlicker(harmony, api);
    }

    private static bool _knapHelpPinned;
    private static FieldInfo? _hudWiUtilField;
    private static FieldInfo? _hudPrevHandUseField;

    internal static void ResetHudHelpPin() => _knapHelpPinned = false;

    // 1.23's HudHotbar recomposes the held-item help every time Controls.HandUse
    // changes. Knapping toggles HandUse between HeldItemAttack and None every chip cycle
    // (ItemFlint.OnHeldAttackStep returns false), so at fast manual intervals the
    // "Place to begin knapping" hint flickers 10+ times per second. Pin the held help
    // while aiming at a knapping surface with flint and skip the vanilla churn.
    private static void PatchKnappingHelpFlicker(Harmony harmony, ICoreClientAPI api)
    {
        Type? hudType = AccessTools.TypeByName("Vintagestory.Client.NoObf.HudHotbar");
        MethodInfo? tick = hudType == null ? null : AccessTools.Method(hudType, "OnGameTick", new[] { typeof(float) });
        if (hudType == null || tick == null)
        {
            api.Logger.Warning("[Handwork] HudHotbar.OnGameTick not found; knapping help flicker fix disabled.");
            return;
        }
        _hudWiUtilField = AccessTools.Field(hudType, "wiUtil");
        _hudPrevHandUseField = AccessTools.Field(hudType, "previousHandUse");
        try
        {
            harmony.Patch(tick, prefix: new HarmonyMethod(typeof(ManualClientPatches), nameof(HudHotbarOnGameTickPrefix)));
        }
        catch (Exception e)
        {
            api.Logger.Warning("[Handwork] Could not patch HudHotbar.OnGameTick: {0}", e.Message);
        }
    }

    private static bool IsKnappingHelpContext(ICoreClientAPI capi)
    {
        var player = capi.World?.Player;
        if (player == null) return false;
        var slot = player.InventoryManager?.ActiveHotbarSlot;
        var collectible = slot?.Itemstack?.Collectible;
        if (collectible == null) return false;
        var sel = player.CurrentBlockSelection;
        if (sel?.Position == null) return false;
        var be = capi.World?.BlockAccessor?.GetBlockEntity(sel.Position);
        if (collectible is ItemFlint && be is BlockEntityKnappingSurface) return true;
        if (collectible is ItemClay && be is BlockEntityClayForm) return true;
        return false;
    }

    private static void ComposeHeldHelp(object hud, ICoreClientAPI capi)
    {
        var slot = capi.World?.Player?.InventoryManager?.ActiveHotbarSlot;
        if (slot?.Itemstack?.Collectible == null) return;
        var help = slot.Itemstack.Collectible.GetHeldInteractionHelp(slot);
        var wiUtil = _hudWiUtilField?.GetValue(hud);
        if (wiUtil == null) return;
        var method = AccessTools.Method(wiUtil.GetType(), "ComposeBlockWorldInteractionHelp", new[] { typeof(WorldInteraction[]) });
        method?.Invoke(wiUtil, new object?[] { help });
    }

    private static bool HudHotbarOnGameTickPrefix(object __instance)
    {
        try
        {
            var capi = HandworkModSystem.ClientApi;
            if (capi == null) return true;
            if (IsKnappingHelpContext(capi))
            {
                if (!_knapHelpPinned)
                {
                    _knapHelpPinned = true;
                    ComposeHeldHelp(__instance, capi);
                }
                return false;
            }
            if (_knapHelpPinned)
            {
                _knapHelpPinned = false;
                if (_hudPrevHandUseField != null)
                {
                    var handUse = (capi.World?.Player?.Entity as EntityPlayer)?.Controls?.HandUse ?? EnumHandInteract.None;
                    var sentinel = handUse == EnumHandInteract.None ? EnumHandInteract.HeldItemAttack : EnumHandInteract.None;
                    _hudPrevHandUseField.SetValue(__instance, sentinel);
                }
            }
        }
        catch
        {
            // Never let a HUD fix break hotbar ticking.
        }
        return true;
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
        HoePacing.Patch(harmony, api);
        ScythePacing.Patch(harmony, api);
        IgnitionPacing.Patch(harmony, api);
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
    // Vanilla scythe hit animation: 26 frames at 30 fps * AnimationSpeed 0.5 = 1733.33 ms per
    // swing cycle; ItemScythe mows once each time the animation crosses frame 14.
    public const float VanillaCycleMs = 26f / (30f * 0.5f) * 1000f;
    private static bool _patched;
    private static FieldInfo? _entityField;

    public static float ScaleFor(float configuredMs) =>
        VanillaCycleMs / Math.Clamp(configuredMs, HandworkLimits.ScytheMinMs, HandworkLimits.IntervalMaxMs);

    public static void Reset()
    {
        _patched = false;
        ReleaseStates.Clear();
        ForceCancels.Clear();
    }

    internal static void MarkGuiCancel(long entityId) => ForceCancels.Add(entityId);
    internal static void ClearGuiCancel(long entityId) => ForceCancels.Remove(entityId);

    public static void Patch(Harmony harmony, ICoreAPI api)
    {
        if (_patched) return;
        MethodInfo? method = AccessTools.Method(typeof(PlayerAnimationManager), "ApplyHeldHitAnimationSpeedMultiplier");
        if (method == null)
        {
            api.Logger.Warning("[Handwork] PlayerAnimationManager.ApplyHeldHitAnimationSpeedMultiplier not found; scythe pace control disabled.");
            return;
        }
        _entityField = AccessTools.Field(typeof(AnimationManager), "entity");
        try
        {
            harmony.Patch(method, prefix: new HarmonyMethod(typeof(ScythePacing), nameof(ApplySpeedPrefix)));
            _patched = true;
        }
        catch (Exception e)
        {
            api.Logger.Warning("[Handwork] Could not patch PlayerAnimationManager speed helper: {0}", e.Message);
        }

        try
        {
            var args = new[] { typeof(float), typeof(ItemSlot), typeof(EntityAgent), typeof(BlockSelection), typeof(EntitySelection) };
            MethodInfo? step = AccessTools.Method(typeof(ItemScythe), "OnHeldAttackStep", args);
            if (step != null)
            {
                harmony.Patch(step,
                    prefix: new HarmonyMethod(typeof(ScythePacing), nameof(OnHeldAttackStepPrefix)),
                    postfix: new HarmonyMethod(typeof(ScythePacing), nameof(OnHeldAttackStepPostfix)));
            }
            else
                api.Logger.Warning("[Handwork] ItemScythe.OnHeldAttackStep not found; scythe release stop disabled.");

            MethodInfo? stop = AccessTools.Method(typeof(ItemScythe), "OnHeldAttackStop", args);
            if (stop != null)
                harmony.Patch(stop, prefix: new HarmonyMethod(typeof(ScythePacing), nameof(OnHeldAttackStopPrefix)));
            else
                api.Logger.Warning("[Handwork] ItemScythe.OnHeldAttackStop not found; scythe stop catch-up disabled.");
        }
        catch (Exception e)
        {
            api.Logger.Warning("[Handwork] Could not patch ItemScythe step/stop: {0}", e.Message);
        }
    }

    private sealed class ReleaseState
    {
        public int Iteration;
        public long ReleasedAtMs;
        public double StopAtMs;
        public float MaxFrame;
    }

    private static readonly Dictionary<long, ReleaseState> ReleaseStates = new();
    private static readonly HashSet<long> ForceCancels = new();

    private static bool OnHeldAttackStepPrefix(ItemScythe __instance, EntityAgent byEntity, ref bool __result)
    {
        if (byEntity?.World?.Side == EnumAppSide.Client && ForceCancels.Contains(byEntity.EntityId))
        {
            __result = false;
            return false;
        }
        return true;
    }

    // Both client and server run the scythe held-hit animation; ItemScythe triggers its mow
    // from the animation's CurrentFrame on each side. Scaling the animation speed scales the
    // mow interval and swing animation together (and server broadcasts the scaled speed to
    // observers). The helper is called once per manager after the animation starts.
    private static void ApplySpeedPrefix(PlayerAnimationManager __instance, string animCode, ref float speedMultiplier)
    {
        try
        {
            Entity? entity = _entityField?.GetValue(__instance) as Entity;
            EntityPlayer? player = entity as EntityPlayer;
            bool isScytheHit =
                (!string.IsNullOrEmpty(animCode) && animCode.StartsWith("scythe", StringComparison.OrdinalIgnoreCase)) ||
                player?.RightHandItemSlot?.Itemstack?.Collectible is ItemScythe;
            if (!isScytheHit) return;

            var cfg = entity?.World?.Side == EnumAppSide.Server
                ? HandworkModSystem.ServerConfig
                : HandworkModSystem.ClientConfig;
            speedMultiplier *= ScaleFor(cfg.Scythe.IntervalMilliseconds);
        }
        catch
        {
            // Never let animation pacing break combat/held-item handling.
        }
    }

    // Opt-in non-vanilla behaviour: when StopOnRelease is enabled, releasing the left mouse
    // button ends the active swing immediately (like the GUI cancel path) instead of letting
    // the current animation iteration finish. Only reads input/controls state; never clears
    // or rewrites mouse state.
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

    // Vanilla ItemScythe.OnHeldAttackStep returns secondsPassed < 2f on the client and
    // OnHeldAttackCancel returns false, so a single click / release keeps the attack (and
    // its looping animation) running for up to 2 seconds. With a fast scythe interval that
    // performs many extra mows after the mouse is released. While the button is held we keep
    // vanilla behavior (the 2 s cycle also resets UsingCount); after release we let the
    // current swing finish (one animation iteration, including its frame-14 mow) and then stop.
    private static void OnHeldAttackStepPostfix(ItemScythe __instance, ItemSlot slot, EntityAgent byEntity, ref bool __result)
    {
        try
        {
            if (byEntity?.World?.Side != EnumAppSide.Client) return;
            if (ForceCancels.Remove(byEntity.EntityId))
            {
                ReleaseStates.Remove(byEntity.EntityId);
                __result = false;
                return;
            }
            if (ShouldStopImmediatelyOnRelease(byEntity))
            {
                ReleaseStates.Remove(byEntity.EntityId);
                __result = false;
                return;
            }
            if (byEntity.Controls?.LeftMouseDown == true)
            {
                ReleaseStates.Remove(byEntity.EntityId);
                return;
            }

            string animCode = slot?.Itemstack?.Collectible?.HeldTpHitAnimation ?? "scythe";
            RunningAnimation? anim = byEntity.AnimManager?.GetAnimationState(animCode);
            if (anim == null)
            {
                // Let vanilla result apply until the animation state exists.
                ReleaseStates.Remove(byEntity.EntityId);
                return;
            }

            float configuredMs = Math.Clamp(HandworkModSystem.ClientConfig.Scythe.IntervalMilliseconds,
                HandworkLimits.ScytheMinMs, HandworkLimits.IntervalMaxMs);
            long timeoutMs = Math.Max(1500L, (long)(configuredMs * 2.5f));
            float quantityFrames = anim.Animation?.QuantityFrames ?? 26f;

            long now = Environment.TickCount64;
            if (!ReleaseStates.TryGetValue(byEntity.EntityId, out ReleaseState? state))
            {
                // 1.23's HandleSeraphHandAnimations restarts a non-authoritative held-hit
                // animation as soon as IsHeldHitActive(1f) turns false at AnimProgress >= 1
                // (frame QuantityFrames - 1), while HandUse is still HeldItemAttack. Schedule
                // the stop just before that frame using wall-clock time (not a frame sample
                // window), so the whole swing plays smoothly and a game tick still lands
                // before the render-side restart check.
                float animSpeed = anim.meta?.AnimationSpeed ?? 0.5f;
                float framesPerSecond = 30f * animSpeed * GlobalConstants.OverallSpeedMultiplier;
                if (framesPerSecond <= 0.001f) framesPerSecond = 15f;
                double remainingMs = Math.Max(0.0, (quantityFrames - 1f - anim.CurrentFrame) / framesPerSecond * 1000.0);
                state = new ReleaseState
                {
                    Iteration = anim.Iterations,
                    ReleasedAtMs = now,
                    StopAtMs = now + remainingMs
                };
                ReleaseStates[byEntity.EntityId] = state;
            }
            if (anim.CurrentFrame > state.MaxFrame)
                state.MaxFrame = anim.CurrentFrame;

            bool iterationChanged = anim.Iterations != state.Iteration;
            const double StopGuardMs = 30.0;
            bool reachedEnd = now >= state.StopAtMs - StopGuardMs;
            bool loopRestarted = state.MaxFrame >= quantityFrames - 3f && anim.CurrentFrame < state.MaxFrame - 3f;
            bool timedOut = now - state.ReleasedAtMs >= timeoutMs;
            if (reachedEnd || iterationChanged || loopRestarted || timedOut)
            {
                ReleaseStates.Remove(byEntity.EntityId);
                // Before the progress-1 frame vanilla's own HandleSeraphHandAnimations will stop
                // the anim cleanly on the next render; only force-stop if we fell through to
                // the wrap/restart or timeout fallback.
                if (iterationChanged || loopRestarted || timedOut)
                    StopClientHeldHitAnimation(byEntity);
                __result = false;
                return;
            }

            __result = true;
        }
        catch
        {
            // Keep vanilla result on unexpected state.
        }
    }

    private static void StopClientHeldHitAnimation(EntityAgent byEntity)
    {
        try
        {
            if (byEntity.AnimManager is PlayerAnimationManager pam)
                pam.StopHeldAttackAnim();
        }
        catch
        {
            // Never let animation cleanup break held-item handling.
        }
    }

    // Multiplayer/late-tick safety: client stops only after its animation completed the swing,
    // but the server animation can lag a few ticks behind. If the server never crossed frame 14
    // for that final released swing, apply its mow here so the released click is not lost.
    private static void OnHeldAttackStopPrefix(ItemScythe __instance, ItemSlot slot, EntityAgent byEntity, BlockSelection blockSelection)
    {
        try
        {
            if (byEntity?.World?.Side != EnumAppSide.Server || blockSelection == null) return;
            if (byEntity is not EntityPlayer player || player.ServerControls?.LeftMouseDown == true) return;
            if (slot?.Itemstack == null) return;
            if (byEntity.Attributes.GetBool("didPassScytheFrame", false)) return;
            RunningAnimation? serverAnim = GetServerScytheAnimation(byEntity, slot);
            if (HandworkModSystem.ServerConfig.Scythe.StopOnRelease)
            {
                // With StopOnRelease an early release cancels the swing before the mow frame, so
                // there is no pending mow to catch up. Only catch up when the server animation
                // itself has reached the mow frame (frame 14).
                if (serverAnim == null || serverAnim.CurrentFrame < 14f)
                    return;
            }
            else if (serverAnim != null && serverAnim.Iterations >= 1)
            {
                // The server animation already completed a full loop (and mowed during the
                // swing via OnUsingTick). The client stops at the iteration boundary, so this
                // catch-up must not mow a second time after the loop wrapped to frame 0.
                return;
            }

            Block block = byEntity.World.BlockAccessor.GetBlock(blockSelection.Position);
            if (!__instance.CanMultiBreak(block)) return;

            IPlayer? plr = player.Player;
            byEntity.Attributes.SetBool("didPassScytheFrame", true);
            byEntity.World.PlaySoundAt(new AssetLocation("sounds/tool/scythe1"), byEntity, plr, true, 16f, 1f);
            if (plr != null && byEntity.World.Claims.TryAccess(plr, blockSelection.Position, (EnumBlockAccessFlags)1))
            {
                __instance.OnBlockBrokenWith(byEntity.World, byEntity, slot, blockSelection, 1f);
            }
        }
        catch
        {
            // Never break scythe stop handling.
        }
    }

    private static RunningAnimation? GetServerScytheAnimation(EntityAgent byEntity, ItemSlot slot)
    {
        string animCode = slot?.Itemstack?.Collectible?.HeldTpHitAnimation ?? "scythe";
        return byEntity.AnimManager?.GetAnimationState(animCode);
    }
}

internal static class IgnitionPacing
{
    private const float VanillaTorchActionMs = 3200f;
    private static bool _patched;
    private static FieldInfo? _igniteAnimationField;
    private static readonly Dictionary<long, long> LastFirestarterAttemptMs = new();

    public static void Reset()
    {
        _patched = false;
        LastFirestarterAttemptMs.Clear();
    }

    public static void Patch(Harmony harmony, ICoreAPI api)
    {
        if (_patched) return;

        var stepArgs = new[]
        {
            typeof(float), typeof(ItemSlot), typeof(EntityAgent), typeof(BlockSelection), typeof(EntitySelection)
        };

        try
        {
            MethodInfo? step = AccessTools.Method(typeof(ItemFirestarter), "OnHeldInteractStep", stepArgs);
            MethodInfo? stop = AccessTools.Method(typeof(ItemFirestarter), "OnHeldInteractStop", stepArgs);
            if (step == null || stop == null)
            {
                api.Logger.Warning("[Handwork] ItemFirestarter held-use methods not found; firestarter ignition pacing disabled.");
            }
            else
            {
                _igniteAnimationField = AccessTools.Field(typeof(ItemFirestarter), "igniteAnimation");
                harmony.Patch(step, prefix: new HarmonyMethod(typeof(IgnitionPacing), nameof(FirestarterStepPrefix)));
                harmony.Patch(stop, prefix: new HarmonyMethod(typeof(IgnitionPacing), nameof(FirestarterStopPrefix)));
            }
        }
        catch (Exception e)
        {
            api.Logger.Warning("[Handwork] Could not patch ItemFirestarter: {0}", e.Message);
        }

        var behaviorArgs = new[]
        {
            typeof(float), typeof(ItemSlot), typeof(EntityAgent), typeof(BlockSelection), typeof(EntitySelection), typeof(EnumHandling).MakeByRefType()
        };

        try
        {
            MethodInfo? step = AccessTools.Method(typeof(BlockBehaviorCanIgnite), "OnHeldInteractStep", behaviorArgs);
            MethodInfo? stop = AccessTools.Method(typeof(BlockBehaviorCanIgnite), "OnHeldInteractStop", behaviorArgs);
            if (step == null || stop == null)
            {
                api.Logger.Warning("[Handwork] BlockBehaviorCanIgnite held-use methods not found; torch ignition pacing disabled.");
            }
            else
            {
                harmony.Patch(step, prefix: new HarmonyMethod(typeof(IgnitionPacing), nameof(TorchBehaviorStepPrefix)));
                harmony.Patch(stop, prefix: new HarmonyMethod(typeof(IgnitionPacing), nameof(TorchBehaviorStopPrefix)));
            }
        }
        catch (Exception e)
        {
            api.Logger.Warning("[Handwork] Could not patch BlockBehaviorCanIgnite: {0}", e.Message);
        }

        try
        {
            MethodInfo? step = AccessTools.Method(typeof(BlockTorch), "OnHeldInteractStep", stepArgs);
            if (step == null)
            {
                api.Logger.Warning("[Handwork] BlockTorch.OnHeldInteractStep not found; held torch lighting pacing disabled.");
            }
            else
            {
                harmony.Patch(step, prefix: new HarmonyMethod(typeof(IgnitionPacing), nameof(HeldExtinctTorchStepPrefix)));
            }
        }
        catch (Exception e)
        {
            api.Logger.Warning("[Handwork] Could not patch BlockTorch: {0}", e.Message);
        }

        _patched = true;
    }

    private static HandworkConfig ConfigFor(EntityAgent? byEntity) =>
        byEntity?.World?.Side == EnumAppSide.Server
            ? HandworkModSystem.ServerConfig
            : HandworkModSystem.ClientConfig;

    private static float EffectiveMs(float configuredMs, float timeScale)
    {
        float scale = Math.Clamp(timeScale, 0.1f, 10f);
        float effective = Math.Clamp(configuredMs * scale, HandworkLimits.IntervalMinMs, HandworkLimits.IntervalMaxMs);
        return effective < HandworkLimits.IntervalMinMs ? HandworkLimits.IntervalMinMs : effective;
    }

    private static float FirestarterFactor(IgnitionConfig cfg, Block target)
    {
        float vanilla = FirestarterVanillaMs(target) ?? 0f;
        if (vanilla <= 0f)
            return 1f / Math.Clamp(cfg.TimeScale, 0.1f, 10f);
        float configured = FirestarterConfiguredMs(cfg, target);
        float effective = EffectiveMs(configured, cfg.TimeScale);
        return vanilla / effective;
    }

    private static float LightTorchFactor(IgnitionConfig cfg, Block target)
    {
        float vanilla = LightTorchVanillaMs(target) ?? 0f;
        if (vanilla <= 0f)
            return 1f / Math.Clamp(cfg.TimeScale, 0.1f, 10f);
        float configured = LightTorchConfiguredMs(cfg, target);
        float effective = EffectiveMs(configured, cfg.TimeScale);
        return vanilla / effective;
    }

    private static float TorchActionFactor(IgnitionConfig cfg)
    {
        float effective = EffectiveMs(cfg.TorchActionMilliseconds, cfg.TimeScale);
        return VanillaTorchActionMs / effective;
    }

    private static float? FirestarterVanillaMs(Block block) => block switch
    {
        BlockFirepit => 3000f,
        BlockCharcoalPit => 3000f,
        BlockPitkiln => 4000f,
        BlockClayOven => 4000f,
        BlockBloomery => 4000f,
        BlockBoiler => 4000f,
        BlockCoalPile => 1500f,
        BlockGroundStorage => 1500f,
        BlockForge => 1500f,
        BlockBomb => 750f,
        BlockGasifier => 2000f,
        BlockTorch => 1000f,
        _ => null
    };

    private static float FirestarterConfiguredMs(IgnitionConfig cfg, Block block) => block switch
    {
        BlockFirepit => cfg.FirestarterFirepitMilliseconds,
        BlockCharcoalPit => cfg.FirestarterCharcoalPitMilliseconds,
        BlockPitkiln => cfg.FirestarterPitKilnMilliseconds,
        BlockClayOven => cfg.FirestarterClayOvenMilliseconds,
        BlockBloomery => cfg.FirestarterBloomeryMilliseconds,
        BlockBoiler => cfg.FirestarterVerticalBoilerMilliseconds,
        BlockCoalPile => cfg.FirestarterCoalPileMilliseconds,
        BlockGroundStorage => cfg.FirestarterGroundStorageMilliseconds,
        BlockForge => cfg.FirestarterForgeMilliseconds,
        BlockBomb => cfg.FirestarterBombMilliseconds,
        BlockGasifier => cfg.FirestarterGasifierMilliseconds,
        BlockTorch => cfg.FirestarterExtinctTorchMilliseconds,
        _ => 0f
    };

    private static float? LightTorchVanillaMs(Block block) => block switch
    {
        BlockFirepit => 2000f,
        BlockCharcoalPit => 2000f,
        BlockPitkiln => 2000f,
        BlockClayOven => 2000f,
        BlockCoalPile => 2000f,
        BlockForge => 2000f,
        BlockBoiler => 3000f,
        BlockGasifier => 3000f,
        BlockTorch => 2000f,
        _ => null
    };

    private static float LightTorchConfiguredMs(IgnitionConfig cfg, Block block) => block switch
    {
        BlockFirepit => cfg.LightTorchFromFirepitMilliseconds,
        BlockCharcoalPit => cfg.LightTorchFromCharcoalPitMilliseconds,
        BlockPitkiln => cfg.LightTorchFromPitKilnMilliseconds,
        BlockClayOven => cfg.LightTorchFromClayOvenMilliseconds,
        BlockCoalPile => cfg.LightTorchFromCoalPileMilliseconds,
        BlockForge => cfg.LightTorchFromForgeMilliseconds,
        BlockBoiler => cfg.LightTorchFromBoilerMilliseconds,
        BlockGasifier => cfg.LightTorchFromGasifierMilliseconds,
        BlockTorch => cfg.LightTorchFromTorchMilliseconds,
        _ => 0f
    };

    private static void FirestarterStepPrefix(ref float secondsUsed, EntityAgent byEntity, BlockSelection blockSel)
    {
        try
        {
            if (byEntity == null || blockSel?.Position == null) return;
            Block? target = byEntity.World?.BlockAccessor?.GetBlock(blockSel.Position);
            if (target == null) return;
            float factor = FirestarterFactor(ConfigFor(byEntity).Ignition, target);
            if (Math.Abs(factor - 1f) > 0.0001f)
                secondsUsed *= factor;
        }
        catch
        {
            // Keep vanilla timing on unexpected state.
        }
    }

    private static void TorchBehaviorStepPrefix(ref float secondsUsed, EntityAgent byEntity)
    {
        try
        {
            if (byEntity == null) return;
            float factor = TorchActionFactor(ConfigFor(byEntity).Ignition);
            if (Math.Abs(factor - 1f) > 0.0001f)
                secondsUsed *= factor;
        }
        catch
        {
            // Keep vanilla timing on unexpected state.
        }
    }

    private static void TorchBehaviorStopPrefix(ref float secondsUsed, EntityAgent byEntity)
    {
        TorchBehaviorStepPrefix(ref secondsUsed, byEntity);
    }

    private static void HeldExtinctTorchStepPrefix(ref float secondsUsed, ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel)
    {
        try
        {
            if (byEntity == null || blockSel?.Position == null) return;
            if (slot?.Itemstack?.Collectible is not BlockTorch torch || !torch.IsExtinct) return;
            Block? target = byEntity.World?.BlockAccessor?.GetBlock(blockSel.Position);
            if (target == null) return;
            float factor = LightTorchFactor(ConfigFor(byEntity).Ignition, target);
            if (Math.Abs(factor - 1f) > 0.0001f)
                secondsUsed *= factor;
        }
        catch
        {
            // Keep vanilla timing on unexpected state.
        }
    }

    private static bool FirestarterStopPrefix(ItemFirestarter __instance, float secondsUsed, ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel)
    {
        try
        {
            if (byEntity == null) return true;
            string? igniteAnimation = _igniteAnimationField?.GetValue(__instance) as string;
            if (igniteAnimation != null)
                byEntity.AnimManager?.StopAnimation(igniteAnimation);

            IWorldAccessor world = byEntity.World;
            if (world is not IServerWorldAccessor)
                return false;
            if (blockSel?.Position == null)
                return false;

            long attemptKey = byEntity.Controls?.UsingBeginMS ?? 0;
            if (attemptKey != 0)
            {
                if (LastFirestarterAttemptMs.TryGetValue(byEntity.EntityId, out long last) && last == attemptKey)
                    return false;
                LastFirestarterAttemptMs[byEntity.EntityId] = attemptKey;
            }

            IgnitionConfig cfg = HandworkModSystem.ServerConfig.Ignition;
            float chance = Math.Clamp(cfg.FirestarterRollChance, 0.1f, 1.0f);
            if (chance < 0.999f && world.Rand.NextDouble() > chance)
                return false;

            Block target = world.BlockAccessor.GetBlock(blockSel.Position);
            if (target == null)
                return false;
            float factor = FirestarterFactor(cfg, target);
            float scaledSeconds = secondsUsed * factor;

            IIgnitable? ignitable = target.GetInterface<IIgnitable>(world, blockSel.Position);
            if ((ignitable?.OnTryIgniteBlock(byEntity, blockSel.Position, scaledSeconds) ?? EnumIgniteState.NotIgnitable) != EnumIgniteState.IgniteNow)
            {
                UnregisterFirestarterSound();
                return false;
            }

            IPlayer? plr = (byEntity as EntityPlayer)?.Player;
            if (world.Claims.TryAccess(plr, blockSel.Position, EnumBlockAccessFlags.Use))
            {
                __instance.DamageItem(world, byEntity, slot, 1, true);
                EnumHandling handling = EnumHandling.PassThrough;
                ignitable?.OnTryIgniteBlockOver(byEntity, blockSel.Position, scaledSeconds, ref handling);
            }
            return false;
        }
        catch
        {
            return true;
        }
    }

    private static void UnregisterFirestarterSound()
    {
        try
        {
            var sapi = HandworkModSystem.ServerApi;
            if (sapi?.Event != null)
                sapi.Event.UnregisterCallback(ObjectCacheUtil.TryGet<long>(sapi, "firestartersound"));
        }
        catch
        {
            // Best-effort cleanup only.
        }
    }
}