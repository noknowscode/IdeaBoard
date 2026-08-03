using IdeaBoard.Domain;
using IdeaBoard.Domain.Policies;

namespace IdeaBoard.Domain.Tests;

public class LifecycleTransitionPolicyTests
{
    // Every cell of the lifecycle table in 05_STATE_AND_TRANSITION_MATRIX §4.
    public static TheoryData<IdeaStage, IdeaStage, TransitionVerdict> Matrix()
    {
        var a = TransitionVerdict.Allowed;
        var m = TransitionVerdict.AllowedWithMetadata;
        var d = TransitionVerdict.DiscouragedButAllowed;
        var n = TransitionVerdict.NoOp;

        IdeaStage[] stages =
        [
            IdeaStage.Captured, IdeaStage.Exploring, IdeaStage.Shaping,
            IdeaStage.Prototyping, IdeaStage.Building, IdeaStage.Paused, IdeaStage.Completed
        ];

        TransitionVerdict[][] expected =
        [
            //            Cap Exp Sha Pro Bui Pau Com
            /* Cap */ [n, a, d, d, d, m, m],
            /* Exp */ [a, n, a, a, d, m, m],
            /* Sha */ [a, a, n, a, a, m, m],
            /* Pro */ [a, a, a, n, a, m, m],
            /* Bui */ [a, a, a, a, n, m, m],
            /* Pau */ [a, a, a, a, a, n, m],
            /* Com */ [m, m, m, m, m, m, n],
        ];

        var data = new TheoryData<IdeaStage, IdeaStage, TransitionVerdict>();
        for (var from = 0; from < stages.Length; from++)
        {
            for (var to = 0; to < stages.Length; to++)
            {
                data.Add(stages[from], stages[to], expected[from][to]);
            }
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(Matrix))]
    public void Evaluate_matches_canonical_matrix(IdeaStage from, IdeaStage to, TransitionVerdict expected) =>
        Assert.Equal(expected, LifecycleTransitionPolicy.Evaluate(from, to));

    [Theory]
    [InlineData(IdeaStage.Building, IdeaStage.Shaping, true)]
    [InlineData(IdeaStage.Exploring, IdeaStage.Captured, true)]
    [InlineData(IdeaStage.Shaping, IdeaStage.Prototyping, false)]
    [InlineData(IdeaStage.Paused, IdeaStage.Exploring, false)]
    [InlineData(IdeaStage.Completed, IdeaStage.Building, false)]
    public void IsReturn_detects_backward_moves_between_active_stages(IdeaStage from, IdeaStage to, bool expected) =>
        Assert.Equal(expected, LifecycleTransitionPolicy.IsReturn(from, to));
}
