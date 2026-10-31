using Microsoft.EntityFrameworkCore;
using SharedExpenseTrackerApp.Database.AppDbContextModels;
using SharedExpenseTrackerApp.Domain.Models.Expense;
using SharedExpenseTrackerApp.Domain.Models.ExpenseList;
using SharedExpenseTrackerApp.Domain.Shared;

namespace SharedExpenseTrackerApp.Domain.Features.ExpenseList;

public class ExpenseListService : IExpenseListService
{
    private readonly AppDbContext _dbContext;

    public ExpenseListService(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    // ── Create Expense List ───────────────────────────────────────────────────
    public async Task<Result<ExpenseListRespModel>> CreateExpenseListAsync(
        long groupId, long userId, CreateExpenseListReqModel request, CancellationToken ct = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.Name))
                return Result<ExpenseListRespModel>.ValidationError("List name is required.");

            var isMember = await _dbContext.TblGroupMembers
                .AsNoTracking()
                .AnyAsync(m => m.GroupId == groupId && m.UserId == userId, ct);

            if (!isMember)
                return Result<ExpenseListRespModel>.ValidationError("You are not a member of this group.");

            // First list in the group becomes the default/primary list
            var existingCount = await _dbContext.TblExpenseLists
                .AsNoTracking()
                .CountAsync(e => e.GroupId == groupId, ct);

            var isDefault = existingCount == 0;

            var list = new TblExpenseList
            {
                GroupId       = groupId,
                Name          = request.Name,
                IsDefault     = isDefault,
                CreatedUserId = userId,
                CreatedAt     = DateTime.UtcNow
            };

            _dbContext.TblExpenseLists.Add(list);
            await _dbContext.SaveChangesAsync(ct);

            return Result<ExpenseListRespModel>.Success(MapToRespModel(list), "Expense list created successfully.");
        }
        catch (Exception ex)
        {
            return Result<ExpenseListRespModel>.SystemError($"An error occurred: {ex.Message}");
        }
    }

    // ── Get All Lists for a Group ─────────────────────────────────────────────
    public async Task<Result<List<ExpenseListRespModel>>> GetGroupListsAsync(
        long groupId, long userId, CancellationToken ct = default)
    {
        try
        {
            var isMember = await _dbContext.TblGroupMembers
                .AsNoTracking()
                .AnyAsync(m => m.GroupId == groupId && m.UserId == userId, ct);

            if (!isMember)
                return Result<List<ExpenseListRespModel>>.ValidationError("You are not a member of this group.");

            var lists = await _dbContext.TblExpenseLists
                .AsNoTracking()
                .Where(e => e.GroupId == groupId)
                .OrderByDescending(e => e.IsDefault)
                .ThenBy(e => e.CreatedAt)
                .Select(e => new ExpenseListRespModel
                {
                    Id            = e.Id,
                    GroupId       = e.GroupId,
                    Name          = e.Name,
                    IsDefault     = e.IsDefault,
                    CreatedUserId = e.CreatedUserId,
                    CreatedAt     = e.CreatedAt
                })
                .ToListAsync(ct);

            return Result<List<ExpenseListRespModel>>.Success(lists);
        }
        catch (Exception ex)
        {
            return Result<List<ExpenseListRespModel>>.SystemError($"An error occurred: {ex.Message}");
        }
    }

    // ── Get Single List with Expenses ─────────────────────────────────────────
    public async Task<Result<ExpenseListDetailRespModel>> GetExpenseListByIdAsync(
        long listId, long userId, CancellationToken ct = default)
    {
        try
        {
            var list = await _dbContext.TblExpenseLists
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.Id == listId, ct);

            if (list is null)
                return Result<ExpenseListDetailRespModel>.NotFound("Expense list not found.");

            var isMember = await _dbContext.TblGroupMembers
                .AsNoTracking()
                .AnyAsync(m => m.GroupId == list.GroupId && m.UserId == userId, ct);

            if (!isMember)
                return Result<ExpenseListDetailRespModel>.ValidationError("You are not a member of this group.");

            var expenses = await _dbContext.TblSharedExpenses
                .AsNoTracking()
                .Include(e => e.PaidByUser)
                .Include(e => e.TblShareRecords)
                    .ThenInclude(r => r.User)
                .Where(e => e.ExpenseListId == listId)
                .OrderByDescending(e => e.CreatedAt)
                .ToListAsync(ct);

            var detail = new ExpenseListDetailRespModel
            {
                Id            = list.Id,
                GroupId       = list.GroupId,
                Name          = list.Name,
                IsDefault     = list.IsDefault,
                CreatedUserId = list.CreatedUserId,
                CreatedAt     = list.CreatedAt,
                Expenses      = expenses.Select(e => new SharedExpenseRespModel
                {
                    Id                    = e.Id,
                    ExpenseListId         = e.ExpenseListId,
                    Name                  = e.Name,
                    Description           = e.Description,
                    Amount                = e.Amount,
                    SharePerPerson        = e.SharePerPerson,
                    PaidByUserId          = e.PaidByUserId,
                    PaidByUserName        = e.PaidByUser.FullName,
                    ExcludePayerFromShare = e.ExcludePayerFromShare,
                    CreatedUserId         = e.CreatedUserId,
                    CreatedAt             = e.CreatedAt,
                    UpdatedAt             = e.UpdatedAt,
                    ShareRecords          = e.TblShareRecords.Select(r => new ShareRecordRespModel
                    {
                        Id              = r.Id,
                        SharedExpenseId = r.SharedExpenseId,
                        UserId          = r.UserId,
                        UserFullName    = r.User.FullName,
                        Amount          = r.Amount,
                        IsPaidFirst     = r.IsPaidFirst,
                        Status          = r.Status,
                        CreatedAt       = r.CreatedAt,
                        SettledAt       = r.SettledAt
                    }).ToList()
                }).ToList()
            };

            return Result<ExpenseListDetailRespModel>.Success(detail);
        }
        catch (Exception ex)
        {
            return Result<ExpenseListDetailRespModel>.SystemError($"An error occurred: {ex.Message}");
        }
    }

    // ── Update List Name ──────────────────────────────────────────────────────
    public async Task<Result<ExpenseListRespModel>> UpdateExpenseListAsync(
        long listId, long userId, UpdateExpenseListReqModel request, CancellationToken ct = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.Name))
                return Result<ExpenseListRespModel>.ValidationError("List name is required.");

            var list = await _dbContext.TblExpenseLists
                .FirstOrDefaultAsync(e => e.Id == listId, ct);

            if (list is null)
                return Result<ExpenseListRespModel>.NotFound("Expense list not found.");

            var isMember = await _dbContext.TblGroupMembers
                .AsNoTracking()
                .AnyAsync(m => m.GroupId == list.GroupId && m.UserId == userId, ct);

            if (!isMember)
                return Result<ExpenseListRespModel>.ValidationError("You are not a member of this group.");

            if (list.CreatedUserId != userId)
                return Result<ExpenseListRespModel>.ValidationError("Only the creator of this list can edit it.");

            list.Name = request.Name.Trim();
            await _dbContext.SaveChangesAsync(ct);

            return Result<ExpenseListRespModel>.Success(MapToRespModel(list), "Expense list updated successfully.");
        }
        catch (Exception ex)
        {
            return Result<ExpenseListRespModel>.SystemError($"An error occurred: {ex.Message}");
        }
    }

    // ── Delete List (non-default only) ────────────────────────────────────────
    public async Task<Result<string>> DeleteExpenseListAsync(
        long listId, long userId, CancellationToken ct = default)
    {
        try
        {
            var list = await _dbContext.TblExpenseLists
                .FirstOrDefaultAsync(e => e.Id == listId, ct);

            if (list is null)
                return Result<string>.NotFound("Expense list not found.");

            if (list.IsDefault)
                return Result<string>.ValidationError("The default list cannot be deleted.");

            var isMember = await _dbContext.TblGroupMembers
                .AsNoTracking()
                .AnyAsync(m => m.GroupId == list.GroupId && m.UserId == userId, ct);

            if (!isMember)
                return Result<string>.ValidationError("You are not a member of this group.");

            if (list.CreatedUserId != userId)
                return Result<string>.ValidationError("Only the creator of this list can delete it.");

            // Check if there are any unsettled (Remaining) share records in this list
            var hasRemainingPayments = await _dbContext.TblShareRecords
                .AsNoTracking()
                .AnyAsync(r => r.SharedExpense.ExpenseListId == listId
                               && (r.Status == ShareRecordStatus.Remaining || r.Status.ToUpper() == "REMAINING"), ct);

            if (hasRemainingPayments)
                return Result<string>.ValidationError("Cannot delete this list because there are still unsettled remaining payments.");

            // Cleanly remove any related expenses and share records in this list
            var expenses = await _dbContext.TblSharedExpenses
                .Where(e => e.ExpenseListId == listId)
                .Include(e => e.TblShareRecords)
                .ToListAsync(ct);

            if (expenses.Count > 0)
            {
                var shareRecords = expenses.SelectMany(e => e.TblShareRecords).ToList();
                if (shareRecords.Count > 0)
                {
                    _dbContext.TblShareRecords.RemoveRange(shareRecords);
                }
                _dbContext.TblSharedExpenses.RemoveRange(expenses);
            }

            _dbContext.TblExpenseLists.Remove(list);
            await _dbContext.SaveChangesAsync(ct);

            return Result<string>.DeleteSuccess("Expense list deleted successfully.");
        }
        catch (Exception ex)
        {
            return Result<string>.SystemError($"An error occurred: {ex.Message}");
        }
    }

    private static ExpenseListRespModel MapToRespModel(TblExpenseList list) => new()
    {
        Id            = list.Id,
        GroupId       = list.GroupId,
        Name          = list.Name,
        IsDefault     = list.IsDefault,
        CreatedUserId = list.CreatedUserId,
        CreatedAt     = list.CreatedAt
    };
}
