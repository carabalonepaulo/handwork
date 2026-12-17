using Xunit.Abstractions;

namespace Handwork.Solver.Tests;

public class SolverRecipeTests
{
    private readonly ITestOutputHelper _out;
    public SolverRecipeTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void Knapping_AllVanillaRecipes_ReachTarget()
    {
        var failures = new List<string>();
        foreach (var (file, path) in TestRecipes.Files("knapping"))
        {
            List<(string Name, bool[,,] Target)> targets;
            try { targets = TestRecipes.LoadTargets(path, 1, false); }
            catch (Exception e) { failures.Add($"{file}: parse error {e.Message}"); continue; }

            foreach (var (name, target3) in targets)
            {
                bool[,] recipe = TestRecipes.To2D(target3);

                var current = new bool[16, 16];
                for (int x = 3; x <= 12; x++)
                for (int z = 3; z <= 12; z++)
                    current[x, z] = true;

                bool impossible = false;
                for (int x = 0; x < 16; x++)
                for (int z = 0; z < 16; z++)
                    if (recipe[x, z] && !current[x, z]) impossible = true;
                if (impossible)
                {
                    failures.Add($"{name}: recipe requires voxel outside initial 10x10 square");
                    continue;
                }

                var plan = KnappingSolver.Solve(current, recipe);
                foreach (var step in plan)
                    KnappingSolver.ApplyClick(current, recipe, step.Voxel.X, step.Voxel.Z);

                bool ok = true;
                for (int x = 0; x < 16 && ok; x++)
                for (int z = 0; z < 16; z++)
                    if (current[x, z] != recipe[x, z]) { ok = false; break; }
                if (!ok) failures.Add($"{name}: mismatch after {plan.Count} steps");
            }
        }

        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    [Fact]
    public void Clay_AllVanillaRecipes_ReachTargetWithAscendingLayers()
    {
        var failures = new List<string>();
        foreach (var (file, path) in TestRecipes.Files("clayforming"))
        {
            List<(string Name, bool[,,] Target)> targets;
            try { targets = TestRecipes.LoadTargets(path, 16, false); }
            catch (Exception e) { failures.Add($"{file}: parse error {e.Message}"); continue; }

            foreach (var (name, recipe) in targets)
            {
                var current = new bool[16, 16, 16];
                var plan = ClaySolver.Solve(current, recipe);

                int lastLayer = -1;
                foreach (var step in plan)
                {
                    if (step.Voxel.Y < lastLayer)
                    {
                        failures.Add($"{name}: layers not ascending at {step.Voxel}");
                        break;
                    }
                    lastLayer = step.Voxel.Y;
                    if (step.Remove)
                    {
                        if (!current[step.Voxel.X, step.Voxel.Y, step.Voxel.Z]) failures.Add($"{name}: removes empty");
                        current[step.Voxel.X, step.Voxel.Y, step.Voxel.Z] = false;
                    }
                    else
                    {
                        if (current[step.Voxel.X, step.Voxel.Y, step.Voxel.Z]) failures.Add($"{name}: adds occupied");
                        current[step.Voxel.X, step.Voxel.Y, step.Voxel.Z] = true;
                    }
                }

                bool ok = true;
                for (int x = 0; x < 16 && ok; x++)
                for (int y = 0; y < 16 && ok; y++)
                for (int z = 0; z < 16; z++)
                    if (current[x, y, z] != recipe[x, y, z]) { ok = false; break; }
                if (!ok) failures.Add($"{name}: mismatch after {plan.Count} steps");
            }
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    [Fact]
    public void Anvil_AllVanillaRecipes_FromMinimalIngots()
    {
        var failures = new List<string>();
        var results = new List<string>();
        var pendingStaged = new List<string>();
        foreach (var (file, path) in TestRecipes.Files("smithing"))
        {
            List<(string Name, bool[,,] Target)> targets;
            try { targets = TestRecipes.LoadTargets(path, 6, true); }
            catch (Exception e) { failures.Add($"{file}: parse error {e.Message}"); continue; }

            foreach (var (name, target) in targets)
            {
                int targetCount = AnvilRules.CountTarget(target);
                int lower = Math.Max(1, (int)Math.Ceiling(targetCount / 42.0));
                if (targetCount > 126)
                {
                    pendingStaged.Add($"{name}: target={targetCount} ingots(lower)={lower} (covered by staged solver tests)");
                    continue;
                }

                var sw = System.Diagnostics.Stopwatch.StartNew();
                int? min = null;
                AnvilSolveResult? solvedResult = null;
                AnvilSolveResult? bestFail = null;
                for (int n = lower; n <= 3; n++)
                {
                    var ingots = AnvilRules.FromIngots(n);
                    var r = AnvilSolver.Solve(ingots, target);
                    if (r.Solved)
                    {
                        min = n;
                        solvedResult = r;
                        break;
                    }
                    if (bestFail == null || r.Plan.Count > bestFail.Plan.Count) bestFail = r;
                }
                sw.Stop();

                if (min == null)
                {
                    string extra = bestFail == null ? "" : $" missing={bestFail.Info.MissingAfter} extra={bestFail.Info.ExtraAfter} steps={bestFail.Info.Steps}";
                    failures.Add($"{name}: target={targetCount} lower={lower} NOT SOLVED ({sw.ElapsedMilliseconds} ms){extra}");
                    continue;
                }

                var startState = AnvilRules.FromIngots(min.Value);
                if (!AnvilPlanValidator.Validate(startState, target, solvedResult!.Plan, out var validationError))
                    failures.Add($"{name}: plan validator rejected solved plan: {validationError}");

                results.Add($"{name}: target={targetCount} lower={lower} min={min} steps={solvedResult.Plan.Count} time={sw.ElapsedMilliseconds}ms");
            }
        }

        _out.WriteLine(string.Join("\n", results));
        _out.WriteLine("--- staged (>126 target, fresh footprint max 126) ---");
        _out.WriteLine(string.Join("\n", pendingStaged));
        Assert.True(failures.Count == 0, string.Join("\n", failures) + "\n--- results ---\n" + string.Join("\n", results));
    }

    [Fact]
    public void Anvil_StagedFiveIngotRecipes_BottomUpWithFullIngotAdds()
    {
        // Bottom-up solver: fresh ingots are raw material (not fixed target voxels).
        // Starting with 1, 2 or 3 fresh ingots must still reach 5 ingots total with full
        // 42-voxel AddIngot steps (no wasted ingots) for the 196/210-voxel recipes.
        foreach (var file in new[] { "anvilbase", "anviltop" })
        {
            string path = TestRecipes.Files("smithing").First(f => f.Name == file).File;
            var target = TestRecipes.LoadTargets(path, 6, true)[0].Target;
            for (int startIngots = 1; startIngots <= 3; startIngots++)
            {
                var start = AnvilRules.FromIngots(startIngots);
                var res = AnvilSolver.Solve(start, target, new AnvilSolverOptions { MacroBeamWidth = 16, TimeBudgetMs = 12000 });
                Assert.True(res.Solved, $"{file} start={startIngots}: not solved miss={res.Info.MissingAfter} extra={res.Info.ExtraAfter}");
                Assert.Equal(5 - startIngots, res.Plan.Count(s => s.Kind == AnvilActionKind.AddIngot));
                Assert.True(AnvilPlanValidator.Validate(start, target, res.Plan, out var error), $"{file} start={startIngots}: {error}");

                var sim = start.Clone();
                int totalIngots = startIngots;
                foreach (var step in res.Plan)
                {
                    int before = sim.CountMetal();
                    AnvilRules.Apply(sim, step);
                    if (step.Kind == AnvilActionKind.AddIngot)
                    {
                        Assert.Equal(42, sim.CountMetal() - before);
                        totalIngots++;
                    }
                }
                Assert.Equal(5, totalIngots);
                Assert.True(AnvilRules.MatchesRecipe(sim, target), $"{file} start={startIngots}: replay mismatch");
            }
        }
    }

    [Fact]
    public void Anvil_IsolatedArrowheads_UseSteppingStoneStagingWithoutExtraIngots()
    {
        string file = TestRecipes.Files("smithing").First(f => f.Name == "9arrowhead").File;
        var target = TestRecipes.LoadTargets(file, 6, true)[0].Target;
        Assert.Equal(27, AnvilRules.CountTarget(target));
        var traces = new List<string>();
        for (int startIngots = 1; startIngots <= 3; startIngots++)
        {
            traces.Clear();
            var start = AnvilRules.FromIngots(startIngots);
            var res = AnvilSolver.Solve(start, target,
                new AnvilSolverOptions { Trace = s => { if (s.StartsWith("macro:")) traces.Add(s); } });
            Assert.True(res.Solved, $"start={startIngots}: not solved miss={res.Info.MissingAfter} extra={res.Info.ExtraAfter}");
            Assert.DoesNotContain(res.Plan, s => s.Kind == AnvilActionKind.AddIngot);
            Assert.True(AnvilPlanValidator.Validate(start, target, res.Plan, out var error), $"start={startIngots}: {error}");
            Assert.Contains(traces, t => t.Contains("layered greedy solved"));
        }
    }

    [Fact]
    public void Anvil_Light4wayhub_StagedFourIngots()
    {
        string file = TestRecipes.Files("smithing").First(f => f.Name == "hub-metal").File;
        var target = TestRecipes.LoadTargets(file, 6, true).First(t => t.Name == "Light4wayhub").Target;
        var start = AnvilRules.FromIngots(3);
        var res = AnvilSolver.Solve(start, target, new AnvilSolverOptions { MacroBeamWidth = 16, TimeBudgetMs = 2500 });
        Assert.True(res.Solved, $"not solved miss={res.Info.MissingAfter} extra={res.Info.ExtraAfter}");
        Assert.Equal(1, res.Plan.Count(s => s.Kind == AnvilActionKind.AddIngot));
        Assert.True(AnvilPlanValidator.Validate(start, target, res.Plan, out var error), error ?? "invalid");
    }

    [Fact]
    public void Anvil_CokeOvenDoor_StagedFourIngots()
    {
        string file = TestRecipes.Files("smithing").First(f => f.Name == "cokeovendoor").File;
        var target = TestRecipes.LoadTargets(file, 6, true)[0].Target;
        var start = AnvilRules.FromIngots(3);
        var res = AnvilSolver.Solve(start, target, new AnvilSolverOptions { MacroBeamWidth = 16, TimeBudgetMs = 2500 });
        Assert.True(res.Solved, $"not solved miss={res.Info.MissingAfter} extra={res.Info.ExtraAfter}");
        Assert.Equal(1, res.Plan.Count(s => s.Kind == AnvilActionKind.AddIngot));
        Assert.True(AnvilPlanValidator.Validate(start, target, res.Plan, out var error), error ?? "invalid");
    }
    [Fact]
    public void Anvil_Hoe_TargetIs35AndOneIngot()
    {
        string file = TestRecipes.Files("smithing").First(f => f.Name == "hoe").File;
        var target = TestRecipes.LoadTargets(file, 6, true)[0].Target;
        Assert.Equal(35, AnvilRules.CountTarget(target));
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var result = AnvilSolver.Solve(AnvilRules.FromIngots(1), target,
            new AnvilSolverOptions { BeamFirst = true, BeamWidth = 128, TimeBudgetMs = 15000, MaxBeamDepth = 120 });
        sw.Stop();
        _out.WriteLine($"solve time {sw.ElapsedMilliseconds}ms solved={result.Solved} steps={result.Plan.Count}");
        if (!result.Solved)
        {
            var sim = AnvilRules.FromIngots(1);
            foreach (var step in result.Plan) AnvilRules.Apply(sim, step);
            Dump("TARGET", target);
            Dump("FINAL", sim);
            _out.WriteLine($"missing={result.Info.MissingAfter} extra={result.Info.ExtraAfter} steps={result.Plan.Count}");
        }
        Assert.True(result.Solved, $"missing={result.Info.MissingAfter} extra={result.Info.ExtraAfter}");
    }

    [Fact]
    public void Anvil_FastUpsetSimulationMatchesRules()
    {
        var rng = new Random(1234);
        var method = typeof(AnvilSolver).GetMethod("TrySimulateSingleMove", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
        for (int iter = 0; iter < 3000; iter++)
        {
            AnvilState state;
            if (iter % 3 == 0) state = AnvilRules.FromIngots(1 + (iter % 2));
            else
            {
                state = new AnvilState();
                int n = rng.Next(10, 100);
                for (int i = 0; i < n; i++)
                    state.Set(rng.Next(16), rng.Next(6), rng.Next(16), AnvilState.Metal);
            }
            int mx = rng.Next(16), my = rng.Next(6), mz = rng.Next(16);
            if (state.Get(mx, my, mz) != AnvilState.Metal) continue;
            var at = new Cell3(mx, my, mz);
            var dir = Directions.Horizontals[rng.Next(4)];
            // Skip if metal above blocks (fast returns false; actual move no-op)
            var board = state.Clone(); board.Set(at, AnvilState.Empty);
            object?[] args = { board, at, dir, null };
            bool movedFast = (bool)method.Invoke(null, args)!;
            Cell3 fastNext = args[3] is Cell3 c ? c : default;
            var actual = state.Clone();
            AnvilRules.ApplyUpset(actual, at, dir);
            bool movedActual = actual.Get(at) == AnvilState.Empty;
            if (movedActual != movedFast)
            {
                Dump("state", state);
                Assert.Fail($"MISMATCH moved iter={iter} at={at} dir={dir} fast={movedFast} actual={movedActual}");
            }
            if (movedActual)
            {
                // find actual destination
                Cell3 dest = default; bool found = false;
                for (int x = 0; x < 16 && !found; x++)
                for (int y = 0; y < 6 && !found; y++)
                for (int z = 0; z < 16; z++)
                    if (actual.Get(x, y, z) == AnvilState.Metal && state.Get(x, y, z) == AnvilState.Empty) { dest = new Cell3(x, y, z); found = true; break; }
                var expected = state.Clone();
                expected.Set(at, AnvilState.Empty);
                expected.Set(fastNext, AnvilState.Metal);
                if (!found || dest != fastNext || !expected.ContentEquals(actual))
                {
                    Dump("state", state);
                    Dump("actual", actual);
                    Dump("expected", expected);
                    Assert.Fail($"MISMATCH dest iter={iter} at={at} dir={dir} fast={fastNext} actual={dest} found={found} stateEq={expected.ContentEquals(actual)}");
                }
            }
        }
        _out.WriteLine("no mismatch");
    }

    private void Dump(string title, bool[,,] target)
    {
        _out.WriteLine($"--- {title} ---");
        for (int y = 5; y >= 0; y--)
        {
            bool any = false;
            for (int x = 0; x < 16; x++)
            for (int z = 0; z < 16; z++)
                if (target[x, y, z]) any = true;
            if (!any) continue;
            _out.WriteLine($"layer y={y} (rows z, cols x):");
            for (int z = 0; z < 16; z++)
            {
                var chars = new char[16];
                for (int x = 0; x < 16; x++) chars[x] = target[x, y, z] ? '#' : '.';
                _out.WriteLine(new string(chars));
            }
        }
    }

    private void Dump(string title, AnvilState state)
    {
        _out.WriteLine($"--- {title} (M=metal, S=slag, .=empty) ---");
        for (int y = 5; y >= 0; y--)
        {
            bool any = false;
            for (int x = 0; x < 16; x++)
            for (int z = 0; z < 16; z++)
                if (state.Get(x, y, z) != 0) any = true;
            if (!any) continue;
            _out.WriteLine($"layer y={y} (rows z, cols x):");
            for (int z = 0; z < 16; z++)
            {
                var chars = new char[16];
                for (int x = 0; x < 16; x++)
                    chars[x] = state.Get(x, y, z) switch { 1 => 'M', 2 => 'S', _ => '.' };
                _out.WriteLine(new string(chars));
            }
        }
    }
}
