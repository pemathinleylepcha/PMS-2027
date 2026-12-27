using PMS.Domain.Appraisals;

namespace PMS.UnitTests.Appraisals;

/// <summary>
/// Covers the ranking rule: a section scores B x W, the self appraisal never enters the total, a
/// disagreement beyond tolerance hands the section to the reviewer, and ties share a position.
/// </summary>
public sealed class AppraisalRankingTests
{
    private static readonly Guid UserId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    [Fact]
    public void Rank_scores_each_section_as_hod_times_weightage()
    {
        var rank = AppraisalRanking.Rank(UserId, "faculty@pms.local",
        [
            new RankedSectionInput("teaching", "Teaching", 19.8m, 20m, 25),
            new RankedSectionInput("research", "Research", 30m, 30m, 75)
        ]);

        Assert.Equal(2, rank.Sections.Count);
        Assert.Equal(5m, rank.Sections[0].Final);
        Assert.Equal(22.5m, rank.Sections[1].Final);
        Assert.Equal(27.5m, rank.Total);
        Assert.False(rank.NeedsReview);
    }

    [Fact]
    public void Rank_ignores_the_self_appraisal_in_the_total()
    {
        var withLowSelf = AppraisalRanking.Rank(UserId, "a@pms.local",
        [
            new RankedSectionInput("teaching", "Teaching", 5m, 20m, 100)
        ]);

        var withHighSelf = AppraisalRanking.Rank(UserId, "a@pms.local",
        [
            new RankedSectionInput("teaching", "Teaching", 20m, 20m, 100)
        ]);

        Assert.Equal(withLowSelf.Total, withHighSelf.Total);
        Assert.Equal(20m, withLowSelf.Total);
    }

    [Fact]
    public void Rank_uses_the_reviewer_when_the_two_appraisals_disagree()
    {
        var rank = AppraisalRanking.Rank(UserId, "a@pms.local",
        [
            new RankedSectionInput("teaching", "Teaching", 10m, 20m, 50)
        ],
        new Dictionary<string, decimal>(StringComparer.Ordinal) { ["teaching"] = 15m });

        var section = rank.Sections[0];

        Assert.True(section.Disagreed);
        Assert.Equal(15m, section.Reviewer);
        Assert.Equal(7.5m, section.Final);
        Assert.Equal("Reviewer", section.Source);
        Assert.True(rank.NeedsReview);
    }

    [Fact]
    public void Rank_keeps_the_hod_value_when_a_disagreement_has_no_reviewer_yet()
    {
        var rank = AppraisalRanking.Rank(UserId, "a@pms.local",
        [
            new RankedSectionInput("teaching", "Teaching", 10m, 20m, 50)
        ]);

        var section = rank.Sections[0];

        Assert.True(section.Disagreed);
        Assert.Null(section.Reviewer);
        Assert.Equal(10m, section.Final);
        Assert.Equal("Hod (awaiting reviewer)", section.Source);
    }

    [Fact]
    public void Rank_treats_a_gap_within_tolerance_as_agreement()
    {
        var rank = AppraisalRanking.Rank(UserId, "a@pms.local",
        [
            new RankedSectionInput("teaching", "Teaching", 19.8m, 20m, 100)
        ]);

        Assert.False(rank.Sections[0].Disagreed);
        Assert.False(rank.NeedsReview);
    }

    [Fact]
    public void Order_sorts_by_total_and_shares_a_position_on_a_tie()
    {
        var first = AppraisalRanking.Rank(Guid.NewGuid(), "first@pms.local",
            [new RankedSectionInput("s", "S", 20m, 20m, 100)]);
        var tied = AppraisalRanking.Rank(Guid.NewGuid(), "tied@pms.local",
            [new RankedSectionInput("s", "S", 20m, 20m, 100)]);
        var last = AppraisalRanking.Rank(Guid.NewGuid(), "last@pms.local",
            [new RankedSectionInput("s", "S", 10m, 10m, 100)]);

        var ordered = AppraisalRanking.Order([last, first, tied]);

        Assert.Equal(3, ordered.Count);
        Assert.Equal(1, ordered[0].Position);
        Assert.Equal(1, ordered[1].Position);
        Assert.Equal(3, ordered[2].Position);
        Assert.Equal("last@pms.local", ordered[2].Email);
    }
}
