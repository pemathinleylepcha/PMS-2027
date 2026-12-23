using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PMS.Domain.Identity;

namespace PMS.Infrastructure.Persistence.Configurations;

/// <summary>Mapping for <see cref="UserSession"/>. Sessions are listed per user, newest first.</summary>
public sealed class UserSessionConfiguration : IEntityTypeConfiguration<UserSession>
{
    public void Configure(EntityTypeBuilder<UserSession> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("UserSessions");
        builder.HasKey(session => session.Id);

        builder.Property(session => session.RevokedReason).HasMaxLength(64);
        builder.Property(session => session.IpAddress).HasMaxLength(64);
        builder.Property(session => session.UserAgent).HasMaxLength(512);

        builder.HasIndex(session => session.UserId);
    }
}
