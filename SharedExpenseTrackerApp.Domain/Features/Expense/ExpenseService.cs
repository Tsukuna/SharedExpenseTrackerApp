using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using SharedExpenseTrackerApp.Database.AppDbContextModels;
using SharedExpenseTrackerApp.Database.DataStore;
using SharedExpenseTrackerApp.Domain.Models.Expense;
using SharedExpenseTrackerApp.Domain.Shared;

namespace SharedExpenseTrackerApp.Domain.Features.Expense;

public class ExpenseService : IExpenseService
{
    private const int DefaultPageNumber = 1;
    private const int DefaultPageSize = 10;
    private const decimal LargeAmountThreshold = 1000m;
    private const decimal MediumAmountThreshold = 100m;
    private const decimal LargeRoundingStep = 100m;
    private const decimal MediumRoundingStep = 10m;
    private const decimal SmallRoundingStep = 1m;
    private const string UnknownUserName = "Unknown";

    private readonly IAppDataStore dataStore;
    private readonly ILogger<ExpenseService> logger;

    public ExpenseService(IAppDataStore dataStore, ILogger<ExpenseService> logger)
    {
        this.dataStore = dataStore;
        this.logger = logger;
    }

    public async Task<Result<SharedExpenseRespModel>> AddSharedExpenseAsync(
        long listId, long userId, CreateSharedExpenseReqModel request, CancellationToken ct = default)
    {
        if (request is null)
            return Result<SharedExpenseRespModel>.ValidationError("Expense details are required.");

        var validationError = ValidateExpenseInput(request.Name, request.Amount, request.PaidByUserId);
        if (validationError is not null)
            return Result<SharedExpenseRespModel>.ValidationError(validationError);

        try
        {
            var list = await dataStore.GetExpenseListByIdAsync(listId, ct);
            if (list is null)
                return Result<SharedExpenseRespModel>.NotFound("Expense list not found.");

            var groupMemberIds = await dataStore.GetGroupMemberIdsAsync(list.GroupId, ct);
            if (!groupMemberIds.Contains(userId))
                return Result<SharedExpenseRespModel>.ValidationError("You are not a member of this group.");

            if (!groupMemberIds.Contains(request.PaidByUserId))
                return Result<SharedExpenseRespModel>.ValidationError("The selected payer is not a member of this group.");

            List<long> shareUserIds;
            if (request.ShareAmongUserIds is { Count: > 0 })
            {
                shareUserIds = request.ShareAmongUserIds.Distinct().ToList();
                if (shareUserIds.Except(groupMemberIds).Any())
                    return Result<SharedExpenseRespModel>.ValidationError("Some selected share members are not in this group.");
            }
            else
            {
                shareUserIds = groupMemberIds;
            }

            var treatedAmount = CalculateTreatedAmount(request.Amount, request.TreatedAmount, request.ExcludePayerFromShare);
            var remainingAmount = Math.Max(0m, request.Amount - treatedAmount);
            var hasTreat = treatedAmount > 0m;
            var hasExplicitParticipants = request.ShareAmongUserIds is { Count: > 0 };
            var splitMembers = ResolveSplitMembers(shareUserIds, request.PaidByUserId, hasTreat, request.ExcludePayerFromShare, hasExplicitParticipants);

            if (splitMembers.Count == 0 && remainingAmount > 0m)
                return Result<SharedExpenseRespModel>.ValidationError("At least one participant must be selected to share the expense.");

            var sharePerPerson = CalculateSharePerPerson(remainingAmount, splitMembers.Count);
            var shareRecords = BuildShareRecords(
                sharedExpenseId: 0,
                totalAmount: request.Amount,
                remainingAmount: remainingAmount,
                paidByUserId: request.PaidByUserId,
                hasTreat: hasTreat,
                splitMembers: splitMembers,
                sharePerPerson: sharePerPerson,
                existingSettled: null);

            var expense = new TblSharedExpense
            {
                ExpenseListId = listId,
                Name = request.Name.Trim(),
                Description = FormatDescriptionWithMetadata(request.Description, treatedAmount),
                Category = request.Category?.Trim(),
                Amount = request.Amount,
                PaidByUserId = request.PaidByUserId,
                ExcludePayerFromShare = hasTreat || request.ExcludePayerFromShare,
                SharePerPerson = sharePerPerson,
                CreatedUserId = userId,
                CreatedAt = DateTime.UtcNow
            };

            expense = await dataStore.AddSharedExpenseAsync(expense, shareRecords, ct);

            var participantUsers = await dataStore.GetUserFullNamesAsync(
                shareRecords.Select(r => r.UserId).Append(request.PaidByUserId), ct);
            var payerName = participantUsers.GetValueOrDefault(request.PaidByUserId, UnknownUserName);

            return Result<SharedExpenseRespModel>.Success(
                MapToRespModel(expense, payerName, shareRecords, participantUsers),
                "Expense added successfully.");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "AddSharedExpenseAsync failed unexpectedly for ListId {ListId}, UserId {UserId}.", listId, userId);
            return Result<SharedExpenseRespModel>.SystemError("An unexpected error occurred while adding the expense.");
        }
    }

    public async Task<Result<SharedExpenseRespModel>> GetExpenseDetailAsync(
        long expenseId, long userId, CancellationToken ct = default)
    {
        try
        {
            var expense = await dataStore.GetSharedExpenseByIdAsync(expenseId, includeGroup: false, ct);
            if (expense is null)
                return Result<SharedExpenseRespModel>.NotFound("Expense not found.");

            if (!await dataStore.IsGroupMemberAsync(expense.ExpenseList.GroupId, userId, ct))
                return Result<SharedExpenseRespModel>.ValidationError("You are not a member of this group.");

            return Result<SharedExpenseRespModel>.Success(MapExpenseWithLoadedUsers(expense));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "GetExpenseDetailAsync failed unexpectedly for ExpenseId {ExpenseId}, UserId {UserId}.", expenseId, userId);
            return Result<SharedExpenseRespModel>.SystemError("An unexpected error occurred while loading the expense.");
        }
    }

    public async Task<Result<SharedExpenseRespModel>> UpdateSharedExpenseAsync(
        long expenseId, long userId, UpdateSharedExpenseReqModel request, CancellationToken ct = default)
    {
        if (request is null)
            return Result<SharedExpenseRespModel>.ValidationError("Expense details are required.");

        try
        {
            var expense = await dataStore.GetSharedExpenseByIdAsync(expenseId, includeGroup: true, ct);
            if (expense is null)
                return Result<SharedExpenseRespModel>.NotFound("Expense not found.");

            if (!CanManageExpense(expense, userId))
                return Result<SharedExpenseRespModel>.ValidationError("Only the creator or payer can edit this expense.");

            if (string.IsNullOrWhiteSpace(request.Name))
                return Result<SharedExpenseRespModel>.ValidationError("Expense name is required.");

            if (request.Amount <= 0m)
                return Result<SharedExpenseRespModel>.ValidationError("Amount must be greater than zero.");

            var groupMemberIds = await dataStore.GetGroupMemberIdsAsync(expense.ExpenseList.GroupId, ct);
            if (!groupMemberIds.Contains(request.PaidByUserId))
                return Result<SharedExpenseRespModel>.ValidationError("The selected payer is not a member of this group.");

            var hasExplicitParticipants = request.ShareAmongUserIds is { Count: > 0 };
            var shareUserIds = hasExplicitParticipants
                ? request.ShareAmongUserIds!.Distinct().Intersect(groupMemberIds).ToList()
                : groupMemberIds;

            var treatedAmount = CalculateTreatedAmount(request.Amount, request.TreatedAmount, request.ExcludePayerFromShare);
            var remainingAmount = Math.Max(0m, request.Amount - treatedAmount);
            var hasTreat = treatedAmount > 0m;
            var splitMembers = ResolveSplitMembers(shareUserIds, request.PaidByUserId, hasTreat, request.ExcludePayerFromShare, hasExplicitParticipants);

            if (splitMembers.Count == 0 && remainingAmount > 0m)
                return Result<SharedExpenseRespModel>.ValidationError("At least one participant must be selected.");

            var sharePerPerson = CalculateSharePerPerson(remainingAmount, splitMembers.Count);

            // Preserve existing settlement status per participant so edits do not wipe recorded cash settlements.
            var existingSettled = expense.TblShareRecords
                .Where(r => !r.IsPaidFirst && ShareRecordStatus.IsSettled(r.Status))
                .ToDictionary(r => r.UserId);

            expense.Name = request.Name.Trim();
            expense.Description = FormatDescriptionWithMetadata(request.Description, treatedAmount);
            expense.Category = request.Category?.Trim();
            expense.Amount = request.Amount;
            expense.PaidByUserId = request.PaidByUserId;
            expense.ExcludePayerFromShare = hasTreat || request.ExcludePayerFromShare;
            expense.SharePerPerson = sharePerPerson;
            expense.UpdatedAt = DateTime.UtcNow;

            var newShareRecords = BuildShareRecords(
                sharedExpenseId: expense.Id,
                totalAmount: request.Amount,
                remainingAmount: remainingAmount,
                paidByUserId: request.PaidByUserId,
                hasTreat: hasTreat,
                splitMembers: splitMembers,
                sharePerPerson: sharePerPerson,
                existingSettled: existingSettled);

            expense = await dataStore.UpdateSharedExpenseAsync(expense, newShareRecords, ct);

            var participantUsers = await dataStore.GetUserFullNamesAsync(
                newShareRecords.Select(r => r.UserId).Append(request.PaidByUserId), ct);
            var payerName = participantUsers.GetValueOrDefault(request.PaidByUserId, UnknownUserName);

            return Result<SharedExpenseRespModel>.Success(
                MapToRespModel(expense, payerName, newShareRecords, participantUsers),
                "Expense updated successfully.");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "UpdateSharedExpenseAsync failed unexpectedly for ExpenseId {ExpenseId}, UserId {UserId}.", expenseId, userId);
            return Result<SharedExpenseRespModel>.SystemError("An unexpected error occurred while updating the expense.");
        }
    }

    public async Task<Result<bool>> DeleteSharedExpenseAsync(
        long expenseId, long userId, CancellationToken ct = default)
    {
        try
        {
            var expense = await dataStore.GetSharedExpenseByIdAsync(expenseId, includeGroup: true, ct);
            if (expense is null)
                return Result<bool>.NotFound("Expense not found.");

            if (!CanManageExpense(expense, userId))
                return Result<bool>.ValidationError("Only the creator or payer can delete this expense.");

            await dataStore.DeleteSharedExpenseAsync(expenseId, ct);
            return Result<bool>.Success(true, "Expense deleted successfully.");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "DeleteSharedExpenseAsync failed unexpectedly for ExpenseId {ExpenseId}, UserId {UserId}.", expenseId, userId);
            return Result<bool>.SystemError("An unexpected error occurred while deleting the expense.");
        }
    }

    public async Task<Result<List<SharedExpenseRespModel>>> GetExpensesByListAsync(
        long listId, long userId, CancellationToken ct = default)
    {
        try
        {
            var list = await dataStore.GetExpenseListByIdAsync(listId, ct);
            if (list is null)
                return Result<List<SharedExpenseRespModel>>.NotFound("Expense list not found.");

            if (!await dataStore.IsGroupMemberAsync(list.GroupId, userId, ct))
                return Result<List<SharedExpenseRespModel>>.ValidationError("You are not a member of this group.");

            var expenses = await dataStore.GetExpensesByListAsync(listId, ct);
            return Result<List<SharedExpenseRespModel>>.Success(expenses.Select(MapExpenseWithLoadedUsers).ToList());
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "GetExpensesByListAsync failed unexpectedly for ListId {ListId}, UserId {UserId}.", listId, userId);
            return Result<List<SharedExpenseRespModel>>.SystemError("An unexpected error occurred while loading expenses.");
        }
    }

    public async Task<Result<PagedExpenseListRespModel>> GetPagedExpensesAsync(
        ExpenseListFilterReqModel filter, long currentUserId, CancellationToken ct = default)
    {
        if (filter is null)
            return Result<PagedExpenseListRespModel>.ValidationError("Filter is required.");

        try
        {
            var list = await dataStore.GetExpenseListByIdAsync(filter.ListId, ct);
            if (list is null)
                return Result<PagedExpenseListRespModel>.NotFound("Expense list not found.");

            if (!await dataStore.IsGroupMemberAsync(list.GroupId, currentUserId, ct))
                return Result<PagedExpenseListRespModel>.ValidationError("You are not a member of this group.");

            var pageNumber = filter.PageNumber <= 0 ? DefaultPageNumber : filter.PageNumber;
            var pageSize = filter.PageSize <= 0 ? DefaultPageSize : filter.PageSize;

            var pagedData = await dataStore.GetPagedExpensesAsync(
                new ExpensePageQuery(filter.ListId, filter.Status, filter.Search, pageNumber, pageSize), ct);

            var response = new PagedExpenseListRespModel
            {
                Items = pagedData.Items.Select(MapExpenseWithLoadedUsers).ToList(),
                TotalCount = pagedData.TotalFilteredCount,
                PageNumber = pageNumber,
                PageSize = pageSize,
                AllCount = pagedData.AllCount,
                UnsettledCount = pagedData.UnsettledCount,
                SettledCount = pagedData.SettledCount,
                TotalSpent = pagedData.TotalSpent
            };

            return Result<PagedExpenseListRespModel>.Success(response);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "GetPagedExpensesAsync failed unexpectedly for ListId {ListId}, UserId {UserId}.", filter.ListId, currentUserId);
            return Result<PagedExpenseListRespModel>.SystemError("An unexpected error occurred while loading expenses.");
        }
    }

    public async Task<Result<ShareRecordRespModel>> SettleShareAsync(
        long shareRecordId, long confirmerUserId, CancellationToken ct = default)
    {
        try
        {
            var record = await dataStore.GetShareRecordByIdAsync(shareRecordId, ct);
            if (record is null)
                return Result<ShareRecordRespModel>.NotFound("Share record not found.");

            if (string.Equals(record.Status, ShareRecordStatus.Paid, StringComparison.OrdinalIgnoreCase))
                return Result<ShareRecordRespModel>.ValidationError("This is the payer's record — nothing to settle.");

            if (ShareRecordStatus.IsSettled(record.Status))
                return Result<ShareRecordRespModel>.ValidationError("This share has already been settled.");

            var groupId = record.SharedExpense.ExpenseList.GroupId;
            var originalPayerId = record.SharedExpense.PaidByUserId;
            var isGroupCreator = await dataStore.IsGroupCreatorAsync(groupId, confirmerUserId, ct);

            if (confirmerUserId != originalPayerId && !isGroupCreator)
                return Result<ShareRecordRespModel>.ValidationError("Only the original payer or group admin can confirm settlement.");

            var settledAt = DateTime.UtcNow;
            await dataStore.SettleShareRecordAsync(shareRecordId, confirmerUserId, settledAt, ct);

            return Result<ShareRecordRespModel>.Success(new ShareRecordRespModel
            {
                Id = record.Id,
                SharedExpenseId = record.SharedExpenseId,
                ExpenseListId = record.SharedExpense.ExpenseListId,
                GroupId = groupId,
                UserId = record.UserId,
                UserFullName = record.User.FullName,
                Amount = record.Amount,
                IsPaidFirst = record.IsPaidFirst,
                Status = ShareRecordStatus.Settled,
                CreatedAt = record.CreatedAt,
                SettledAt = settledAt
            }, "Share settled successfully.");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "SettleShareAsync failed unexpectedly for ShareRecordId {ShareRecordId}, UserId {UserId}.", shareRecordId, confirmerUserId);
            return Result<ShareRecordRespModel>.SystemError("An unexpected error occurred while settling the share.");
        }
    }

    public async Task<Result<ExpenseSummaryRespModel>> GetSummaryAsync(
        long listId, long userId, CancellationToken ct = default)
    {
        try
        {
            var list = await dataStore.GetExpenseListByIdAsync(listId, ct);
            if (list is null)
                return Result<ExpenseSummaryRespModel>.NotFound("Expense list not found.");

            if (!await dataStore.IsGroupMemberAsync(list.GroupId, userId, ct))
                return Result<ExpenseSummaryRespModel>.ValidationError("You are not a member of this group.");

            var expenses = await dataStore.GetExpensesByListAsync(listId, ct);
            var remainingRecords = expenses
                .SelectMany(e => e.TblShareRecords)
                .Where(r => ShareRecordStatus.IsRemaining(r.Status))
                .ToList();

            var summary = new ExpenseSummaryRespModel
            {
                TotalExpenseCount = expenses.Count,
                TotalAmount = expenses.Sum(e => e.Amount),
                RemainingShareCount = remainingRecords.Count,
                TotalRemainingAmount = remainingRecords.Sum(r => r.Amount),
                Expenses = expenses.Select(MapExpenseWithLoadedUsers).ToList()
            };

            return Result<ExpenseSummaryRespModel>.Success(summary);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "GetSummaryAsync failed unexpectedly for ListId {ListId}, UserId {UserId}.", listId, userId);
            return Result<ExpenseSummaryRespModel>.SystemError("An unexpected error occurred while loading the expense summary.");
        }
    }

    internal static List<decimal> CalculateFriendlyShares(decimal amount, int count)
    {
        if (count <= 0 || amount <= 0m) return new List<decimal>();
        if (count == 1) return new List<decimal> { amount };

        var exact = amount / count;
        var step = ResolveRoundingStep(amount);

        var baseShare = Math.Round(exact / step, MidpointRounding.AwayFromZero) * step;
        var diff = amount - (baseShare * count);

        var shares = Enumerable.Repeat(baseShare, count).ToList();
        var units = (int)Math.Round(diff / step, MidpointRounding.AwayFromZero);

        var index = 0;
        while (units > 0)
        {
            shares[index % count] += step;
            units--;
            index++;
        }

        while (units < 0)
        {
            shares[index % count] -= step;
            units++;
            index++;
        }

        return shares;
    }

    internal static (string? CleanDesc, string? LegacyCategory, decimal TreatedAmount) ParseMetadata(string? fullDescription)
    {
        if (string.IsNullOrWhiteSpace(fullDescription))
            return (null, null, 0m);

        var desc = fullDescription.Trim();
        string? legacyCat = null;
        var treated = 0m;

        // Parse metadata tags strictly anchored to the start of the description.
        bool matched;
        do
        {
            matched = false;
            var catMatch = Regex.Match(desc, @"^\[Category:\s*([^\]]+)\]\s*");
            if (catMatch.Success)
            {
                legacyCat ??= catMatch.Groups[1].Value.Trim();
                desc = desc.Substring(catMatch.Length);
                matched = true;
                continue;
            }

            var treatMatch = Regex.Match(desc, @"^\[Treat:\s*([0-9\.]+)\]\s*");
            if (treatMatch.Success)
            {
                if (treated == 0m && decimal.TryParse(treatMatch.Groups[1].Value, out var parsedTreat))
                    treated = parsedTreat;

                desc = desc.Substring(treatMatch.Length);
                matched = true;
            }
        } while (matched);

        return (string.IsNullOrWhiteSpace(desc) ? null : desc, legacyCat, treated);
    }

    private static string? ValidateExpenseInput(string? name, decimal amount, long paidByUserId)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "Expense name is required.";

        if (amount <= 0m)
            return "Amount must be greater than zero.";

        if (paidByUserId <= 0)
            return "PaidBy user is required.";

        return null;
    }

    private static bool CanManageExpense(TblSharedExpense expense, long userId) =>
        expense.CreatedUserId == userId
        || expense.PaidByUserId == userId
        || expense.ExpenseList.Group.CreatedUserId == userId;

    private static decimal CalculateTreatedAmount(decimal amount, decimal? requestedTreat, bool excludePayerFromShare)
    {
        if (requestedTreat.HasValue && requestedTreat.Value > 0m)
            return Math.Min(amount, requestedTreat.Value);

        return excludePayerFromShare ? amount : 0m;
    }

    private static List<long> ResolveSplitMembers(
        List<long> shareUserIds,
        long paidByUserId,
        bool hasTreat,
        bool excludePayerFromShare,
        bool hasExplicitParticipants)
    {
        if (hasTreat || excludePayerFromShare)
            return shareUserIds.Where(id => id != paidByUserId).ToList();

        var splitMembers = shareUserIds.ToList();
        if (!hasExplicitParticipants && !splitMembers.Contains(paidByUserId))
            splitMembers.Add(paidByUserId);

        return splitMembers;
    }

    private static decimal CalculateSharePerPerson(decimal remainingAmount, int participantCount) =>
        participantCount > 0 ? Math.Round(remainingAmount / participantCount, 2) : 0m;

    private static List<TblShareRecord> BuildShareRecords(
        long sharedExpenseId,
        decimal totalAmount,
        decimal remainingAmount,
        long paidByUserId,
        bool hasTreat,
        List<long> splitMembers,
        decimal sharePerPerson,
        Dictionary<long, TblShareRecord>? existingSettled)
    {
        var now = DateTime.UtcNow;
        var shareRecords = new List<TblShareRecord>
        {
            new()
            {
                SharedExpenseId = sharedExpenseId,
                UserId = paidByUserId,
                Amount = totalAmount,
                IsPaidFirst = true,
                Status = ShareRecordStatus.Paid,
                CreatedAt = now
            }
        };

        if (hasTreat && remainingAmount <= 0m)
        {
            foreach (var participantId in splitMembers)
            {
                var previous = existingSettled?.GetValueOrDefault(participantId);

                shareRecords.Add(new TblShareRecord
                {
                    SharedExpenseId = sharedExpenseId,
                    UserId = participantId,
                    Amount = 0m,
                    IsPaidFirst = false,
                    Status = ShareRecordStatus.Settled,
                    SettledAt = previous?.SettledAt ?? now,
                    ConfirmedByUserId = previous is not null ? previous.ConfirmedByUserId : paidByUserId,
                    CreatedAt = now
                });
            }

            return shareRecords;
        }

        var friendlyShares = CalculateFriendlyShares(remainingAmount, splitMembers.Count);
        for (var i = 0; i < splitMembers.Count; i++)
        {
            var memberId = splitMembers[i];
            if (memberId == paidByUserId)
                continue;

            var shareAmount = i < friendlyShares.Count ? friendlyShares[i] : sharePerPerson;
            var previous = existingSettled?.GetValueOrDefault(memberId);

            shareRecords.Add(new TblShareRecord
            {
                SharedExpenseId = sharedExpenseId,
                UserId = memberId,
                Amount = shareAmount,
                IsPaidFirst = false,
                Status = previous is not null ? ShareRecordStatus.Settled : ShareRecordStatus.Remaining,
                SettledAt = previous?.SettledAt,
                ConfirmedByUserId = previous?.ConfirmedByUserId,
                CreatedAt = now
            });
        }

        return shareRecords;
    }

    private static decimal ResolveRoundingStep(decimal amount)
    {
        if (amount < MediumAmountThreshold) return SmallRoundingStep;
        if (amount < LargeAmountThreshold) return MediumRoundingStep;
        return LargeRoundingStep;
    }

    private static string FormatDescriptionWithMetadata(string? rawDescription, decimal treatedAmount)
    {
        var (cleanDesc, _, _) = ParseMetadata(rawDescription);

        var parts = new List<string>();
        if (treatedAmount > 0m)
            parts.Add($"[Treat: {treatedAmount:0.##}]");

        if (!string.IsNullOrWhiteSpace(cleanDesc))
            parts.Add(cleanDesc.Trim());

        return string.Join(" ", parts);
    }

    private static Dictionary<long, string> BuildUserNameMap(IEnumerable<TblShareRecord> records)
    {
        var userNames = new Dictionary<long, string>();
        foreach (var record in records)
        {
            if (record.User is not null && !userNames.ContainsKey(record.UserId))
                userNames[record.UserId] = record.User.FullName;
        }

        return userNames;
    }

    private static SharedExpenseRespModel MapExpenseWithLoadedUsers(TblSharedExpense expense) =>
        MapToRespModel(
            expense,
            expense.PaidByUser?.FullName ?? UnknownUserName,
            expense.TblShareRecords.ToList(),
            BuildUserNameMap(expense.TblShareRecords));

    private static SharedExpenseRespModel MapToRespModel(
        TblSharedExpense expense,
        string payerName,
        List<TblShareRecord> records,
        Dictionary<long, string> userNames)
    {
        var (cleanDesc, legacyCat, treatedAmount) = ParseMetadata(expense.Description);

        return new SharedExpenseRespModel
        {
            Id = expense.Id,
            ExpenseListId = expense.ExpenseListId,
            Name = expense.Name,
            Description = cleanDesc,
            Category = !string.IsNullOrWhiteSpace(expense.Category) ? expense.Category : legacyCat,
            TreatedAmount = treatedAmount,
            Amount = expense.Amount,
            SharePerPerson = expense.SharePerPerson,
            PaidByUserId = expense.PaidByUserId,
            PaidByUserName = payerName,
            ExcludePayerFromShare = expense.ExcludePayerFromShare,
            CreatedUserId = expense.CreatedUserId,
            CreatedAt = expense.CreatedAt,
            UpdatedAt = expense.UpdatedAt,
            ShareRecords = records.Select(r => new ShareRecordRespModel
            {
                Id = r.Id,
                SharedExpenseId = r.SharedExpenseId,
                ExpenseListId = expense.ExpenseListId,
                UserId = r.UserId,
                UserFullName = userNames.TryGetValue(r.UserId, out var name) ? name : UnknownUserName,
                Amount = r.Amount,
                IsPaidFirst = r.IsPaidFirst,
                Status = r.Status,
                CreatedAt = r.CreatedAt,
                SettledAt = r.SettledAt
            }).ToList()
        };
    }
}
