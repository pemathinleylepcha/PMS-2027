using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PMS.Domain.Forms;

namespace PMS.Infrastructure.Persistence.Configurations;

/// <summary>Mapping for <see cref="FormSubmission"/>, indexed by template and by submitter.</summary>
public sealed class FormSubmissionConfiguration : IEntityTypeConfiguration<FormSubmission>
{
    public void Configure(EntityTypeBuilder<FormSubmission> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("FormSubmissions");
        builder.HasKey(submission => submission.Id);

        builder.Property(submission => submission.TemplateKey).HasMaxLength(100).IsRequired();
        builder.Property(submission => submission.SubmittedByEmail).HasMaxLength(320).IsRequired();
        builder.Property(submission => submission.DataJson).IsRequired();

        builder.HasIndex(submission => submission.TemplateId);
        builder.HasIndex(submission => submission.SubmittedByUserId);
    }
}
