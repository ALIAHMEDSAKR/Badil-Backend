using Badil.Domain.Common;
using Badil.Domain.Enums;

namespace Badil.Domain.Entities;

public sealed class Offer : Entity
{
    public Guid FactoryId { get; private set; }

    public Guid CategoryId { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string Description { get; private set; } = string.Empty;

    public decimal Quantity { get; private set; }

    public decimal RemainingQuantity { get; private set; }

    /// <summary>
    /// Zero means no minimum order is configured.
    /// </summary>
    public decimal MinOrderQuantity { get; private set; }

    public MeasurementUnit Unit { get; private set; }

    /// <summary>
    /// Asking price per unit in EGP. The agreed price is locked on Deal.
    /// </summary>
    public decimal AskingUnitPrice { get; private set; }

    public OfferStatus Status { get; private set; }

    public OfferStatus? StatusBeforeLock { get; private set; }

    public LockReason? LockReason { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public DateTime UpdatedAtUtc { get; private set; }

    // Map as a SQL Server rowversion in Infrastructure.
    public byte[] RowVersion { get; private set; } = [];

    private Offer()
    {
    }

    public Offer(
        Guid factoryId,
        Guid categoryId,
        string title,
        string description,
        decimal quantity,
        decimal minOrderQuantity,
        MeasurementUnit unit,
        decimal askingUnitPrice,
        DateTime createdAtUtc)
    {
        if (factoryId == Guid.Empty)
        {
            throw new DomainException("Factory ID is required.");
        }

        if (categoryId == Guid.Empty)
        {
            throw new DomainException("Category ID is required.");
        }

        ValidateQuantity(quantity);
        ValidateMinimumOrder(minOrderQuantity, quantity);
        ValidatePrice(askingUnitPrice);
        ValidateUnit(unit);

        FactoryId = factoryId;
        CategoryId = categoryId;
        Title = Required(title, nameof(Title));
        Description = Required(description, nameof(Description));
        Quantity = quantity;
        RemainingQuantity = quantity;
        MinOrderQuantity = minOrderQuantity;
        Unit = unit;
        AskingUnitPrice = askingUnitPrice;

        CreatedAtUtc = EnsureUtc(createdAtUtc, nameof(CreatedAtUtc));
        UpdatedAtUtc = CreatedAtUtc;
        Status = OfferStatus.Available;
    }

    public void UpdateDetails(
        string title,
        string description,
        decimal minOrderQuantity,
        decimal askingUnitPrice,
        DateTime updatedAtUtc)
    {
        EnsureStatus(OfferStatus.Available);

        var newTitle = Required(title, nameof(Title));
        var newDescription = Required(description, nameof(Description));
        ValidateMinimumOrder(minOrderQuantity, Quantity);
        ValidatePrice(askingUnitPrice);
        ValidateUpdateTime(updatedAtUtc);

        Title = newTitle;
        Description = newDescription;
        MinOrderQuantity = minOrderQuantity;
        AskingUnitPrice = askingUnitPrice;
        UpdatedAtUtc = updatedAtUtc;
    }

    public void ValidateOrderQuantity(decimal quantity)
    {
        EnsureStatus(OfferStatus.Available);

        if (quantity <= 0)
        {
            throw new DomainException("Order quantity must be positive.");
        }

        if (MinOrderQuantity > 0 && quantity < MinOrderQuantity)
        {
            throw new DomainException("Quantity is below the minimum order quantity.");
        }

        if (quantity > RemainingQuantity)
        {
            throw new DomainException("Not enough remaining quantity.");
        }
    }

    public void Reserve(decimal quantity, DateTime updatedAtUtc)
    {
        ValidateOrderQuantity(quantity);
        ValidateUpdateTime(updatedAtUtc);
        RemainingQuantity -= quantity;

        // Positive uncommitted stock stays Available; zero stock with active reservations is Reserved.
        Status = RemainingQuantity == 0
            ? OfferStatus.Reserved
            : OfferStatus.Available;

        UpdatedAtUtc = updatedAtUtc;
    }

    /// <summary>
    /// Application must call this only for a Deal whose reservation is awaiting release.
    /// Offer and Deal updates must be committed atomically.
    /// </summary>
    public void Release(decimal quantity, DateTime updatedAtUtc)
    {
        var underlyingStatus = StatusBeforeLock ?? Status;
        if (underlyingStatus != OfferStatus.Available && underlyingStatus != OfferStatus.Reserved)
        {
            throw new DomainException(
                "Quantity cannot be released from the current offer status.");
        }

        if (quantity <= 0)
        {
            throw new DomainException("Released quantity must be positive.");
        }

        var allocatedQuantity = Quantity - RemainingQuantity;

        if (quantity > allocatedQuantity)
        {
            throw new DomainException(
                "Released quantity exceeds the quantity currently allocated.");
        }

        ValidateUpdateTime(updatedAtUtc);
        RemainingQuantity += quantity;
        SetInventoryStatus(OfferStatus.Available);
        UpdatedAtUtc = updatedAtUtc;
    }

    // The completion handler checks other outstanding reservations in the same transaction.
    public void ApplyDealCompletion(Deal completedDeal, bool hasOtherReservations, DateTime updatedAtUtc)
    {
        if (completedDeal.OfferId != Id || completedDeal.Status != DealStatus.Completed)
            throw new DomainException("A completed deal for this offer is required.");

        ValidateUpdateTime(updatedAtUtc);
        if (updatedAtUtc < completedDeal.CompletedAtUtc)
            throw new DomainException("Stock cannot be settled before completion.");

        if (!hasOtherReservations && RemainingQuantity == 0 &&
            (StatusBeforeLock ?? Status) == OfferStatus.Reserved)
        {
            SetInventoryStatus(OfferStatus.Sold);
            UpdatedAtUtc = updatedAtUtc;
        }
    }

    private void SetInventoryStatus(OfferStatus status)
    {
        if (Status == OfferStatus.Locked)
            StatusBeforeLock = status;
        else
            Status = status;
    }

    /// <summary>
    /// Closing is allowed only when there is no non-terminal Deal, including Proposed.
    /// The Application layer supplies the result of that cross-aggregate check.
    /// </summary>
    public void Close(bool hasNonTerminalDeals, DateTime updatedAtUtc)
    {
        EnsureStatus(OfferStatus.Available);

        if (hasNonTerminalDeals)
        {
            throw new DomainException(
                "An offer cannot be closed while a non-terminal Deal exists.");
        }

        ValidateUpdateTime(updatedAtUtc);
        Status = OfferStatus.Closed;
        UpdatedAtUtc = updatedAtUtc;
    }

    /// <summary>
    /// Suspension applies to available stock. Moderation preserves the underlying listing state.
    /// </summary>
    public void Lock(LockReason reason, DateTime updatedAtUtc)
    {
        // An admin may replace a suspension lock with a moderation lock.
        var replacingSuspension = LockReason == Enums.LockReason.OwnerSuspended &&
            reason == Enums.LockReason.Moderation;
        if ((Status == OfferStatus.Locked && !replacingSuspension) ||
            (reason == Enums.LockReason.OwnerSuspended && Status != OfferStatus.Available))
        {
            throw new DomainException("Listing cannot be locked for this reason in its current state.");
        }

        if (!Enum.IsDefined(reason))
        {
            throw new DomainException("Invalid lock reason.");
        }

        ValidateUpdateTime(updatedAtUtc);
        StatusBeforeLock ??= Status;
        LockReason = reason;
        Status = OfferStatus.Locked;
        UpdatedAtUtc = updatedAtUtc;
    }

    /// <summary>
    /// The caller must specify the lock reason it is authorized to clear.
    /// Reactivation must pass OwnerSuspended and must never clear Moderation locks.
    /// </summary>
    public void Unlock(LockReason expectedReason, DateTime updatedAtUtc)
    {
        EnsureStatus(OfferStatus.Locked);

        if (LockReason != expectedReason)
        {
            throw new DomainException(
                $"Offer is locked for {LockReason}; it cannot be unlocked as {expectedReason}.");
        }

        ValidateUpdateTime(updatedAtUtc);
        Status = StatusBeforeLock!.Value;
        StatusBeforeLock = null;
        LockReason = null;
        UpdatedAtUtc = updatedAtUtc;
    }

    private void ValidateUpdateTime(DateTime updatedAtUtc)
    {
        EnsureUtc(updatedAtUtc, nameof(updatedAtUtc));
        if (updatedAtUtc < UpdatedAtUtc)
            throw new DomainException("Offer update cannot predate the previous change.");
    }

    private void EnsureStatus(OfferStatus expected)
    {
        if (Status != expected)
        {
            throw new DomainException($"Offer must be in {expected} status.");
        }
    }

    private static void ValidateQuantity(decimal quantity)
    {
        if (quantity <= 0)
        {
            throw new DomainException("Offer quantity must be greater than zero.");
        }
    }

    private static void ValidateMinimumOrder(decimal minimum, decimal maximum)
    {
        if (minimum < 0 || minimum > maximum)
        {
            throw new DomainException(
                "Minimum order must be between zero and the offer quantity.");
        }
    }

    private static void ValidatePrice(decimal price)
    {
        if (price < 0)
        {
            throw new DomainException("Asking price cannot be negative.");
        }
    }

    private static void ValidateUnit(MeasurementUnit unit)
    {
        if (!Enum.IsDefined(unit))
        {
            throw new DomainException("Invalid measurement unit.");
        }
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
