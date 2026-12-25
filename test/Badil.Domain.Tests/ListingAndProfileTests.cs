using Badil.Domain.Common;
using Badil.Domain.Entities;
using Badil.Domain.Enums;
using Badil.Domain.ValueObjects;

namespace Badil.Domain.Tests;

public class ListingAndProfileTests
{
    private static readonly DateTime Now = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void ClosedListingsRememberTheirStateAcrossModeration()
    {
        var offer = new Offer(Guid.NewGuid(), Guid.NewGuid(), "Paper", "Bales", 100, 0,
            MeasurementUnit.Kg, 0, Now);
        offer.Close(false, Now);
        Assert.Throws<DomainException>(() => offer.Lock(LockReason.OwnerSuspended, Now));
        offer.Lock(LockReason.Moderation, Now);
        offer.Unlock(LockReason.Moderation, Now);
        Assert.Equal(OfferStatus.Closed, offer.Status);

        var request = new Request(Guid.NewGuid(), Guid.NewGuid(), "Paper", 100, MeasurementUnit.Kg, Now, 20);
        request.UpdateDetails("Bales", 200, MeasurementUnit.Kg);
        Assert.Equal(20, request.RadiusKm);
        request.Lock(LockReason.OwnerSuspended);
        request.Unlock(LockReason.OwnerSuspended);
        Assert.Equal(RequestStatus.Open, request.Status);
        request.Lock(LockReason.OwnerSuspended);
        request.Lock(LockReason.Moderation);
        Assert.Throws<DomainException>(() => request.Unlock(LockReason.OwnerSuspended));
        request.Unlock(LockReason.Moderation);
        request.Close();
        Assert.Throws<DomainException>(() => request.Lock(LockReason.OwnerSuspended));
        request.Lock(LockReason.Moderation);
        Assert.Throws<DomainException>(() => request.Unlock(LockReason.OwnerSuspended));
        request.Unlock(LockReason.Moderation);
        Assert.Equal(RequestStatus.Closed, request.Status);
    }

    [Fact]
    public void InvalidOfferTimestampHasNoSideEffects()
    {
        var offer = new Offer(Guid.NewGuid(), Guid.NewGuid(), "Paper", "Bales", 100, 0,
            MeasurementUnit.Kg, 0, Now);
        var invalid = DateTime.SpecifyKind(Now, DateTimeKind.Unspecified);
        Assert.Throws<DomainException>(() => offer.UpdateDetails("Metal", "New", 20, 2, invalid));
        Assert.Throws<DomainException>(() => offer.Reserve(20, invalid));
        Assert.Throws<DomainException>(() => offer.Lock(LockReason.Moderation, invalid));
        Assert.Equal(("Paper", 100m, OfferStatus.Available, Now),
            (offer.Title, offer.RemainingQuantity, offer.Status, offer.UpdatedAtUtc));
        Assert.Null(offer.LockReason);
    }

    [Fact]
    public void SavedSearchEditsPreserveStoredRadius()
    {
        var search = new SavedSearch(Guid.NewGuid(), null, "scrap", 45);
        var category = Guid.NewGuid();
        search.Update(category, " bales ");
        Assert.Throws<DomainException>(() => search.Update(null, " "));
        Assert.Equal((category, "bales", 45), (search.CategoryId, search.Keywords, search.RadiusKm));
    }

    [Fact]
    public void EachVerificationSubmissionStartsWithFreshReviewFields()
    {
        var factory = new FactoryProfile(Guid.NewGuid(), "Mill", "Paper", "Street", "Cairo",
            new GeoLocation(30, 31), Now);
        factory.UpdateVerificationDetails("register", "tax");
        factory.SubmitForVerification(Now);
        factory.Reject(Guid.NewGuid(), "Unclear", Now.AddDays(1));
        var submitted = Now.AddDays(2);
        factory.SubmitForVerification(submitted);
        Assert.Throws<DomainException>(() => factory.Approve(Guid.NewGuid(), Now));
        Assert.Equal(VerificationStatus.Pending, factory.VerificationStatus);
        Assert.Equal(submitted, factory.VerificationSubmittedAtUtc);
        Assert.Null(factory.VerificationReviewedByUserId);
        Assert.Null(factory.VerificationReviewedAtUtc);
        Assert.Null(factory.VerificationRejectionReason);
        factory.Approve(Guid.NewGuid(), submitted);
    }

    [Theory]
    [InlineData(DisputeResolution.ReleaseToSeller, " ", 0)]
    [InlineData((DisputeResolution)99, "Evidence", 0)]
    [InlineData(DisputeResolution.RefundBuyer, "Evidence", -1)]
    public void InvalidDisputeRulingLeavesNoPartialDecision(DisputeResolution ruling, string notes, int hours)
    {
        var dispute = new Dispute(Guid.NewGuid(), Guid.NewGuid(), "Quality", Now);
        var admin = Guid.NewGuid();
        Assert.Throws<DomainException>(() => dispute.Resolve(admin, ruling, notes, Now.AddHours(hours)));
        Assert.Equal(DisputeStatus.Open, dispute.Status);
        Assert.Null(dispute.Resolution);
        Assert.Null(dispute.ResolvedByUserId);
        Assert.Null(dispute.ResolutionNotes);
        Assert.Null(dispute.ResolvedAtUtc);
        dispute.Resolve(admin, DisputeResolution.RefundBuyer, " Evidence ", Now);
        Assert.Equal("Evidence", dispute.ResolutionNotes);
        Assert.Equal(DisputeStatus.Resolved, dispute.Status);
    }

    [Fact]
    public void EquatorialDegreeUsesMeanEarthRadiusAtFullPrecision()
    {
        var distance = new GeoLocation(0, 0).DistanceKmTo(new GeoLocation(0, 1));
        Assert.Equal(111.1950802335, distance, 9);
    }

    [Fact]
    public void ConversionRespectsUnitFamilies()
    {
        Assert.Equal(1.5m, MeasurementUnitConverter.Convert(1500, MeasurementUnit.Kg, MeasurementUnit.Ton));
        Assert.Equal(1500m, MeasurementUnitConverter.Convert(1.5m, MeasurementUnit.Ton, MeasurementUnit.Kg));
        Assert.Equal(0.5m, MeasurementUnitConverter.Convert(500, MeasurementUnit.Liter, MeasurementUnit.CubicMeter));
        Assert.Equal(500m, MeasurementUnitConverter.Convert(0.5m, MeasurementUnit.CubicMeter, MeasurementUnit.Liter));
        Assert.Equal(5m, MeasurementUnitConverter.Convert(5, MeasurementUnit.Piece, MeasurementUnit.Piece));
        Assert.Throws<DomainException>(() => MeasurementUnitConverter.Convert(1, MeasurementUnit.Kg, MeasurementUnit.Liter));
        Assert.Throws<DomainException>(() => MeasurementUnitConverter.Convert(1, MeasurementUnit.Piece, MeasurementUnit.Kg));
    }

    [Fact]
    public void InvalidRevocationPreservesAnActiveToken()
    {
        var expires = Now.AddDays(1);
        var token = new RefreshToken(Guid.NewGuid(), "hash", expires, Now);
        Assert.Throws<DomainException>(() => token.Revoke(Now.AddTicks(-1), "new"));
        Assert.Throws<DomainException>(() => token.Revoke(Now, " "));
        Assert.Null(token.ReplacedByHash);
        Assert.True(token.IsActiveAt(Now));
        Assert.False(token.IsActiveAt(expires));
    }
}
