using Badil.Domain.Common;
using Badil.Domain.Entities;
using Badil.Domain.Enums;
using Badil.Domain.Events;

namespace Badil.Domain.Tests;

public class DealWorkflowTests
{
    private static readonly DateTime Start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static DateTime At(int hours) => Start.AddHours(hours);
    private static Offer Listing() => new(Guid.NewGuid(), Guid.NewGuid(), "Metal", "Scrap",
        1000, 0, MeasurementUnit.Kg, 1, Start);
    private static Deal Propose(Offer offer, decimal qty = 300, decimal price = 1) =>
        new(offer, null, Guid.NewGuid(), qty, price, 20, 100, Start, At(2));

    [Theory]
    [InlineData(-1, 1)]
    [InlineData(1001, 1)]
    [InlineData(0, -1)]
    public void RejectedEditPreservesEntireOffer(int minimum, int price)
    {
        var offer = Listing();
        Assert.Throws<DomainException>(() => offer.UpdateDetails("Changed", "New", minimum, price, At(1)));
        Assert.Equal(("Metal", "Scrap", 0m, 1m, Start),
            (offer.Title, offer.Description, offer.MinOrderQuantity, offer.AskingUnitPrice, offer.UpdatedAtUtc));
    }

    [Fact]
    public void MinimumUsesTotalOnEditAndAvailableStockOnEveryOrder()
    {
        var offer = Listing();
        var first = Propose(offer, 700);
        var second = Propose(offer, 400);
        first.Accept(offer, At(1), At(2));
        Assert.Throws<DomainException>(() => second.Accept(offer, At(1), At(2)));
        offer.UpdateDetails("Metal", "Scrap", 400, 0, At(1));
        Assert.Throws<DomainException>(() => Propose(offer, 300));
        Assert.Equal(DealStatus.Proposed, second.Status);
        Assert.Null(second.InventoryReservedAtUtc);
        Assert.Equal(300m, offer.RemainingQuantity);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CancellationOrRefundRestoresStockUnderOriginalLock(bool funded)
    {
        var offer = Listing();
        var deal = Propose(offer);
        deal.Accept(offer, At(1), At(2));
        Assert.Equal(700m, offer.RemainingQuantity);
        Assert.Throws<DomainException>(() => deal.Accept(offer, At(1), At(2)));
        offer.Lock(LockReason.Moderation, At(1));
        if (funded)
        {
            var held = deal.MarkEscrowFunded(At(2), At(3));
            deal.Refund(At(3), "Seller cancelled");
            held.Refund(At(3));
            Assert.Equal(EscrowStatus.Refunded, held.Status);
        }
        else
        {
            deal.Cancel("Cancelled before deposit", At(2));
        }

        Assert.True(deal.NeedsInventoryReservationRelease);
        Assert.Throws<DomainException>(() => offer.Release(301, At(3)));
        Assert.Throws<DomainException>(() => offer.Release(0, At(3)));
        offer.Release(deal.Quantity, At(3));
        deal.MarkInventoryReservationReleased(At(3));
        Assert.False(deal.NeedsInventoryReservationRelease);
        Assert.Throws<DomainException>(() => deal.MarkInventoryReservationReleased(At(3)));
        Assert.Equal((1000m, OfferStatus.Locked, LockReason.Moderation),
            (offer.RemainingQuantity, offer.Status, offer.LockReason!.Value));
        Assert.Throws<DomainException>(() => offer.Unlock(LockReason.OwnerSuspended, At(4)));
        Assert.Empty(deal.DomainEvents);
    }

    [Fact]
    public void ProposalBlocksClosingButDoesNotReserveOrBlockFinalSale()
    {
        var offer = Listing();
        var proposal = Propose(offer);
        Assert.Null(proposal.InventoryReservedAtUtc);
        Assert.Equal(1000m, offer.RemainingQuantity);
        Assert.Throws<DomainException>(() => offer.Close(hasNonTerminalDeals: true, Start));

        var first = Propose(offer, 600);
        var last = Propose(offer, 400);
        first.Accept(offer, Start, At(1));
        last.Accept(offer, Start, At(1));
        Assert.Throws<DomainException>(() => offer.Lock(LockReason.OwnerSuspended, Start));
        offer.Lock(LockReason.Moderation, Start);
        offer.Unlock(LockReason.Moderation, Start);
        Assert.Equal(OfferStatus.Reserved, offer.Status);
        offer.Lock(LockReason.Moderation, Start);

        foreach (var deal in new[] { first, last })
        {
            deal.MarkEscrowFunded(Start, At(1));
            deal.MarkShipped(Start);
            deal.ConfirmDelivery(Start, At(1));
            deal.AcceptInspection(Start);
            var completed = Assert.IsType<DealCompletedEvent>(Assert.Single(deal.DomainEvents));
            Assert.Equal(deal.Id, completed.DealId);
            offer.ApplyDealCompletion(deal, hasOtherReservations: deal == first, Start);
            Assert.Equal(0m, offer.RemainingQuantity);
            Assert.Equal(deal == first ? OfferStatus.Reserved : OfferStatus.Sold, offer.StatusBeforeLock);
        }

        offer.Unlock(LockReason.Moderation, Start);
        Assert.Equal(OfferStatus.Sold, offer.Status);
        offer.Lock(LockReason.Moderation, Start);
        offer.Unlock(LockReason.Moderation, Start);
        Assert.Equal(OfferStatus.Sold, offer.Status);
        proposal.Cancel("Unavailable", Start);
        Assert.False(proposal.NeedsInventoryReservationRelease);
        Assert.Throws<DomainException>(() => proposal.MarkInventoryReservationReleased(Start));
    }

    [Fact]
    public void FundedAmountUsesRoundedDealTotalAndExcludesTransport()
    {
        var offer = Listing();
        Assert.Throws<DomainException>(() => Propose(offer, 0.01m, 0.49m));
        var deal = Propose(offer, 1.5m, 1.01m);
        Assert.Equal(1.52m, deal.TotalAmount);
        deal.Accept(offer, Start, At(1));
        var payment = deal.MarkEscrowFunded(Start, At(1));
        Assert.Equal((deal.Id, deal.TotalAmount, EscrowStatus.Held), (payment.DealId, payment.Amount, payment.Status));
        Assert.Throws<DomainException>(() => deal.MarkEscrowFunded(Start, At(1)));
        payment.Release(Start);
        Assert.Throws<DomainException>(() => payment.Refund(Start));
    }

    [Fact]
    public void DeadlinesIncludeTheirInstantAndTransitionsMustBeOrdered()
    {
        var offer = Listing();
        var deal = Propose(offer);
        Assert.Throws<DomainException>(() => deal.Accept(offer, At(-1), At(3)));
        Assert.Throws<DomainException>(() => deal.Accept(offer, At(2).AddTicks(1), At(3)));
        Assert.Null(deal.InventoryReservedAtUtc);
        deal.Accept(offer, At(2), At(3));
        Assert.Throws<DomainException>(() => deal.MarkEscrowFunded(At(1), At(4)));
        Assert.Throws<DomainException>(() => deal.MarkEscrowFunded(At(3).AddTicks(1), At(4)));
        deal.MarkEscrowFunded(At(3), At(4));
        Assert.Throws<DomainException>(() => deal.MarkShipped(At(2)));
        deal.FlagForAdminReview("Shipping overdue");
        Assert.Throws<DomainException>(() => deal.MarkShipped(At(5)));
        deal.ResolveAdminReview(Guid.NewGuid(), DealReviewDecision.Continue, "Proceed", At(5));
        deal.MarkShipped(At(5));
        Assert.Throws<DomainException>(() => deal.ConfirmDelivery(At(4), At(6)));
        deal.ConfirmDelivery(At(6), At(7));
        Assert.Throws<DomainException>(() => deal.AcceptInspection(At(5)));
        deal.AcceptInspection(At(8));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AfterShipmentRefundRequiresAdminReview(bool inInspection)
    {
        var offer = Listing();
        var deal = Propose(offer);
        deal.Accept(offer, Start, At(1));
        deal.MarkEscrowFunded(Start, At(1));
        deal.MarkShipped(Start);
        if (inInspection) deal.ConfirmDelivery(Start, At(1));
        Assert.Throws<DomainException>(() => deal.Refund(Start, "Seller cancelled"));
        deal.FlagForAdminReview("Suspended");
        Assert.Throws<DomainException>(() => deal.AcceptInspection(Start));
        deal.ResolveAdminReview(Guid.NewGuid(), DealReviewDecision.CancelAndRefund, "Refund", Start);
        Assert.Equal(DealStatus.Refunded, deal.Status);
        Assert.False(deal.IsUnderAdminReview);
        Assert.True(deal.NeedsInventoryReservationRelease);
        Assert.Empty(deal.DomainEvents);
    }

    [Theory]
    [InlineData(DisputeResolution.RefundBuyer)]
    [InlineData(DisputeResolution.ReleaseToSeller)]
    public void FlaggedDisputeEndsOnlyWithRuling(DisputeResolution ruling)
    {
        var offer = Listing();
        var deal = Propose(offer);
        deal.Accept(offer, Start, At(1));
        deal.MarkEscrowFunded(Start, At(1));
        deal.MarkShipped(Start);
        deal.ConfirmDelivery(Start, At(1));
        deal.RaiseDispute("Wrong grade", At(1));
        Assert.Empty(deal.DomainEvents);
        deal.FlagForAdminReview("Suspension");
        Assert.Throws<DomainException>(() => deal.ResolveAdminReview(Guid.NewGuid(),
            DealReviewDecision.CancelAndRefund, "Cancel", At(1)));
        Assert.Throws<DomainException>(() => deal.ResolveDispute(ruling, Start));
        Assert.True(deal.IsUnderAdminReview);
        deal.ResolveDispute(ruling, At(1));
        Assert.False(deal.IsUnderAdminReview);
        if (ruling == DisputeResolution.ReleaseToSeller)
        {
            Assert.Equal(DealStatus.Completed, deal.Status);
            Assert.IsType<DealCompletedEvent>(Assert.Single(deal.DomainEvents));
        }
        else
        {
            Assert.Equal(DealStatus.Refunded, deal.Status);
            Assert.True(deal.NeedsInventoryReservationRelease);
            Assert.Empty(deal.DomainEvents);
        }
    }
}
