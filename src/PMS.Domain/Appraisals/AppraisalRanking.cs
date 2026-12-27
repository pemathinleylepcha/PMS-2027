namespace PMS.Domain.Appraisals;

/// <summary>
/// One section's ranked result. <see cref="Self"/> is the faculty member's own appraisal (A),
/// <see cref="Hod"/> is the Head of Department's appraisal of the same section (B), and
/// <see cref="Weightage"/> is the section's weight percentage (W). <see cref="Final"/> is B x W.
/// </summary>
public sealed record RankedSection(
    string SectionId,
    string Title,
    decimal Self,
    decimal Hod,
    int Weightage,
    decimal Final,
    bool Disagreed,
    decimal? Reviewer,
    string Source)
{
    /// <summary>Difference between the two appraisals, always positive.</summary>
    public decimal Gap => Math.Abs(Hod - Self);
}

/// <summary>
/// A faculty member's ranked appraisal: every section plus the total that orders the ranking.
/// </summary>
public sealed record AppraisalRank(
    Guid UserId,
    string Email,
    IReadOnlyList<RankedSection> Sections,
    decimal Total,
    int Position)
{
    /// <summary>True when any section needed a reviewer to settle a disagreement.</summary>
    public bool NeedsReview => Sections.Any(section => section.Disagreed);
}

/// <summary>
/// The ranking rule, fixed and deliberately simple: a section scores B x W, where B is the Head of
/// Department's appraisal and W is the section weightage. The faculty member's own appraisal (A) is
/// carried alongside for comparison but never enters the total; it exists so a disagreement can be
/// seen. When A and B differ by more than the tolerance, the reviewer's value (R) replaces B.
/// </summary>
public static class AppraisalRanking
{
    /// <summary>
    /// Points of difference between A and B that are treated as agreement. A gap at or below this is
    /// rounding, not a dispute, so no reviewer is involved.
    /// </summary>
    public const decimal DisagreementTolerance = 0.5m;

    /// <summary>
    /// Ranks one faculty member. <paramref name="reviewerScores"/> supplies R per section id and is
    /// only consulted for sections where A and B disagree.
    /// </summary>
    public static AppraisalRank Rank(
        Guid userId,
        string email,
        IReadOnlyList<RankedSectionInput> sections,
        IReadOnlyDictionary<string, decimal>? reviewerScores = null)
    {
        ArgumentNullException.ThrowIfNull(sections);

        var ranked = new List<RankedSection>(sections.Count);

        foreach (var section in sections)
        {
            var disagreed = Math.Abs(section.Hod - section.Self) > DisagreementTolerance;
            decimal? reviewer = null;
            var basis = section.Hod;
            var source = "Hod";

            if (disagreed && reviewerScores is not null && reviewerScores.TryGetValue(section.SectionId, out var value))
            {
                reviewer = value;
                basis = value;
                source = "Reviewer";
            }
            else if (disagreed)
            {
                source = "Hod (awaiting reviewer)";
            }

            var final = basis * section.Weightage / 100m;

            ranked.Add(new RankedSection(
                section.SectionId,
                section.Title,
                section.Self,
                section.Hod,
                section.Weightage,
                final,
                disagreed,
                reviewer,
                source));
        }

        return new AppraisalRank(userId, email, ranked, ranked.Sum(item => item.Final), 0);
    }

    /// <summary>
    /// Orders ranks by total, highest first, and assigns positions. Ties share a position, so two equal
    /// totals both read first and the next distinct total is third.
    /// </summary>
    public static IReadOnlyList<AppraisalRank> Order(IReadOnlyList<AppraisalRank> ranks)
    {
        ArgumentNullException.ThrowIfNull(ranks);

        var ordered = ranks.OrderByDescending(rank => rank.Total).ToList();
        var result = new List<AppraisalRank>(ordered.Count);
        var position = 0;
        decimal? previous = null;

        for (var index = 0; index < ordered.Count; index++)
        {
            var rank = ordered[index];

            if (previous is null || rank.Total != previous)
            {
                position = index + 1;
                previous = rank.Total;
            }

            result.Add(rank with { Position = position });
        }

        return result;
    }
}

/// <summary>The three inputs a section needs before it can be ranked.</summary>
public sealed record RankedSectionInput(
    string SectionId,
    string Title,
    decimal Self,
    decimal Hod,
    int Weightage);
