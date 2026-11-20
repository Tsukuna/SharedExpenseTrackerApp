using SharedExpenseTrackerApp.Domain.Models.Expense;
using SharedExpenseTrackerApp.Domain.Shared;

namespace SharedExpenseTrackerApp.Domain.Features.Expense;

public interface IExpenseService
{
    /// <summary>
    /// Create a shared expense: calculates friendly rounded shares, handles partial/full treat,
    /// generates share records for participants (payer gets PAID, others get REMAINING).
    /// </summary>
    Task<Result<SharedExpenseRespModel>> AddSharedExpenseAsync(long listId, long userId, CreateSharedExpenseReqModel request, CancellationToken ct = default);

    /// <summary>Get single shared expense detail with all participant records.</summary>
    Task<Result<SharedExpenseRespModel>> GetExpenseDetailAsync(long expenseId, long userId, CancellationToken ct = default);

    /// <summary>Update an existing shared expense and recalculate share records.</summary>
    Task<Result<SharedExpenseRespModel>> UpdateSharedExpenseAsync(long expenseId, long userId, UpdateSharedExpenseReqModel request, CancellationToken ct = default);

    /// <summary>Delete a shared expense and its share records.</summary>
    Task<Result<bool>> DeleteSharedExpenseAsync(long expenseId, long userId, CancellationToken ct = default);

    /// <summary>Get all shared expenses in a list (with share records).</summary>
    Task<Result<List<SharedExpenseRespModel>>> GetExpensesByListAsync(long listId, long userId, CancellationToken ct = default);

    /// <summary>Get filtered and paginated shared expenses in a list.</summary>
    Task<Result<PagedExpenseListRespModel>> GetPagedExpensesAsync(ExpenseListFilterReqModel filter, long currentUserId, CancellationToken ct = default);

    /// <summary>
    /// Confirm cash settlement for a share record.
    /// Only the original payer or group admin can confirm.
    /// Changes status: REMAINING → SETTLED.
    /// </summary>
    Task<Result<ShareRecordRespModel>> SettleShareAsync(long shareRecordId, long confirmerUserId, CancellationToken ct = default);

    /// <summary>Get remaining-balance summary for a list.</summary>
    Task<Result<ExpenseSummaryRespModel>> GetSummaryAsync(long listId, long userId, CancellationToken ct = default);
}
