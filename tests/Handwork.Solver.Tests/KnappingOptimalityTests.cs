namespace Handwork.Solver.Tests;
public class KnappingOptimalityTests
{
    [Fact]
    public void AllVanillaRecipes_UseMinimumClicks()
    {
        foreach (var (file, path) in TestRecipes.Files("knapping"))
        {
            foreach (var (name, target3) in TestRecipes.LoadTargets(path, 1, false))
            {
                bool[,] recipe = TestRecipes.To2D(target3);
                var cur = new bool[16, 16];
                for (int x = 3; x <= 12; x++) for (int z = 3; z <= 12; z++) cur[x, z] = true;

                // Lower bound: every excess voxel adjacent to a required voxel must be clicked.
                int forced = 0;
                for (int x = 0; x < 16; x++) for (int z = 0; z < 16; z++)
                {
                    if (!cur[x, z] || recipe[x, z]) continue;
                    foreach (var (dx, dz) in new[] { (0, -1), (1, 0), (0, 1), (-1, 0) })
                    {
                        int nx = x + dx, nz = z + dz;
                        if (nx >= 0 && nx < 16 && nz >= 0 && nz < 16 && recipe[nx, nz]) { forced++; break; }
                    }
                }

                var plan = KnappingSolver.Solve(cur, recipe);
                Assert.True(plan.Count == forced, $"{name}: plan {plan.Count} != forced lower bound {forced}");
                foreach (var step in plan) KnappingSolver.ApplyClick(cur, recipe, step.Voxel.X, step.Voxel.Z);
                for (int x = 0; x < 16; x++) for (int z = 0; z < 16; z++)
                    Assert.True(cur[x, z] == recipe[x, z], $"{name}: mismatch at {x},{z}");
            }
        }
    }
}
