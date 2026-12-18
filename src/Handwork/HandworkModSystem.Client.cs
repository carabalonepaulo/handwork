using HarmonyLib;
using Handwork.Solver;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace Handwork;

public partial class HandworkModSystem
{
    public const string AutoHotkeyCode = "handwork-auto";

    private Harmony? _clientHarmony;
    private long _clientTickId;
    private EntityPlayer? _hookedPlayerEntity;

    private bool _autoKeyWasDown;
    private bool _autoWaitingRelease;
    private bool _autoStartSent;
    private long _autoStartSentAtMs;
    private int _activeAutoSessionId;
    private long _lastAutoHeartbeatMs;
    private BlockPos? _autoTargetPos;
    private AutoSurfaceKind _autoTargetKind;

    // Client-side anvil solver task (server validates the resulting plan before executing).
    private Task<AnvilSolveResult>? _clientAnvilSolve;
    private CancellationTokenSource? _clientAnvilCts;
    private int _planRecipeId;
    private ulong _planStartHash;
    private long _planStartedAtMs;
    private bool _planSolvingNoticeShown;
    private bool _inAutoFx;
    private readonly Dictionary<string, AnimationMetaData> _autoFxAnims = new();
    private readonly Dictionary<string, long> _autoFxExpiryMs = new();

    internal enum AutoSurfaceKind
    {
        None,
        Knapping,
        ClayForming,
        Smithing
    }

    public override void StartClientSide(ICoreClientAPI api)
    {
        ClientApi = api;
        ClientConfig = new HandworkConfig();
        _clientHarmony = new Harmony(Mod.Info.ModID + ".client");
        ManualClientPatches.Apply(_clientHarmony, api);

        api.Input.RegisterHotKey(AutoHotkeyCode, "Handwork: auto interaction (hold)", GlKeys.R, HotkeyType.CharacterControls);
        _clientTickId = api.Event.RegisterGameTickListener(OnClientTick, 25);
        api.Event.LeaveWorld += OnClientLeaveWorld;
    }

    private void OnClientLeaveWorld()
    {
        _clientConfigSynced = false;
        CancelClientAnvilPlan();
        _autoFxAnims.Clear();
        _autoFxExpiryMs.Clear();
        _inAutoFx = false;
        SendAutoStopIfActive();
        _autoKeyWasDown = false;
        _autoWaitingRelease = false;
        _autoStartSent = false;
        _autoTargetPos = null;
        _autoTargetKind = AutoSurfaceKind.None;
        UnhookPlayerAnimations();
    }

    private void DisposeClient()
    {
        OnClientLeaveWorld();
        if (ClientApi != null && _clientTickId != 0)
        {
            try { ClientApi.Event.UnregisterGameTickListener(_clientTickId); } catch { }
            try { ClientApi.Event.LeaveWorld -= OnClientLeaveWorld; } catch { }
        }
        _clientTickId = 0;
        _clientHarmony?.UnpatchAll(Mod.Info.ModID + ".client");
        _clientHarmony = null;
    }

    private void OnClientTick(float dt)
    {
        var capi = ClientApi;
        if (capi == null) return;

        SyncInWorldMouseState(capi);
        EnsurePlayerAnimationHook(capi);
        CleanupExpiredAutoFx(capi);
        HandleAutoHotkey(capi);
    }

    // VS updates InWorldMouseState only when a mouse up/down is not consumed by a GUI. If the
    // player opens a menu (e.g. Esc) while holding a mouse button and releases it over the GUI,
    // InWorldMouseState can stay stuck down, causing held attacks to repeat forever and
    // blocking other interactions after closing the menu. Clear in-world buttons only when
    // world interaction is actually blocked (GUI open / focus lost). When MouseGrabbed is
    // false but MouseWorldInteractAnyway is true, in-world held interactions are still active
    // and must keep their mouse state (e.g. windowed/unfocused-not-blocking mouse setups).
    private void SyncInWorldMouseState(ICoreClientAPI capi)
    {
        try
        {
            var input = capi.Input;
            var inWorld = input?.InWorldMouseButton;
            if (input == null || inWorld == null) return;
            if (!input.MouseGrabbed && !input.MouseWorldInteractAnyway)
            {
                inWorld.Clear();
            }
        }
        catch
        {
            // Never let mouse-state hygiene break client ticking.
        }
    }

    // ------------------------------------------------------------------
    // Hammer swing animation scaling (only when looking at an anvil)
    // ------------------------------------------------------------------

    private void EnsurePlayerAnimationHook(ICoreClientAPI capi)
    {
        var plr = capi.World?.Player;
        var entity = plr?.Entity as EntityPlayer;
        if (ReferenceEquals(entity, _hookedPlayerEntity)) return;

        UnhookPlayerAnimations();
        if (entity == null) return;
        try
        {
            entity.TpAnimManager.OnStartAnimation += HeldToolAnimationHandler;
            entity.SelfFpAnimManager.OnStartAnimation += HeldToolAnimationHandler;
            _hookedPlayerEntity = entity;
        }
        catch (Exception e)
        {
            capi.Logger.Warning("[Handwork] Could not hook player animations: {0}", e.Message);
        }
    }

    private void UnhookPlayerAnimations()
    {
        if (_hookedPlayerEntity == null) return;
        try
        {
            _hookedPlayerEntity.TpAnimManager.OnStartAnimation -= HeldToolAnimationHandler;
            _hookedPlayerEntity.SelfFpAnimManager.OnStartAnimation -= HeldToolAnimationHandler;
        }
        catch { }
        _hookedPlayerEntity = null;
    }

    private bool HeldToolAnimationHandler(ref AnimationMetaData animationMeta, ref EnumHandling handling)
    {
        if (_inAutoFx) return true;
        try
        {
            string? code = animationMeta.Code;
            string? anim = animationMeta.Animation;
            if (code == null || anim == null) return true;

            bool isHammer =
                code.StartsWith("smithingwide", StringComparison.OrdinalIgnoreCase) ||
                anim.StartsWith("smithingwide", StringComparison.OrdinalIgnoreCase) ||
                code.StartsWith("hammerhit", StringComparison.OrdinalIgnoreCase) ||
                anim.StartsWith("hammerhit", StringComparison.OrdinalIgnoreCase);
            bool isChisel =
                code.StartsWith("chiselhit", StringComparison.OrdinalIgnoreCase) ||
                anim.StartsWith("chiselhit", StringComparison.OrdinalIgnoreCase);
            bool isHoe =
                code.StartsWith("hoe", StringComparison.OrdinalIgnoreCase) ||
                anim.StartsWith("hoe", StringComparison.OrdinalIgnoreCase);
            bool isScytheHit =
                code.Equals("scythe", StringComparison.OrdinalIgnoreCase) ||
                anim.Equals("scythe", StringComparison.OrdinalIgnoreCase) ||
                code.StartsWith("scythe-", StringComparison.OrdinalIgnoreCase) ||
                anim.StartsWith("scythe-", StringComparison.OrdinalIgnoreCase);
            if (!isHammer && !isChisel && !isHoe && !isScytheHit) return true;

            float baseSpeed = animationMeta.AnimationSpeed;
            if (baseSpeed <= 0f) return true;

            if (isScytheHit)
            {
                // scythe / scythe-fp / scythe-ifp: 26 frames at 30 fps * AnimationSpeed 0.5.
                // Match the visual swing to the paced 1.22 attack cycle (2s vanilla).
                float scytheMs = Math.Clamp(ClientConfig.Scythe.IntervalMilliseconds, HandworkLimits.ScytheMinMs, HandworkLimits.IntervalMaxMs);
                float scytheScale = ScythePacing.ScaleFor(scytheMs);
                if (Math.Abs(scytheScale - 1f) > 0.001f)
                {
                    var scytheClone = animationMeta.Clone();
                    scytheClone.AnimationSpeed = baseSpeed * scytheScale;
                    animationMeta = scytheClone;
                }
                return true;
            }

            if (isHoe)
            {
                // hoe / hoe-fp / hoe-ifp: 40-frame looping swing at 30 fps * AnimationSpeed.
                // Vanilla till hold lasts 1s; match the visual swing speed to that duration.
                float hoeMs = Math.Clamp(ClientConfig.Hoe.IntervalMilliseconds, HandworkLimits.IntervalMinMs, HandworkLimits.IntervalMaxMs);
                float hoeScale = HoePacing.VanillaDurationMs / hoeMs;
                if (Math.Abs(hoeScale - 1f) > 0.001f)
                {
                    var hoeClone = animationMeta.Clone();
                    hoeClone.AnimationSpeed = baseSpeed * hoeScale;
                    animationMeta = hoeClone;
                }
                return true;
            }

            var capi = ClientApi;
            BlockSelection? sel = capi?.World?.Player?.CurrentBlockSelection;
            if (sel?.Position == null) return true;
            BlockEntity? be = capi!.World.BlockAccessor.GetBlockEntity(sel.Position);
            if (isHammer && be is not BlockEntityAnvil) return true;
            if (isChisel && be is not BlockEntityChisel) return true;

            if (isHammer)
            {
                float interval = Math.Clamp(ClientConfig.Smithing.ManualIntervalMilliseconds, HandworkLimits.IntervalMinMs, HandworkLimits.IntervalMaxMs) / 1000f;
                // smithingwide/hammerhit have 30 frames played at 30 fps * AnimationSpeed:
                // duration = 1 / speed. Setting speed = 1 / interval matches the configured delay.
                float baseDuration = 1f / baseSpeed;
                if (interval < baseDuration - 0.001f)
                {
                    var clone = animationMeta.Clone();
                    clone.AnimationSpeed = 1f / interval;
                    animationMeta = clone;
                }
                return true;
            }

            // chiselhit / chiselhit-fp: 13-frame looping swing played at 30 fps * AnimationSpeed.
            // Only speed it up when the configured reach interval is faster than the vanilla
            // 250 ms repeat delay; cycle duration then matches the configured interval.
            float intervalMs = Math.Clamp(ClientConfig.Chiseling.IntervalMilliseconds, HandworkLimits.IntervalMinMs, HandworkLimits.IntervalMaxMs);
            if (intervalMs >= 250f) return true;
            const float chiselFrames = 13f;
            const float frameRate = 30f;
            float chiselDuration = chiselFrames / frameRate / baseSpeed;
            float wanted = intervalMs / 1000f;
            if (wanted < chiselDuration - 0.0005f)
            {
                var clone = animationMeta.Clone();
                clone.AnimationSpeed = (chiselFrames / frameRate) / wanted;
                animationMeta = clone;
            }
        }
        catch
        {
            // Never let a cosmetic animation issue break gameplay.
        }
        return true;
    }

    // ------------------------------------------------------------------
    // Auto hotkey client state machine
    // ------------------------------------------------------------------

    private void HandleAutoHotkey(ICoreClientAPI capi)
    {
        bool down = capi.Input.IsHotKeyPressed(AutoHotkeyCode);
        long now = Environment.TickCount64;

        if (!down)
        {
            if (_autoKeyWasDown)
            {
                CancelClientAnvilPlan();
                SendAutoStopIfActive();
                _autoStartSent = false;
                _autoWaitingRelease = false;
                _autoTargetPos = null;
                _autoTargetKind = AutoSurfaceKind.None;
            }
            _autoKeyWasDown = false;
            return;
        }

        if (!_autoKeyWasDown)
        {
            _autoKeyWasDown = true;
            _autoWaitingRelease = false;
            _autoStartSent = false;
            _activeAutoSessionId = 0;
            TryStartAuto(capi);
        }

        if (_autoWaitingRelease) return;

        if (_clientAnvilSolve != null)
        {
            HandleClientAnvilPlanning(capi, now);
            return;
        }

        if (_activeAutoSessionId > 0)
        {
            // Cancel if the player moved the crosshair away or changed the target block/state.
            var sel = capi.World?.Player?.CurrentBlockSelection;
            if (sel?.Position == null || _autoTargetPos == null ||
                !sel.Position.Equals(_autoTargetPos) ||
                DetectEligibleSurface(capi, out var _, out var _) != _autoTargetKind)
            {
                SendAutoStopIfActive();
                _autoWaitingRelease = true;
                _autoTargetPos = null;
                _autoTargetKind = AutoSurfaceKind.None;
                return;
            }

            if (now - _lastAutoHeartbeatMs >= 250)
            {
                _lastAutoHeartbeatMs = now;
                _clientChannel?.SendPacket(new AutoHeartbeatPacket { SessionId = _activeAutoSessionId });
            }
        }
        else if (_autoStartSent && now - _autoStartSentAtMs > 3000)
        {
            // No response from server (should not normally happen); let key release re-arm.
            _autoStartSent = false;
            _autoWaitingRelease = true;
        }
    }

    private void TryStartAuto(ICoreClientAPI capi)
    {
        var player = capi.World?.Player;
        if (player == null) return;

        AutoSurfaceKind kind = DetectEligibleSurface(capi, out var pos, out var beOut);
        if (kind == AutoSurfaceKind.None || pos == null) return;

        var cfg = ClientConfig;
        bool enabled = kind switch
        {
            AutoSurfaceKind.Knapping => cfg.Knapping.AutoEnabled,
            AutoSurfaceKind.ClayForming => cfg.ClayForming.AutoEnabled,
            AutoSurfaceKind.Smithing => cfg.Smithing.AutoEnabled,
            _ => false
        };
        if (!enabled) return; // feature effectively does not exist for the client

        _autoTargetPos = pos.Copy();
        _autoTargetKind = kind;
        _autoStartSent = false;
        _activeAutoSessionId = 0;

        if (kind == AutoSurfaceKind.Smithing)
        {
            if (beOut is not BlockEntityAnvil anvil || anvil.SelectedRecipe == null || anvil.WorkItemStack == null)
                return;
            var recipes = anvil.recipeVoxels;
            if (recipes == null) return;

            var snapshot = AnvilState.FromArray(anvil.Voxels);
            var target = (bool[,,])recipes.Clone();
            CancelClientAnvilPlan();
            _planRecipeId = anvil.SelectedRecipe.RecipeId;
            _planStartHash = snapshot.Hash();
            _planStartedAtMs = Environment.TickCount64;
            _planSolvingNoticeShown = false;
            var cts = new CancellationTokenSource();
            _clientAnvilCts = cts;
            var token = cts.Token;
            _clientAnvilSolve = Task.Run(() => AnvilSolver.Solve(snapshot, target, new AnvilSolverOptions
            {
                MacroBeamWidth = 16,
                TimeBudgetMs = 12000
            }, token), token);
            return;
        }

        _autoStartSent = true;
        _autoStartSentAtMs = Environment.TickCount64;
        _clientChannel?.SendPacket(new AutoStartPacket
        {
            X = pos.X,
            Y = pos.Y,
            Z = pos.Z,
            HotbarSlot = 0
        });
    }

    private void CancelClientAnvilPlan()
    {
        try { _clientAnvilCts?.Cancel(); } catch { }
        _clientAnvilCts = null;
        _clientAnvilSolve = null;
        _planRecipeId = 0;
        _planStartHash = 0;
        _planStartedAtMs = 0;
        _planSolvingNoticeShown = false;
    }

    private void HandleClientAnvilPlanning(ICoreClientAPI capi, long now)
    {
        var task = _clientAnvilSolve;
        if (task == null) return;

        var sel = capi.World?.Player?.CurrentBlockSelection;
        if (sel?.Position == null || _autoTargetPos == null ||
            !sel.Position.Equals(_autoTargetPos) ||
            _autoTargetKind != AutoSurfaceKind.Smithing ||
            DetectEligibleSurface(capi, out _, out _) != AutoSurfaceKind.Smithing)
        {
            CancelClientAnvilPlan();
            _autoWaitingRelease = true;
            _autoTargetPos = null;
            _autoTargetKind = AutoSurfaceKind.None;
            return;
        }

        if (!_planSolvingNoticeShown && now - _planStartedAtMs >= 300)
        {
            _planSolvingNoticeShown = true;
            try { capi.ShowChatMessage("Handwork: solving recipe..."); } catch { }
        }

        if (!task.IsCompleted) return;

        AnvilSolveResult? result = null;
        if (task.IsCanceled)
        {
            CancelClientAnvilPlan();
            _autoWaitingRelease = true;
            _autoTargetPos = null;
            _autoTargetKind = AutoSurfaceKind.None;
            return;
        }
        try
        {
            result = task.Result;
        }
        catch (Exception e)
        {
            capi.Logger.Warning("[Handwork] Client anvil solver failed: {0}", e.GetBaseException().Message);
        }

        int recipeId = _planRecipeId;
        ulong startHash = _planStartHash;
        var pos = _autoTargetPos!;
        CancelClientAnvilPlan();

        if (result == null || !result.Solved || result.Plan.Count == 0)
        {
            if (result != null && result.Info.MetalShort > 0)
            {
                int additional = Math.Max(1, (int)Math.Ceiling(result.Info.MetalShort / 42.0));
                int total = Math.Max(additional, (int)Math.Ceiling(result.Info.TargetCount / 42.0));
                try { capi.ShowChatMessage($"Handwork: needs {additional} more ingot{(additional == 1 ? "" : "s")} ({total} total)."); } catch { }
            }
            else
            {
                try { capi.ShowChatMessage("Handwork: could not find a forge plan."); } catch { }
            }
            _autoWaitingRelease = true;
            _autoTargetPos = null;
            _autoTargetKind = AutoSurfaceKind.None;
            return;
        }

        if (result.Plan.Count > AnvilPlanValidator.MaxAutoPlanSteps)
        {
            try { capi.ShowChatMessage("Handwork: could not find a forge plan."); } catch { }
            _autoWaitingRelease = true;
            _autoTargetPos = null;
            _autoTargetKind = AutoSurfaceKind.None;
            return;
        }

        var plan = new List<AnvilPlanStepPacket>(result.Plan.Count);
        foreach (var step in result.Plan)
        {
            plan.Add(new AnvilPlanStepPacket
            {
                Kind = (int)step.Kind,
                X = step.Voxel.X,
                Y = step.Voxel.Y,
                Z = step.Voxel.Z,
                Face = (int)step.Face
            });
        }

        _autoStartSent = true;
        _autoStartSentAtMs = now;
        _clientChannel?.SendPacket(new AutoStartPacket
        {
            X = pos.X,
            Y = pos.Y,
            Z = pos.Z,
            HotbarSlot = 0,
            RecipeId = recipeId,
            StartStateHash = startHash,
            HasAnvilPlan = true,
            AnvilPlan = plan
        });
    }

    private AutoSurfaceKind DetectEligibleSurface(ICoreClientAPI capi, out BlockPos? pos, out BlockEntity? beOut)
    {
        pos = null;
        beOut = null;
        var sel = capi.World?.Player?.CurrentBlockSelection;
        if (sel?.Position == null) return AutoSurfaceKind.None;
        var player = capi.World.Player;
        if (player == null) return AutoSurfaceKind.None;

        var be = capi.World.BlockAccessor.GetBlockEntity(sel.Position);
        var slot = player.InventoryManager?.ActiveHotbarSlot;
        var stack = slot?.Itemstack;
        if (be == null || stack == null) return AutoSurfaceKind.None;

        if (be is BlockEntityKnappingSurface ks)
        {
            if (ks.SelectedRecipe == null) return AutoSurfaceKind.None;
            bool knappable = stack.Collectible is ItemFlint || stack.Collectible.Attributes?.IsTrue("knappable") == true;
            if (!knappable) return AutoSurfaceKind.None;
            pos = sel.Position;
            beOut = be;
            return AutoSurfaceKind.Knapping;
        }

        if (be is BlockEntityClayForm cf)
        {
            if (cf.SelectedRecipe == null || !cf.CanWorkCurrent) return AutoSurfaceKind.None;
            if (stack.Collectible is not ItemClay clay) return AutoSurfaceKind.None;
            string? baseType = cf.BaseMaterial?.Collectible?.Variant?["type"];
            string? clayType = clay.Variant?["type"];
            if (baseType == null || clayType == null || !string.Equals(baseType, clayType, StringComparison.OrdinalIgnoreCase))
                return AutoSurfaceKind.None;
            pos = sel.Position;
            beOut = be;
            return AutoSurfaceKind.ClayForming;
        }

        if (be is BlockEntityAnvil anvil)
        {
            if (anvil.WorkItemStack == null || anvil.SelectedRecipe == null) return AutoSurfaceKind.None;
            if (!anvil.CanWorkCurrent) return AutoSurfaceKind.None;
            if (stack.Collectible is not ItemHammer) return AutoSurfaceKind.None;
            pos = sel.Position;
            beOut = be;
            return AutoSurfaceKind.Smithing;
        }

        return AutoSurfaceKind.None;
    }

    private void SendAutoStopIfActive()
    {
        if (_activeAutoSessionId > 0)
        {
            _clientChannel?.SendPacket(new AutoStopPacket { SessionId = _activeAutoSessionId });
            _activeAutoSessionId = 0;
            StopAutoFxAnimations(ClientApi?.World?.Player?.Entity as EntityPlayer);
        }
        _autoStartSent = false;
    }

    private void OnAutoFxPacket(AutoFxPacket p)
    {
        var capi = ClientApi;
        if (capi == null || p == null) return;
        try
        {
            var localPlayer = capi.World?.Player;
            var entity = capi.World?.GetEntityById(p.PlayerEntityId) as EntityPlayer;
            if (entity == null && localPlayer?.Entity?.EntityId == p.PlayerEntityId)
                entity = localPlayer.Entity as EntityPlayer;
            if (p.Stop)
            {
                StopAutoFxAnimations(entity);
                return;
            }
            bool isSelf = entity != null && ReferenceEquals(localPlayer?.Entity, entity);
            if (entity != null) PlayAutoFxAnimation(capi, entity, p, isSelf);
            // Vanilla knapping/clay BE sounds use dual-call with the acting player, so the
            // server call excludes the auto player (observers already hear the server sound).
            if (isSelf && p.Kind == 0) PlayAutoKnapSound(capi, p);
            else if (isSelf && p.Kind == 1) PlayAutoClaySound(capi, p);
            if (p.Kind == 2) PlayAutoAnvilSound(capi, p);
            SpawnAutoFxParticles(capi, p, isSelf);
        }
        catch { }
    }

    private void StopAutoFxAnimations(EntityPlayer? entity)
    {
        if (entity == null) return;
        string prefix = entity.EntityId + "|";
        var keys = new List<string>();
        foreach (var key in _autoFxAnims.Keys)
            if (key.StartsWith(prefix, StringComparison.Ordinal)) keys.Add(key);
        foreach (var key in keys)
        {
            StopAutoFxCode(entity, key[prefix.Length..]);
            _autoFxAnims.Remove(key);
            _autoFxExpiryMs.Remove(key);
        }
    }

    private static void StopAutoFxCode(EntityPlayer? entity, string code)
    {
        if (entity == null || string.IsNullOrEmpty(code)) return;
        string baseCode = code.EndsWith("-fp", StringComparison.OrdinalIgnoreCase) ? code[..^3] : code;
        try { entity.AnimManager?.StopAnimation(baseCode); } catch { }
    }

    private void CleanupExpiredAutoFx(ICoreClientAPI capi)
    {
        if (_autoFxAnims.Count == 0) return;
        long now = Environment.TickCount64;
        List<string>? expired = null;
        foreach (var kv in _autoFxExpiryMs)
        {
            if (kv.Value <= now)
                (expired ??= new List<string>()).Add(kv.Key);
        }
        if (expired == null) return;
        foreach (var key in expired)
        {
            try
            {
                int sep = key.IndexOf('|');
                if (sep > 0 && int.TryParse(key[..sep], out int entityId))
                {
                    var entity = capi.World?.GetEntityById(entityId) as EntityPlayer;
                    StopAutoFxCode(entity, key[(sep + 1)..]);
                }
            }
            catch { }
            _autoFxAnims.Remove(key);
            _autoFxExpiryMs.Remove(key);
        }
    }

    private void PlayAutoFxAnimation(ICoreClientAPI capi, EntityPlayer entity, AutoFxPacket p, bool isSelf)
    {
        bool selfFp = isSelf &&
                      capi.World?.Player?.CameraMode == EnumCameraMode.FirstPerson &&
                      !entity.selfNowShadowPass;
        string baseCode = p.Kind switch { 0 => "knap", 1 => "clayform", _ => "smithingwide" };
        string code = selfFp ? baseCode + "-fp" : baseCode;
        if (!entity.Properties.Client.AnimationsByMetaCode.TryGetValue(code, out var source)) return;

        float interval = p.Kind switch
        {
            0 => ClientConfig.Knapping.AutoIntervalMilliseconds,
            1 => ClientConfig.ClayForming.AutoIntervalMilliseconds,
            _ => ClientConfig.Smithing.AutoIntervalMilliseconds
        };
        float duration = Math.Clamp(interval / 1000f, 0.02f, 1f);
        float frames = p.Kind == 2 ? 30f : 12f;
        float speed = Math.Clamp(frames / (30f * duration), 0.5f, 12f);

        string key = entity.EntityId + "|" + code;
        if (!_autoFxAnims.TryGetValue(key, out var meta))
        {
            meta = source.Clone();
            _autoFxAnims[key] = meta;
        }
        meta.AnimationSpeed = speed;
        // Safety net: stop the cosmetic loop if a stop packet is lost (e.g. disconnect).
        _autoFxExpiryMs[key] = Environment.TickCount64 + Math.Max(2000L, (long)Math.Ceiling(interval * 2.0) + 500);

        var mgr = entity.AnimManager;
        if (mgr == null) return;
        bool prev = _inAutoFx;
        _inAutoFx = true;
        try
        {
            mgr.ResetAnimation(meta.Animation ?? code);
            mgr.StartAnimation(meta);
        }
        finally
        {
            _inAutoFx = prev;
        }
    }

    private static void PlayAutoKnapSound(ICoreClientAPI capi, AutoFxPacket p)
    {
        try
        {
            double bx = p.X + (p.VoxelX + 0.5) / 16.0;
            double bz = p.Z + (p.VoxelZ + 0.5) / 16.0;
            int variant = capi.World.Rand.Next(2) > 0 ? 1 : 2;
            capi.World.PlaySoundAt(new AssetLocation("sounds/player/knap" + variant),
                bx, p.Y + 0.1, bz, null, true, 12f, 1f);
        }
        catch { }
    }

    private static void PlayAutoClaySound(ICoreClientAPI capi, AutoFxPacket p)
    {
        try
        {
            capi.World.PlaySoundAt(new AssetLocation("sounds/player/clayform.ogg"),
                p.X + 0.5, p.Y + 0.5, p.Z + 0.5, null, true, 8f, 1f);
        }
        catch { }
    }

    private static void PlayAutoAnvilSound(ICoreClientAPI capi, AutoFxPacket p)
    {
        try
        {
            float pitch = 0.9f + (float)capi.World.Rand.NextDouble() * 0.2f;
            capi.World.PlaySoundAt(new AssetLocation("sounds/effect/anvilhit"),
                p.X + 0.5, p.Y + 0.65, p.Z + 0.5, null, pitch, 16f, 0.35f);
        }
        catch { }
    }

    private static void SpawnAutoFxParticles(ICoreClientAPI capi, AutoFxPacket p, bool isSelf)
    {
        if (capi.World == null) return;
        var pos = new BlockPos(p.X, p.Y, p.Z);
        double bx = p.X + (p.VoxelX + 0.5) / 16.0;
        double by = p.Y + (p.VoxelY + 0.5) / 16.0;
        double bz = p.Z + (p.VoxelZ + 0.5) / 16.0;

        if (p.Kind == 0)
        {
            int color = ColorUtil.ToRgba(255, 170, 155, 135);
            if (capi.World.BlockAccessor.GetBlockEntity(pos) is BlockEntityKnappingSurface ks && ks.BaseMaterial != null)
            {
                try { color = ks.BaseMaterial.Collectible.GetRandomColor(capi, ks.BaseMaterial); } catch { }
            }
            SpawnParticleBurst(capi, new Vec3d(bx, p.Y + 0.08, bz), color, 5, 0.10f, 0.08f, EnumParticleModel.Cube);
        }
        else if (p.Kind == 1)
        {
            int color = ColorUtil.ToRgba(255, 155, 105, 80);
            SpawnParticleBurst(capi, new Vec3d(bx, by + 0.04, bz), color, 3, 0.07f, 0.05f, EnumParticleModel.Cube);
        }
        else if (p.Kind == 2)
        {
            // Other clients already receive vanilla anvil sparks from server-side OnUseOver.
            if (!isSelf) return;
            if (p.Material == 2)
                SpawnParticleBurst(capi, new Vec3d(bx, by, bz), ColorUtil.ToRgba(255, 130, 105, 85), 4, 0.08f, 0.05f, EnumParticleModel.Cube);
            else if (p.Material == 1 && p.Hot)
                SpawnParticleBurst(capi, new Vec3d(bx, by, bz), ColorUtil.ToRgba(255, 255, 196, 72), 5, 0.06f, 0.04f, EnumParticleModel.Quad);
        }
    }

    private static void SpawnParticleBurst(ICoreClientAPI capi, Vec3d center, int color, int quantity,
        float spread, float scale, EnumParticleModel model)
    {
        try
        {
            var minPos = new Vec3d(center.X - spread, center.Y, center.Z - spread);
            var maxPos = new Vec3d(center.X + spread, center.Y + 0.02, center.Z + spread);
            capi.World.SpawnParticles(quantity, color, minPos, maxPos,
                new Vec3f(-0.6f, 0.25f, -0.6f), new Vec3f(0.6f, 1.6f, 0.6f),
                0.35f, 1f, scale, model, null);
        }
        catch { }
    }

    private void OnAutoResultPacket(AutoResultPacket packet)
    {
        long now = Environment.TickCount64;
        if (packet.Status == AutoResultStatus.Started)
        {
            CancelClientAnvilPlan();
            _activeAutoSessionId = packet.SessionId;
            _autoStartSent = false;
            _lastAutoHeartbeatMs = now;
            // Release happened before the server confirmed the session: stop it immediately.
            if (ClientApi?.Input.IsHotKeyPressed(AutoHotkeyCode) != true)
            {
                SendAutoStopIfActive();
                _autoWaitingRelease = true;
                _autoTargetPos = null;
                _autoTargetKind = AutoSurfaceKind.None;
            }
            return;
        }

        // Finished, Stopped, Rejected: do not restart until the hotkey is released.
        if (packet.SessionId == _activeAutoSessionId || _autoStartSent || packet.Status == AutoResultStatus.Rejected)
        {
            CancelClientAnvilPlan();
            _activeAutoSessionId = 0;
            _autoStartSent = false;
            _autoWaitingRelease = true;
            _autoTargetPos = null;
            _autoTargetKind = AutoSurfaceKind.None;
            StopAutoFxAnimations(ClientApi?.World?.Player?.Entity as EntityPlayer);
        }
    }
}
