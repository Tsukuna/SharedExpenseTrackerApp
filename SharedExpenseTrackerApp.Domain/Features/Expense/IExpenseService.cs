using SharedExpenseTrackerApp.Domain.Models.Expense;
using SharedExpenseTrackerApp.Domain.Shared;

namespace SharedExpenseTrackerApp.Domain.Features.Expense;

public interface IExpenseService
{
    /// <summary>
    /// Create a shared expense: auto-calculates equal share, generates share records
    /// for each participant (payer gets Status=PAID, others get Status=REMAINING).
    /// </summary>
    Task<Result<SharedExpenseRespModel>> AddSharedExpenseAsync(long listId, long userId, CreateSharedExpenseReqModel request, CancellationToken ct = default);

    /// <summary>Get all shared expenses in a list (with share records).</summary>
    Task<Result<List<SharedExpenseRespModel>>> GetExpensesByListAsync(long listId, long userId, CancellationToken ct = default);

    /// <summary>
    /// Confirm cash settlement for a share record.
    /// Only the original payer or group admin can confirm.
    /// Changes status: REMAINING → SETTLED.
    /// </summary>
    Task<Result<ShareRecordRespModel>> SettleShareAsync(long shareRecordId, long confirmerUserId, CancellationToken ct = default);

    /// <summary>Get remaining-balance summary for a list.</summary>
    Task<Result<ExpenseSummaryRespModel>> GetSummaryAsync(long listId, long userId, CancellationToken ct = default);
}
