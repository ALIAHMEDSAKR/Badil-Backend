using Badil.Domain.Common;
using Badil.Domain.Enums;
using Badil.Domain.Events;

namespace Badil.Domain.Entities;

public sealed class Deal : Entity
{
    public Guid OfferId { get; private set; }

    public Guid? RequestId { get; private set; }

    public Guid SellerFactoryId { get; private set; }

    public Guid BuyerFactoryId { get; private set; }

    public decimal Quantity { get; private set; }

    public MeasurementUnit Unit { get; private set; }

    public decimal AgreedUnitPrice { get; private set; }

    public decimal TotalAmount { get; private set; }

    public decimal DistanceKm { get; private set; }

    public decimal TransportEstimate { get; private set; }

    public DealStatus Status { get; private set; }

    // Deadlines are based on PlatformSetting values supplied by Application.
    public DateTime ProposalExpiresAtUtc { get; private set; }

    public DateTime? DepositDeadlineUtc { get; private set; }

    public DateTime? ShippingDeadlineUtc { get; private set; }

    public DateTime? InspectionDeadlineUtc { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public DateTime? AcceptedAtUtc { get; private set; }

    public DateTime? EscrowFundedAtUtc { get; private set; }

    public DateTime? ShippedAtUtc { get; private set; }

    public DateTime? DeliveredAtUtc { get; private set; }

    public DateTime? CompletedAtUtc { get; private set; }

    public DateTime? CancelledAtUtc { get; private set; }

    public DateTime? RefundedAtUtc { get; private set; }

    // A successful Accept reserves the offer quantity in the same DB transaction.
    public DateTime? InventoryReservedAtUtc { get; private set; }

    // Set in the same transaction that restores quantity to Offer.
    public DateTime? InventoryReleasedAtUtc { get; private set; }

    public bool NeedsInventoryReservationRelease =>
        InventoryReservedAtUtc.HasValue &&
        !InventoryReleasedAtUtc.HasValue &&
        (Status == DealStatus.Cancelled || Status == DealStatus.Refunded);

    public bool IsTerminal =>
        Status == DealStatus.Completed ||
        Status == DealStatus.Refunded ||
        Status == DealStatus.Cancelled;

    public bool IsUnderAdminReview { get; private set; }

    public string? AdminReviewReason { get; private set; }

    public DealReviewDecision? AdminReviewDecision { get; private set; }

    public string? AdminReviewNotes { get; private set; }

    public Guid? AdminReviewedByUserId { get; private set; }

    public DateTime? AdminReviewedAtUtc { get; private set; }

    public string? CancelReason { get; private set; }

    // Configured as SQL Server rowversion concurrency token by Infrastructure.
    public byte[] RowVersion { get; private set; } = [];

    private Deal()
    {
    }

    public Deal(
        Guid offerId,
        Guid? requestId,
        Guid sellerFactoryId,
        Guid buyerFactoryId,
        decimal quantity,
        MeasurementUnit unit,
        decimal agreedUnitPrice,
        decimal distanceKm,
        decimal transportEstimate,
        DateTime createdAtUtc,
        DateTime proposalExpiresAtUtc)
    {
        if (offerId == Guid.Empty)
        {
            throw new DomainException("Offer ID is required.");
        }

        if (requestId == Guid.Empty)
        {
            throw new DomainException("Request ID cannot be empty.");
        }

        if (sellerFactoryId == Guid.Empty || buyerFactoryId == Guid.Empty)
        {
            throw new DomainException("Both factories are required.");
        }

        if (sellerFactoryId == buyerFactoryId)
        {
            throw new DomainException("A factory cannot trade with itself.");
        }

        if (quantity <= 0)
        {
            throw new DomainException("Deal quantity must be positive.");
        }

        if (!Enum.IsDefined(unit))
        {
            throw new DomainException("Invalid measurement unit.");
        }

        if (agreedUnitPrice < 0)
        {
            throw new DomainException("Unit price cannot be negative.");
        }

        if (distanceKm < 0 || transportEstimate < 0)
        {
            throw new DomainException(
                "Distance and transport estimate cannot be negative.");
        }

        var createdAt = EnsureUtc(createdAtUtc, nameof(createdAtUtc));
        var proposalExpiresAt = EnsureUtc(
            proposalExpiresAtUtc,
            nameof(proposalExpiresAtUtc));

        if (proposalExpiresAt <= createdAt)
        {
            throw new DomainException(
                "Proposal expiry must be after deal creation.");
        }

        OfferId = offerId;
        RequestId = requestId;
        SellerFactoryId = sellerFactoryId;
        BuyerFactoryId = buyerFactoryId;
        Quantity = quantity;
        Unit = unit;
        AgreedUnitPrice = decimal.Round(
            agreedUnitPrice,
            2,
            MidpointRounding.AwayFromZero);

        // Never accept a client-supplied total.
        TotalAmount = decimal.Round(
            quantity * AgreedUnitPrice,
            2,
            MidpointRounding.AwayFromZero);

        DistanceKm = distanceKm;
        TransportEstimate = decimal.Round(
            transportEstimate,
            2,
            MidpointRounding.AwayFromZero);

        CreatedAtUtc = createdAt;
        ProposalExpiresAtUtc = proposalExpiresAt;
        Status = DealStatus.Proposed;
    }

    /// <summary>
    /// Application must call Offer.Reserve and this method inside the same transaction.
    /// Proposed Deals never reserve stock.
    /// </summary>
    public void Accept(DateTime acceptedAtUtc, DateTime depositDeadlineUtc)
    {
        EnsureNotUnderAdminReview();
        EnsureStatus(DealStatus.Proposed);

        var acceptedAt = EnsureUtc(acceptedAtUtc, nameof(acceptedAtUtc));
        var depositDeadline = EnsureUtc(
            depositDeadlineUtc,
            nameof(depositDeadlineUtc));

        if (acceptedAt > ProposalExpiresAtUtc)
        {
            throw new DomainException("The proposal has expired.");
        }

        if (depositDeadline <= acceptedAt)
        {
            throw new DomainException(
                "Deposit deadline must be after acceptance.");
        }

        AcceptedAtUtc = acceptedAt;
        DepositDeadlineUtc = depositDeadline;
        InventoryReservedAtUtc = acceptedAt;
        Status = DealStatus.Accepted;
    }

    /// <summary>
    /// Call only after the simulated/provider Hold succeeds. The Escrow row and Deal
    /// transition must be committed in the same transaction.
    /// </summary>
    public void MarkEscrowFunded(
        DateTime fundedAtUtc,
        DateTime shippingDeadlineUtc)
    {
        EnsureNotUnderAdminReview();
        EnsureStatus(DealStatus.Accepted);

        var fundedAt = EnsureUtc(fundedAtUtc, nameof(fundedAtUtc));
        var shippingDeadline = EnsureUtc(
            shippingDeadlineUtc,
            nameof(shippingDeadlineUtc));

        if (DepositDeadlineUtc.HasValue &&
            fundedAt > DepositDeadlineUtc.Value)
        {
            throw new DomainException("The deposit window has expired.");
        }

        if (shippingDeadline <= fundedAt)
        {
            throw new DomainException(
                "Shipping deadline must be after escrow funding.");
        }

        EscrowFundedAtUtc = fundedAt;
        ShippingDeadlineUtc = shippingDeadline;
        Status = DealStatus.EscrowFunded;
    }

    public void MarkShipped(DateTime shippedAtUtc)
    {
        EnsureNotUnderAdminReview();
        EnsureStatus(DealStatus.EscrowFunded);

        var shippedAt = EnsureUtc(shippedAtUtc, nameof(shippedAtUtc));

        ShippedAtUtc = shippedAt;
        Status = DealStatus.Shipped;
    }

    public void ConfirmDelivery(
        DateTime deliveredAtUtc,
        DateTime inspectionDeadlineUtc)
    {
        EnsureNotUnderAdminReview();
        EnsureStatus(DealStatus.Shipped);

        var deliveredAt = EnsureUtc(deliveredAtUtc, nameof(deliveredAtUtc));
        var inspectionDeadline = EnsureUtc(
            inspectionDeadlineUtc,
            nameof(inspectionDeadlineUtc));

        if (ShippedAtUtc.HasValue && deliveredAt < ShippedAtUtc.Value)
        {
            throw new DomainException(
                "Delivery time cannot be before shipment time.");
        }

        if (inspectionDeadline <= deliveredAt)
        {
            throw new DomainException(
                "Inspection deadline must be after delivery.");
        }

        DeliveredAtUtc = deliveredAt;
        InspectionDeadlineUtc = inspectionDeadline;
        Status = DealStatus.InInspection;
    }

    public void AcceptInspection(DateTime completedAtUtc)
    {
        EnsureNotUnderAdminReview();
        EnsureStatus(DealStatus.InInspection);

        var completedAt = EnsureUtc(completedAtUtc, nameof(completedAtUtc));

        CompletedAtUtc = completedAt;
        Status = DealStatus.Completed;

        AddDomainEvent(new DealCompletedEvent(
            Id,
            OfferId,
            SellerFactoryId,
            BuyerFactoryId,
            Quantity,
            Unit,
            completedAt));
    }

    public void RaiseDispute(string reason, DateTime raisedAtUtc)
    {
        EnsureNotUnderAdminReview();
        EnsureStatus(DealStatus.InInspection);

        var raisedAt = EnsureUtc(raisedAtUtc, nameof(raisedAtUtc));

        if (DeliveredAtUtc.HasValue && raisedAt < DeliveredAtUtc.Value)
        {
            throw new DomainException(
                "Dispute time cannot be before delivery.");
        }

        _ = Required(reason, nameof(reason));

        // The Application handler creates the related Dispute in the same transaction.
        Status = DealStatus.Disputed;
    }

    public void ResolveDispute(
        DisputeResolution resolution,
        DateTime resolvedAtUtc)
    {
        EnsureStatus(DealStatus.Disputed);

        if (!Enum.IsDefined(resolution))
        {
            throw new DomainException("Invalid dispute resolution.");
        }

        var resolvedAt = EnsureUtc(resolvedAtUtc, nameof(resolvedAtUtc));

        if (resolution == DisputeResolution.ReleaseToSeller)
        {
            Status = DealStatus.Completed;
            CompletedAtUtc = resolvedAt;

            AddDomainEvent(new DealCompletedEvent(
                Id,
                OfferId,
                SellerFactoryId,
                BuyerFactoryId,
                Quantity,
                Unit,
                resolvedAt));
        }
        else
        {
            Status = DealStatus.Refunded;
            RefundedAtUtc = resolvedAt;
        }
    }

    /// <summary>
    /// Used for a seller cancellation after funding. Dispute outcomes use ResolveDispute.
    /// </summary>
    public void Refund(DateTime refundedAtUtc, string reason)
    {
        EnsureNotUnderAdminReview();

        if (Status != DealStatus.EscrowFunded &&
            Status != DealStatus.Shipped &&
            Status != DealStatus.InInspection)
        {
            throw new DomainException(
                "Deal cannot be refunded in its current status.");
        }

        var refundedAt = EnsureUtc(refundedAtUtc, nameof(refundedAtUtc));

        if (EscrowFundedAtUtc.HasValue && refundedAt < EscrowFundedAtUtc.Value)
        {
            throw new DomainException(
                "Refund time cannot be before escrow funding.");
        }

        CancelReason = Required(reason, nameof(reason));
        RefundedAtUtc = refundedAt;
        Status = DealStatus.Refunded;
    }

    public void Cancel(string reason, DateTime cancelledAtUtc)
    {
        EnsureNotUnderAdminReview();

        if (Status != DealStatus.Proposed &&
            Status != DealStatus.Accepted)
        {
            throw new DomainException(
                "Only unfunded deals can be cancelled directly.");
        }

        CancelReason = Required(reason, nameof(reason));
        CancelledAtUtc = EnsureUtc(cancelledAtUtc, nameof(cancelledAtUtc));
        Status = DealStatus.Cancelled;
    }

    /// <summary>
    /// Called in the same transaction as Offer.Release after a Cancelled/Refunded Deal.
    /// This persisted timestamp makes quantity restoration a one-time operation.
    /// </summary>
    public void MarkInventoryReservationReleased(DateTime releasedAtUtc)
    {
        if (!NeedsInventoryReservationRelease)
        {
            throw new DomainException(
                "This Deal has no pending inventory reservation release.");
        }

        var releasedAt = EnsureUtc(releasedAtUtc, nameof(releasedAtUtc));

        if (InventoryReservedAtUtc.HasValue &&
            releasedAt < InventoryReservedAtUtc.Value)
        {
            throw new DomainException(
                "Inventory release cannot be before its reservation.");
        }

        InventoryReleasedAtUtc = releasedAt;
    }

    public void FlagForAdminReview(string reason)
    {
        if (IsTerminal)
        {
            throw new DomainException(
                "A terminal Deal cannot be flagged for review.");
        }

        if (IsUnderAdminReview)
        {
            throw new DomainException("Deal is already under review.");
        }

        AdminReviewReason = Required(reason, nameof(AdminReviewReason));
        AdminReviewDecision = null;
        AdminReviewNotes = null;
        AdminReviewedByUserId = null;
        AdminReviewedAtUtc = null;
        IsUnderAdminReview = true;
    }

    public void ResolveAdminReview(
        Guid adminUserId,
        DealReviewDecision decision,
        string notes,
        DateTime reviewedAtUtc)
    {
        if (!IsUnderAdminReview)
        {
            throw new DomainException("Deal is not under admin review.");
        }

        if (adminUserId == Guid.Empty)
        {
            throw new DomainException("Admin user ID is required.");
        }

        if (!Enum.IsDefined(decision))
        {
            throw new DomainException("Invalid deal review decision.");
        }

        var reviewedAt = EnsureUtc(reviewedAtUtc, nameof(reviewedAtUtc));
        var normalizedNotes = Required(notes, nameof(notes));

        if (decision == DealReviewDecision.CancelAndRefund)
        {
            if (Status == DealStatus.Proposed || Status == DealStatus.Accepted)
            {
                Status = DealStatus.Cancelled;
                CancelReason = normalizedNotes;
                CancelledAtUtc = reviewedAt;
            }
            else if (Status == DealStatus.EscrowFunded ||
                     Status == DealStatus.Shipped ||
                     Status == DealStatus.InInspection)
            {
                Status = DealStatus.Refunded;
                CancelReason = normalizedNotes;
                RefundedAtUtc = reviewedAt;
            }
            else
            {
                throw new DomainException(
                    "Disputed deals must be resolved through the dispute workflow.");
            }
        }

        AdminReviewDecision = decision;
        AdminReviewNotes = normalizedNotes;
        AdminReviewedByUserId = adminUserId;
        AdminReviewedAtUtc = reviewedAt;
        IsUnderAdminReview = false;
    }

    private void EnsureNotUnderAdminReview()
    {
        if (IsUnderAdminReview)
        {
            throw new DomainException(
                "Only an admin can change a deal under review.");
        }
    }

    private void EnsureStatus(DealStatus expected)
    {
        if (Status != expected)
        {
            throw new DomainException($"Deal must be in {expected} status.");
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
