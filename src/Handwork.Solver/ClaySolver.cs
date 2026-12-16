namespace Handwork.Solver;

public readonly record struct ClayStep(Cell3 Voxel, bool Remove);

public sealed class ClayPlanInfo
{
    public int Steps { get; init; }
    public int Adds { get; init; }
    public int Removes { get; init; }
    public int Layers { get; init; }
    public int RemainingMismatches { get; init; }
    public bool Finishes => RemainingMismatches == 0;
}

/// <summary>
/// Clayforming plan: process layers from 0..15, turning every mismatch into one 1x1 add or
/// remove step. The server executes each step through the vanilla single-layer rules.
/// </summary>
public static class ClaySolver
{
    public static ClayPlanInfo Analyze(bool[,,] current, bool[,,] recipe)
    {
        int mismatches = 0;
        int layers = 0;
        for (int y = 0; y < 16; y++)
        {
            bool layerMismatch = false;
            for (int x = 0; x < 16; x++)
            for (int z = 0; z < 16; z++)
            {
                if (current[x, y, z] != recipe[x, y, z])
                {
                    mismatches++;
                    layerMismatch = true;
                }
            }
            if (layerMismatch) layers++;
        }
        return new ClayPlanInfo { RemainingMismatches = mismatches, Layers = layers };
    }

    public static List<ClayStep> Solve(bool[,,] current, bool[,,] recipe)
    {
        var steps = new List<ClayStep>();
        for (int y = 0; y < 16; y++)
        {
            for (int x = 0; x < 16; x++)
            for (int z = 0; z < 16; z++)
            {
                bool cur = current[x, y, z];
                bool want = recipe[x, y, z];
                if (cur == want) continue;
                steps.Add(new ClayStep(new Cell3(x, y, z), Remove: cur && !want));
            }
        }
        return steps;
    }

    public static ClayPlanInfo Describe(IReadOnlyList<ClayStep> steps)
    {
        int adds = 0, removes = 0;
        var layers = new HashSet<int>();
        foreach (var s in steps)
        {
            layers.Add(s.Voxel.Y);
            if (s.Remove) removes++; else adds++;
        }
        return new ClayPlanInfo { Steps = steps.Count, Adds = adds, Removes = removes, Layers = layers.Count };
    }

    /// <summary>
    /// How many extra clay items are needed for a plan, given the current AvailableVoxels.
    /// Each clay adds 25 voxels; removals add 1 voxel back.
    /// </summary>
    public static int AdditionalClayNeeded(IReadOnlyList<ClayStep> steps, int availableVoxels)
    {
        int avail = availableVoxels;
        int clayTaken = 0;
        foreach (var s in steps)
        {
            if (s.Remove)
            {
                avail++;
            }
            else
            {
                if (avail <= 0)
                {
                    clayTaken++;
                    avail += 25;
                }
                avail--;
            }
        }
        return clayTaken;
    }
}
