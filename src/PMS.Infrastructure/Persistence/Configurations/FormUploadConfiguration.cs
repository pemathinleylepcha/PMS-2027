using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PMS.Domain.Forms;

namespace PMS.Infrastructure.Persistence.Configurations;

/// <summary>Mapping for <see cref="FormUpload"/>, indexed by uploader.</summary>
public sealed class FormUploadConfiguration : IEntityTypeConfiguration<FormUpload>
{
    public void Configure(EntityTypeBuilder<FormUpload> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("FormUploads");
        builder.HasKey(upload => upload.Id);

        builder.Property(upload => upload.FileName).HasMaxLength(255).IsRequired();
        builder.Property(upload => upload.ContentType).HasMaxLength(200).IsRequired();
        builder.Property(upload => upload.StoredName).HasMaxLength(100).IsRequired();
        builder.Property(upload => upload.UploadedByEmail).HasMaxLength(320).IsRequired();

        builder.HasIndex(upload => upload.UploadedByUserId);
        builder.HasIndex(upload => upload.StoredName).IsUnique();
    }
}
