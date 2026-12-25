using Badil.Domain.Common;
using Badil.Domain.Enums;

namespace Badil.Domain.Entities;

public sealed class Dispute : Entity
{
    public Guid DealId { get; private set; }

    public Guid RaisedByFactoryId { get; private set; }

    public string Reason { get; private set; } = string.Empty;

    public DisputeStatus Status { get; private set; }

    public DisputeResolution? Resolution { get; private set; }

    public string? ResolutionNotes { get; private set; }

    public Guid? ResolvedByUserId { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public DateTime? ResolvedAtUtc { get; private set; }

    private Dispute()
    {
    }

    public Dispute(
        Guid dealId,
        Guid raisedByFactoryId,
        string reason,
        DateTime createdAtUtc)
    {
        if (dealId == Guid.Empty || raisedByFactoryId == Guid.Empty)
        {
            throw new DomainException("Deal and factory are required.");
        }

        DealId = dealId;
        RaisedByFactoryId = raisedByFactoryId;
        Reason = Required(reason, nameof(Reason));
        Status = DisputeStatus.Open;
        CreatedAtUtc = EnsureUtc(createdAtUtc, nameof(CreatedAtUtc));
    }

    public void Resolve(
        Guid adminUserId,
        DisputeResolution resolution,
        string resolutionNotes,
        DateTime resolvedAtUtc)
    {
        if (Status != DisputeStatus.Open)
        {
            throw new DomainException("Dispute is not open.");
        }

        if (adminUserId == Guid.Empty)
        {
            throw new DomainException("Admin user is required.");
        }

        if (!Enum.IsDefined(resolution))
        {
            throw new DomainException("Invalid dispute resolution.");
        }

        var resolvedAt = EnsureUtc(resolvedAtUtc, nameof(resolvedAtUtc));

        if (resolvedAt < CreatedAtUtc)
        {
            throw new DomainException(
                "Resolution time cannot be before dispute creation.");
        }

        var notes = Required(resolutionNotes, nameof(ResolutionNotes));
        ResolvedByUserId = adminUserId;
        Resolution = resolution;
        ResolutionNotes = notes;
        ResolvedAtUtc = resolvedAt;
        Status = DisputeStatus.Resolved;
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
