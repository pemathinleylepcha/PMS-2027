using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PMS.Domain.Identity;

namespace PMS.Infrastructure.Persistence.Configurations;

/// <summary>Mapping for <see cref="LoginLinkToken"/>. Only the hash is stored, and it is unique.</summary>
public sealed class LoginLinkTokenConfiguration : IEntityTypeConfiguration<LoginLinkToken>
{
    public void Configure(EntityTypeBuilder<LoginLinkToken> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("LoginLinkTokens");
        builder.HasKey(token => token.Id);

        builder.Property(token => token.Email).HasMaxLength(320).IsRequired();
        builder.Property(token => token.TokenHash).HasMaxLength(64).IsRequired();
        builder.Property(token => token.RequestedIpAddress).HasMaxLength(64);
        builder.Property(token => token.RequestedUserAgent).HasMaxLength(512);

        builder.HasIndex(token => token.TokenHash).IsUnique();
        builder.HasIndex(token => token.UserId);
    }
}
