using Badil.Domain.Common;
using Badil.Domain.Enums;
using Badil.Domain.ValueObjects;

namespace Badil.Domain.Entities;

public sealed class FactoryProfile : Entity
{
    public Guid UserId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string Sector { get; private set; } = string.Empty;

    public string Address { get; private set; } = string.Empty;

    public string City { get; private set; } = string.Empty;

    public string? LogoFileName { get; private set; }

    // The factory is the single source of truth for city and geographic location.
    public GeoLocation Location { get; private set; } = null!;

    public string? CommercialRegisterNumber { get; private set; }

    public string? TaxId { get; private set; }

    public VerificationStatus VerificationStatus { get; private set; }
        = VerificationStatus.NotSubmitted;

    public string? VerificationRejectionReason { get; private set; }

    public DateTime? VerificationSubmittedAtUtc { get; private set; }

    public Guid? VerificationReviewedByUserId { get; private set; }

    public DateTime? VerificationReviewedAtUtc { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    private FactoryProfile()
    {
    }

    public FactoryProfile(
        Guid userId,
        string name,
        string sector,
        string address,
        string city,
        GeoLocation location,
        DateTime createdAtUtc)
    {
        if (userId == Guid.Empty)
        {
            throw new DomainException(
                "Factory must be associated with a valid user.");
        }

        UserId = userId;
        Name = Required(name, nameof(Name));
        Sector = Required(sector, nameof(Sector));
        Address = Required(address, nameof(Address));
        City = Required(city, nameof(City));
        Location = location
            ?? throw new DomainException("Factory location is required.");
        CreatedAtUtc = EnsureUtc(createdAtUtc, nameof(CreatedAtUtc));
    }

    public void UpdateProfileDetails(
        string name,
        string sector,
        string address,
        string city,
        GeoLocation location)
    {
        var newName = Required(name, nameof(Name));
        var newSector = Required(sector, nameof(Sector));
        var newAddress = Required(address, nameof(Address));
        var newCity = Required(city, nameof(City));
        if (location is null)
            throw new DomainException("Factory location is required.");

        Name = newName;
        Sector = newSector;
        Address = newAddress;
        City = newCity;
        Location = location;
    }

    public void UpdateLogo(string? logoFileName)
    {
        LogoFileName = Optional(logoFileName);
    }

    public void UpdateVerificationDetails(
        string commercialRegisterNumber,
        string taxId)
    {
        if (VerificationStatus == VerificationStatus.Pending)
        {
            throw new DomainException(
                "Verification details cannot be changed while review is pending.");
        }

        if (VerificationStatus == VerificationStatus.Approved)
        {
            throw new DomainException(
                "Approved verification details cannot be changed directly.");
        }

        var register = Required(
            commercialRegisterNumber,
            nameof(CommercialRegisterNumber));

        TaxId = Required(taxId, nameof(TaxId));
        CommercialRegisterNumber = register;
    }

    public void SubmitForVerification(DateTime submittedAtUtc)
    {
        if (VerificationStatus != VerificationStatus.NotSubmitted &&
            VerificationStatus != VerificationStatus.Rejected)
        {
            throw new DomainException(
                "Factory verification can only be submitted from NotSubmitted or Rejected status.");
        }

        if (string.IsNullOrWhiteSpace(CommercialRegisterNumber))
        {
            throw new DomainException(
                "Commercial register number is required.");
        }

        if (string.IsNullOrWhiteSpace(TaxId))
        {
            throw new DomainException("Tax ID is required.");
        }

        if (submittedAtUtc < CreatedAtUtc || submittedAtUtc < VerificationReviewedAtUtc)
            throw new DomainException("Submission cannot predate creation or the previous review.");

        VerificationSubmittedAtUtc = EnsureUtc(
            submittedAtUtc,
            nameof(VerificationSubmittedAtUtc));

        VerificationStatus = VerificationStatus.Pending;
        VerificationRejectionReason = null;
        VerificationReviewedByUserId = null;
        VerificationReviewedAtUtc = null;
    }

    public void Approve(Guid adminUserId, DateTime reviewedAtUtc)
    {
        EnsurePendingVerification();

        if (adminUserId == Guid.Empty)
        {
            throw new DomainException(
                "A valid admin user is required to approve verification.");
        }

        var reviewedAt = EnsureUtc(
            reviewedAtUtc,
            nameof(VerificationReviewedAtUtc));

        EnsureReviewNotBeforeSubmission(reviewedAt);

        VerificationStatus = VerificationStatus.Approved;
        VerificationReviewedByUserId = adminUserId;
        VerificationReviewedAtUtc = reviewedAt;
        VerificationRejectionReason = null;
    }

    public void Reject(
        Guid adminUserId,
        string reason,
        DateTime reviewedAtUtc)
    {
        EnsurePendingVerification();

        if (adminUserId == Guid.Empty)
        {
            throw new DomainException(
                "A valid admin user is required to reject verification.");
        }

        var reviewedAt = EnsureUtc(
            reviewedAtUtc,
            nameof(VerificationReviewedAtUtc));

        EnsureReviewNotBeforeSubmission(reviewedAt);

        VerificationRejectionReason = Required(
            reason,
            nameof(VerificationRejectionReason));

        VerificationStatus = VerificationStatus.Rejected;
        VerificationReviewedByUserId = adminUserId;
        VerificationReviewedAtUtc = reviewedAt;
    }

    private void EnsurePendingVerification()
    {
        if (VerificationStatus != VerificationStatus.Pending)
        {
            throw new DomainException(
                "Only pending factory verifications can be reviewed.");
        }
    }

    private void EnsureReviewNotBeforeSubmission(DateTime reviewedAtUtc)
    {
        if (VerificationSubmittedAtUtc.HasValue &&
            reviewedAtUtc < VerificationSubmittedAtUtc.Value)
        {
            throw new DomainException(
                "Verification review time cannot be before submission.");
        }
    }

    private static string Required(string value, string propertyName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new DomainException($"{propertyName} is required.");
        }

        return value.Trim();
    }

    private static string? Optional(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static DateTime EnsureUtc(DateTime value, string propertyName)
    {
        if (value.Kind != DateTimeKind.Utc)
        {
            throw new DomainException($"{propertyName} must be UTC.");
        }

        return value;
    }
}
