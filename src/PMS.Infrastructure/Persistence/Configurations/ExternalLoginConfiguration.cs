using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PMS.Domain.Identity;

namespace PMS.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapping for <see cref="ExternalLogin"/>. The provider/subject pair is unique, which is what makes a
/// repeated provider sign-in resolve to the same user.
/// </summary>
public sealed class ExternalLoginConfiguration : IEntityTypeConfiguration<ExternalLogin>
{
    public void Configure(EntityTypeBuilder<ExternalLogin> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("ExternalLogins");
        builder.HasKey(login => login.Id);

        builder.Property(login => login.Provider).HasMaxLength(64).IsRequired();
        builder.Property(login => login.ProviderSubject).HasMaxLength(256).IsRequired();
        builder.Property(login => login.Email).HasMaxLength(320);

        builder.HasIndex(login => new { login.Provider, login.ProviderSubject }).IsUnique();
        builder.HasIndex(login => login.UserId);
    }
}
