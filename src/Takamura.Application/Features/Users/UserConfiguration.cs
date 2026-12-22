using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Takamura.Application.Features.Users;

public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users");
        builder.Property(u => u.Email).HasMaxLength(User.MaxEmailLength);

        // Not filtered by status: a deleted user keeps their subject, so they can't sign up again (UC-001: "User is disabled").
        builder.HasIndex(u => u.ExternalSubject).IsUnique();
    }
}
