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

    public LockReason? LockReason { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public DateTime UpdatedAtUtc { get; private set; }

    // Configured as a SQL Server rowversion concurrency token by Infrastructure.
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

        Title = Required(title, nameof(Title));
        Description = Required(description, nameof(Description));
        ValidateMinimumOrder(minOrderQuantity, RemainingQuantity);
        ValidatePrice(askingUnitPrice);

        MinOrderQuantity = minOrderQuantity;
        AskingUnitPrice = askingUnitPrice;
        UpdatedAtUtc = EnsureUtc(updatedAtUtc, nameof(updatedAtUtc));
    }

    /// <summary>
    /// Called in the same database transaction that accepts the corresponding Deal.
    /// A Proposed Deal must never reserve stock.
    /// </summary>
    public void Reserve(decimal quantity, DateTime updatedAtUtc)
    {
        EnsureStatus(OfferStatus.Available);

        if (quantity <= 0)
        {
            throw new DomainException("Reserved quantity must be positive.");
        }

        if (MinOrderQuantity > 0 && quantity < MinOrderQuantity)
        {
            throw new DomainException("Quantity is below the minimum order quantity.");
        }

        if (quantity > RemainingQuantity)
        {
            throw new DomainException("Not enough remaining quantity.");
        }

        RemainingQuantity -= quantity;

        // Positive uncommitted stock stays Available; zero stock with active reservations is Reserved.
        Status = RemainingQuantity == 0
            ? OfferStatus.Reserved
            : OfferStatus.Available;

        UpdatedAtUtc = EnsureUtc(updatedAtUtc, nameof(updatedAtUtc));
    }

    /// <summary>
    /// Application must call this only for a Deal whose reservation is awaiting release.
    /// Offer and Deal updates must be committed atomically.
    /// </summary>
    public void Release(decimal quantity, DateTime updatedAtUtc)
    {
        if (Status != OfferStatus.Available && Status != OfferStatus.Reserved)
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

        RemainingQuantity += quantity;
        Status = OfferStatus.Available;
        UpdatedAtUtc = EnsureUtc(updatedAtUtc, nameof(updatedAtUtc));
    }

    /// <summary>
    /// Mark Sold only after all quantity has been allocated and every related Deal is terminal.
    /// hasActiveDeals is determined by the Application query in the same transaction.
    /// </summary>
    public void MarkSold(bool hasActiveDeals, DateTime updatedAtUtc)
    {
        if (Status != OfferStatus.Reserved || RemainingQuantity != 0)
        {
            throw new DomainException(
                "An offer can be sold only when no uncommitted quantity remains.");
        }

        if (hasActiveDeals)
        {
            throw new DomainException(
                "An offer cannot be marked Sold while any related Deal is still active.");
        }

        Status = OfferStatus.Sold;
        UpdatedAtUtc = EnsureUtc(updatedAtUtc, nameof(updatedAtUtc));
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

        Status = OfferStatus.Closed;
        UpdatedAtUtc = EnsureUtc(updatedAtUtc, nameof(updatedAtUtc));
    }

    /// <summary>
    /// Suspension/moderation locks apply only to Available offers.
    /// Reserved offers remain reserved; their Deals are flagged for admin review instead.
    /// </summary>
    public void Lock(LockReason reason, DateTime updatedAtUtc)
    {
        EnsureStatus(OfferStatus.Available);

        if (!Enum.IsDefined(reason))
        {
            throw new DomainException("Invalid lock reason.");
        }

        LockReason = reason;
        Status = OfferStatus.Locked;
        UpdatedAtUtc = EnsureUtc(updatedAtUtc, nameof(updatedAtUtc));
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

        LockReason = null;
        Status = OfferStatus.Available;
        UpdatedAtUtc = EnsureUtc(updatedAtUtc, nameof(updatedAtUtc));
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
