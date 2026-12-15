using Badil.Domain.Common;
using Badil.Domain.Enums;

namespace Badil.Domain.Entities;

public sealed class EscrowPayment : Entity
{
    public Guid DealId { get; private set; }

    public decimal Amount { get; private set; }

    public EscrowStatus Status { get; private set; }

    public DateTime HeldAtUtc { get; private set; }

    public DateTime? SettledAtUtc { get; private set; }

    private EscrowPayment()
    {
    }

    /// <summary>
    /// MVP constructor: use only after IEscrowGateway.Hold succeeds.
    /// The created payment is Held; no Pending row is created for a simulated hold.
    /// Pending remains reserved for a future external provider workflow.
    /// </summary>
    public EscrowPayment(
        Guid dealId,
        decimal amount,
        DateTime heldAtUtc)
    {
        if (dealId == Guid.Empty)
        {
            throw new DomainException("Deal ID is required.");
        }

        if (amount <= 0)
        {
            throw new DomainException("Escrow amount must be greater than zero.");
        }

        var normalizedAmount = decimal.Round(
            amount,
            2,
            MidpointRounding.AwayFromZero);

        if (normalizedAmount <= 0)
        {
            throw new DomainException(
                "Escrow amount must remain greater than zero after EGP rounding.");
        }

        DealId = dealId;
        Amount = normalizedAmount;
        HeldAtUtc = EnsureUtc(heldAtUtc, nameof(HeldAtUtc));
        Status = EscrowStatus.Held;
    }

    public void Release(DateTime settledAtUtc)
    {
        EnsureStatus(EscrowStatus.Held);

        SettledAtUtc = EnsureSettlementTime(settledAtUtc);
        Status = EscrowStatus.Released;
    }

    public void Refund(DateTime settledAtUtc)
    {
        EnsureStatus(EscrowStatus.Held);

        SettledAtUtc = EnsureSettlementTime(settledAtUtc);
        Status = EscrowStatus.Refunded;
    }

    private void EnsureStatus(EscrowStatus expected)
    {
        if (Status != expected)
        {
            throw new DomainException(
                $"Escrow must be in {expected} status.");
        }
    }

    private DateTime EnsureSettlementTime(DateTime value)
    {
        var utcValue = EnsureUtc(value, nameof(value));

        if (utcValue < HeldAtUtc)
        {
            throw new DomainException(
                "Settlement time cannot be before the funds were held.");
        }

        return utcValue;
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
