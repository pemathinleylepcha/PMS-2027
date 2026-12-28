using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PMS.Domain.Identity;

namespace PMS.Infrastructure.Persistence.Configurations;

/// <summary>Mapping for <see cref="User"/>. The normalised email is the natural key for lookups.</summary>
public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("Users");
        builder.HasKey(user => user.Id);

        builder.Property(user => user.Email).HasMaxLength(320).IsRequired();
        builder.Property(user => user.NormalizedEmail).HasMaxLength(320).IsRequired();
        builder.Property(user => user.DisplayName).HasMaxLength(200).IsRequired();
        builder.Property(user => user.MapperCode).HasMaxLength(32);
        builder.Property(user => user.CreatedBy).HasMaxLength(320);
        builder.Property(user => user.ModifiedBy).HasMaxLength(320);

        builder.HasIndex(user => user.NormalizedEmail).IsUnique();
    }
}
