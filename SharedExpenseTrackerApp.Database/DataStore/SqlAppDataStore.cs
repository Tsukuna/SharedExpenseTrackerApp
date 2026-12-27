using Microsoft.EntityFrameworkCore;
using SharedExpenseTrackerApp.Database.AppDbContextModels;

namespace SharedExpenseTrackerApp.Database.DataStore;

public class SqlAppDataStore : IAppDataStore
{
    private const string RemainingStatus = "Remaining";
    private const string UpperRemainingStatus = "REMAINING";
    private const string SettledStatus = "Settled";
    private const string FilterStatusAll = "all";
    private const string FilterStatusSettled = "settled";
    private const string FilterStatusUnsettled = "unsettled";

    private readonly AppDbContext dbContext;

    public SqlAppDataStore(AppDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public async Task<TblUser?> GetUserByIdAsync(long userId, CancellationToken ct = default) =>
        await dbContext.TblUsers
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId, ct);

    public async Task<TblUser?> GetUserByPhoneAsync(string phoneNumber, CancellationToken ct = default) =>
        await dbContext.TblUsers
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.PhoneNumber == phoneNumber, ct);

    public async Task<bool> UserPhoneExistsAsync(string phoneNumber, CancellationToken ct = default) =>
        await dbContext.TblUsers
            .AsNoTracking()
            .AnyAsync(u => u.PhoneNumber == phoneNumber, ct);

    public async Task<Dictionary<long, string>> GetUserFullNamesAsync(IEnumerable<long> userIds, CancellationToken ct = default)
    {
        var ids = userIds.Distinct().ToList();
        if (ids.Count == 0)
            return new Dictionary<long, string>();

        return await dbContext.TblUsers
            .AsNoTracking()
            .Where(u => ids.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName, ct);
    }

    public async Task<TblUser> AddUserAsync(TblUser user, CancellationToken ct = default)
    {
        dbContext.TblUsers.Add(user);
        await dbContext.SaveChangesAsync(ct);
        return user;
    }

    public async Task UpdateUserPasswordAsync(long userId, string passwordHash, CancellationToken ct = default)
    {
        var user = await dbContext.TblUsers.FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null)
            return;

        user.Password = passwordHash;
        await dbContext.SaveChangesAsync(ct);
    }

    public async Task<TblGroup> AddGroupAsync(TblGroup group, CancellationToken ct = default)
    {
        dbContext.TblGroups.Add(group);
        await dbContext.SaveChangesAsync(ct);
        return group;
    }

    public async Task<TblGroup?> GetGroupByIdAsync(long groupId, bool includeMembersWithUsers = false, CancellationToken ct = default)
    {
        IQueryable<TblGroup> query = dbContext.TblGroups.AsNoTracking();
        if (includeMembersWithUsers)
        {
            query = query.Include(g => g.TblGroupMembers)
                .ThenInclude(m => m.User);
        }

        return await query.FirstOrDefaultAsync(g => g.Id == groupId, ct);
    }

    public async Task<TblGroup?> GetGroupByShareCodeAsync(string shareCode, CancellationToken ct = default) =>
        await dbContext.TblGroups
            .AsNoTracking()
            .FirstOrDefaultAsync(g => g.ShareCode == shareCode, ct);

    public async Task<bool> IsGroupCreatorAsync(long groupId, long userId, CancellationToken ct = default) =>
        await dbContext.TblGroups
            .AsNoTracking()
            .AnyAsync(g => g.Id == groupId && g.CreatedUserId == userId, ct);

    public async Task<List<TblGroup>> GetUserGroupsAsync(long userId, CancellationToken ct = default) =>
        await dbContext.TblGroupMembers
            .AsNoTracking()
            .Where(m => m.UserId == userId)
            .Select(m => m.Group)
            .ToListAsync(ct);

    public async Task<bool> IsGroupMemberAsync(long groupId, long userId, CancellationToken ct = default) =>
        await dbContext.TblGroupMembers
            .AsNoTracking()
            .AnyAsync(m => m.GroupId == groupId && m.UserId == userId, ct);

    public async Task<List<long>> GetGroupMemberIdsAsync(long groupId, CancellationToken ct = default) =>
        await dbContext.TblGroupMembers
            .AsNoTracking()
            .Where(m => m.GroupId == groupId)
            .Select(m => m.UserId)
            .ToListAsync(ct);

    public async Task<List<TblGroupMember>> GetGroupMembersWithUsersAsync(long groupId, CancellationToken ct = default) =>
        await dbContext.TblGroupMembers
            .AsNoTracking()
            .Include(m => m.User)
            .Where(m => m.GroupId == groupId)
            .ToListAsync(ct);

    public async Task<TblGroupMember> AddGroupMemberAsync(TblGroupMember member, CancellationToken ct = default)
    {
        dbContext.TblGroupMembers.Add(member);
        await dbContext.SaveChangesAsync(ct);
        return member;
    }

    public async Task<int> CountGroupListsAsync(long groupId, CancellationToken ct = default) =>
        await dbContext.TblExpenseLists
            .AsNoTracking()
            .CountAsync(e => e.GroupId == groupId, ct);

    public async Task<TblExpenseList> AddExpenseListAsync(TblExpenseList list, CancellationToken ct = default)
    {
        dbContext.TblExpenseLists.Add(list);
        await dbContext.SaveChangesAsync(ct);
        return list;
    }

    public async Task<List<TblExpenseList>> GetGroupListsAsync(long groupId, CancellationToken ct = default) =>
        await dbContext.TblExpenseLists
            .AsNoTracking()
            .Where(e => e.GroupId == groupId)
            .OrderByDescending(e => e.IsDefault)
            .ThenBy(e => e.CreatedAt)
            .ToListAsync(ct);

    public async Task<TblExpenseList?> GetExpenseListByIdAsync(long listId, CancellationToken ct = default) =>
        await dbContext.TblExpenseLists
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == listId, ct);

    public async Task<TblExpenseList?> UpdateExpenseListNameAsync(long listId, string name, CancellationToken ct = default)
    {
        var list = await dbContext.TblExpenseLists.FirstOrDefaultAsync(e => e.Id == listId, ct);
        if (list is null)
            return null;

        list.Name = name;
        await dbContext.SaveChangesAsync(ct);
        return list;
    }

    public async Task<bool> HasRemainingShareRecordsAsync(long listId, CancellationToken ct = default) =>
        await dbContext.TblShareRecords
            .AsNoTracking()
            .AnyAsync(r => r.SharedExpense.ExpenseListId == listId
                           && (r.Status == RemainingStatus || r.Status.ToUpper() == UpperRemainingStatus), ct);

    public async Task DeleteExpenseListCascadeAsync(long listId, CancellationToken ct = default)
    {
        var list = await dbContext.TblExpenseLists.FirstOrDefaultAsync(e => e.Id == listId, ct);
        if (list is null)
            return;

        var expenses = await dbContext.TblSharedExpenses
            .Where(e => e.ExpenseListId == listId)
            .Include(e => e.TblShareRecords)
            .ToListAsync(ct);

        if (expenses.Count > 0)
        {
            var shareRecords = expenses.SelectMany(e => e.TblShareRecords).ToList();
            if (shareRecords.Count > 0)
                dbContext.TblShareRecords.RemoveRange(shareRecords);

            dbContext.TblSharedExpenses.RemoveRange(expenses);
        }

        dbContext.TblExpenseLists.Remove(list);
        await dbContext.SaveChangesAsync(ct);
    }

    public async Task<TblSharedExpense> AddSharedExpenseAsync(
        TblSharedExpense expense, List<TblShareRecord> shareRecords, CancellationToken ct = default)
    {
        expense.TblShareRecords = shareRecords;
        dbContext.TblSharedExpenses.Add(expense);
        await dbContext.SaveChangesAsync(ct);
        return expense;
    }

    public async Task<TblSharedExpense?> GetSharedExpenseByIdAsync(
        long expenseId, bool includeGroup = false, CancellationToken ct = default)
    {
        IQueryable<TblSharedExpense> query = dbContext.TblSharedExpenses
            .AsNoTracking()
            .Include(e => e.PaidByUser)
            .Include(e => e.TblShareRecords)
                .ThenInclude(r => r.User);

        query = includeGroup
            ? query.Include(e => e.ExpenseList).ThenInclude(l => l.Group)
            : query.Include(e => e.ExpenseList);

        return await query.FirstOrDefaultAsync(e => e.Id == expenseId, ct);
    }

    public async Task<List<TblSharedExpense>> GetExpensesByListAsync(long listId, CancellationToken ct = default) =>
        await dbContext.TblSharedExpenses
            .AsNoTracking()
            .Include(e => e.PaidByUser)
            .Include(e => e.TblShareRecords)
                .ThenInclude(r => r.User)
            .Where(e => e.ExpenseListId == listId)
            .OrderByDescending(e => e.CreatedAt)
            .ToListAsync(ct);

    public async Task<PagedExpensesData> GetPagedExpensesAsync(ExpensePageQuery query, CancellationToken ct = default)
    {
        var baseQuery = dbContext.TblSharedExpenses
            .AsNoTracking()
            .Where(e => e.ExpenseListId == query.ListId);

        var allCount = await baseQuery.CountAsync(ct);
        var totalSpent = await baseQuery.SumAsync(e => (decimal?)e.Amount, ct) ?? 0m;
        var unsettledCount = await baseQuery.CountAsync(
            e => e.TblShareRecords.Any(r => !r.IsPaidFirst && r.Status == RemainingStatus), ct);
        var settledCount = allCount - unsettledCount;

        var filteredQuery = baseQuery;
        if (!string.IsNullOrWhiteSpace(query.Status)
            && !query.Status.Equals(FilterStatusAll, StringComparison.OrdinalIgnoreCase))
        {
            if (query.Status.Equals(FilterStatusSettled, StringComparison.OrdinalIgnoreCase))
            {
                filteredQuery = filteredQuery.Where(
                    e => !e.TblShareRecords.Any(r => !r.IsPaidFirst && r.Status == RemainingStatus));
            }
            else if (query.Status.Equals(FilterStatusUnsettled, StringComparison.OrdinalIgnoreCase))
            {
                filteredQuery = filteredQuery.Where(
                    e => e.TblShareRecords.Any(r => !r.IsPaidFirst && r.Status == RemainingStatus));
            }
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            filteredQuery = filteredQuery.Where(e =>
                e.Name.Contains(term) ||
                (e.Category != null && e.Category.Contains(term)) ||
                (e.PaidByUser != null && e.PaidByUser.FullName.Contains(term)) ||
                (e.Description != null && e.Description.Contains(term)));
        }

        var totalFilteredCount = await filteredQuery.CountAsync(ct);

        var items = await filteredQuery
            .OrderByDescending(e => e.CreatedAt)
            .Skip((query.PageNumber - 1) * query.PageSize)
            .Take(query.PageSize)
            .Include(e => e.PaidByUser)
            .Include(e => e.TblShareRecords)
                .ThenInclude(r => r.User)
            .ToListAsync(ct);

        return new PagedExpensesData(items, totalFilteredCount, allCount, unsettledCount, settledCount, totalSpent);
    }

    public async Task<TblSharedExpense> UpdateSharedExpenseAsync(
        TblSharedExpense expense, List<TblShareRecord> newShareRecords, CancellationToken ct = default)
    {
        var existing = await dbContext.TblSharedExpenses
            .Include(e => e.TblShareRecords)
            .FirstOrDefaultAsync(e => e.Id == expense.Id, ct)
            ?? throw new InvalidOperationException($"Expense {expense.Id} not found.");

        existing.Name = expense.Name;
        existing.Description = expense.Description;
        existing.Category = expense.Category;
        existing.Amount = expense.Amount;
        existing.PaidByUserId = expense.PaidByUserId;
        existing.ExcludePayerFromShare = expense.ExcludePayerFromShare;
        existing.SharePerPerson = expense.SharePerPerson;
        existing.UpdatedAt = expense.UpdatedAt;

        dbContext.TblShareRecords.RemoveRange(existing.TblShareRecords);

        foreach (var record in newShareRecords)
            record.SharedExpenseId = existing.Id;

        dbContext.TblShareRecords.AddRange(newShareRecords);
        await dbContext.SaveChangesAsync(ct);

        existing.TblShareRecords = newShareRecords;
        return existing;
    }

    public async Task DeleteSharedExpenseAsync(long expenseId, CancellationToken ct = default)
    {
        var existing = await dbContext.TblSharedExpenses
            .Include(e => e.TblShareRecords)
            .FirstOrDefaultAsync(e => e.Id == expenseId, ct);

        if (existing is null)
            return;

        dbContext.TblShareRecords.RemoveRange(existing.TblShareRecords);
        dbContext.TblSharedExpenses.Remove(existing);
        await dbContext.SaveChangesAsync(ct);
    }

    public async Task<TblShareRecord?> GetShareRecordByIdAsync(long shareRecordId, CancellationToken ct = default) =>
        await dbContext.TblShareRecords
            .AsNoTracking()
            .Include(r => r.SharedExpense)
                .ThenInclude(e => e.ExpenseList)
            .Include(r => r.User)
            .FirstOrDefaultAsync(r => r.Id == shareRecordId, ct);

    public async Task SettleShareRecordAsync(long shareRecordId, long confirmerUserId, DateTime settledAt, CancellationToken ct = default)
    {
        var record = await dbContext.TblShareRecords.FirstOrDefaultAsync(r => r.Id == shareRecordId, ct);
        if (record is null)
            return;

        record.Status = SettledStatus;
        record.SettledAt = settledAt;
        record.ConfirmedByUserId = confirmerUserId;
        await dbContext.SaveChangesAsync(ct);
    }
}
