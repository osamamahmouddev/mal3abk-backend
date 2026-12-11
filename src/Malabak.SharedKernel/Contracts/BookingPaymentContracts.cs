namespace Malabak.SharedKernel.Contracts;

public sealed record PayableBookingDetails(
    Guid BookingId,
    Guid PlayerId,
    string BookingReference,
    decimal CommissionAmount,
    string Currency,
    string Status,
    bool IsCommissionPaid);

public interface IBookingPaymentDetailsProvider
{
    Task<Result<PayableBookingDetails>> GetPayableBookingAsync(Guid bookingId, Guid playerId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Safe, non-personal payment summary shown to members of a match.
/// </summary>
public sealed record MatchBookingReceiptDetails(
    Guid BookingId,
    string BookingReference,
    string Status,
    decimal DepositAmount,
    decimal OnlinePaidAmount,
    string Currency,
    bool IsDepositPaid,
    DateTime? PaidAtUtc);

public interface IBookingMatchReceiptProvider
{
    Task<Result<MatchBookingReceiptDetails>> GetMatchBookingReceiptAsync(
        Guid bookingId,
        CancellationToken cancellationToken = default);
}

public sealed record ConfirmBookingCommissionRequest(
    Guid BookingId,
    string ProviderOrderId,
    string ProviderTransactionId,
    decimal AmountPaid,
    string Currency,
    DateTime PaidAtUtc);

public interface IBookingPaymentConfirmationContract
{
    Task<Result> ConfirmCommissionPaymentAsync(ConfirmBookingCommissionRequest request, CancellationToken cancellationToken = default);
}
