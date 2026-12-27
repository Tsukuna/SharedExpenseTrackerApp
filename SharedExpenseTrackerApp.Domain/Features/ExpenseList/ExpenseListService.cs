using Microsoft.Extensions.Logging;
using SharedExpenseTrackerApp.Database.AppDbContextModels;
using SharedExpenseTrackerApp.Database.DataStore;
using SharedExpenseTrackerApp.Domain.Models.Expense;
using SharedExpenseTrackerApp.Domain.Models.ExpenseList;
using SharedExpenseTrackerApp.Domain.Shared;

namespace SharedExpenseTrackerApp.Domain.Features.ExpenseList;

public class ExpenseListService : IExpenseListService
{
    private readonly IAppDataStore dataStore;
    private readonly ILogger<ExpenseListService> logger;

    public ExpenseListService(IAppDataStore dataStore, ILogger<ExpenseListService> logger)
    {
        this.dataStore = dataStore;
        this.logger = logger;
    }

    public async Task<Result<ExpenseListRespModel>> CreateExpenseListAsync(
        long groupId, long userId, CreateExpenseListReqModel request, CancellationToken ct = default)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.Name))
            return Result<ExpenseListRespModel>.ValidationError("List name is required.");

        try
        {
            if (!await dataStore.IsGroupMemberAsync(groupId, userId, ct))
                return Result<ExpenseListRespModel>.ValidationError("You are not a member of this group.");

            var existingCount = await dataStore.CountGroupListsAsync(groupId, ct);

            var list = await dataStore.AddExpenseListAsync(new TblExpenseList
            {
                GroupId = groupId,
                Name = request.Name,
                IsDefault = existingCount == 0,
                CreatedUserId = userId,
                CreatedAt = DateTime.UtcNow
            }, ct);

            return Result<ExpenseListRespModel>.Success(MapToRespModel(list), "Expense list created successfully.");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "CreateExpenseListAsync failed unexpectedly for GroupId {GroupId}, UserId {UserId}.", groupId, userId);
            return Result<ExpenseListRespModel>.SystemError("An unexpected error occurred while creating the expense list.");
        }
    }

    public async Task<Result<List<ExpenseListRespModel>>> GetGroupListsAsync(
        long groupId, long userId, CancellationToken ct = default)
    {
        try
        {
            if (!await dataStore.IsGroupMemberAsync(groupId, userId, ct))
                return Result<List<ExpenseListRespModel>>.ValidationError("You are not a member of this group.");

            var lists = await dataStore.GetGroupListsAsync(groupId, ct);
            return Result<List<ExpenseListRespModel>>.Success(lists.Select(MapToRespModel).ToList());
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "GetGroupListsAsync failed unexpectedly for GroupId {GroupId}, UserId {UserId}.", groupId, userId);
            return Result<List<ExpenseListRespModel>>.SystemError("An unexpected error occurred while loading expense lists.");
        }
    }

    public async Task<Result<ExpenseListDetailRespModel>> GetExpenseListByIdAsync(
        long listId, long userId, CancellationToken ct = default)
    {
        try
        {
            var list = await dataStore.GetExpenseListByIdAsync(listId, ct);
            if (list is null)
                return Result<ExpenseListDetailRespModel>.NotFound("Expense list not found.");

            if (!await dataStore.IsGroupMemberAsync(list.GroupId, userId, ct))
                return Result<ExpenseListDetailRespModel>.ValidationError("You are not a member of this group.");

            var expenses = await dataStore.GetExpensesByListAsync(listId, ct);

            var detail = new ExpenseListDetailRespModel
            {
                Id = list.Id,
                GroupId = list.GroupId,
                Name = list.Name,
                IsDefault = list.IsDefault,
                CreatedUserId = list.CreatedUserId,
                CreatedAt = list.CreatedAt,
                Expenses = expenses.Select(e => new SharedExpenseRespModel
                {
                    Id = e.Id,
                    ExpenseListId = e.ExpenseListId,
                    Name = e.Name,
                    Description = e.Description,
                    Amount = e.Amount,
                    SharePerPerson = e.SharePerPerson,
                    PaidByUserId = e.PaidByUserId,
                    PaidByUserName = e.PaidByUser.FullName,
                    ExcludePayerFromShare = e.ExcludePayerFromShare,
                    CreatedUserId = e.CreatedUserId,
                    CreatedAt = e.CreatedAt,
                    UpdatedAt = e.UpdatedAt,
                    ShareRecords = e.TblShareRecords.Select(r => new ShareRecordRespModel
                    {
                        Id = r.Id,
                        SharedExpenseId = r.SharedExpenseId,
                        UserId = r.UserId,
                        UserFullName = r.User.FullName,
                        Amount = r.Amount,
                        IsPaidFirst = r.IsPaidFirst,
                        Status = r.Status,
                        CreatedAt = r.CreatedAt,
                        SettledAt = r.SettledAt
                    }).ToList()
                }).ToList()
            };

            return Result<ExpenseListDetailRespModel>.Success(detail);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "GetExpenseListByIdAsync failed unexpectedly for ListId {ListId}, UserId {UserId}.", listId, userId);
            return Result<ExpenseListDetailRespModel>.SystemError("An unexpected error occurred while loading the expense list.");
        }
    }

    public async Task<Result<ExpenseListRespModel>> UpdateExpenseListAsync(
        long listId, long userId, UpdateExpenseListReqModel request, CancellationToken ct = default)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.Name))
            return Result<ExpenseListRespModel>.ValidationError("List name is required.");

        try
        {
            var list = await dataStore.GetExpenseListByIdAsync(listId, ct);
            if (list is null)
                return Result<ExpenseListRespModel>.NotFound("Expense list not found.");

            if (!await dataStore.IsGroupMemberAsync(list.GroupId, userId, ct))
                return Result<ExpenseListRespModel>.ValidationError("You are not a member of this group.");

            if (list.CreatedUserId != userId)
                return Result<ExpenseListRespModel>.ValidationError("Only the creator of this list can edit it.");

            var updated = await dataStore.UpdateExpenseListNameAsync(listId, request.Name.Trim(), ct);
            if (updated is null)
                return Result<ExpenseListRespModel>.NotFound("Expense list not found.");

            return Result<ExpenseListRespModel>.Success(MapToRespModel(updated), "Expense list updated successfully.");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "UpdateExpenseListAsync failed unexpectedly for ListId {ListId}, UserId {UserId}.", listId, userId);
            return Result<ExpenseListRespModel>.SystemError("An unexpected error occurred while updating the expense list.");
        }
    }

    public async Task<Result<string>> DeleteExpenseListAsync(
        long listId, long userId, CancellationToken ct = default)
    {
        try
        {
            var list = await dataStore.GetExpenseListByIdAsync(listId, ct);
            if (list is null)
                return Result<string>.NotFound("Expense list not found.");

            if (list.IsDefault)
                return Result<string>.ValidationError("The default list cannot be deleted.");

            if (!await dataStore.IsGroupMemberAsync(list.GroupId, userId, ct))
                return Result<string>.ValidationError("You are not a member of this group.");

            if (list.CreatedUserId != userId)
                return Result<string>.ValidationError("Only the creator of this list can delete it.");

            if (await dataStore.HasRemainingShareRecordsAsync(listId, ct))
                return Result<string>.ValidationError("Cannot delete this list because there are still unsettled remaining payments.");

            await dataStore.DeleteExpenseListCascadeAsync(listId, ct);
            return Result<string>.DeleteSuccess("Expense list deleted successfully.");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "DeleteExpenseListAsync failed unexpectedly for ListId {ListId}, UserId {UserId}.", listId, userId);
            return Result<string>.SystemError("An unexpected error occurred while deleting the expense list.");
        }
    }

    private static ExpenseListRespModel MapToRespModel(TblExpenseList list) => new()
    {
        Id = list.Id,
        GroupId = list.GroupId,
        Name = list.Name,
        IsDefault = list.IsDefault,
        CreatedUserId = list.CreatedUserId,
        CreatedAt = list.CreatedAt
    };
}
