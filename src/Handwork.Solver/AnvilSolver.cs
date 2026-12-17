using System.Diagnostics;

namespace Handwork.Solver;

public enum AnvilActionKind
{
    Hit = 0,
    Upset = 1,
    Split = 5,
    AddIngot = 6
}

public readonly record struct AnvilStep(AnvilActionKind Kind, Cell3 Voxel, Direction Face = Direction.North)
{
    public static AnvilStep Hit(Cell3 v) => new(AnvilActionKind.Hit, v, Direction.North);
    public static AnvilStep Upset(Cell3 v, Direction face) => new(AnvilActionKind.Upset, v, face);
    public static AnvilStep Split(Cell3 v) => new(AnvilActionKind.Split, v, Direction.North);
    public static AnvilStep AddIngot() => new(AnvilActionKind.AddIngot, default, Direction.North);
}

public sealed class AnvilSolverOptions
{
    public int MaxSteps { get; init; } = 800;
    public int BeamWidth { get; init; } = 64;
    public int MacroBeamWidth { get; init; } = 16;
    public int MaxBeamDepth { get; init; } = 400;
    public int TimeBudgetMs { get; init; } = 1500;
    public int MaxTransferBfsNodes { get; init; } = 2500;
    public int MaxMacroRounds { get; init; } = 1200;
    public bool BeamFirst { get; init; } = false;
    public bool EnableBeamFallback { get; init; } = true;
    public bool EnableAddIngot { get; init; } = true;
    public int MaxIngotAdds { get; init; } = 8;
    public int MaxSourceTries { get; init; } = 24;
    public Action<string>? Trace { get; init; }
}

public sealed class AnvilPlanInfo
{
    public int MissingAfter { get; init; }
    public int ExtraAfter { get; init; }
    public int MetalShort { get; init; }
    public int MetalLost { get; init; }
    public int MetalCount { get; init; }
    public int TargetCount { get; init; }
    public int Steps { get; init; }
    public int Rounds { get; init; }
    public bool Finishes => MissingAfter == 0 && ExtraAfter == 0;
    public bool NeedsIngot => MetalShort > 0;
}

public sealed class AnvilSolveResult
{
    public List<AnvilStep> Plan { get; init; } = new();
    public AnvilPlanInfo Info { get; init; } = new();
    public bool Solved => Info.Finishes;
}

public static class AnvilSolver
{
    private static readonly Direction[] Horizontals = Directions.Horizontals;

    public static AnvilPlanInfo Analyze(AnvilState state, bool[,,] target)
    {
        int missing = AnvilRules.CountMissing(state, target);
        int extra = AnvilRules.CountExtra(state, target);
        int metal = state.CountMetal();
        int targetCount = AnvilRules.CountTarget(target);
        return new AnvilPlanInfo
        {
            MissingAfter = missing,
            ExtraAfter = extra,
            MetalShort = Math.Max(0, targetCount - metal),
            MetalCount = metal,
            TargetCount = targetCount
        };
    }

    public static AnvilSolveResult Solve(AnvilState current, bool[,,] target, AnvilSolverOptions? options = null, CancellationToken ct = default)
    {
        options ??= new AnvilSolverOptions();
        int targetCount = AnvilRules.CountTarget(target);
        int startMetal = current.CountMetal();
        int metalShort = Math.Max(0, targetCount - startMetal);

        if (metalShort > 0 && !options.EnableAddIngot)
        {
            return new AnvilSolveResult
            {
                Plan = new List<AnvilStep>(),
                Info = new AnvilPlanInfo
                {
                    MissingAfter = AnvilRules.CountMissing(current, target),
                    ExtraAfter = AnvilRules.CountExtra(current, target),
                    MetalShort = metalShort,
                    MetalCount = startMetal,
                    TargetCount = targetCount
                }
            };
        }

        var sw = Stopwatch.StartNew();

        // Phase A: clear all slag (Split on slag never costs metal).
        var state = current.Clone();
        var plan = new List<AnvilStep>();
        ClearSlag(state, plan);

        if (options.BeamFirst && plan.Count == 0)
        {
            var direct = BeamSolve(state, target, targetCount, options, Math.Min(options.TimeBudgetMs, 5000), ct);
            if (direct != null)
            {
                foreach (var step in direct)
                {
                    AnvilRules.Apply(state, step);
                    plan.Add(step);
                }
                return new AnvilSolveResult
                {
                    Plan = plan,
                    Info = new AnvilPlanInfo
                    {
                        MissingAfter = AnvilRules.CountMissing(state, target),
                        ExtraAfter = AnvilRules.CountExtra(state, target),
                        MetalShort = 0,
                        MetalLost = Math.Max(0, startMetal - state.CountMetal()),
                        MetalCount = state.CountMetal(),
                        TargetCount = targetCount,
                        Steps = plan.Count
                    }
                };
            }
        }

        // Phase B: deterministic macro solver (single-voxel upset transfers, trims, nudges).
        bool solved = MacroSolve(state, target, targetCount, plan, options, sw, ct);

        if (!solved && options.EnableBeamFallback && !ct.IsCancellationRequested && sw.ElapsedMilliseconds < options.TimeBudgetMs)
        {
            // Phase C: macro beam search fallback from the current state.
            var remainBudgetMs = Math.Max(50, options.TimeBudgetMs - (int)sw.ElapsedMilliseconds);
            var beamPlan = MacroBeamSolve(state, target, targetCount, options, remainBudgetMs, ct);
            if (beamPlan == null && sw.ElapsedMilliseconds < options.TimeBudgetMs)
            {
                remainBudgetMs = Math.Max(50, options.TimeBudgetMs - (int)sw.ElapsedMilliseconds);
                beamPlan = BeamSolve(state, target, targetCount, options, Math.Min(remainBudgetMs, 500), ct);
            }
            if (beamPlan != null)
            {
                foreach (var step in beamPlan)
                {
                    AnvilRules.Apply(state, step);
                    plan.Add(step);
                }
                solved = true;
            }
        }

        return new AnvilSolveResult
        {
            Plan = plan,
            Info = new AnvilPlanInfo
            {
                MissingAfter = AnvilRules.CountMissing(state, target),
                ExtraAfter = AnvilRules.CountExtra(state, target),
                MetalShort = 0,
                MetalLost = Math.Max(0, startMetal - state.CountMetal()),
                MetalCount = state.CountMetal(),
                TargetCount = targetCount,
                Steps = plan.Count
            }
        };
    }

    private static void ClearSlag(AnvilState state, List<AnvilStep> plan)
    {
        // Split slag: 3x3 slag clearing + center. Repeat until no slag remains.
        int guard = 0;
        while (state.CountSlag() > 0 && guard++ < 200)
        {
            bool found = false;
            for (int x = 0; x < 16 && !found; x++)
            for (int y = 0; y < 6 && !found; y++)
            for (int z = 0; z < 16 && !found; z++)
            {
                if (state.Get(x, y, z) == AnvilState.Slag)
                {
                    var step = AnvilStep.Split(new Cell3(x, y, z));
                    AnvilRules.Apply(state, step);
                    plan.Add(step);
                    found = true;
                }
            }
            if (!found) break;
        }
    }

    private static bool MacroSolve(AnvilState state, bool[,,] target, int targetCount, List<AnvilStep> plan,
        AnvilSolverOptions opt, Stopwatch sw, CancellationToken ct)
    {
        var backup = state.Clone();
        int planStart = plan.Count;
        if (TryLayeredGreedy(state, target, targetCount, plan, opt, sw, ct))
        {
            opt.Trace?.Invoke("macro: layered greedy solved");
            return true;
        }
        opt.Trace?.Invoke("macro: layered greedy failed, falling back to legacy");

        CopyState(backup, state);
        if (plan.Count > planStart)
            plan.RemoveRange(planStart, plan.Count - planStart);
        return MacroSolveLegacy(state, target, targetCount, plan, opt, sw, ct);
    }

    private static bool HasTargetAtLayer(bool[,,] target, int layer)
    {
        for (int x = 0; x < AnvilState.SizeX; x++)
        for (int z = 0; z < AnvilState.SizeZ; z++)
            if (target[x, layer, z]) return true;
        return false;
    }

    private static int LayerOrderDistance(Cell3 p)
    {
        // Center of the vanilla ingot footprint is (7, *, 7). Fill bottom layers
        // from the footprint outwards so each ring can be reached by dropping/sliding.
        int dx = p.X - 7;
        int dz = p.Z - 7;
        return dx * dx + dz * dz;
    }

    /// <summary>
    /// Bottom-up constructive solver: complete layer y=0, then y=1, ... Higher-layer metal
    /// (including fresh ingots stacked in the footprint) is treated as movable raw material,
    /// not as fixed target voxels. Footprint target cells are only protected once their layer
    /// is being built. Adds an ingot (one per step) whenever holes remain and no existing
    /// metal can be routed to them.
    /// </summary>
    private static bool TryLayeredGreedy(AnvilState state, bool[,,] target, int targetCount,
        List<AnvilStep> plan, AnvilSolverOptions opt, Stopwatch sw, CancellationToken ct)
    {
        for (int layer = 0; layer < AnvilState.SizeY; layer++)
        {
            if (!HasTargetAtLayer(target, layer)) continue;

            var holes = new List<Cell3>();
            while (true)
            {
                if (ct.IsCancellationRequested) return false;
                if (sw.ElapsedMilliseconds > Math.Min(opt.TimeBudgetMs, 1200)) return false;

                holes.Clear();
                for (int x = 0; x < AnvilState.SizeX; x++)
                for (int z = 0; z < AnvilState.SizeZ; z++)
                {
                    if (target[x, layer, z] && state.Get(x, layer, z) != AnvilState.Metal)
                        holes.Add(new Cell3(x, layer, z));
                }
                if (holes.Count == 0) break;

                holes.Sort((a, b) =>
                {
                    int c = LayerOrderDistance(a).CompareTo(LayerOrderDistance(b));
                    if (c != 0) return c;
                    c = a.X.CompareTo(b.X);
                    return c != 0 ? c : a.Z.CompareTo(b.Z);
                });

                bool filled = false;
                foreach (var hole in holes)
                {
                    if (ct.IsCancellationRequested) return false;
                    if (sw.ElapsedMilliseconds > Math.Min(opt.TimeBudgetMs, 1200)) return false;
                    // A voxel cannot be moved into a cell with no support below it
                    // (upset slides/climbs need metal below and drops only move down).
                    if (hole.Y > 0 && state.Get(hole.X, hole.Y - 1, hole.Z) != AnvilState.Metal)
                        continue;
                    if (TryRouteUnprotectedSourceToHole(state, target, hole, layer, opt, plan, ct))
                    {
                        filled = true;
                        break;
                    }
                }
                if (filled) continue;

                // Floating target voxels (no target below) cannot receive metal directly;
                // stage a temporary support from surplus metal and retry the layer.
                if (TryStageSupport(state, target, opt, plan, ct))
                    continue;

                // Sparse/isolated holes may only be reachable after placing a temporary
                // stepping-stone voxel next to them (e.g. arrowhead tips at the ground).
                if (TryStageRouteCell(state, target, layer, holes, opt, plan, ct))
                    continue;

                // Still stuck: add one ingot if the footprint has room.
                if (!TryAddIngotStep(state, targetCount, plan, opt))
                {
                    opt.Trace?.Invoke($"layered: stuck layer={layer} holes={holes.Count} metal={state.CountMetal()} steps={plan.Count} adds={plan.Count(s => s.Kind == AnvilActionKind.AddIngot)}");
                    return false;
                }
                opt.Trace?.Invoke($"layered: add ingot at layer={layer} holes={holes.Count} metal={state.CountMetal()} adds={plan.Count(s => s.Kind == AnvilActionKind.AddIngot)}");
            }
        }

        // Trim surplus metal once every target voxel is in place.
        while (!AnvilRules.MatchesRecipe(state, target))
        {
            if (ct.IsCancellationRequested) return false;
            if (sw.ElapsedMilliseconds > Math.Min(opt.TimeBudgetMs, 1200)) return false;
            if (AnvilRules.CountMissing(state, target) != 0) return false;
            if (!TrimOne(state, target, targetCount, plan)) return false;
            if (plan.Count >= opt.MaxSteps) return AnvilRules.MatchesRecipe(state, target);
        }
        return true;
    }

    private static bool TryAddIngotStep(AnvilState state, int targetCount, List<AnvilStep> plan, AnvilSolverOptions opt)
    {
        if (!opt.EnableAddIngot) return false;
        if (state.CountMetal() >= targetCount) return false;
        int addsUsed = 0;
        foreach (var st in plan) if (st.Kind == AnvilActionKind.AddIngot) addsUsed++;
        if (addsUsed >= opt.MaxIngotAdds) return false;

        var before = state.Clone();
        int added = AnvilRules.AddVoxelsFromIngot(state);
        if (added <= 0 || state.CountMetal() > targetCount + 84)
        {
            CopyState(before, state);
            return false;
        }
        plan.Add(AnvilStep.AddIngot());
        return true;
    }

    private static bool TryStageRouteCell(AnvilState state, bool[,,] target, int layer, List<Cell3> holes,
        AnvilSolverOptions opt, List<AnvilStep> plan, CancellationToken ct)
    {
        foreach (var hole in holes)
        {
            foreach (var dir in Horizontals)
            {
                var (dx, dz) = Directions.Delta(dir);
                int sx = hole.X + dx;
                int sz = hole.Z + dz;
                if (sx < 0 || sx >= AnvilState.SizeX || sz < 0 || sz >= AnvilState.SizeZ) continue;
                if (target[sx, hole.Y, sz]) continue; // another target hole, not a scaffold
                if (state.Get(sx, hole.Y, sz) != AnvilState.Empty) continue;
                var scaffold = new Cell3(sx, hole.Y, sz);
                if (TryRouteUnprotectedSourceToHole(state, target, scaffold, layer, opt, plan, ct))
                    return true;
            }
        }
        return false;
    }

    private static bool TryRouteUnprotectedSourceToHole(AnvilState state, bool[,,] target, Cell3 hole, int layer,
        AnvilSolverOptions opt, List<AnvilStep> plan, CancellationToken ct)
    {
        var candidates = new List<(Cell3 pos, int distance)>();
        for (int x = 0; x < AnvilState.SizeX; x++)
        for (int y = 0; y < AnvilState.SizeY; y++)
        for (int z = 0; z < AnvilState.SizeZ; z++)
        {
            if (state.Get(x, y, z) != AnvilState.Metal) continue;
            // Completed lower layers and target cells of the current layer are fixed.
            // Target metal in higher layers is raw material and may be spread first.
            if (target[x, y, z] && y <= layer) continue;
            // Only a voxel with empty space above it can be moved by an upset.
            if (y < AnvilState.SizeY - 1 && state.Get(x, y + 1, z) != AnvilState.Empty) continue;
            int d = Math.Abs(x - hole.X) + Math.Abs(y - hole.Y) + Math.Abs(z - hole.Z);
            candidates.Add((new Cell3(x, y, z), d));
        }
        if (candidates.Count == 0) return false;

        candidates.Sort((a, b) => a.distance.CompareTo(b.distance));
        var holeSet = new HashSet<Cell3> { hole };
        int tried = 0;
        foreach (var (source, _) in candidates)
        {
            if (ct.IsCancellationRequested) return false;
            if (++tried > Math.Max(1, opt.MaxSourceTries)) break;
            var route = RouteVoxel(state, source, holeSet, opt.MaxTransferBfsNodes, ct);
            if (route == null || route.Count == 0) continue;
            foreach (var step in route)
            {
                AnvilRules.Apply(state, step);
                plan.Add(step);
                if (plan.Count >= opt.MaxSteps) return false;
            }
            return true;
        }
        return false;
    }

    private static bool MacroSolveLegacy(AnvilState state, bool[,,] target, int targetCount, List<AnvilStep> plan,
        AnvilSolverOptions opt, Stopwatch sw, CancellationToken ct)
    {
        for (int round = 0; round < opt.MaxMacroRounds && plan.Count < opt.MaxSteps; round++)
        {
            if (ct.IsCancellationRequested) return false;
            if (sw.ElapsedMilliseconds > Math.Min(opt.TimeBudgetMs, 1200)) return false;

            int missing = AnvilRules.CountMissing(state, target);
            int extra = AnvilRules.CountExtra(state, target);
            if (missing == 0 && extra == 0) return true;

            if (missing == 0)
            {
                // Only extra material remains: trim excess metal off-target.
                if (!TrimOne(state, target, targetCount, plan)) return false;
                continue;
            }

            // Try to route an off-target metal voxel into a hole using single-voxel upsets.
            var route = FindBestTransfer(state, target, opt, ct);
            if (route != null && route.Count > 0)
            {
                foreach (var step in route)
                {
                    AnvilRules.Apply(state, step);
                    plan.Add(step);
                    if (plan.Count >= opt.MaxSteps) break;
                }
                continue;
            }

            // No direct route to a hole: try to stage metal on a support cell below a
            // floating hole (temporary scaffolding, trimmed only after all holes are filled).
            if (TryStageSupport(state, target, opt, plan, ct))
                continue;

            // Staged ingot addition: if the current metal cannot fill the remaining holes
            // directly, add one ingot whenever the footprint has room (one per step).
            if (opt.EnableAddIngot && state.CountMetal() < targetCount)
            {
                int addsUsed = 0;
                foreach (var st in plan) if (st.Kind == AnvilActionKind.AddIngot) addsUsed++;
                if (addsUsed < opt.MaxIngotAdds)
                {
                    var addedState = state.Clone();
                    int added = AnvilRules.AddVoxelsFromIngot(addedState);
                    if (added > 0 && addedState.CountMetal() <= targetCount + 84)
                    {
                        CopyState(addedState, state);
                        plan.Add(AnvilStep.AddIngot());
                        continue;
                    }
                }
            }

            // Do NOT trim metal while holes remain: surplus metal may be needed as temporary
            // scaffolding for floating target voxels (e.g. hoe second layer).
            // Try a single Nudge hit that lowers the heuristic cost.
            if (TryNudge(state, target, targetCount, plan))
                continue;

            return false;
        }
        return AnvilRules.MatchesRecipe(state, target);
    }

    private static bool TryStageSupport(AnvilState state, bool[,,] target, AnvilSolverOptions opt,
        List<AnvilStep> plan, CancellationToken ct)
    {
        // Collect empty support cells directly below missing target voxels at y > 0.
        var supports = new HashSet<Cell3>();
        for (int x = 0; x < 16; x++)
        for (int y = 1; y < 6; y++)
        for (int z = 0; z < 16; z++)
        {
            if (!target[x, y, z]) continue;
            if (state.Get(x, y, z) == AnvilState.Metal) continue;
            if (state.Get(x, y - 1, z) == AnvilState.Empty)
                supports.Add(new Cell3(x, y - 1, z));
        }
        if (supports.Count == 0) return false;

        // Stage from off-target metal sources, nearest to a support first.
        var sources = new List<Cell3>();
        for (int x = 0; x < 16; x++)
        for (int y = 0; y < 6; y++)
        for (int z = 0; z < 16; z++)
        {
            if (state.Get(x, y, z) == AnvilState.Metal && !target[x, y, z])
                sources.Add(new Cell3(x, y, z));
        }
        if (sources.Count == 0) return false;

        var supportList = supports.ToList();
        sources.Sort((a, b) => NearestDistance(a, supportList).CompareTo(NearestDistance(b, supportList)));

        foreach (var source in sources)
        {
            if (ct.IsCancellationRequested) return false;
            var route = RouteVoxel(state, source, supports, opt.MaxTransferBfsNodes, ct);
            if (route == null || route.Count == 0) continue;
            foreach (var step in route)
            {
                AnvilRules.Apply(state, step);
                plan.Add(step);
                if (plan.Count >= opt.MaxSteps) return false;
            }
            return true;
        }
        return false;
    }

    private static bool TrimOne(AnvilState state, bool[,,] target, int targetCount, List<AnvilStep> plan)
    {
        int metalCount = state.CountMetal();
        if (metalCount <= targetCount) return false;

        int bestScore = int.MaxValue;
        AnvilStep? bestStep = null;
        AnvilState? bestState = null;

        for (int x = 0; x < 16; x++)
        for (int y = 0; y < 6; y++)
        for (int z = 0; z < 16; z++)
        {
            if (state.Get(x, y, z) != AnvilState.Metal) continue;
            if (target[x, y, z]) continue; // never split target-required metal here

            var step = AnvilStep.Split(new Cell3(x, y, z));
            var sim = state.Clone();
            AnvilRules.Apply(sim, step);
            int score = Heuristic(sim, target, targetCount);
            if (score < bestScore)
            {
                bestScore = score;
                bestStep = step;
                bestState = sim;
            }
        }

        if (bestStep == null || bestState == null) return false;
        CopyState(bestState, state);
        plan.Add(bestStep.Value);
        return true;
    }

    private static bool TryNudge(AnvilState state, bool[,,] target, int targetCount, List<AnvilStep> plan)
    {
        int baseScore = Heuristic(state, target, targetCount);
        int bestScore = baseScore;
        AnvilStep? bestStep = null;
        AnvilState? bestState = null;

        for (int x = 0; x < 16; x++)
        for (int y = 1; y < 6; y++)
        for (int z = 0; z < 16; z++)
        {
            if (state.Get(x, y, z) != AnvilState.Metal) continue;
            var step = AnvilStep.Hit(new Cell3(x, y, z));
            var sim = state.Clone();
            AnvilRules.Apply(sim, step);
            if (sim.ContentEquals(state)) continue;
            int score = Heuristic(sim, target, targetCount);
            if (score < bestScore)
            {
                bestScore = score;
                bestStep = step;
                bestState = sim;
            }
        }

        if (bestStep == null || bestState == null) return false;
        CopyState(bestState, state);
        plan.Add(bestStep.Value);
        return true;
    }

    private static List<AnvilStep>? FindBestTransfer(AnvilState state, bool[,,] target, AnvilSolverOptions opt, CancellationToken ct)
    {
        var sources = new List<Cell3>();
        for (int x = 0; x < 16; x++)
        for (int y = 0; y < 6; y++)
        for (int z = 0; z < 16; z++)
        {
            if (state.Get(x, y, z) == AnvilState.Metal && !target[x, y, z])
                sources.Add(new Cell3(x, y, z));
        }
        if (sources.Count == 0) return null;

        var holes = new List<Cell3>();
        for (int x = 0; x < 16; x++)
        for (int y = 0; y < 6; y++)
        for (int z = 0; z < 16; z++)
        {
            if (target[x, y, z] && state.Get(x, y, z) != AnvilState.Metal)
                holes.Add(new Cell3(x, y, z));
        }
        if (holes.Count == 0) return null;

        // Try sources nearest to any hole first.
        sources.Sort((a, b) => NearestDistance(a, holes).CompareTo(NearestDistance(b, holes)));
        var holeSet = new HashSet<Cell3>(holes);

        foreach (var source in sources)
        {
            if (ct.IsCancellationRequested) return null;
            var route = RouteVoxel(state, source, holeSet, opt.MaxTransferBfsNodes, ct);
            if (route != null && route.Count > 0) return route;
        }
        return null;
    }

    private static int NearestDistance(Cell3 p, List<Cell3> cells)
    {
        int best = int.MaxValue;
        foreach (var c in cells)
        {
            int d = Math.Abs(c.X - p.X) + Math.Abs(c.Y - p.Y) + Math.Abs(c.Z - p.Z);
            if (d < best) best = d;
        }
        return best;
    }

    /// <summary>
    /// BFS of a single moving metal voxel (source removed from the static board) using only
    /// vanilla Upset transitions, until it reaches any hole (missing target cell).
    /// </summary>
    private static List<AnvilStep>? RouteVoxel(AnvilState state, Cell3 from, HashSet<Cell3> holes,
        int maxNodes, CancellationToken ct)
    {
        var board = state.Clone();
        board.Set(from, AnvilState.Empty);

        var prev = new Dictionary<Cell3, (Cell3 prev, Direction dir)>();
        var visited = new HashSet<Cell3> { from };
        var queue = new Queue<Cell3>();
        queue.Enqueue(from);
        int processed = 0;

        while (queue.Count > 0)
        {
            if (ct.IsCancellationRequested) return null;
            var cur = queue.Dequeue();
            if (++processed > maxNodes) return null;

            foreach (var dir in Horizontals)
            {
                if (!TrySimulateSingleMove(board, cur, dir, out var next)) continue;
                if (!visited.Add(next)) continue;

                prev[next] = (cur, dir);
                if (holes.Contains(next))
                {
                    return BuildRoute(from, next, prev);
                }
                queue.Enqueue(next);
            }
        }
        return null;
    }

    private static List<AnvilStep> BuildRoute(Cell3 from, Cell3 to, Dictionary<Cell3, (Cell3 prev, Direction dir)> prev)
    {
        var reversed = new List<AnvilStep>();
        var cur = to;
        while (cur != from)
        {
            var (p, dir) = prev[cur];
            reversed.Add(AnvilStep.Upset(p, dir));
            cur = p;
        }
        reversed.Reverse();
        return reversed;
    }

    /// <summary>
    /// Fast exact simulation of one Upset for a single moving metal voxel at 'at' on the static
    /// board (where 'at' is empty), matching AnvilRules.ApplyUpset without cloning the grid.
    /// </summary>
    private static bool TrySimulateSingleMove(AnvilState staticBoard, Cell3 at, Direction dir, out Cell3 next)
    {
        next = at;
        if (staticBoard.Get(at) != AnvilState.Empty) return false;
        if (at.Y < 5 && staticBoard.Get(at.X, at.Y + 1, at.Z) != AnvilState.Empty) return false;

        byte GetV(int x, int y, int z)
        {
            if (x == at.X && y == at.Y && z == at.Z) return AnvilState.Metal;
            return staticBoard.Get(x, y, z);
        }

        var (dx, dz) = Directions.Delta(dir);
        var (odx, odz) = Directions.Delta(Directions.Opposite(dir));

        int npx = at.X + dx;
        int npy = at.Y;
        int npz = at.Z + dz;
        if (!AnvilState.InBounds(npx, npy, npz)) return false;

        if (at.Y > 0)
        {
            if (GetV(npx, npy, npz) == AnvilState.Empty &&
                GetV(npx, npy - 1, npz) != AnvilState.Empty)
            {
                next = new Cell3(npx, npy, npz);
                return true;
            }

            int upY = npy + 1;
            if (at.X + odx < 0 || at.X + odx >= 16 || at.Z + odz < 0 || at.Z + odz >= 16)
                return false;

            if (upY < 6 &&
                GetV(npx, upY, npz) == AnvilState.Empty &&
                GetV(npx, upY - 1, npz) != AnvilState.Empty &&
                GetV(at.X + odx, at.Y, at.Z + odz) == AnvilState.Empty)
            {
                next = new Cell3(npx, upY, npz);
                return true;
            }

            var down = MoveSingleDown(staticBoard, at, dir, 1) ?? MoveSingleDown(staticBoard, at, dir, 2);
            if (down != null)
            {
                next = down.Value;
                return true;
            }
            return false;
        }

        // at.Y == 0: only the climb-over move exists
        int y1 = 1;
        if (at.X + odx < 0 || at.X + odx >= 16 || at.Z + odz < 0 || at.Z + odz >= 16)
            return false;

        if (y1 < 6 &&
            GetV(npx, y1, npz) == AnvilState.Empty &&
            GetV(npx, y1 - 1, npz) != AnvilState.Empty &&
            GetV(at.X + odx, at.Y, at.Z + odz) == AnvilState.Empty)
        {
            next = new Cell3(npx, y1, npz);
            return true;
        }
        return false;
    }

    private static Cell3? MoveSingleDown(AnvilState board, Cell3 at, Direction face, int maxDist)
    {
        for (int y = at.Y - 1; y >= 0; y--)
        {
            var spos = GetClosestBfsFast(board, new Cell3(at.X, y, at.Z), face, maxDist);
            if (spos == null) continue;

            var sp = spos.Value;
            for (int yy = 0; yy <= sp.Y; yy++)
            {
                if (board.Get(sp.X, yy, sp.Z) == AnvilState.Empty)
                    return new Cell3(sp.X, yy, sp.Z);
            }
            return null;
        }
        return null;
    }

    private static Cell3? GetClosestBfsFast(AnvilState board, Cell3 voxelPos, Direction? towardsFace, int maxDist)
    {
        // Same BFS as AnvilRules.GetClosestBfs; the moving voxel is above this search height and
        // does not participate (matches the game's state layout for MoveVoxelDownwards).
        var nodesToVisit = new Queue<Cell3>();
        var nodesVisited = new HashSet<Cell3>();
        nodesToVisit.Enqueue(voxelPos);

        while (nodesToVisit.Count > 0)
        {
            var node = nodesToVisit.Dequeue();
            foreach (var f in Horizontals)
            {
                var (fdx, fdz) = Directions.Delta(f);
                var nnode = new Cell3(node.X + fdx, node.Y, node.Z + fdz);
                if (nnode.X < 0 || nnode.X >= 16 || nnode.Y < 0 || nnode.Y >= 6 ||
                    nnode.Z < 0 || nnode.Z >= 16) continue;
                if (!nodesVisited.Add(nnode)) continue;

                double vx = nnode.X - voxelPos.X;
                double vz = nnode.Z - voxelPos.Z;
                double len = Math.Sqrt(vx * vx + vz * vz);
                if (len > maxDist) continue;
                vx /= len;
                vz /= len;

                bool inCone = true;
                if (towardsFace != null)
                {
                    var (tdx, tdz) = Directions.Delta(towardsFace.Value);
                    double dot = tdx * vx + tdz * vz;
                    if (dot > 1.0) dot = 1.0;
                    if (dot < -1.0) dot = -1.0;
                    inCone = Math.Abs(Math.Acos(dot)) < 25.0 * Math.PI / 180.0;
                }

                byte cell = board.Get(nnode);
                if (inCone && cell == AnvilState.Empty) return nnode;
                if (cell == AnvilState.Metal) nodesToVisit.Enqueue(nnode);
            }
        }
        return null;
    }

    private static int Heuristic(AnvilState state, bool[,,] target, int targetCount)
    {
        int missing = 0, extra = 0;
        var missingCells = new List<Cell3>();
        var metalCells = new List<Cell3>();
        for (int x = 0; x < 16; x++)
        for (int y = 0; y < 6; y++)
        for (int z = 0; z < 16; z++)
        {
            byte v = state.Get(x, y, z);
            if (target[x, y, z])
            {
                if (v != AnvilState.Metal) { missing++; missingCells.Add(new Cell3(x, y, z)); }
            }
            else if (v != AnvilState.Empty) extra++;
            if (v == AnvilState.Metal) metalCells.Add(new Cell3(x, y, z));
        }

        int metalShort = Math.Max(0, targetCount - metalCells.Count);
        int surplus = Math.Max(0, metalCells.Count - targetCount);
        int dist = 0;
        if (missingCells.Count > 0 && metalCells.Count > 0)
        {
            foreach (var h in missingCells)
            {
                int best = int.MaxValue;
                foreach (var m in metalCells)
                {
                    int d = Math.Abs(h.X - m.X) + Math.Abs(h.Y - m.Y) + Math.Abs(h.Z - m.Z);
                    if (d < best) best = d;
                }
                dist += best;
            }
        }

        return missing * 100 + extra * 12 + metalShort * 200 + surplus * 4 + dist * 3;
    }

    private static void CopyState(AnvilState from, AnvilState to)
    {
        var src = from.RawCellViewUnsafe();
        var dst = to.RawCellViewUnsafe();
        Array.Copy(src, dst, AnvilState.CellCount);
    }

    // ---------------------------------------------------------------------
    // Macro beam search fallback
    // ---------------------------------------------------------------------

    private sealed class MacroNode
    {
        public AnvilState State = null!;
        public List<AnvilStep> Steps = null!;
        public int Score;
    }

    private static List<AnvilStep>? MacroBeamSolve(AnvilState start, bool[,,] target, int targetCount,
        AnvilSolverOptions opt, int timeBudgetMs, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        int width = Math.Max(4, Math.Min(opt.MacroBeamWidth, 96));
        var beam = new List<MacroNode>
        {
            new() { State = start.Clone(), Steps = new List<AnvilStep>(), Score = Heuristic(start, target, targetCount) }
        };
        var visited = new HashSet<AnvilState>(StateComparer.Instance) { start };

        int maxDepth = Math.Min(opt.MaxBeamDepth, 150);

        for (int depth = 0; depth < maxDepth; depth++)
        {
            if (ct.IsCancellationRequested || sw.ElapsedMilliseconds > timeBudgetMs) return null;

            var nextDict = new Dictionary<AnvilState, MacroNode>(StateComparer.Instance);
            var stagedNodes = new List<MacroNode>();
            int stagedProbes = 0;

            foreach (var node in beam)
            {
                if (ct.IsCancellationRequested) return null;

                var state = node.State;
                int metalCount = state.CountMetal();

                var holes = new List<Cell3>();
                var holeSet = new HashSet<Cell3>();
                for (int x = 0; x < 16; x++)
                for (int y = 0; y < 6; y++)
                for (int z = 0; z < 16; z++)
                {
                    if (target[x, y, z] && state.Get(x, y, z) != AnvilState.Metal)
                    {
                        var h = new Cell3(x, y, z);
                        holes.Add(h);
                        holeSet.Add(h);
                    }
                }

                var offSources = new List<Cell3>();
                var onSources = new List<Cell3>();
                for (int x = 0; x < 16; x++)
                for (int y = 0; y < 6; y++)
                for (int z = 0; z < 16; z++)
                {
                    if (state.Get(x, y, z) != AnvilState.Metal) continue;
                    var p = new Cell3(x, y, z);
                    if (!target[x, y, z]) offSources.Add(p);
                    else onSources.Add(p);
                }

                if (holes.Count > 0)
                {
                    offSources.Sort((a, b) => NearestDistance(a, holes).CompareTo(NearestDistance(b, holes)));
                    int triedRoutes = 0;
                    foreach (var source in offSources)
                    {
                        if (triedRoutes >= 8) break;
                        var route = RouteVoxel(state, source, holeSet, Math.Min(opt.MaxTransferBfsNodes, 900), ct);
                        if (route == null || route.Count == 0) continue;
                        triedRoutes++;
                        AddMacroCandidate(nextDict, node, state, route, target, targetCount, visited, out var goal);
                        if (goal != null) return goal;
                    }

                    if (triedRoutes < 4)
                    {
                        onSources.Sort((a, b) => NearestDistance(a, holes).CompareTo(NearestDistance(b, holes)));
                        foreach (var source in onSources)
                        {
                            if (triedRoutes >= 6) break;
                            var route = RouteVoxel(state, source, holeSet, Math.Min(opt.MaxTransferBfsNodes, 900), ct);
                            if (route == null || route.Count == 0) continue;
                            triedRoutes++;
                            AddMacroCandidate(nextDict, node, state, route, target, targetCount, visited, out var goal);
                            if (goal != null) return goal;
                        }
                    }

                    // Floating holes (support below empty): stage support + fill hole as one macro action.
                    int floatingTried = 0;
                    foreach (var hole in holes)
                    {
                        if (floatingTried >= 4) break;
                        if (hole.Y == 0) continue;
                        var support = new Cell3(hole.X, hole.Y - 1, hole.Z);
                        if (state.Get(support) != AnvilState.Empty) continue;
                        floatingTried++;
                        var supportSet = new HashSet<Cell3> { support };
                        var offSorted1 = new List<Cell3>(offSources);
                        offSorted1.Sort((a, b) => NearestDistance(a, new List<Cell3> { support }).CompareTo(NearestDistance(b, new List<Cell3> { support })));
                        int s1Tried = 0;
                        foreach (var src1 in offSorted1)
                        {
                            if (s1Tried >= 3) break;
                            var route1 = RouteVoxel(state, src1, supportSet, Math.Min(opt.MaxTransferBfsNodes, 700), ct);
                            if (route1 == null || route1.Count == 0) continue;
                            s1Tried++;
                            var state1 = state.Clone();
                            foreach (var st in route1) AnvilRules.Apply(state1, st);

                            var holeOnly = new HashSet<Cell3> { hole };
                            var offSources2 = new List<Cell3>();
                            for (int x = 0; x < 16; x++)
                            for (int y = 0; y < 6; y++)
                            for (int z = 0; z < 16; z++)
                                if (state1.Get(x, y, z) == AnvilState.Metal && !target[x, y, z])
                                    offSources2.Add(new Cell3(x, y, z));
                            offSources2.Sort((a, b) => NearestDistance(a, new List<Cell3> { hole }).CompareTo(NearestDistance(b, new List<Cell3> { hole })));
                            int s2Tried = 0;
                            foreach (var src2 in offSources2)
                            {
                                if (s2Tried >= 3) break;
                                var route2 = RouteVoxel(state1, src2, holeOnly, Math.Min(opt.MaxTransferBfsNodes, 700), ct);
                                if (route2 == null || route2.Count == 0) continue;
                                s2Tried++;
                                var combined = new List<AnvilStep>(route1.Count + route2.Count);
                                combined.AddRange(route1);
                                combined.AddRange(route2);
                                var ns = state1.Clone();
                                foreach (var st in route2) AnvilRules.Apply(ns, st);
                                var steps = new List<AnvilStep>(node.Steps.Count + combined.Count);
                                steps.AddRange(node.Steps);
                                steps.AddRange(combined);
                                if (AnvilRules.MatchesRecipe(ns, target)) return steps;
                                if (!visited.Contains(ns) && !nextDict.ContainsKey(ns))
                                {
                                    int sc = Heuristic(ns, target, targetCount);
                                    nextDict[ns] = new MacroNode { State = ns, Steps = steps, Score = sc };
                                }
                            }
                        }
                    }

                    // Support staging for floating holes.
                    var supports = new HashSet<Cell3>();
                    for (int x = 0; x < 16; x++)
                    for (int y = 1; y < 6; y++)
                    for (int z = 0; z < 16; z++)
                    {
                        if (!target[x, y, z] || state.Get(x, y, z) == AnvilState.Metal) continue;
                        if (state.Get(x, y - 1, z) == AnvilState.Empty)
                            supports.Add(new Cell3(x, y - 1, z));
                    }
                    if (supports.Count > 0 && offSources.Count > 0)
                    {
                        var supportList = supports.ToList();
                        offSources.Sort((a, b) => NearestDistance(a, supportList).CompareTo(NearestDistance(b, supportList)));
                        int staged = 0;
                        foreach (var source in offSources)
                        {
                            if (staged >= 3) break;
                            var route = RouteVoxel(state, source, supports, Math.Min(opt.MaxTransferBfsNodes, 900), ct);
                            if (route == null || route.Count == 0) continue;
                            staged++;
                            AddMacroCandidate(nextDict, node, state, route, target, targetCount, visited, out var goal);
                            if (goal != null) return goal;
                        }
                    }
                }

                // Staged ingot addition: an ingot can be placed whenever the footprint has room.
                if (opt.EnableAddIngot && metalCount < targetCount + 84)
                {
                    int addsUsed = 0;
                    foreach (var st in node.Steps) if (st.Kind == AnvilActionKind.AddIngot) addsUsed++;
                    if (addsUsed < opt.MaxIngotAdds)
                    {
                        var ns = state.Clone();
                        int added = AnvilRules.AddVoxelsFromIngot(ns);
                        if (added > 0 && ns.CountMetal() <= targetCount + 84)
                        {
                            if (AddMacroState(nextDict, node, ns, new List<AnvilStep> { AnvilStep.AddIngot() },
                                    Heuristic(ns, target, targetCount), target, targetCount, visited, out var addGoal))
                            {
                                if (addGoal != null) return addGoal;
                                if (nextDict.TryGetValue(ns, out var stagedNode)) stagedNodes.Add(stagedNode);
                            }
                            if (added >= 40 && stagedProbes < 3 && !ct.IsCancellationRequested)
                            {
                                stagedProbes++;
                                var probePlan = new List<AnvilStep>(node.Steps.Count + 1);
                                probePlan.AddRange(node.Steps);
                                probePlan.Add(AnvilStep.AddIngot());
                                var probeState = ns.Clone();
                                var probeOpt = new AnvilSolverOptions
                                {
                                    MaxSteps = opt.MaxSteps,
                                    MacroBeamWidth = 1,
                                    MaxBeamDepth = 1,
                                    TimeBudgetMs = 400,
                                    MaxTransferBfsNodes = opt.MaxTransferBfsNodes,
                                    MaxMacroRounds = opt.MaxMacroRounds,
                                    EnableBeamFallback = false,
                                    EnableAddIngot = true,
                                    MaxIngotAdds = opt.MaxIngotAdds
                                };
                                if (MacroSolve(probeState, target, targetCount, probePlan, probeOpt, Stopwatch.StartNew(), ct))
                                    return probePlan;
                            }
                        }
                    }
                }

                // Split surplus metal candidates (best few by heuristic). Only trim once all
                // target holes are filled: surplus metal may be needed as temporary scaffolding.
                if (holes.Count == 0 && metalCount > targetCount && offSources.Count > 0)
                {
                    var splitCandidates = new List<(AnvilState state, List<AnvilStep> steps, int score)>();
                    foreach (var src in offSources)
                    {
                        var step = AnvilStep.Split(src);
                        var ns = state.Clone();
                        AnvilRules.Apply(ns, step);
                        int sc = Heuristic(ns, target, targetCount);
                        splitCandidates.Add((ns, new List<AnvilStep> { step }, sc));
                    }
                    splitCandidates.Sort((a, b) => a.score.CompareTo(b.score));
                    int added = 0;
                    foreach (var c in splitCandidates)
                    {
                        if (added >= 4) break;
                        if (AddMacroState(nextDict, node, c.state, c.steps, c.score, target, targetCount, visited, out var goal))
                        {
                            if (goal != null) return goal;
                            added++;
                        }
                    }
                }

                // Nudge single primitive moves (hits / upsets) as fallback candidates.
                var primitive = new List<(AnvilState state, AnvilStep step, int score)>();
                for (int x = 0; x < 16; x++)
                for (int y = 0; y < 6; y++)
                for (int z = 0; z < 16; z++)
                {
                    if (state.Get(x, y, z) != AnvilState.Metal) continue;
                    var p = new Cell3(x, y, z);
                    if (y > 0)
                    {
                        var step = AnvilStep.Hit(p);
                        var ns = state.Clone();
                        AnvilRules.Apply(ns, step);
                        if (!ns.ContentEquals(state))
                            primitive.Add((ns, step, Heuristic(ns, target, targetCount)));
                    }
                    if (y == 5 || state.Get(x, y + 1, z) == AnvilState.Empty)
                    {
                        foreach (var dir in Horizontals)
                        {
                            var step = AnvilStep.Upset(p, dir);
                            var ns = state.Clone();
                            AnvilRules.Apply(ns, step);
                            if (!ns.ContentEquals(state))
                                primitive.Add((ns, step, Heuristic(ns, target, targetCount)));
                        }
                    }
                }
                primitive.Sort((a, b) => a.score.CompareTo(b.score));
                int primAdded = 0;
                foreach (var c in primitive)
                {
                    if (primAdded >= 6) break;
                    if (AddMacroState(nextDict, node, c.state, new List<AnvilStep> { c.step }, c.score, target, targetCount, visited, out var goal))
                    {
                        if (goal != null) return goal;
                        primAdded++;
                    }
                }
            }

            if (nextDict.Count == 0) return null;

            var candidates = nextDict.Values.ToList();
            candidates.Sort((a, b) => a.Score.CompareTo(b.Score));
            int take = Math.Min(width, candidates.Count);
            beam = candidates.GetRange(0, take);
            if (stagedNodes.Count > 0)
            {
                stagedNodes.Sort((a, b) => a.Score.CompareTo(b.Score));
                int keepStaged = 0;
                foreach (var sn in stagedNodes)
                {
                    if (keepStaged >= 2) break;
                    if (beam.Contains(sn)) continue;
                    beam.Add(sn);
                    keepStaged++;
                }
            }
            foreach (var node in beam) visited.Add(node.State);

            if (opt.Trace != null && (depth < 30 || depth % 5 == 0))
            {
                var b0 = beam[0].State;
                int m0 = AnvilRules.CountMissing(b0, target);
                int e0 = AnvilRules.CountExtra(b0, target);
                opt.Trace($"macro-beam depth={depth + 1} next={nextDict.Count} beam={beam.Count} best={beam[0].Score} miss={m0} extra={e0} metal={b0.CountMetal()} steps={beam[0].Steps.Count} elapsed={sw.ElapsedMilliseconds}ms");
            }

            if (sw.ElapsedMilliseconds > timeBudgetMs) return null;
        }
        return null;
    }

    private static void AddMacroCandidate(Dictionary<AnvilState, MacroNode> dict, MacroNode parent,
        AnvilState baseState, List<AnvilStep> routeSteps, bool[,,] target, int targetCount,
        HashSet<AnvilState> visited, out List<AnvilStep>? goal)
    {
        goal = null;
        var ns = baseState.Clone();
        foreach (var step in routeSteps) AnvilRules.Apply(ns, step);
        var steps = new List<AnvilStep>(parent.Steps.Count + routeSteps.Count);
        steps.AddRange(parent.Steps);
        steps.AddRange(routeSteps);
        if (AnvilRules.MatchesRecipe(ns, target))
        {
            goal = steps;
            return;
        }
        if (visited.Contains(ns)) return;
        int score = Heuristic(ns, target, targetCount);
        if (!dict.ContainsKey(ns))
            dict[ns] = new MacroNode { State = ns, Steps = steps, Score = score };
        else if (score < dict[ns].Score)
            dict[ns] = new MacroNode { State = ns, Steps = steps, Score = score };
    }

    private static bool AddMacroState(Dictionary<AnvilState, MacroNode> dict, MacroNode parent,
        AnvilState candidateState, List<AnvilStep> candidateSteps, int score, bool[,,] target, int targetCount,
        HashSet<AnvilState> visited, out List<AnvilStep>? goal)
    {
        goal = null;
        if (AnvilRules.MatchesRecipe(candidateState, target))
        {
            goal = new List<AnvilStep>(parent.Steps.Count + candidateSteps.Count);
            goal.AddRange(parent.Steps);
            goal.AddRange(candidateSteps);
            return true;
        }
        if (visited.Contains(candidateState)) return false;
        if (dict.TryGetValue(candidateState, out var existing) && existing.Score <= score) return false;
        var steps = new List<AnvilStep>(parent.Steps.Count + candidateSteps.Count);
        steps.AddRange(parent.Steps);
        steps.AddRange(candidateSteps);
        dict[candidateState] = new MacroNode { State = candidateState, Steps = steps, Score = score };
        return true;
    }

    // ---------------------------------------------------------------------
    // Beam search fallback
    // ---------------------------------------------------------------------

    private sealed class BeamNode
    {
        public AnvilState State = null!;
        public List<AnvilStep> Steps = null!;
        public int Score;
    }

    private sealed class StateComparer : IEqualityComparer<AnvilState>
    {
        public static readonly StateComparer Instance = new();
        public bool Equals(AnvilState? x, AnvilState? y)
        {
            if (ReferenceEquals(x, y)) return true;
            if (x is null || y is null) return false;
            return x.ContentEquals(y);
        }
        public int GetHashCode(AnvilState obj) => (int)obj.Hash();
    }

    private static List<AnvilStep>? BeamSolve(AnvilState start, bool[,,] target, int targetCount,
        AnvilSolverOptions opt, int timeBudgetMs, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        var beam = new List<BeamNode>
        {
            new() { State = start.Clone(), Steps = new List<AnvilStep>(), Score = Heuristic(start, target, targetCount) }
        };

        for (int depth = 0; depth < opt.MaxBeamDepth; depth++)
        {
            if (ct.IsCancellationRequested || sw.ElapsedMilliseconds > timeBudgetMs) return null;
            var expanded = new Dictionary<AnvilState, (AnvilState state, AnvilStep step, List<AnvilStep> prefix)>(StateComparer.Instance);

            foreach (var node in beam)
            {
                foreach (var (next, step) in EnumerateActions(node.State, target, targetCount))
                {
                    if (expanded.ContainsKey(next)) continue;
                    expanded[next] = (next, step, node.Steps);
                    if (AnvilRules.MatchesRecipe(next, target))
                    {
                        var result = new List<AnvilStep>(node.Steps.Count + 1);
                        result.AddRange(node.Steps);
                        result.Add(step);
                        return result;
                    }
                }
            }

            if (expanded.Count == 0) return null;

            var candidates = new List<BeamNode>(expanded.Count);
            foreach (var (state, (ns, step, prefix)) in expanded)
            {
                int score = Heuristic(ns, target, targetCount);
                candidates.Add(new BeamNode
                {
                    State = ns,
                    Steps = AppendStep(prefix, step),
                    Score = score
                });
            }

            candidates.Sort((a, b) => a.Score.CompareTo(b.Score));
            int width = Math.Min(opt.BeamWidth, candidates.Count);
            beam = candidates.GetRange(0, width);
        }
        return null;
    }

    private static List<AnvilStep> AppendStep(List<AnvilStep> prefix, AnvilStep step)
    {
        var list = new List<AnvilStep>(prefix.Count + 1);
        list.AddRange(prefix);
        list.Add(step);
        return list;
    }

    private static IEnumerable<(AnvilState next, AnvilStep step)> EnumerateActions(AnvilState state, bool[,,] target, int targetCount)
    {
        int metalCount = state.CountMetal();
        bool canSplitMetal = metalCount > targetCount;

        for (int x = 0; x < 16; x++)
        for (int y = 0; y < 6; y++)
        for (int z = 0; z < 16; z++)
        {
            byte v = state.Get(x, y, z);
            var p = new Cell3(x, y, z);

            if (v == AnvilState.Slag)
            {
                var step = AnvilStep.Split(p);
                var next = state.Clone();
                AnvilRules.Apply(next, step);
                if (!next.ContentEquals(state)) yield return (next, step);
                continue;
            }

            if (v != AnvilState.Metal) continue;

            // Split surplus metal only if it sits on a non-target cell.
            if (canSplitMetal && !target[x, y, z])
            {
                var step = AnvilStep.Split(p);
                var next = state.Clone();
                AnvilRules.Apply(next, step);
                if (!next.ContentEquals(state)) yield return (next, step);
            }

            if (y > 0)
            {
                var hit = AnvilStep.Hit(p);
                var nextHit = state.Clone();
                AnvilRules.Apply(nextHit, hit);
                if (!nextHit.ContentEquals(state)) yield return (nextHit, hit);
            }

            if (y == 5 || state.Get(x, y + 1, z) == AnvilState.Empty)
            {
                foreach (var dir in Horizontals)
                {
                    var up = AnvilStep.Upset(p, dir);
                    var nextUp = state.Clone();
                    AnvilRules.Apply(nextUp, up);
                    if (!nextUp.ContentEquals(state)) yield return (nextUp, up);
                }
            }
        }
    }

    /// <summary>
    /// Minimal ingots for a fresh anvil and target shape, by trying ceil(target/42), +1, ...
    /// Only fresh ingot stacks up to 3 ingots fit the footprint (126 voxels); returns null if
    /// the target cannot be forged from a fresh stack without adding ingots mid-plan.
    /// </summary>
    public static int? ComputeMinIngots(bool[,,] target, AnvilSolverOptions? options = null, CancellationToken ct = default)
    {
        int targetCount = AnvilRules.CountTarget(target);
        if (targetCount == 0) return 0;
        int start = Math.Max(1, (int)Math.Ceiling(targetCount / 42.0));
        for (int n = start; n <= 3; n++)
        {
            if (ct.IsCancellationRequested) return null;
            var ingots = AnvilRules.FromIngots(n);
            var res = Solve(ingots, target, options, ct);
            if (res.Solved && res.Plan.All(s => s.Kind != AnvilActionKind.AddIngot)) return n;
        }
        return null;
    }
}
