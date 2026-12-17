using Badil.Domain.Common;
using Badil.Domain.Enums;

namespace Badil.Domain.Entities;

public sealed class Request : Entity
{
    public Guid FactoryId { get; private set; }

    public Guid CategoryId { get; private set; }

    public string Description { get; private set; } = string.Empty;

    public decimal Quantity { get; private set; }

    public MeasurementUnit Unit { get; private set; }

    // Retained as nullable for future use. The MVP does not collect or apply radius filtering.
    public int? RadiusKm { get; private set; }

    public RequestStatus Status { get; private set; }

    public LockReason? LockReason { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    private Request()
    {
    }

    public Request(
        Guid factoryId,
        Guid categoryId,
        string description,
        decimal quantity,
        MeasurementUnit unit,
        DateTime createdAtUtc,
        int? radiusKm = null)
    {
        if (factoryId == Guid.Empty || categoryId == Guid.Empty)
        {
            throw new DomainException("Factory and category are required.");
        }

        ValidateQuantity(quantity);
        ValidateUnit(unit);
        ValidateOptionalRadius(radiusKm);

        FactoryId = factoryId;
        CategoryId = categoryId;
        Description = Required(description);
        Quantity = quantity;
        Unit = unit;
        RadiusKm = radiusKm;
        Status = RequestStatus.Open;
        CreatedAtUtc = EnsureUtc(createdAtUtc, nameof(CreatedAtUtc));
    }

    public void UpdateDetails(
        string description,
        decimal quantity,
        MeasurementUnit unit)
    {
        EnsureStatus(RequestStatus.Open);
        ValidateQuantity(quantity);
        ValidateUnit(unit);

        Description = Required(description);
        Quantity = quantity;
        Unit = unit;
    }

    public void Close()
    {
        EnsureStatus(RequestStatus.Open);
        Status = RequestStatus.Closed;
    }

    public void Lock(LockReason reason)
    {
        EnsureStatus(RequestStatus.Open);

        if (!Enum.IsDefined(reason))
        {
            throw new DomainException("Invalid lock reason.");
        }

        LockReason = reason;
        Status = RequestStatus.Locked;
    }

    public void Unlock(LockReason expectedReason)
    {
        EnsureStatus(RequestStatus.Locked);

        if (LockReason != expectedReason)
        {
            throw new DomainException(
                $"Request is locked for {LockReason}; it cannot be unlocked as {expectedReason}.");
        }

        LockReason = null;
        Status = RequestStatus.Open;
    }

    private void EnsureStatus(RequestStatus expected)
    {
        if (Status != expected)
        {
            throw new DomainException($"Request must be in {expected} status.");
        }
    }

    private static void ValidateQuantity(decimal quantity)
    {
        if (quantity <= 0)
        {
            throw new DomainException("Requested quantity must be positive.");
        }
    }

    private static void ValidateUnit(MeasurementUnit unit)
    {
        if (!Enum.IsDefined(unit))
        {
            throw new DomainException("Invalid measurement unit.");
        }
    }

    private static void ValidateOptionalRadius(int? radiusKm)
    {
        if (radiusKm < 0)
        {
            throw new DomainException("Radius cannot be negative.");
        }
    }

    private static string Required(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new DomainException("Description is required.");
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
