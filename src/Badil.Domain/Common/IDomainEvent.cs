namespace Badil.Domain.Common;

/// <summary>
/// Marker contract for domain events raised by domain entities.
/// Events are dispatched by the Application/Infrastructure pipeline after commit.
/// </summary>
public interface IDomainEvent
{
    DateTime OccurredAtUtc { get; }
}
