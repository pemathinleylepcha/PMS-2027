using PMS.Domain.Appraisals;

namespace PMS.UnitTests.Appraisals;

public sealed class AppraisalWorkflowTests
{
    [Fact]
    public void Draft_can_only_move_to_submitted()
    {
        Assert.True(AppraisalWorkflow.CanTransition(AppraisalStatus.Draft, AppraisalStatus.SubmittedToHod));
        Assert.False(AppraisalWorkflow.CanTransition(AppraisalStatus.Draft, AppraisalStatus.Finalized));
        Assert.False(AppraisalWorkflow.CanTransition(AppraisalStatus.Draft, AppraisalStatus.HrModeration));
    }

    [Fact]
    public void Hod_assessment_offers_accept_and_reject()
    {
        var next = AppraisalWorkflow.NextStates(AppraisalStatus.HodAssessmentCompleted);

        Assert.Contains(AppraisalStatus.AcceptedByFaculty, next);
        Assert.Contains(AppraisalStatus.RejectedByFaculty, next);
        Assert.Equal(2, next.Count);
    }

    [Fact]
    public void Rejection_routes_through_dean_intervention_before_hr()
    {
        Assert.True(AppraisalWorkflow.CanTransition(AppraisalStatus.RejectedByFaculty, AppraisalStatus.DeanIntervention));
        Assert.False(AppraisalWorkflow.CanTransition(AppraisalStatus.RejectedByFaculty, AppraisalStatus.ForwardedToHr));
        Assert.True(AppraisalWorkflow.CanTransition(AppraisalStatus.DeanIntervention, AppraisalStatus.ForwardedToHr));
    }

    [Fact]
    public void Acceptance_goes_straight_to_hr()
    {
        Assert.True(AppraisalWorkflow.CanTransition(AppraisalStatus.AcceptedByFaculty, AppraisalStatus.ForwardedToHr));
    }

    [Fact]
    public void Finalized_is_terminal()
    {
        Assert.True(AppraisalWorkflow.IsTerminal(AppraisalStatus.Finalized));
        Assert.Empty(AppraisalWorkflow.NextStates(AppraisalStatus.Finalized));
    }

    [Fact]
    public void Only_finalized_is_terminal()
    {
        var terminal = Enum.GetValues<AppraisalStatus>()
            .Where(AppraisalWorkflow.IsTerminal)
            .ToArray();

        Assert.Equal([AppraisalStatus.Finalized], terminal);
    }

    [Fact]
    public void Every_status_has_a_defined_transition_set()
    {
        foreach (var status in Enum.GetValues<AppraisalStatus>())
        {
            var next = AppraisalWorkflow.NextStates(status);

            Assert.NotNull(next);
            Assert.All(next, candidate => Assert.True(
                AppraisalWorkflow.CanTransition(status, candidate),
                $"{status} -> {candidate} must be permitted when it is listed as a next state."));
        }
    }

    [Fact]
    public void Happy_path_reaches_finalized()
    {
        AppraisalStatus[] path =
        [
            AppraisalStatus.Draft,
            AppraisalStatus.SubmittedToHod,
            AppraisalStatus.HodAssessmentCompleted,
            AppraisalStatus.AcceptedByFaculty,
            AppraisalStatus.ForwardedToHr,
            AppraisalStatus.HrModeration,
            AppraisalStatus.DeanApproval,
            AppraisalStatus.Normalization,
            AppraisalStatus.ViceChancellorReview,
            AppraisalStatus.Finalized
        ];

        for (var i = 0; i < path.Length - 1; i++)
        {
            Assert.True(
                AppraisalWorkflow.CanTransition(path[i], path[i + 1]),
                $"Expected {path[i]} -> {path[i + 1]} to be permitted.");
        }

        Assert.True(AppraisalWorkflow.IsTerminal(path[^1]));
    }
}
