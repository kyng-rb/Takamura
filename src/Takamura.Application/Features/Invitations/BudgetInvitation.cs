using System.Security.Cryptography;
using System.Text;
using FluentResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Takamura.Application.Common;
using Takamura.Application.Features.Budgets;

namespace Takamura.Application.Features.Invitations;

/// <summary>What is stored. Expired is not stored: it is a pending invitation past its expiry (UC-003 A2).</summary>
public enum InvitationState
{
    Pending,
    Accepted,
    Declined,
    Cancelled,
}

/// <summary>What the owner sees (UC-003).</summary>
public enum InvitationStatus
{
    Pending,
    Expired,
    Accepted,
    Declined,
    Cancelled,
}

/// <summary>
/// An owner's offer of a role in a budget (UC-003). Whoever holds the token may accept it once (UC-004); the email only stops
/// duplicates and tells the owner who was invited. Only the SHA-256 of the token is kept.
/// </summary>
public sealed class BudgetInvitation : EntityBase, IBudgetRow
{
    public const int Days = 7;

    private BudgetInvitation(int budgetId, string email, BudgetRole role, byte[] tokenHash, DateTime expiresAt)
    {
        BudgetId = budgetId;
        Email = email;
        Role = role;
        TokenHash = tokenHash;
        ExpiresAt = expiresAt;
        State = InvitationState.Pending;
    }

    public int BudgetId { get; private set; }

    public Budget Budget { get; private set; } = null!;

    public string Email { get; private set; }

    public BudgetRole Role { get; private set; }

    public byte[] TokenHash { get; private set; }

    public DateTime ExpiresAt { get; private set; }

    public InvitationState State { get; private set; }

    /// <summary>A new invitation and the token to hand to the person; the token is not kept.</summary>
    public static (BudgetInvitation Invitation, string Token) Create(int budgetId, string email, BudgetRole role, DateTime now)
    {
        var token = Base64Url(RandomNumberGenerator.GetBytes(32));
        return (new BudgetInvitation(budgetId, email, role, Hash(token), now.AddDays(Days)), token);
    }

    public static byte[] Hash(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));

    /// <summary>UC-004: only a pending invitation that has not expired can be answered.</summary>
    public bool IsOpen(DateTime now) => State == InvitationState.Pending && ExpiresAt > now;

    /// <summary>UC-004 A2: whoever accepted it is the last one who changed it.</summary>
    public bool WasAcceptedBy(int? userId) => State == InvitationState.Accepted && userId is not null && LastUpdatedByUserId == userId;

    public void Accept() => State = InvitationState.Accepted;

    public void Decline() => State = InvitationState.Declined;

    public InvitationStatus StatusAt(DateTime now) => State switch
    {
        InvitationState.Pending when ExpiresAt <= now => InvitationStatus.Expired,
        _ => Enum.Parse<InvitationStatus>(State.ToString()),
    };

    /// <summary>A1: cancelling a pending (or expired) invitation, or one already cancelled, ends the same.</summary>
    public Result Cancel()
    {
        if (State is InvitationState.Accepted or InvitationState.Declined)
        {
            return Result.Fail("Invitation is not pending");
        }

        State = InvitationState.Cancelled;
        return Result.Ok();
    }

    private static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}

public sealed class BudgetInvitationConfiguration : IEntityTypeConfiguration<BudgetInvitation>
{
    public void Configure(EntityTypeBuilder<BudgetInvitation> builder)
    {
        builder.ToTable("BudgetInvitations");
        builder.Property(i => i.TokenHash).HasMaxLength(32).IsFixedLength();
        builder.HasOne(i => i.Budget).WithMany().HasForeignKey(i => i.BudgetId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(i => i.TokenHash).IsUnique();
        builder.HasIndex(i => new { i.BudgetId, i.Email });
    }
}
