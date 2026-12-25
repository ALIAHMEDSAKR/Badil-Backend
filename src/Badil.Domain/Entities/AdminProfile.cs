using Badil.Domain.Common;

namespace Badil.Domain.Entities;

/// <summary>
/// Optional one-to-one profile for an Identity user with the Admin role.
/// Admin accounts are provisioned/invited; they are not factory accounts.
/// </summary>
public sealed class AdminProfile
{
    // Shared primary key with the Identity user.
    public Guid UserId { get; private set; }

    public string FullName { get; private set; } = string.Empty;

    public bool IsOwner { get; private set; }

    public bool MustChangePassword { get; private set; }

    public Guid? InvitedByUserId { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    private AdminProfile()
    {
    }

    public AdminProfile(
        Guid userId,
        string fullName,
        bool isOwner,
        bool mustChangePassword,
        Guid? invitedByUserId,
        DateTime createdAtUtc)
    {
        if (userId == Guid.Empty)
        {
            throw new DomainException("Admin user ID is required.");
        }

        if (invitedByUserId == Guid.Empty)
        {
            throw new DomainException("Inviter ID cannot be empty.");
        }

        if (invitedByUserId == userId)
        {
            throw new DomainException("An admin cannot invite himself.");
        }

        if (isOwner && invitedByUserId.HasValue)
        {
            throw new DomainException(
                "The seeded owner admin cannot have an inviter.");
        }

        if (!isOwner && !invitedByUserId.HasValue)
        {
            throw new DomainException(
                "Non-owner admin accounts must be invited by the owner.");
        }

        if (isOwner && !mustChangePassword)
            throw new DomainException("The seeded owner must change the initial password.");

        UserId = userId;
        FullName = Required(fullName, nameof(FullName));
        IsOwner = isOwner;
        MustChangePassword = mustChangePassword;
        InvitedByUserId = invitedByUserId;
        CreatedAtUtc = EnsureUtc(createdAtUtc, nameof(CreatedAtUtc));
    }

    public void UpdateFullName(string fullName)
    {
        FullName = Required(fullName, nameof(FullName));
    }

    public void MarkPasswordChanged()
    {
        MustChangePassword = false;
    }

    private static string Required(string value, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new DomainException($"{field} is required.");
        }

        return value.Trim();
    }

    private static DateTime EnsureUtc(DateTime value, string field)
    {
        if (value.Kind != DateTimeKind.Utc)
        {
            throw new DomainException($"{field} must be UTC.");
        }

        return value;
    }
}
