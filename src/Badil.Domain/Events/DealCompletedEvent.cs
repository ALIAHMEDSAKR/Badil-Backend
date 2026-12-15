using Badil.Domain.Common;
using Badil.Domain.Enums;

namespace Badil.Domain.Events;

public sealed record DealCompletedEvent(
    Guid DealId,
    Guid OfferId,
    Guid SellerFactoryId,
    Guid BuyerFactoryId,
    decimal Quantity,
    MeasurementUnit Unit,
    DateTime OccurredAtUtc) : IDomainEvent;
