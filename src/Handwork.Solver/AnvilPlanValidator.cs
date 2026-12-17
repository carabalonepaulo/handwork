namespace Handwork.Solver;

/// <summary>
/// Server-side authority check for a client-solved anvil plan: replay the exact steps with the
/// pure vanilla-rule simulator from the live server state and require legal, state-changing
/// steps ending exactly at the target recipe shape.
/// </summary>
public static class AnvilPlanValidator
{
    public const int MaxAutoPlanSteps = 800;

    public static bool Validate(AnvilState start, bool[,,] target, IReadOnlyList<AnvilStep> steps, out string? error)
    {
        if (steps == null)
        {
            error = "null plan";
            return false;
        }
        if (steps.Count > MaxAutoPlanSteps)
        {
            error = $"plan too long ({steps.Count} > {MaxAutoPlanSteps})";
            return false;
        }
        if (steps.Count == 0)
        {
            if (AnvilRules.MatchesRecipe(start, target))
            {
                error = null;
                return true;
            }
            error = "empty plan";
            return false;
        }

        var state = start.Clone();
        for (int i = 0; i < steps.Count; i++)
        {
            var step = steps[i];
            if (!Enum.IsDefined(step.Kind))
            {
                error = $"step {i}: invalid action";
                return false;
            }
            if (step.Kind != AnvilActionKind.AddIngot && !AnvilState.InBounds(step.Voxel))
            {
                error = $"step {i}: voxel out of bounds";
                return false;
            }
            if (step.Kind == AnvilActionKind.Upset && !Enum.IsDefined(step.Face))
            {
                error = $"step {i}: invalid upset face";
                return false;
            }

            ulong before = state.Hash();
            AnvilRules.Apply(state, step);
            if (state.Hash() == before)
            {
                error = $"step {i}: no state change";
                return false;
            }
        }

        if (!AnvilRules.MatchesRecipe(state, target))
        {
            error = $"final state does not match recipe (missing={AnvilRules.CountMissing(state, target)}, extra={AnvilRules.CountExtra(state, target)})";
            return false;
        }

        error = null;
        return true;
    }
}
