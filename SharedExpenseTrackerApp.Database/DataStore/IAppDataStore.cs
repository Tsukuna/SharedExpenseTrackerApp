using SharedExpenseTrackerApp.Database.AppDbContextModels;

namespace SharedExpenseTrackerApp.Database.DataStore;

public interface IAppDataStore
{
    // Users
    Task<TblUser?> GetUserByIdAsync(long userId, CancellationToken ct = default);
    Task<TblUser?> GetUserByPhoneAsync(string phoneNumber, CancellationToken ct = default);
    Task<bool> UserPhoneExistsAsync(string phoneNumber, CancellationToken ct = default);
    Task<Dictionary<long, string>> GetUserFullNamesAsync(IEnumerable<long> userIds, CancellationToken ct = default);
    Task<TblUser> AddUserAsync(TblUser user, CancellationToken ct = default);
    Task UpdateUserPasswordAsync(long userId, string passwordHash, CancellationToken ct = default);

    // Groups & Members
    Task<TblGroup> AddGroupAsync(TblGroup group, CancellationToken ct = default);
    Task<TblGroup?> GetGroupByIdAsync(long groupId, bool includeMembersWithUsers = false, CancellationToken ct = default);
    Task<TblGroup?> GetGroupByShareCodeAsync(string shareCode, CancellationToken ct = default);
    Task<bool> IsGroupCreatorAsync(long groupId, long userId, CancellationToken ct = default);
    Task<List<TblGroup>> GetUserGroupsAsync(long userId, CancellationToken ct = default);
    Task<bool> IsGroupMemberAsync(long groupId, long userId, CancellationToken ct = default);
    Task<List<long>> GetGroupMemberIdsAsync(long groupId, CancellationToken ct = default);
    Task<List<TblGroupMember>> GetGroupMembersWithUsersAsync(long groupId, CancellationToken ct = default);
    Task<TblGroupMember> AddGroupMemberAsync(TblGroupMember member, CancellationToken ct = default);

    // Expense Lists
    Task<int> CountGroupListsAsync(long groupId, CancellationToken ct = default);
    Task<TblExpenseList> AddExpenseListAsync(TblExpenseList list, CancellationToken ct = default);
    Task<List<TblExpenseList>> GetGroupListsAsync(long groupId, CancellationToken ct = default);
    Task<TblExpenseList?> GetExpenseListByIdAsync(long listId, CancellationToken ct = default);
    Task<TblExpenseList?> UpdateExpenseListNameAsync(long listId, string name, CancellationToken ct = default);
    Task<bool> HasRemainingShareRecordsAsync(long listId, CancellationToken ct = default);
    Task DeleteExpenseListCascadeAsync(long listId, CancellationToken ct = default);

    // Shared Expenses & Share Records
    Task<TblSharedExpense> AddSharedExpenseAsync(TblSharedExpense expense, List<TblShareRecord> shareRecords, CancellationToken ct = default);
    Task<TblSharedExpense?> GetSharedExpenseByIdAsync(long expenseId, bool includeGroup = false, CancellationToken ct = default);
    Task<List<TblSharedExpense>> GetExpensesByListAsync(long listId, CancellationToken ct = default);
    Task<PagedExpensesData> GetPagedExpensesAsync(ExpensePageQuery query, CancellationToken ct = default);
    Task<TblSharedExpense> UpdateSharedExpenseAsync(TblSharedExpense expense, List<TblShareRecord> newShareRecords, CancellationToken ct = default);
    Task DeleteSharedExpenseAsync(long expenseId, CancellationToken ct = default);
    Task<TblShareRecord?> GetShareRecordByIdAsync(long shareRecordId, CancellationToken ct = default);
    Task SettleShareRecordAsync(long shareRecordId, long confirmerUserId, DateTime settledAt, CancellationToken ct = default);
}

public sealed record ExpensePageQuery(
    long ListId,
    string? Status,
    string? Search,
    int PageNumber,
    int PageSize);

public sealed record PagedExpensesData(
    List<TblSharedExpense> Items,
    int TotalFilteredCount,
    int AllCount,
    int UnsettledCount,
    int SettledCount,
    decimal TotalSpent);
