using System.Text.Json;
using SharedExpenseTrackerApp.Database.AppDbContextModels;

namespace SharedExpenseTrackerApp.Database.DataStore;

public class NotionAppDataStore : IAppDataStore
{
    private const string RemainingStatus = "Remaining";
    private const string SettledStatus = "Settled";
    private const string FilterStatusAll = "all";
    private const string FilterStatusSettled = "settled";
    private const string FilterStatusUnsettled = "unsettled";

    // shortcut: single-instance monotonic ms ID (safe in JS Number <= 2^53); replace with a distributed sequence if scaling horizontally.
    private static long lastGeneratedId;

    private readonly NotionClient client;
    private readonly NotionOptions options;

    public NotionAppDataStore(NotionClient client, NotionOptions options)
    {
        this.client = client;
        this.options = options;
    }

    public async Task<TblUser?> GetUserByIdAsync(long userId, CancellationToken ct = default)
    {
        var pages = await client.QueryAllAsync(options.UsersDatabaseId, NotionClient.NumberEqualsFilter("Id", userId), ct);
        return pages.Count > 0 ? MapUser(pages[0]) : null;
    }

    public async Task<TblUser?> GetUserByPhoneAsync(string phoneNumber, CancellationToken ct = default)
    {
        var pages = await client.QueryAllAsync(options.UsersDatabaseId, NotionClient.TextEqualsFilter("PhoneNumber", phoneNumber), ct);
        return pages.Count > 0 ? MapUser(pages[0]) : null;
    }

    public async Task<bool> UserPhoneExistsAsync(string phoneNumber, CancellationToken ct = default)
    {
        var pages = await client.QueryAllAsync(options.UsersDatabaseId, NotionClient.TextEqualsFilter("PhoneNumber", phoneNumber), ct);
        return pages.Count > 0;
    }

    public async Task<Dictionary<long, string>> GetUserFullNamesAsync(IEnumerable<long> userIds, CancellationToken ct = default)
    {
        var targetIds = userIds.ToHashSet();
        if (targetIds.Count == 0)
            return new Dictionary<long, string>();

        var users = await LoadAllUsersMapAsync(ct);
        return users
            .Where(kv => targetIds.Contains(kv.Key))
            .ToDictionary(kv => kv.Key, kv => kv.Value.FullName);
    }

    public async Task<TblUser> AddUserAsync(TblUser user, CancellationToken ct = default)
    {
        if (user.Id <= 0)
            user.Id = GenerateId();

        await client.CreatePageAsync(options.UsersDatabaseId, new Dictionary<string, object?>
        {
            ["FullName"] = NotionClient.TitleProp(user.FullName),
            ["Id"] = NotionClient.NumberProp(user.Id),
            ["PhoneNumber"] = NotionClient.TextProp(user.PhoneNumber),
            ["Password"] = NotionClient.TextProp(user.Password),
            ["CreatedAt"] = NotionClient.DateProp(user.CreatedAt)
        }, ct);

        return user;
    }

    public async Task UpdateUserPasswordAsync(long userId, string passwordHash, CancellationToken ct = default)
    {
        var pages = await client.QueryAllAsync(options.UsersDatabaseId, NotionClient.NumberEqualsFilter("Id", userId), ct);
        if (pages.Count == 0)
            return;

        await client.UpdatePageAsync(NotionClient.GetPageId(pages[0]), new Dictionary<string, object?>
        {
            ["Password"] = NotionClient.TextProp(passwordHash)
        }, ct);
    }

    public async Task<TblGroup> AddGroupAsync(TblGroup group, CancellationToken ct = default)
    {
        if (group.Id <= 0)
            group.Id = GenerateId();

        await client.CreatePageAsync(options.GroupsDatabaseId, new Dictionary<string, object?>
        {
            ["Name"] = NotionClient.TitleProp(group.Name),
            ["Id"] = NotionClient.NumberProp(group.Id),
            ["ShareCode"] = NotionClient.TextProp(group.ShareCode),
            ["CreatedUserId"] = NotionClient.NumberProp(group.CreatedUserId),
            ["CreatedAt"] = NotionClient.DateProp(group.CreatedAt)
        }, ct);

        return group;
    }

    public async Task<TblGroup?> GetGroupByIdAsync(long groupId, bool includeMembersWithUsers = false, CancellationToken ct = default)
    {
        var pages = await client.QueryAllAsync(options.GroupsDatabaseId, NotionClient.NumberEqualsFilter("Id", groupId), ct);
        if (pages.Count == 0)
            return null;

        var group = MapGroup(pages[0]);
        if (includeMembersWithUsers)
            group.TblGroupMembers = await GetGroupMembersWithUsersAsync(groupId, ct);

        return group;
    }

    public async Task<TblGroup?> GetGroupByShareCodeAsync(string shareCode, CancellationToken ct = default)
    {
        var pages = await client.QueryAllAsync(options.GroupsDatabaseId, NotionClient.TextEqualsFilter("ShareCode", shareCode), ct);
        return pages.Count > 0 ? MapGroup(pages[0]) : null;
    }

    public async Task<bool> IsGroupCreatorAsync(long groupId, long userId, CancellationToken ct = default)
    {
        var filter = NotionClient.AndFilter(
            NotionClient.NumberEqualsFilter("Id", groupId),
            NotionClient.NumberEqualsFilter("CreatedUserId", userId));
        var pages = await client.QueryAllAsync(options.GroupsDatabaseId, filter, ct);
        return pages.Count > 0;
    }

    public async Task<List<TblGroup>> GetUserGroupsAsync(long userId, CancellationToken ct = default)
    {
        var memberPages = await client.QueryAllAsync(
            options.GroupMembersDatabaseId,
            NotionClient.NumberEqualsFilter("UserId", userId),
            ct);

        var groupIds = memberPages
            .Select(p => NotionClient.GetInt64(p, "GroupId"))
            .ToHashSet();

        if (groupIds.Count == 0)
            return new List<TblGroup>();

        var groupPages = await client.QueryAllAsync(options.GroupsDatabaseId, ct: ct);
        return groupPages
            .Select(MapGroup)
            .Where(g => groupIds.Contains(g.Id))
            .ToList();
    }

    public async Task<bool> IsGroupMemberAsync(long groupId, long userId, CancellationToken ct = default)
    {
        var filter = NotionClient.AndFilter(
            NotionClient.NumberEqualsFilter("GroupId", groupId),
            NotionClient.NumberEqualsFilter("UserId", userId));
        var pages = await client.QueryAllAsync(options.GroupMembersDatabaseId, filter, ct);
        return pages.Count > 0;
    }

    public async Task<List<long>> GetGroupMemberIdsAsync(long groupId, CancellationToken ct = default)
    {
        var pages = await client.QueryAllAsync(
            options.GroupMembersDatabaseId,
            NotionClient.NumberEqualsFilter("GroupId", groupId),
            ct);

        return pages.Select(p => NotionClient.GetInt64(p, "UserId")).ToList();
    }

    public async Task<List<TblGroupMember>> GetGroupMembersWithUsersAsync(long groupId, CancellationToken ct = default)
    {
        var memberPages = await client.QueryAllAsync(
            options.GroupMembersDatabaseId,
            NotionClient.NumberEqualsFilter("GroupId", groupId),
            ct);

        if (memberPages.Count == 0)
            return new List<TblGroupMember>();

        var users = await LoadAllUsersMapAsync(ct);
        var members = new List<TblGroupMember>(memberPages.Count);
        foreach (var page in memberPages)
        {
            var member = MapGroupMember(page);
            member.User = users.GetValueOrDefault(member.UserId) ?? CreateFallbackUser(member.UserId);
            members.Add(member);
        }

        return members;
    }

    public async Task<TblGroupMember> AddGroupMemberAsync(TblGroupMember member, CancellationToken ct = default)
    {
        if (member.Id <= 0)
            member.Id = GenerateId();

        await client.CreatePageAsync(options.GroupMembersDatabaseId, new Dictionary<string, object?>
        {
            ["Description"] = NotionClient.TitleProp(member.Description ?? $"Member {member.UserId}"),
            ["Id"] = NotionClient.NumberProp(member.Id),
            ["GroupId"] = NotionClient.NumberProp(member.GroupId),
            ["UserId"] = NotionClient.NumberProp(member.UserId),
            ["JoinedAt"] = NotionClient.DateProp(member.JoinedAt)
        }, ct);

        return member;
    }

    public async Task<int> CountGroupListsAsync(long groupId, CancellationToken ct = default)
    {
        var pages = await client.QueryAllAsync(
            options.ExpenseListsDatabaseId,
            NotionClient.NumberEqualsFilter("GroupId", groupId),
            ct);
        return pages.Count;
    }

    public async Task<TblExpenseList> AddExpenseListAsync(TblExpenseList list, CancellationToken ct = default)
    {
        if (list.Id <= 0)
            list.Id = GenerateId();

        await client.CreatePageAsync(options.ExpenseListsDatabaseId, new Dictionary<string, object?>
        {
            ["Name"] = NotionClient.TitleProp(list.Name),
            ["Id"] = NotionClient.NumberProp(list.Id),
            ["GroupId"] = NotionClient.NumberProp(list.GroupId),
            ["IsDefault"] = NotionClient.CheckboxProp(list.IsDefault),
            ["CreatedUserId"] = NotionClient.NumberProp(list.CreatedUserId),
            ["CreatedAt"] = NotionClient.DateProp(list.CreatedAt)
        }, ct);

        return list;
    }

    public async Task<List<TblExpenseList>> GetGroupListsAsync(long groupId, CancellationToken ct = default)
    {
        var pages = await client.QueryAllAsync(
            options.ExpenseListsDatabaseId,
            NotionClient.NumberEqualsFilter("GroupId", groupId),
            ct);

        return pages
            .Select(MapExpenseList)
            .OrderByDescending(l => l.IsDefault)
            .ThenBy(l => l.CreatedAt)
            .ToList();
    }

    public async Task<TblExpenseList?> GetExpenseListByIdAsync(long listId, CancellationToken ct = default)
    {
        var pages = await client.QueryAllAsync(
            options.ExpenseListsDatabaseId,
            NotionClient.NumberEqualsFilter("Id", listId),
            ct);
        return pages.Count > 0 ? MapExpenseList(pages[0]) : null;
    }

    public async Task<TblExpenseList?> UpdateExpenseListNameAsync(long listId, string name, CancellationToken ct = default)
    {
        var pages = await client.QueryAllAsync(
            options.ExpenseListsDatabaseId,
            NotionClient.NumberEqualsFilter("Id", listId),
            ct);

        if (pages.Count == 0)
            return null;

        await client.UpdatePageAsync(NotionClient.GetPageId(pages[0]), new Dictionary<string, object?>
        {
            ["Name"] = NotionClient.TitleProp(name)
        }, ct);

        var updated = MapExpenseList(pages[0]);
        updated.Name = name;
        return updated;
    }

    public async Task<bool> HasRemainingShareRecordsAsync(long listId, CancellationToken ct = default)
    {
        var expensePages = await client.QueryAllAsync(
            options.SharedExpensesDatabaseId,
            NotionClient.NumberEqualsFilter("ExpenseListId", listId),
            ct);

        var expenseIds = expensePages.Select(p => NotionClient.GetInt64(p, "Id")).ToHashSet();
        if (expenseIds.Count == 0)
            return false;

        var sharePages = await client.QueryAllAsync(options.ShareRecordsDatabaseId, ct: ct);
        return sharePages.Any(p =>
            expenseIds.Contains(NotionClient.GetInt64(p, "SharedExpenseId"))
            && string.Equals(NotionClient.GetString(p, "Status"), RemainingStatus, StringComparison.OrdinalIgnoreCase));
    }

    public async Task DeleteExpenseListCascadeAsync(long listId, CancellationToken ct = default)
    {
        var listPages = await client.QueryAllAsync(
            options.ExpenseListsDatabaseId,
            NotionClient.NumberEqualsFilter("Id", listId),
            ct);

        if (listPages.Count == 0)
            return;

        var expensePages = await client.QueryAllAsync(
            options.SharedExpensesDatabaseId,
            NotionClient.NumberEqualsFilter("ExpenseListId", listId),
            ct);

        var expenseIds = expensePages.Select(p => NotionClient.GetInt64(p, "Id")).ToHashSet();
        if (expenseIds.Count > 0)
        {
            var sharePages = await client.QueryAllAsync(options.ShareRecordsDatabaseId, ct: ct);
            foreach (var sharePage in sharePages.Where(p => expenseIds.Contains(NotionClient.GetInt64(p, "SharedExpenseId"))))
                await client.ArchivePageAsync(NotionClient.GetPageId(sharePage), ct);

            foreach (var expensePage in expensePages)
                await client.ArchivePageAsync(NotionClient.GetPageId(expensePage), ct);
        }

        await client.ArchivePageAsync(NotionClient.GetPageId(listPages[0]), ct);
    }

    public async Task<TblSharedExpense> AddSharedExpenseAsync(
        TblSharedExpense expense, List<TblShareRecord> shareRecords, CancellationToken ct = default)
    {
        if (expense.Id <= 0)
            expense.Id = GenerateId();

        await client.CreatePageAsync(options.SharedExpensesDatabaseId, BuildExpenseProperties(expense), ct);

        foreach (var record in shareRecords)
        {
            if (record.Id <= 0)
                record.Id = GenerateId();
            record.SharedExpenseId = expense.Id;

            await client.CreatePageAsync(options.ShareRecordsDatabaseId, BuildShareRecordProperties(record), ct);
        }

        expense.TblShareRecords = shareRecords;
        return expense;
    }

    public async Task<TblSharedExpense?> GetSharedExpenseByIdAsync(
        long expenseId, bool includeGroup = false, CancellationToken ct = default)
    {
        var expensePages = await client.QueryAllAsync(
            options.SharedExpensesDatabaseId,
            NotionClient.NumberEqualsFilter("Id", expenseId),
            ct);

        if (expensePages.Count == 0)
            return null;

        var expense = MapSharedExpense(expensePages[0]);
        var list = await GetExpenseListByIdAsync(expense.ExpenseListId, ct);
        if (list is not null)
        {
            if (includeGroup)
                list.Group = await GetGroupByIdAsync(list.GroupId, includeMembersWithUsers: false, ct) ?? new TblGroup { Id = list.GroupId };
            expense.ExpenseList = list;
        }

        var sharePages = await client.QueryAllAsync(
            options.ShareRecordsDatabaseId,
            NotionClient.NumberEqualsFilter("SharedExpenseId", expenseId),
            ct);

        var users = await LoadAllUsersMapAsync(ct);
        expense.PaidByUser = users.GetValueOrDefault(expense.PaidByUserId) ?? CreateFallbackUser(expense.PaidByUserId);
        expense.TblShareRecords = sharePages.Select(p =>
        {
            var record = MapShareRecord(p);
            record.User = users.GetValueOrDefault(record.UserId) ?? CreateFallbackUser(record.UserId);
            return record;
        }).ToList();

        return expense;
    }

    public async Task<List<TblSharedExpense>> GetExpensesByListAsync(long listId, CancellationToken ct = default)
    {
        var expensePages = await client.QueryAllAsync(
            options.SharedExpensesDatabaseId,
            NotionClient.NumberEqualsFilter("ExpenseListId", listId),
            ct);

        if (expensePages.Count == 0)
            return new List<TblSharedExpense>();

        var expenses = expensePages
            .Select(MapSharedExpense)
            .OrderByDescending(e => e.CreatedAt)
            .ToList();

        var expenseIds = expenses.Select(e => e.Id).ToHashSet();
        var sharePages = await client.QueryAllAsync(options.ShareRecordsDatabaseId, ct: ct);
        var users = await LoadAllUsersMapAsync(ct);

        var sharesByExpense = sharePages
            .Select(MapShareRecord)
            .Where(r => expenseIds.Contains(r.SharedExpenseId))
            .GroupBy(r => r.SharedExpenseId)
            .ToDictionary(g => g.Key, g => g.ToList());

        foreach (var expense in expenses)
        {
            expense.PaidByUser = users.GetValueOrDefault(expense.PaidByUserId) ?? CreateFallbackUser(expense.PaidByUserId);
            var records = sharesByExpense.GetValueOrDefault(expense.Id) ?? new List<TblShareRecord>();
            foreach (var record in records)
                record.User = users.GetValueOrDefault(record.UserId) ?? CreateFallbackUser(record.UserId);

            expense.TblShareRecords = records;
        }

        return expenses;
    }

    public async Task<PagedExpensesData> GetPagedExpensesAsync(ExpensePageQuery query, CancellationToken ct = default)
    {
        var allExpenses = await GetExpensesByListAsync(query.ListId, ct);
        var allCount = allExpenses.Count;
        var totalSpent = allExpenses.Sum(e => e.Amount);
        var unsettledCount = allExpenses.Count(HasUnsettledShares);
        var settledCount = allCount - unsettledCount;

        IEnumerable<TblSharedExpense> filtered = allExpenses;
        if (!string.IsNullOrWhiteSpace(query.Status)
            && !query.Status.Equals(FilterStatusAll, StringComparison.OrdinalIgnoreCase))
        {
            if (query.Status.Equals(FilterStatusSettled, StringComparison.OrdinalIgnoreCase))
                filtered = filtered.Where(e => !HasUnsettledShares(e));
            else if (query.Status.Equals(FilterStatusUnsettled, StringComparison.OrdinalIgnoreCase))
                filtered = filtered.Where(HasUnsettledShares);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            filtered = filtered.Where(e =>
                ContainsIgnoreCase(e.Name, term)
                || ContainsIgnoreCase(e.Category, term)
                || ContainsIgnoreCase(e.PaidByUser?.FullName, term)
                || ContainsIgnoreCase(e.Description, term));
        }

        var filteredList = filtered.ToList();
        var pageItems = filteredList
            .Skip((query.PageNumber - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToList();

        return new PagedExpensesData(pageItems, filteredList.Count, allCount, unsettledCount, settledCount, totalSpent);
    }

    public async Task<TblSharedExpense> UpdateSharedExpenseAsync(
        TblSharedExpense expense, List<TblShareRecord> newShareRecords, CancellationToken ct = default)
    {
        var expensePages = await client.QueryAllAsync(
            options.SharedExpensesDatabaseId,
            NotionClient.NumberEqualsFilter("Id", expense.Id),
            ct);

        if (expensePages.Count == 0)
            throw new InvalidOperationException($"Expense {expense.Id} not found in Notion.");

        await client.UpdatePageAsync(NotionClient.GetPageId(expensePages[0]), BuildExpenseProperties(expense), ct);

        var oldSharePages = await client.QueryAllAsync(
            options.ShareRecordsDatabaseId,
            NotionClient.NumberEqualsFilter("SharedExpenseId", expense.Id),
            ct);

        foreach (var oldPage in oldSharePages)
            await client.ArchivePageAsync(NotionClient.GetPageId(oldPage), ct);

        foreach (var record in newShareRecords)
        {
            if (record.Id <= 0)
                record.Id = GenerateId();
            record.SharedExpenseId = expense.Id;

            await client.CreatePageAsync(options.ShareRecordsDatabaseId, BuildShareRecordProperties(record), ct);
        }

        expense.TblShareRecords = newShareRecords;
        return expense;
    }

    public async Task DeleteSharedExpenseAsync(long expenseId, CancellationToken ct = default)
    {
        var sharePages = await client.QueryAllAsync(
            options.ShareRecordsDatabaseId,
            NotionClient.NumberEqualsFilter("SharedExpenseId", expenseId),
            ct);

        foreach (var sharePage in sharePages)
            await client.ArchivePageAsync(NotionClient.GetPageId(sharePage), ct);

        var expensePages = await client.QueryAllAsync(
            options.SharedExpensesDatabaseId,
            NotionClient.NumberEqualsFilter("Id", expenseId),
            ct);

        if (expensePages.Count > 0)
            await client.ArchivePageAsync(NotionClient.GetPageId(expensePages[0]), ct);
    }

    public async Task<TblShareRecord?> GetShareRecordByIdAsync(long shareRecordId, CancellationToken ct = default)
    {
        var pages = await client.QueryAllAsync(
            options.ShareRecordsDatabaseId,
            NotionClient.NumberEqualsFilter("Id", shareRecordId),
            ct);

        if (pages.Count == 0)
            return null;

        var record = MapShareRecord(pages[0]);
        var expensePages = await client.QueryAllAsync(
            options.SharedExpensesDatabaseId,
            NotionClient.NumberEqualsFilter("Id", record.SharedExpenseId),
            ct);

        if (expensePages.Count == 0)
            return null;

        var expense = MapSharedExpense(expensePages[0]);
        var list = await GetExpenseListByIdAsync(expense.ExpenseListId, ct);
        if (list is null)
            return null;

        expense.ExpenseList = list;
        record.SharedExpense = expense;
        record.User = await GetUserByIdAsync(record.UserId, ct) ?? CreateFallbackUser(record.UserId);
        return record;
    }

    public async Task SettleShareRecordAsync(long shareRecordId, long confirmerUserId, DateTime settledAt, CancellationToken ct = default)
    {
        var pages = await client.QueryAllAsync(
            options.ShareRecordsDatabaseId,
            NotionClient.NumberEqualsFilter("Id", shareRecordId),
            ct);

        if (pages.Count == 0)
            return;

        await client.UpdatePageAsync(NotionClient.GetPageId(pages[0]), new Dictionary<string, object?>
        {
            ["Status"] = NotionClient.TitleProp(SettledStatus),
            ["SettledAt"] = NotionClient.DateProp(settledAt),
            ["ConfirmedByUserId"] = NotionClient.NumberProp(confirmerUserId)
        }, ct);
    }

    private async Task<Dictionary<long, TblUser>> LoadAllUsersMapAsync(CancellationToken ct)
    {
        var pages = await client.QueryAllAsync(options.UsersDatabaseId, ct: ct);
        var map = new Dictionary<long, TblUser>();
        foreach (var page in pages)
        {
            var user = MapUser(page);
            map[user.Id] = user;
        }

        return map;
    }

    private static Dictionary<string, object?> BuildExpenseProperties(TblSharedExpense expense) => new()
    {
        ["Name"] = NotionClient.TitleProp(expense.Name),
        ["Id"] = NotionClient.NumberProp(expense.Id),
        ["ExpenseListId"] = NotionClient.NumberProp(expense.ExpenseListId),
        ["Description"] = NotionClient.TextProp(expense.Description),
        ["Category"] = NotionClient.TextProp(expense.Category),
        ["Amount"] = NotionClient.NumberProp(expense.Amount),
        ["PaidByUserId"] = NotionClient.NumberProp(expense.PaidByUserId),
        ["ExcludePayerFromShare"] = NotionClient.CheckboxProp(expense.ExcludePayerFromShare),
        ["SharePerPerson"] = NotionClient.NumberProp(expense.SharePerPerson),
        ["CreatedUserId"] = NotionClient.NumberProp(expense.CreatedUserId),
        ["CreatedAt"] = NotionClient.DateProp(expense.CreatedAt),
        ["UpdatedAt"] = NotionClient.DateProp(expense.UpdatedAt)
    };

    private static Dictionary<string, object?> BuildShareRecordProperties(TblShareRecord record) => new()
    {
        ["Status"] = NotionClient.TitleProp(record.Status),
        ["Id"] = NotionClient.NumberProp(record.Id),
        ["SharedExpenseId"] = NotionClient.NumberProp(record.SharedExpenseId),
        ["UserId"] = NotionClient.NumberProp(record.UserId),
        ["Amount"] = NotionClient.NumberProp(record.Amount),
        ["IsPaidFirst"] = NotionClient.CheckboxProp(record.IsPaidFirst),
        ["ConfirmedByUserId"] = NotionClient.NumberProp(record.ConfirmedByUserId),
        ["SettledAt"] = NotionClient.DateProp(record.SettledAt),
        ["CreatedAt"] = NotionClient.DateProp(record.CreatedAt)
    };

    private static TblUser MapUser(JsonElement page) => new()
    {
        Id = NotionClient.GetInt64(page, "Id"),
        FullName = NotionClient.GetString(page, "FullName"),
        PhoneNumber = NotionClient.GetString(page, "PhoneNumber"),
        Password = NotionClient.GetString(page, "Password"),
        CreatedAt = NotionClient.GetDateTime(page, "CreatedAt")
    };

    private static TblGroup MapGroup(JsonElement page) => new()
    {
        Id = NotionClient.GetInt64(page, "Id"),
        Name = NotionClient.GetString(page, "Name"),
        ShareCode = NotionClient.GetString(page, "ShareCode"),
        CreatedUserId = NotionClient.GetInt64(page, "CreatedUserId"),
        CreatedAt = NotionClient.GetDateTime(page, "CreatedAt")
    };

    private static TblGroupMember MapGroupMember(JsonElement page)
    {
        var desc = NotionClient.GetString(page, "Description");
        return new TblGroupMember
        {
            Id = NotionClient.GetInt64(page, "Id"),
            GroupId = NotionClient.GetInt64(page, "GroupId"),
            UserId = NotionClient.GetInt64(page, "UserId"),
            Description = string.IsNullOrEmpty(desc) ? null : desc,
            JoinedAt = NotionClient.GetDateTime(page, "JoinedAt")
        };
    }

    private static TblExpenseList MapExpenseList(JsonElement page) => new()
    {
        Id = NotionClient.GetInt64(page, "Id"),
        GroupId = NotionClient.GetInt64(page, "GroupId"),
        Name = NotionClient.GetString(page, "Name"),
        IsDefault = NotionClient.GetBool(page, "IsDefault"),
        CreatedUserId = NotionClient.GetInt64(page, "CreatedUserId"),
        CreatedAt = NotionClient.GetDateTime(page, "CreatedAt")
    };

    private static TblSharedExpense MapSharedExpense(JsonElement page)
    {
        var desc = NotionClient.GetString(page, "Description");
        var cat = NotionClient.GetString(page, "Category");
        return new TblSharedExpense
        {
            Id = NotionClient.GetInt64(page, "Id"),
            ExpenseListId = NotionClient.GetInt64(page, "ExpenseListId"),
            Name = NotionClient.GetString(page, "Name"),
            Description = string.IsNullOrEmpty(desc) ? null : desc,
            Category = string.IsNullOrEmpty(cat) ? null : cat,
            Amount = NotionClient.GetDecimal(page, "Amount"),
            PaidByUserId = NotionClient.GetInt64(page, "PaidByUserId"),
            ExcludePayerFromShare = NotionClient.GetBool(page, "ExcludePayerFromShare"),
            SharePerPerson = NotionClient.GetDecimal(page, "SharePerPerson"),
            CreatedUserId = NotionClient.GetInt64(page, "CreatedUserId"),
            CreatedAt = NotionClient.GetDateTime(page, "CreatedAt"),
            UpdatedAt = NotionClient.GetNullableDateTime(page, "UpdatedAt")
        };
    }

    private static TblShareRecord MapShareRecord(JsonElement page) => new()
    {
        Id = NotionClient.GetInt64(page, "Id"),
        SharedExpenseId = NotionClient.GetInt64(page, "SharedExpenseId"),
        UserId = NotionClient.GetInt64(page, "UserId"),
        Amount = NotionClient.GetDecimal(page, "Amount"),
        IsPaidFirst = NotionClient.GetBool(page, "IsPaidFirst"),
        Status = NotionClient.GetString(page, "Status"),
        ConfirmedByUserId = NotionClient.GetNullableInt64(page, "ConfirmedByUserId"),
        SettledAt = NotionClient.GetNullableDateTime(page, "SettledAt"),
        CreatedAt = NotionClient.GetDateTime(page, "CreatedAt")
    };

    private static bool HasUnsettledShares(TblSharedExpense expense) =>
        expense.TblShareRecords.Any(r =>
            !r.IsPaidFirst && string.Equals(r.Status, RemainingStatus, StringComparison.OrdinalIgnoreCase));

    private static bool ContainsIgnoreCase(string? source, string term) =>
        !string.IsNullOrEmpty(source) && source.Contains(term, StringComparison.OrdinalIgnoreCase);

    private static TblUser CreateFallbackUser(long userId) => new()
    {
        Id = userId,
        FullName = "Unknown",
        PhoneNumber = string.Empty,
        Password = string.Empty
    };

    private static long GenerateId()
    {
        while (true)
        {
            var current = Volatile.Read(ref lastGeneratedId);
            var candidate = Math.Max(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), current + 1);
            if (Interlocked.CompareExchange(ref lastGeneratedId, candidate, current) == current)
                return candidate;
        }
    }
}
