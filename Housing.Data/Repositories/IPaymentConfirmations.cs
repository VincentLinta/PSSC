using Housing.Domain.Errors;
using Housing.Domain.States;
using Housing.Functional;

namespace Housing.Data.Repositories;

/// <summary>Receives facts from the local trusted payment-system adapter.</summary>
public interface IPaymentConfirmations
{
    /// <summary>Records a payment attestation without allowing an existing reference to change.</summary>
    Task<Result<PaymentConfirmation, WorkflowError>> RecordAsync(PaymentConfirmation confirmation, CancellationToken ct);
}
