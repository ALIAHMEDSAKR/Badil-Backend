using Badil.Domain.Common;
using Badil.Domain.Enums;

namespace Badil.Domain.Entities;

public sealed class Conversation : Entity
{
    public ListingType ListingType { get; private set; }

    public Guid? OfferId { get; private set; }

    public Guid? RequestId { get; private set; }

    public Guid InitiatorFactoryId { get; private set; }

    public Guid OwnerFactoryId { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    private Conversation()
    {
    }

    public Conversation(
        ListingType listingType,
        Guid? offerId,
        Guid? requestId,
        Guid initiatorFactoryId,
        Guid ownerFactoryId,
        DateTime createdAtUtc)
    {
        if (!Enum.IsDefined(listingType))
        {
            throw new DomainException("Invalid listing type.");
        }

        if (initiatorFactoryId == Guid.Empty || ownerFactoryId == Guid.Empty)
        {
            throw new DomainException("Both factories are required.");
        }

        if (initiatorFactoryId == ownerFactoryId)
        {
            throw new DomainException(
                "A factory cannot start a conversation with itself.");
        }

        if (listingType == ListingType.Offer)
        {
            if (!offerId.HasValue || offerId.Value == Guid.Empty || requestId.HasValue)
            {
                throw new DomainException(
                    "An Offer conversation must reference only a valid Offer.");
            }
        }
        else
        {
            if (!requestId.HasValue || requestId.Value == Guid.Empty || offerId.HasValue)
            {
                throw new DomainException(
                    "A Request conversation must reference only a valid Request.");
            }
        }

        ListingType = listingType;
        OfferId = offerId;
        RequestId = requestId;
        InitiatorFactoryId = initiatorFactoryId;
        OwnerFactoryId = ownerFactoryId;
        CreatedAtUtc = EnsureUtc(createdAtUtc, nameof(createdAtUtc));
    }

    public Message Send(
        Guid senderFactoryId,
        string body,
        DateTime sentAtUtc)
    {
        if (senderFactoryId != InitiatorFactoryId &&
            senderFactoryId != OwnerFactoryId)
        {
            throw new DomainException(
                "Sender is not a participant in this conversation.");
        }

        return new Message(Id, senderFactoryId, body, sentAtUtc);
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
