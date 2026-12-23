using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PMS.Domain.Forms;

namespace PMS.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapping for <see cref="FormTemplate"/>. A key may be reused across versions but not within one, so
/// the unique index is on the pair.
/// </summary>
public sealed class FormTemplateConfiguration : IEntityTypeConfiguration<FormTemplate>
{
    public void Configure(EntityTypeBuilder<FormTemplate> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("FormTemplates");
        builder.HasKey(template => template.Id);

        builder.Property(template => template.Key).HasMaxLength(100).IsRequired();
        builder.Property(template => template.Title).HasMaxLength(200).IsRequired();
        builder.Property(template => template.Description).HasMaxLength(2000).IsRequired();
        builder.Property(template => template.SchemaJson).IsRequired();
        builder.Property(template => template.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(template => template.CreatedBy).HasMaxLength(320);
        builder.Property(template => template.ModifiedBy).HasMaxLength(320);

        builder.HasIndex(template => new { template.Key, template.Version }).IsUnique();
    }
}
