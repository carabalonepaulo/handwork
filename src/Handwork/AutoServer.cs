using System.Reflection;
using Handwork.Solver;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace Handwork;

public partial class HandworkModSystem
{
    private sealed class AutoPlan
    {
        public AutoKind Kind;
        public List<KnappingStep>? Knapping;
        public List<ClayStep>? Clay;
        public List<AnvilStep>? Anvil;
        public string? ErrorMessage;
        public int RecipeId;
    }

    private enum AutoKind { Knapping, ClayForming, Smithing }

    private sealed class AutoSession
    {
        public int Id;
        public string PlayerUid = "";
        public IServerPlayer Player = null!;
        public BlockPos Pos = null!;
        public AutoKind Kind;
        public int RecipeId;
        public long LastHeartbeatMs;
        public double NextStepMs;
        public int StepIndex;
        public Task<AutoPlan>? PlanningTask;
        public AutoPlan? Plan;
        public CancellationTokenSource Cts = new();
        public bool Ready;
        public long LastFxMs;
        public bool[]? ExpectedKnap; // 256
        public bool[,,]? ExpectedClay; // 16x16x16
        public AnvilState? ExpectedAnvil;
    }

    private readonly Dictionary<string, AutoSession> _sessions = new();
    private int _nextSessionId = 1;

    private static readonly MethodInfo? KnapOnUseOver = typeof(BlockEntityKnappingSurface).GetMethod(
        "OnUseOver", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null,
        new[] { typeof(IPlayer), typeof(Vec3i), typeof(BlockFacing), typeof(bool) }, null);

    private static readonly MethodInfo? AnvilOnUseOver = typeof(BlockEntityAnvil).GetMethod(
        "OnUseOver", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null,
        new[] { typeof(IPlayer), typeof(Vec3i), typeof(BlockSelection) }, null);

    private void OnServerAutoTick(float dt)
    {
        if (ServerApi == null || _sessions.Count == 0) return;
        long now = Environment.TickCount64;
        string[] keys = _sessions.Keys.ToArray();
        foreach (string uid in keys)
        {
            if (!_sessions.TryGetValue(uid, out var s)) continue;
            try
            {
                if (!IsPlayerOnline(s.Player) || now - s.LastHeartbeatMs > 1500)
                {
                    StopSession(uid, AutoResultStatus.Stopped, sendResult: true);
                    continue;
                }

                if (s.PlanningTask != null)
                {
                    if (!s.PlanningTask.IsCompleted) continue;
                    AutoPlan? plan;
                    try { plan = s.PlanningTask.Result; }
                    catch (Exception e)
                    {
                        Api?.Logger.Warning("[Handwork] Auto plan failed for {0}: {1}", s.Player.PlayerName, e.Message);
                        StopSession(uid, AutoResultStatus.Stopped, sendResult: true);
                        continue;
                    }
                    s.PlanningTask = null;
                    if (plan == null)
                    {
                        StopSession(uid, AutoResultStatus.Stopped, sendResult: true);
                        continue;
                    }
                    if (!string.IsNullOrEmpty(plan.ErrorMessage))
                    {
                        SendLocalMessage(s.Player, plan.ErrorMessage!);
                        StopSession(uid, AutoResultStatus.Stopped, sendResult: true);
                        continue;
                    }
                    s.Plan = plan;
                    s.Ready = true;
                    s.NextStepMs = now; // first step immediately on press
                }

                if (!s.Ready || s.Plan == null) continue;

                // Run due steps in order (the schedule accumulates fractional ms), capped per
                // tick so tiny intervals or lag cannot burst unboundedly.
                double intervalMs = GetAutoIntervalMs(s.Kind);
                for (int k = 0; k < 8; k++)
                {
                    if (!_sessions.TryGetValue(uid, out var cur) || !ReferenceEquals(cur, s)) break;
                    if (!s.Ready || s.Plan == null) break;
                    if (now < s.NextStepMs) break;
                    ExecuteAutoStep(s);
                    s.NextStepMs += intervalMs;
                }
                if (_sessions.TryGetValue(uid, out var cur2) && ReferenceEquals(cur2, s) && s.Ready && now >= s.NextStepMs)
                    s.NextStepMs = now + intervalMs;
            }
            catch (Exception e)
            {
                Api?.Logger.Warning("[Handwork] Auto session error for {0}: {1}", s.Player?.PlayerName, e.Message);
                StopSession(uid, AutoResultStatus.Stopped, sendResult: true);
            }
        }
    }

    private static bool IsPlayerOnline(IServerPlayer player)
    {
        var sapi = ServerApi;
        if (sapi == null || player == null) return false;
        foreach (var p in sapi.World.AllOnlinePlayers)
            if (ReferenceEquals(p, player)) return true;
        return false;
    }

    private static double GetAutoIntervalMs(AutoKind kind) => Math.Clamp(
        (double)(kind switch
        {
            AutoKind.Knapping => ServerConfig.Knapping.AutoIntervalMilliseconds,
            AutoKind.ClayForming => ServerConfig.ClayForming.AutoIntervalMilliseconds,
            AutoKind.Smithing => ServerConfig.Smithing.AutoIntervalMilliseconds,
            _ => 25f
        }),
        (double)HandworkLimits.IntervalMinMs,
        (double)HandworkLimits.IntervalMaxMs);

    private void ExecuteAutoStep(AutoSession s)
    {
        if (!IsPlayerOnline(s.Player)) { StopSession(s.PlayerUid, AutoResultStatus.Stopped, true); return; }
        if (!InReachAndAllowed(s.Player, s.Pos)) { StopSession(s.PlayerUid, AutoResultStatus.Stopped, true); return; }
        var be = ServerApi!.World.BlockAccessor.GetBlockEntity(s.Pos);

        switch (s.Kind)
        {
            case AutoKind.Knapping: ExecuteKnappingStep(s, be); break;
            case AutoKind.ClayForming: ExecuteClayStep(s, be); break;
            case AutoKind.Smithing: ExecuteAnvilStep(s, be); break;
        }
    }

    private void ExecuteKnappingStep(AutoSession s, BlockEntity? be)
    {
        if (s.Plan?.Knapping == null) { StopSession(s.PlayerUid, AutoResultStatus.Stopped, true); return; }
        if (s.StepIndex >= s.Plan.Knapping.Count)
        {
            FinishOrStop(s, AutoResultStatus.Finished);
            return;
        }
        if (be is not BlockEntityKnappingSurface ks || ks.SelectedRecipe == null || ks.SelectedRecipe.RecipeId != s.RecipeId)
        {
            FinishOrStop(s, AutoResultStatus.Finished);
            return;
        }
        if (!ExpectedKnapMatches(s, ks))
        {
            StopSession(s.PlayerUid, AutoResultStatus.Stopped, true);
            return;
        }
        if (KnapOnUseOver == null)
        {
            StopSession(s.PlayerUid, AutoResultStatus.Stopped, true);
            return;
        }

        var step = s.Plan.Knapping[s.StepIndex++];
        ManualServerPatches.BeginAutoStep();
        try
        {
            KnapOnUseOver.Invoke(ks, new object[]
            {
                s.Player,
                new Vec3i(step.Voxel.X, 0, step.Voxel.Z),
                BlockFacing.UP,
                true
            });
        }
        catch (Exception e)
        {
            Api?.Logger.Warning("[Handwork] Knapping auto step failed: {0}", e.InnerException?.Message ?? e.Message);
            StopSession(s.PlayerUid, AutoResultStatus.Stopped, true);
            return;
        }
        finally
        {
            ManualServerPatches.EndAutoStep();
        }

        SendAutoFx(s, 0, step.Voxel.X, 0, step.Voxel.Z, 0, false);

        var again = ServerApi!.World.BlockAccessor.GetBlockEntity(s.Pos);
        if (again is not BlockEntityKnappingSurface ks2 || ks2.SelectedRecipe == null)
        {
            FinishOrStop(s, AutoResultStatus.Finished);
            return;
        }
        // Update expected from actual state for the next step.
        var actual = CopyKnap(ks2.Voxels);
        s.ExpectedKnap = actual;
        if (s.StepIndex >= s.Plan.Knapping.Count)
            FinishOrStop(s, AutoResultStatus.Finished);
    }

    private void ExecuteClayStep(AutoSession s, BlockEntity? be)
    {
        if (s.Plan?.Clay == null) { StopSession(s.PlayerUid, AutoResultStatus.Stopped, true); return; }
        if (s.StepIndex >= s.Plan.Clay.Count)
        {
            FinishOrStop(s, AutoResultStatus.Finished);
            return;
        }
        if (be is not BlockEntityClayForm cf || cf.SelectedRecipe == null || cf.SelectedRecipe.RecipeId != s.RecipeId)
        {
            FinishOrStop(s, AutoResultStatus.Finished);
            return;
        }
        if (!ExpectedClayMatches(s, cf))
        {
            StopSession(s.PlayerUid, AutoResultStatus.Stopped, true);
            return;
        }

        var step = s.Plan.Clay[s.StepIndex++];
        ItemSlot slot = s.Player.InventoryManager.ActiveHotbarSlot;
        if (slot?.Itemstack == null || slot.Itemstack.Collectible is not ItemClay clay)
        {
            StopSession(s.PlayerUid, AutoResultStatus.Stopped, true);
            return;
        }
        string? baseType = cf.BaseMaterial?.Collectible?.Variant?["type"];
        string? clayType = clay.Variant?["type"];
        if (baseType == null || clayType == null || !string.Equals(baseType, clayType, StringComparison.OrdinalIgnoreCase))
        {
            StopSession(s.PlayerUid, AutoResultStatus.Stopped, true);
            return;
        }

        if (!step.Remove)
        {
            // Mirror ItemClay.OnHeldInteractStop clay consumption.
            if (cf.AvailableVoxels <= 0)
            {
                // Keep the last clay piece in hand so OnUseOver still has an active clay stack
                // (vanilla empties the slot on TakeOut of the last item and OnUseOver then returns).
                if (slot.StackSize <= 1)
                {
                    SendLocalMessage(s.Player, "Handwork: out of clay.");
                    StopSession(s.PlayerUid, AutoResultStatus.Stopped, true);
                    return;
                }
                slot.TakeOut(1);
                slot.MarkDirty();
                cf.AvailableVoxels += 25;
            }
        }

        var attrs = slot.Itemstack!.Attributes;
        bool hadToolMode = attrs.HasAttribute("toolMode");
        int oldToolMode = attrs.GetInt("toolMode");
        ManualServerPatches.BeginAutoStep();
        try
        {
            attrs.SetInt("toolMode", 0); // auto always uses 1x1 exact edits
            cf.OnUseOver(s.Player, new Vec3i(step.Voxel.X, step.Voxel.Y, step.Voxel.Z), BlockFacing.UP, step.Remove);
        }
        finally
        {
            ManualServerPatches.EndAutoStep();
            if (hadToolMode) attrs.SetInt("toolMode", oldToolMode);
            else attrs.RemoveAttribute("toolMode");
        }

        SendAutoFx(s, 1, step.Voxel.X, step.Voxel.Y, step.Voxel.Z, 0, false);

        var again = ServerApi!.World.BlockAccessor.GetBlockEntity(s.Pos) as BlockEntityClayForm;
        if (again == null || again.SelectedRecipe == null)
        {
            FinishOrStop(s, AutoResultStatus.Finished);
            return;
        }
        s.ExpectedClay = CopyClay(again.Voxels);
        if (s.StepIndex >= s.Plan.Clay.Count)
            FinishOrStop(s, AutoResultStatus.Finished);
    }

    private void ExecuteAnvilStep(AutoSession s, BlockEntity? be)
    {
        if (s.Plan?.Anvil == null) { StopSession(s.PlayerUid, AutoResultStatus.Stopped, true); return; }
        if (s.StepIndex >= s.Plan.Anvil.Count)
        {
            FinishOrStop(s, AutoResultStatus.Finished);
            return;
        }
        if (be is not BlockEntityAnvil anvil || anvil.WorkItemStack == null ||
            anvil.SelectedRecipe == null || anvil.SelectedRecipe.RecipeId != s.RecipeId)
        {
            FinishOrStop(s, AutoResultStatus.Finished);
            return;
        }
        if (!anvil.CanWorkCurrent)
        {
            SendLocalMessage(s.Player, "Handwork: the metal is too cold. Reheat it and try again.");
            StopSession(s.PlayerUid, AutoResultStatus.Stopped, true);
            return;
        }
        if (!ExpectedAnvilMatches(s, anvil))
        {
            StopSession(s.PlayerUid, AutoResultStatus.Stopped, true);
            return;
        }
        if (AnvilOnUseOver == null)
        {
            StopSession(s.PlayerUid, AutoResultStatus.Stopped, true);
            return;
        }

        ItemSlot slot = s.Player.InventoryManager.ActiveHotbarSlot;
        if (slot?.Itemstack == null || slot.Itemstack.Collectible is not ItemHammer)
        {
            SendLocalMessage(s.Player, "Handwork: the hammer is missing or broke.");
            StopSession(s.PlayerUid, AutoResultStatus.Stopped, true);
            return;
        }

        var step = s.Plan.Anvil[s.StepIndex++];
        if (step.Kind == AnvilActionKind.AddIngot)
        {
            if (!TryConsumeHotbarIngot(s.Player, anvil, out string ingestMessage))
            {
                SendLocalMessage(s.Player, ingestMessage);
                StopSession(s.PlayerUid, AutoResultStatus.Stopped, true);
                return;
            }
            var afterAdd = ServerApi!.World.BlockAccessor.GetBlockEntity(s.Pos) as BlockEntityAnvil;
            if (afterAdd == null || afterAdd.WorkItemStack == null || afterAdd.SelectedRecipe == null)
            {
                FinishOrStop(s, AutoResultStatus.Finished);
                return;
            }
            s.ExpectedAnvil = AnvilState.FromArray(afterAdd.Voxels);
            if (s.StepIndex >= s.Plan.Anvil.Count)
                FinishOrStop(s, AutoResultStatus.Finished);
            return;
        }

        int mode = step.Kind switch
        {
            AnvilActionKind.Hit => 0,
            AnvilActionKind.Split => 5,
            AnvilActionKind.Upset => ModeForFace(s.Player, step.Face),
            _ => 0
        };
        if (mode < 0)
        {
            StopSession(s.PlayerUid, AutoResultStatus.Stopped, true);
            return;
        }

        byte voxelMat = anvil.Voxels[step.Voxel.X, step.Voxel.Y, step.Voxel.Z];
        float metalTemp = anvil.WorkItemStack.Collectible.GetTemperature(ServerApi!.World, anvil.WorkItemStack);
        var attrs = slot.Itemstack!.Attributes;
        bool hadToolMode = attrs.HasAttribute("toolMode");
        int oldToolMode = attrs.GetInt("toolMode");
        ManualServerPatches.BeginAutoStep();
        try
        {
            attrs.SetInt("toolMode", mode);
            AnvilOnUseOver.Invoke(anvil, new object[]
            {
                s.Player,
                new Vec3i(step.Voxel.X, step.Voxel.Y, step.Voxel.Z),
                new BlockSelection { Position = s.Pos }
            });
        }
        catch (Exception e)
        {
            Api?.Logger.Warning("[Handwork] Anvil auto step failed: {0}", e.InnerException?.Message ?? e.Message);
            StopSession(s.PlayerUid, AutoResultStatus.Stopped, true);
            return;
        }
        finally
        {
            ManualServerPatches.EndAutoStep();
            if (slot.Itemstack != null)
            {
                var a = slot.Itemstack.Attributes;
                if (hadToolMode) a.SetInt("toolMode", oldToolMode);
                else a.RemoveAttribute("toolMode");
            }
        }

        SendAutoFx(s, 2, step.Voxel.X, step.Voxel.Y, step.Voxel.Z, voxelMat, metalTemp > 800f);

        var again = ServerApi!.World.BlockAccessor.GetBlockEntity(s.Pos) as BlockEntityAnvil;
        if (again == null || again.WorkItemStack == null || again.SelectedRecipe == null)
        {
            FinishOrStop(s, AutoResultStatus.Finished);
            return;
        }
        s.ExpectedAnvil = AnvilState.FromArray(again.Voxels);
        if (s.StepIndex >= s.Plan.Anvil.Count)
            FinishOrStop(s, AutoResultStatus.Finished);
    }

    private bool TryConsumeHotbarIngot(IServerPlayer player, BlockEntityAnvil anvil, out string message)
    {
        message = "Handwork: add a hot matching ingot to your hotbar and press auto again.";
        try
        {
            var workStack = anvil.WorkItemStack;
            if (workStack == null) return false;
            if (workStack.Collectible is not ItemWorkItem wi || wi.isBlisterSteel) return false;
            string? workMetal = workStack.Collectible.Variant?["metal"];
            if (string.IsNullOrEmpty(workMetal)) return false;

            var hotbar = player.InventoryManager?.GetOwnInventory(GlobalConstants.hotBarInvClassName);
            if (hotbar == null) return false;

            ItemSlot? chosen = null;
            bool coldMatching = false;
            for (int i = 0; i < hotbar.Count; i++)
            {
                var slot = hotbar[i];
                if (slot?.Itemstack?.Collectible is not ItemIngot ingot) continue;
                string? ingotMetal = ingot.Variant?["metal"];
                if (!string.Equals(ingotMetal, workMetal, StringComparison.OrdinalIgnoreCase)) continue;
                if (ingot.GetRequiredAnvilTier(slot.Itemstack) > anvil.OwnMetalTier) continue;
                if (!ingot.CanWork(slot.Itemstack))
                {
                    coldMatching = true;
                    continue;
                }
                chosen = slot;
                break;
            }

            if (chosen == null)
            {
                if (coldMatching)
                    message = "Handwork: the matching ingot is too cold. Reheat it or add a hot ingot and press auto again.";
                else
                    message = $"Handwork: add a hot {workMetal} ingot to your hotbar and press auto again.";
                return false;
            }

            var ingotStack = chosen.Itemstack!;
            var placed = ((IAnvilWorkable)ingotStack.Collectible).TryPlaceOn(ingotStack, anvil);
            if (placed == null)
            {
                message = $"Handwork: add a hot {workMetal} ingot to your hotbar and press auto again.";
                return false;
            }

            chosen.TakeOut(1);
            chosen.MarkDirty();
            anvil.CheckIfFinished(player);
            ServerApi!.World.BlockAccessor.MarkBlockDirty(anvil.Pos);
            ServerApi!.World.BlockAccessor.MarkBlockEntityDirty(anvil.Pos);
            anvil.MarkDirty();
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static int ModeForFace(IPlayer player, Direction wanted)
    {
        float yaw = GameMath.Mod(player.Entity.Pos.Yaw, 2 * GameMath.PI);
        for (int i = 1; i <= 4; i++)
        {
            BlockFacing baseFace = i switch
            {
                1 => BlockFacing.NORTH,
                2 => BlockFacing.EAST,
                3 => BlockFacing.SOUTH,
                _ => BlockFacing.WEST
            };
            BlockFacing mapped = baseFace.FaceWhenRotatedBy(0, yaw - GameMath.PI, 0);
            var wantFacing = wanted switch
            {
                Direction.North => BlockFacing.NORTH,
                Direction.East => BlockFacing.EAST,
                Direction.South => BlockFacing.SOUTH,
                _ => BlockFacing.WEST
            };
            if (mapped == wantFacing) return i;
        }
        return -1;
    }

    private static bool ExpectedKnapMatches(AutoSession s, BlockEntityKnappingSurface ks)
    {
        if (s.ExpectedKnap == null || s.ExpectedKnap.Length != 256) return false;
        var v = ks.Voxels;
        for (int x = 0; x < 16; x++)
        for (int z = 0; z < 16; z++)
            if (s.ExpectedKnap[x * 16 + z] != v[x, z]) return false;
        return true;
    }

    private static bool[] CopyKnap(bool[,] v)
    {
        var r = new bool[256];
        for (int x = 0; x < 16; x++)
        for (int z = 0; z < 16; z++)
            r[x * 16 + z] = v[x, z];
        return r;
    }

    private static bool ExpectedClayMatches(AutoSession s, BlockEntityClayForm cf)
    {
        if (s.ExpectedClay == null) return false;
        for (int x = 0; x < 16; x++)
        for (int y = 0; y < 16; y++)
        for (int z = 0; z < 16; z++)
            if (s.ExpectedClay[x, y, z] != cf.Voxels[x, y, z]) return false;
        return true;
    }

    private static bool[,,] CopyClay(bool[,,] v)
    {
        var r = new bool[16, 16, 16];
        for (int x = 0; x < 16; x++)
        for (int y = 0; y < 16; y++)
        for (int z = 0; z < 16; z++)
            r[x, y, z] = v[x, y, z];
        return r;
    }

    private static bool ExpectedAnvilMatches(AutoSession s, BlockEntityAnvil anvil)
    {
        if (s.ExpectedAnvil == null) return false;
        var actual = AnvilState.FromArray(anvil.Voxels);
        return s.ExpectedAnvil.ContentEquals(actual);
    }

    private void FinishOrStop(AutoSession s, byte status)
    {
        StopSession(s.PlayerUid, status, sendResult: true);
    }

    private bool InReachAndAllowed(IServerPlayer player, BlockPos pos)
    {
        var sapi = ServerApi;
        if (sapi == null || player?.Entity == null) return false;
        try
        {
            if (!sapi.World.Claims.TryAccess(player, pos, EnumBlockAccessFlags.Use)) return false;
            double max = (player.WorldData?.PickingRange ?? 5.5) + 2.0;
            var e = player.Entity;
            double dx = e.Pos.X - (pos.X + 0.5);
            double dy = (e.Pos.Y + e.LocalEyePos.Y) - (pos.Y + 0.5);
            double dz = e.Pos.Z - (pos.Z + 0.5);
            return dx * dx + dy * dy + dz * dz <= max * max;
        }
        catch
        {
            return false;
        }
    }

    private void OnAutoStartPacket(IServerPlayer player, AutoStartPacket packet)
    {
        if (ServerApi == null || player == null) return;
        string uid = player.PlayerUID ?? "";
        if (_sessions.ContainsKey(uid))
        {
            SendAutoResult(player, 0, AutoResultStatus.Rejected);
            return;
        }
        if (packet == null) return;

        var pos = new BlockPos(packet.X, packet.Y, packet.Z);
        if (!InReachAndAllowed(player, pos))
        {
            SendAutoResult(player, 0, AutoResultStatus.Rejected);
            return;
        }

        var be = ServerApi.World.BlockAccessor.GetBlockEntity(pos);
        ItemSlot? slot = player.InventoryManager?.ActiveHotbarSlot;
        var stack = slot?.Itemstack;
        if (be == null || stack == null)
        {
            SendAutoResult(player, 0, AutoResultStatus.Rejected);
            return;
        }

        if (be is BlockEntityAnvil anvil)
        {
            StartAnvilAutoFromClientPlan(player, uid, pos, anvil, stack, packet);
            return;
        }

        AutoKind kind;
        int recipeId;
        bool autoEnabled;
        object snapshot;

        if (be is BlockEntityKnappingSurface ks)
        {
            if (ks.SelectedRecipe == null) { SendAutoResult(player, 0, AutoResultStatus.Rejected); return; }
            bool knappable = stack.Collectible is ItemFlint || stack.Collectible.Attributes?.IsTrue("knappable") == true;
            if (!knappable) { SendAutoResult(player, 0, AutoResultStatus.Rejected); return; }
            kind = AutoKind.Knapping;
            autoEnabled = ServerConfig.Knapping.AutoEnabled;
            recipeId = ks.SelectedRecipe.RecipeId;
            var cur = new bool[16, 16];
            for (int x = 0; x < 16; x++)
            for (int z = 0; z < 16; z++)
                cur[x, z] = ks.Voxels[x, z];
            var target = new bool[16, 16];
            for (int x = 0; x < 16; x++)
            for (int z = 0; z < 16; z++)
                target[x, z] = ks.SelectedRecipe.Voxels[x, 0, z];
            snapshot = new KnapPlanInput(cur, target);
        }
        else if (be is BlockEntityClayForm cf)
        {
            if (cf.SelectedRecipe == null || !cf.CanWorkCurrent) { SendAutoResult(player, 0, AutoResultStatus.Rejected); return; }
            if (stack.Collectible is not ItemClay clay) { SendAutoResult(player, 0, AutoResultStatus.Rejected); return; }
            string? baseType = cf.BaseMaterial?.Collectible?.Variant?["type"];
            string? clayType = clay.Variant?["type"];
            if (baseType == null || clayType == null || !string.Equals(baseType, clayType, StringComparison.OrdinalIgnoreCase))
            {
                SendAutoResult(player, 0, AutoResultStatus.Rejected);
                return;
            }
            kind = AutoKind.ClayForming;
            autoEnabled = ServerConfig.ClayForming.AutoEnabled;
            recipeId = cf.SelectedRecipe.RecipeId;
            var cur = CopyClay(cf.Voxels);
            var target = CopyClay(cf.SelectedRecipe.Voxels);
            snapshot = new ClayPlanInput(cur, target);
        }
        else
        {
            SendAutoResult(player, 0, AutoResultStatus.Rejected);
            return;
        }

        if (!autoEnabled)
        {
            SendAutoResult(player, 0, AutoResultStatus.Rejected);
            return;
        }

        long now = Environment.TickCount64;
        var s = new AutoSession
        {
            Id = _nextSessionId++,
            PlayerUid = uid,
            Player = player,
            Pos = pos,
            Kind = kind,
            RecipeId = recipeId,
            LastHeartbeatMs = now,
            NextStepMs = now
        };

        switch (snapshot)
        {
            case KnapPlanInput k:
                s.ExpectedKnap = CopyKnap(k.Current);
                s.PlanningTask = Task.Run(() =>
                {
                    var steps = KnappingSolver.Solve(k.Current, k.Target);
                    return new AutoPlan { Kind = AutoKind.Knapping, Knapping = steps, RecipeId = recipeId };
                });
                break;
            case ClayPlanInput c:
                s.ExpectedClay = CopyClay(c.Current);
                s.PlanningTask = Task.Run(() =>
                {
                    var steps = ClaySolver.Solve(c.Current, c.Target);
                    return new AutoPlan { Kind = AutoKind.ClayForming, Clay = steps, RecipeId = recipeId };
                });
                break;
        }

        _sessions[uid] = s;
        SendAutoResult(player, s.Id, AutoResultStatus.Started);
    }

    private void StartAnvilAutoFromClientPlan(IServerPlayer player, string uid, BlockPos pos, BlockEntityAnvil anvil, ItemStack stack, AutoStartPacket packet)
    {
        if (anvil.WorkItemStack == null || anvil.SelectedRecipe == null || !anvil.CanWorkCurrent)
        {
            SendAutoResult(player, 0, AutoResultStatus.Rejected);
            return;
        }
        if (stack.Collectible is not ItemHammer)
        {
            SendAutoResult(player, 0, AutoResultStatus.Rejected);
            return;
        }
        if (!ServerConfig.Smithing.AutoEnabled)
        {
            SendAutoResult(player, 0, AutoResultStatus.Rejected);
            return;
        }

        int recipeId = anvil.SelectedRecipe.RecipeId;
        if (!packet.HasAnvilPlan || packet.AnvilPlan == null || packet.AnvilPlan.Count == 0 ||
            packet.AnvilPlan.Count > AnvilPlanValidator.MaxAutoPlanSteps ||
            packet.RecipeId != recipeId)
        {
            SendAutoResult(player, 0, AutoResultStatus.Rejected);
            return;
        }

        var currentState = AnvilState.FromArray(anvil.Voxels);
        if (packet.StartStateHash != currentState.Hash())
        {
            SendAutoResult(player, 0, AutoResultStatus.Rejected);
            return;
        }

        var target = anvil.recipeVoxels;
        if (target == null)
        {
            SendAutoResult(player, 0, AutoResultStatus.Rejected);
            return;
        }

        var steps = new List<AnvilStep>(packet.AnvilPlan.Count);
        foreach (var dto in packet.AnvilPlan)
        {
            if (dto == null) { SendAutoResult(player, 0, AutoResultStatus.Rejected); return; }
            if (dto.Kind != (int)AnvilActionKind.Hit &&
                dto.Kind != (int)AnvilActionKind.Upset &&
                dto.Kind != (int)AnvilActionKind.Split &&
                dto.Kind != (int)AnvilActionKind.AddIngot)
            {
                SendAutoResult(player, 0, AutoResultStatus.Rejected);
                return;
            }
            if (dto.X < 0 || dto.X >= AnvilState.SizeX ||
                dto.Y < 0 || dto.Y >= AnvilState.SizeY ||
                dto.Z < 0 || dto.Z >= AnvilState.SizeZ ||
                dto.Face < 0 || dto.Face > 3)
            {
                SendAutoResult(player, 0, AutoResultStatus.Rejected);
                return;
            }
            steps.Add(new AnvilStep((AnvilActionKind)dto.Kind, new Cell3(dto.X, dto.Y, dto.Z), (Direction)dto.Face));
        }

        if (!AnvilPlanValidator.Validate(currentState, target, steps, out var error))
        {
            Api?.Logger.Debug("[Handwork] Rejected client anvil plan: " + (error ?? "invalid"));
            SendAutoResult(player, 0, AutoResultStatus.Rejected);
            return;
        }

        long now = Environment.TickCount64;
        var s = new AutoSession
        {
            Id = _nextSessionId++,
            PlayerUid = uid,
            Player = player,
            Pos = pos,
            Kind = AutoKind.Smithing,
            RecipeId = recipeId,
            LastHeartbeatMs = now,
            NextStepMs = now,
            Ready = true,
            Plan = new AutoPlan { Kind = AutoKind.Smithing, Anvil = steps, RecipeId = recipeId },
            ExpectedAnvil = currentState.Clone()
        };
        _sessions[uid] = s;
        SendAutoResult(player, s.Id, AutoResultStatus.Started);
    }

    private sealed record KnapPlanInput(bool[,] Current, bool[,] Target);
    private sealed record ClayPlanInput(bool[,,] Current, bool[,,] Target);


    private void OnAutoStopPacket(IServerPlayer player, AutoStopPacket packet)
    {
        if (player == null) return;
        StopSession(player.PlayerUID ?? "", AutoResultStatus.Stopped, sendResult: true);
    }

    private void OnAutoHeartbeatPacket(IServerPlayer player, AutoHeartbeatPacket packet)
    {
        if (player == null) return;
        string uid = player.PlayerUID ?? "";
        if (_sessions.TryGetValue(uid, out var s) && s.Id == packet.SessionId)
            s.LastHeartbeatMs = Environment.TickCount64;
    }

    private void StopSessionForPlayer(string? uid)
    {
        if (uid == null) return;
        StopSession(uid, AutoResultStatus.Stopped, sendResult: false);
    }

    private void StopAllSessions()
    {
        foreach (string uid in _sessions.Keys.ToArray())
            StopSession(uid, AutoResultStatus.Stopped, sendResult: false);
    }

    private void StopSession(string uid, byte status, bool sendResult)
    {
        if (!_sessions.TryGetValue(uid, out var s)) return;
        _sessions.Remove(uid);
        try { s.Cts.Cancel(); } catch { }
        BroadcastAutoFxStop(s);
        if (sendResult) SendAutoResult(s.Player, s.Id, status);
    }

    private void BroadcastAutoFxStop(AutoSession s)
    {
        if (ServerApi == null || _serverChannel == null) return;
        var fx = new AutoFxPacket
        {
            Kind = s.Kind switch
            {
                AutoKind.Knapping => 0,
                AutoKind.ClayForming => 1,
                _ => 2
            },
            PlayerEntityId = s.Player?.Entity?.EntityId ?? 0,
            X = s.Pos.X,
            Y = s.Pos.Y,
            Z = s.Pos.Z,
            Stop = true
        };
        foreach (var p in ServerApi.World.AllOnlinePlayers)
        {
            if (p is IServerPlayer sp)
                _serverChannel.SendPacket(fx, sp);
        }
    }

    private void SendAutoResult(IServerPlayer player, int sessionId, byte status)
    {
        _serverChannel?.SendPacket(new AutoResultPacket { SessionId = sessionId, Status = status }, player);
    }

    private void SendLocalMessage(IServerPlayer player, string message)
    {
        try { player.SendMessage(0, message, EnumChatType.Notification); }
        catch (Exception e) { Api?.Logger.Warning("[Handwork] Could not send message: {0}", e.Message); }
    }

    private void SendAutoFx(AutoSession s, int kind, int vx, int vy, int vz, int material, bool hot)
    {
        if (ServerApi == null || _serverChannel == null) return;
        long now = Environment.TickCount64;
        if (s.LastFxMs != 0 && now - s.LastFxMs < 40) return;
        s.LastFxMs = now;
        var fx = new AutoFxPacket
        {
            Kind = kind,
            PlayerEntityId = s.Player.Entity?.EntityId ?? 0,
            X = s.Pos.X,
            Y = s.Pos.Y,
            Z = s.Pos.Z,
            VoxelX = vx,
            VoxelY = vy,
            VoxelZ = vz,
            Material = material,
            Hot = hot
        };
        foreach (var p in ServerApi.World.AllOnlinePlayers)
        {
            if (p is IServerPlayer sp)
                _serverChannel.SendPacket(fx, sp);
        }
    }
}
