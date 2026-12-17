namespace Handwork.Solver.Tests;

public class BloomTests
{
    // Replicates ItemIronBloom.CreateVoxelsFromIronBloom (1.22.7) deterministically.
    public static AnvilState CreateBloom(Random rand)
    {
        var s = new AnvilState();
        AnvilRules.CreateVoxelsFromIngot(s);
        int length = 9, height = 5, width = 6;
        int metalVoxels = 0;
        for (int x = 3; x < 12; x++)
        for (int y = 0; y < height; y++)
        for (int z = 5; z < 11; z++)
        {
            if (y == 0 && s.Get(x, y, z) == AnvilState.Metal) { metalVoxels++; continue; }
            float dist = Math.Max(0, Math.Abs(x - 7) - 1) + Math.Max(0, Math.Abs(z - 8) - 1) + Math.Max(0, y - 1f);
            if (rand.NextDouble() < dist / 3f - 0.4f + (y - 1.5f) / 4f) continue;
            if (rand.NextDouble() > dist / 2f) { s.Set(x, y, z, AnvilState.Metal); metalVoxels++; }
            else s.Set(x, y, z, AnvilState.Slag);
        }
        for (int tries = 0; metalVoxels < ItemIngotCount && tries < 1000; ++tries)
        {
            int n = rand.Next(length * width);
            int x = n / width + 3;
            int z = n % width + 5;
            if (s.Get(x, height, z) == AnvilState.Metal) continue;
            for (int y = height; y > 0; --y) s.Set(x, y, z, s.Get(x, y - 1, z));
            s.Set(x, 0, z, AnvilState.Metal);
            metalVoxels++;
        }
        return s;
    }
    private const int ItemIngotCount = 42;

    [Fact]
    public void IronBloom_PurifiesToIngot_ForManyBlooms()
    {
        string file = TestRecipes.Files("smithing").First(f => f.Name == "ingot").File;
        var target = TestRecipes.LoadTargets(file, 6, true)[0].Target;
        Assert.Equal(42, AnvilRules.CountTarget(target));
        var failures = new List<string>();
        for (int seed = 1; seed <= 12; seed++)
        {
            var bloom = CreateBloom(new Random(seed));
            int slag = bloom.CountSlag();
            int metal = bloom.CountMetal();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var res = AnvilSolver.Solve(bloom, target, new AnvilSolverOptions
            {
                MacroBeamWidth = 16,
                TimeBudgetMs = 2500
            });
            sw.Stop();
            string? validationError = null;
            bool valid = res.Solved && AnvilPlanValidator.Validate(bloom.Clone(), target, res.Plan, out validationError);
            if (!res.Solved || !valid)
                failures.Add($"seed {seed}: metal={metal} slag={slag} solved={res.Solved} valid={valid} err={validationError} missing={res.Info.MissingAfter} extra={res.Info.ExtraAfter} steps={res.Plan.Count} time={sw.ElapsedMilliseconds}ms");
            else if (sw.ElapsedMilliseconds > 1000)
                failures.Add($"seed {seed}: slow {sw.ElapsedMilliseconds}ms steps={res.Plan.Count} slag={slag}");
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }
}


