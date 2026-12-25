using Badil.Domain.Common;
using Badil.Domain.Enums;

namespace Badil.Domain.Entities;

public sealed class Notification : Entity
{
    public Guid UserId { get; private set; }

    public NotificationType Type { get; private set; }

    /// <summary>
    /// Stable key used with UserId for database-level deduplication on retries.
    /// </summary>
    public string EventKey { get; private set; } = string.Empty;

    public string Title { get; private set; } = string.Empty;

    public string Body { get; private set; } = string.Empty;

    public string? RelatedEntityType { get; private set; }

    public Guid? RelatedEntityId { get; private set; }

    /// <summary>
    /// Internal application route only; external URLs are rejected.
    /// </summary>
    public string? DeepLink { get; private set; }

    public bool IsRead { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    private Notification()
    {
    }

    public Notification(
        Guid userId,
        NotificationType type,
        string eventKey,
        string title,
        string body,
        string? relatedEntityType,
        Guid? relatedEntityId,
        string? deepLink,
        DateTime createdAtUtc)
    {
        if (userId == Guid.Empty)
        {
            throw new DomainException("User ID is required.");
        }

        if (!Enum.IsDefined(type))
        {
            throw new DomainException("Invalid notification type.");
        }

        if (relatedEntityId == Guid.Empty)
        {
            throw new DomainException("Related entity ID cannot be empty.");
        }

        if (relatedEntityId.HasValue &&
            string.IsNullOrWhiteSpace(relatedEntityType))
        {
            throw new DomainException(
                "Related entity type is required when a related entity ID is provided.");
        }

        UserId = userId;
        Type = type;
        EventKey = Required(eventKey, nameof(EventKey));
        Title = Required(title, nameof(Title));
        Body = Required(body, nameof(Body));
        RelatedEntityType = Optional(relatedEntityType);
        RelatedEntityId = relatedEntityId;
        DeepLink = ValidateDeepLink(deepLink);
        CreatedAtUtc = EnsureUtc(createdAtUtc, nameof(CreatedAtUtc));
        IsRead = false;
    }

    public void MarkRead()
    {
        IsRead = true;
    }

    private static string Required(string value, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new DomainException($"{field} is required.");
        }

        return value.Trim();
    }

    private static string? Optional(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static string? ValidateDeepLink(string? deepLink)
    {
        var normalized = Optional(deepLink);

        if (normalized is null)
        {
            return null;
        }

        if (!normalized.StartsWith('/') || normalized.StartsWith("//") ||
            normalized.Contains((char)92) || normalized.Any(char.IsControl))
        {
            throw new DomainException(
                "Notification deep link must be an internal application path.");
        }

        return normalized;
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
