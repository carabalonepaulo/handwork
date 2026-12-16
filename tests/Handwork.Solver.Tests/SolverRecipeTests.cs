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
                    pendingStaged.Add($"{name}: target={targetCount} ingots(lower)={lower}");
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

                var sim = AnvilRules.FromIngots(min.Value);
                foreach (var step in solvedResult!.Plan) AnvilRules.Apply(sim, step);
                if (!AnvilRules.MatchesRecipe(sim, target)) failures.Add($"{name}: replay mismatch");

                results.Add($"{name}: target={targetCount} lower={lower} min={min} steps={solvedResult.Plan.Count} time={sw.ElapsedMilliseconds}ms");
            }
        }

        _out.WriteLine(string.Join("\n", results));
        _out.WriteLine("--- staged (>126 target, fresh footprint max 126) ---");
        _out.WriteLine(string.Join("\n", pendingStaged));
        Assert.True(failures.Count == 0, string.Join("\n", failures) + "\n--- results ---\n" + string.Join("\n", results));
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

    [Theory]
    [InlineData("9arrowhead", 1)]
    [InlineData("boss", 1)]
    [InlineData("chutesection", 1)]
    [InlineData("punchset", 1)]
    [InlineData("hub-metal", 3)]
    public void Debug_FailedRecipes_MacroOnly(string file, int ingots)
    {
        string path = TestRecipes.Files("smithing").First(f => f.Name == file).File;
        foreach (var (name, target) in TestRecipes.LoadTargets(path, 6, true))
        {
            var sim = AnvilRules.FromIngots(ingots);
            var res = AnvilSolver.Solve(sim, target, new AnvilSolverOptions
            {
                BeamFirst = false,
                EnableBeamFallback = false,
                TimeBudgetMs = 3000
            });
            var after = AnvilRules.FromIngots(ingots);
            foreach (var step in res.Plan) AnvilRules.Apply(after, step);
            _out.WriteLine($"=== {name} target={AnvilRules.CountTarget(target)} metal={ingots * 42} solved={res.Solved} missing={res.Info.MissingAfter} extra={res.Info.ExtraAfter} steps={res.Plan.Count}");
            if (!res.Solved)
            {
                Dump("TARGET " + name, target);
                Dump("STATE " + name, after);
            }
        }
    }

    [Fact]
    public void Debug_Hub_Beam32()
    {
        string path = TestRecipes.Files("smithing").First(f => f.Name == "hub-metal").File;
        foreach (var (name, target) in TestRecipes.LoadTargets(path, 6, true))
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var res = AnvilSolver.Solve(AnvilRules.FromIngots(3), target, new AnvilSolverOptions
            {
                MacroBeamWidth = 32,
                TimeBudgetMs = 30000,
                Trace = s => _out.WriteLine(s)
            });
            sw.Stop();
            _out.WriteLine($"=== {name} solved={res.Solved} missing={res.Info.MissingAfter} extra={res.Info.ExtraAfter} steps={res.Plan.Count} time={sw.ElapsedMilliseconds}ms");
        }
    }

    [Fact]
    public void Debug_FastUpsetMatchesRules()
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
                _out.WriteLine($"MISMATCH moved iter={iter} at={at} dir={dir} fast={movedFast} actual={movedActual}");
                Dump("state", state);
                return;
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
                    _out.WriteLine($"MISMATCH dest iter={iter} at={at} dir={dir} fast={fastNext} actual={dest} found={found} stateEq={expected.ContentEquals(actual)}");
                    Dump("state", state);
                    Dump("actual", actual);
                    Dump("expected", expected);
                    return;
                }
            }
        }
        _out.WriteLine("no mismatch");
    }

    [Fact]
    public void Debug_BossFinalStateRoute()
    {
        string path = TestRecipes.Files("smithing").First(f => f.Name == "boss").File;
        var target = TestRecipes.LoadTargets(path, 6, true)[0].Target;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var res = AnvilSolver.Solve(AnvilRules.FromIngots(1), target, new AnvilSolverOptions
        {
            BeamWidth = 16,
            TimeBudgetMs = 20000,
            Trace = s => _out.WriteLine(s)
        });
        sw.Stop();
        _out.WriteLine($"solved={res.Solved} missing={res.Info.MissingAfter} extra={res.Info.ExtraAfter} steps={res.Plan.Count} time={sw.ElapsedMilliseconds}ms");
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
