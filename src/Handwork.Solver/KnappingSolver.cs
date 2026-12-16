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

    public static List<KnappingStep> Solve(bool[,] current, bool[,] recipe, int maxSteps = 512)
    {
        var state = (bool[,])current.Clone();
        var plan = new List<KnappingStep>();
        int removedTotal = 0;
        int steps = 0;

        while (steps < maxSteps)
        {
            bool anyExcess = false;
            for (int x = 0; x < 16 && !anyExcess; x++)
            for (int z = 0; z < 16; z++)
                if (state[x, z] && !recipe[x, z]) { anyExcess = true; break; }
            if (!anyExcess) break;

            (int x, int z)? bestVoxel = null;
            int bestRemoved = 0;

            for (int x = 0; x < 16; x++)
            for (int z = 0; z < 16; z++)
            {
                if (!state[x, z] || recipe[x, z]) continue;
                var sim = (bool[,])state.Clone();
                int removed = ApplyClickSim(sim, recipe, x, z);
                if (removed > bestRemoved)
                {
                    bestRemoved = removed;
                    bestVoxel = (x, z);
                }
            }

            if (bestVoxel == null || bestRemoved <= 0) break;

            ApplyClick(state, recipe, bestVoxel.Value.x, bestVoxel.Value.z);
            plan.Add(new KnappingStep(new Cell2(bestVoxel.Value.x, bestVoxel.Value.z)));
            removedTotal += bestRemoved;
            steps++;
        }

        return plan;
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
