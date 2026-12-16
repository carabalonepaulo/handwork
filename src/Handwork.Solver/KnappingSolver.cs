namespace Handwork.Solver;

public readonly record struct KnappingStep(Cell2 Voxel);

public sealed class KnappingPlanInfo
{
    public int Steps { get; init; }
    public int RemovedVoxels { get; init; }
    public int RemainingExcess { get; init; }
    public int RemainingMissing { get; init; }
    public bool Finishes => RemainingExcess == 0 && RemainingMissing == 0;
}

/// <summary>
/// Pure replica of BlockEntityKnappingSurface.OnUseOver(mouseMode=true) for the 1.22.7 rules:
/// remove a non-required voxel then, for each horizontal neighbor, BFS-remove non-required
/// connected components that do not touch a required recipe voxel.
/// </summary>
public static class KnappingSolver
{
    private static readonly (int dx, int dz)[] Neighbors =
    {
        (0, -1), (1, 0), (0, 1), (-1, 0)
    };

    public static KnappingPlanInfo Analyze(bool[,] current, bool[,] recipe)
    {
        int excess = 0, missing = 0;
        for (int x = 0; x < 16; x++)
        for (int z = 0; z < 16; z++)
        {
            if (recipe[x, z] && !current[x, z]) missing++;
            if (!recipe[x, z] && current[x, z]) excess++;
        }
        return new KnappingPlanInfo { RemainingExcess = excess, RemainingMissing = missing };
    }

    /// <summary>
    /// Minimum-click plan. An excess voxel orthogonally adjacent to a required recipe voxel can
    /// never be flood-removed (the BFS always sees the required neighbor and aborts), so every
    /// such voxel must be clicked. Clicking all of them also cuts the remaining excess loose;
    /// those components are then auto-removed by vanilla BFS on the final boundary clicks.
    /// </summary>
    public static List<KnappingStep> Solve(bool[,] current, bool[,] recipe, int maxSteps = 512)
    {
        var state = (bool[,])current.Clone();
        var plan = new List<KnappingStep>();

        // Phase 1: every excess voxel that touches the recipe must be clicked individually.
        for (int x = 0; x < 16 && plan.Count < maxSteps; x++)
        for (int z = 0; z < 16 && plan.Count < maxSteps; z++)
        {
            if (recipe[x, z] || !state[x, z]) continue;
            if (!TouchesRecipe(recipe, x, z)) continue;

            if (ApplyClickSim(state, recipe, x, z) <= 0) continue;
            plan.Add(new KnappingStep(new Cell2(x, z)));
        }

        // Phase 2: any leftover excess component (not touching the recipe) is cleared with a
        // single click, because its BFS flood fill no longer aborts against a required voxel.
        while (plan.Count < maxSteps)
        {
            (int x, int z)? pick = null;
            for (int x = 0; x < 16 && pick == null; x++)
            for (int z = 0; z < 16; z++)
                if (state[x, z] && !recipe[x, z]) { pick = (x, z); break; }
            if (pick == null) break;

            if (ApplyClickSim(state, recipe, pick.Value.x, pick.Value.z) <= 0) break;
            plan.Add(new KnappingStep(new Cell2(pick.Value.x, pick.Value.z)));
        }

        return plan;
    }

    private static bool TouchesRecipe(bool[,] recipe, int x, int z)
    {
        foreach (var (dx, dz) in Neighbors)
        {
            int nx = x + dx, nz = z + dz;
            if (nx < 0 || nx >= 16 || nz < 0 || nz >= 16) continue;
            if (recipe[nx, nz]) return true;
        }
        return false;
    }

    public static bool ApplyClick(bool[,] state, bool[,] recipe, int x, int z)
    {
        int removed = ApplyClickSim(state, recipe, x, z);
        return removed > 0;
    }

    private static int ApplyClickSim(bool[,] state, bool[,] recipe, int x, int z)
    {
        if (x < 0 || x >= 16 || z < 0 || z >= 16) return 0;
        if (recipe[x, z] || !state[x, z]) return 0;

        state[x, z] = false;
        int removed = 1;

        foreach (var (dx, dz) in Neighbors)
        {
            int nx = x + dx, nz = z + dz;
            if (nx < 0 || nx >= 16 || nz < 0 || nz >= 16) continue;
            if (!state[nx, nz]) continue;
            if (recipe[nx, nz]) continue;
            removed += TryBfsRemove(state, recipe, nx, nz);
        }

        return removed;
    }

    private static int TryBfsRemove(bool[,] state, bool[,] recipe, int startX, int startZ)
    {
        var queue = new Queue<(int x, int z)>();
        var visited = new HashSet<(int x, int z)>();
        var found = new List<(int x, int z)>();

        queue.Enqueue((startX, startZ));

        while (queue.Count > 0)
        {
            var (x, z) = queue.Dequeue();
            foreach (var (dx, dz) in Neighbors)
            {
                int nx = x + dx, nz = z + dz;
                if (nx < 0 || nx >= 16 || nz < 0 || nz >= 16) continue;
                if (!state[nx, nz]) continue;
                if (!visited.Add((nx, nz))) continue;

                found.Add((nx, nz));
                if (recipe[nx, nz]) return 0; // touches required voxel: clear nothing
                queue.Enqueue((nx, nz));
            }
        }

        if (visited.Count == 0 && found.Count == 0)
        {
            found.Add((startX, startZ));
        }

        foreach (var (x, z) in found) state[x, z] = false;
        return found.Count;
    }
}
