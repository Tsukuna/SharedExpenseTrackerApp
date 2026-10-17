using Microsoft.EntityFrameworkCore;
using SharedExpenseTrackerApp.Database.AppDbContextModels;
using SharedExpenseTrackerApp.Domain.Models.Expense;
using SharedExpenseTrackerApp.Domain.Shared;

namespace SharedExpenseTrackerApp.Domain.Features.Expense;

public class ExpenseService : IExpenseService
{
    private readonly AppDbContext _dbContext;

    public ExpenseService(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    // ── Add Shared Expense ────────────────────────────────────────────────────
    public async Task<Result<SharedExpenseRespModel>> AddSharedExpenseAsync(
        long listId, long userId, CreateSharedExpenseReqModel request, CancellationToken ct = default)
    {
        try
        {
            // Validate input
            if (string.IsNullOrWhiteSpace(request.Name))
                return Result<SharedExpenseRespModel>.ValidationError("Expense name is required.");

            if (request.Amount <= 0)
                return Result<SharedExpenseRespModel>.ValidationError("Amount must be greater than zero.");

            if (request.PaidByUserId <= 0)
                return Result<SharedExpenseRespModel>.ValidationError("PaidBy user is required.");

            // Verify the expense list exists
            var list = await _dbContext.TblExpenseLists
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.Id == listId, ct);

            if (list is null)
                return Result<SharedExpenseRespModel>.NotFound("Expense list not found.");

            // Verify caller is a member of this group
            var isMember = await _dbContext.TblGroupMembers
                .AsNoTracking()
                .AnyAsync(m => m.GroupId == list.GroupId && m.UserId == userId, ct);

            if (!isMember)
                return Result<SharedExpenseRespModel>.ValidationError("You are not a member of this group.");

            // Verify the payer is also a member
            var payerIsMember = await _dbContext.TblGroupMembers
                .AsNoTracking()
                .AnyAsync(m => m.GroupId == list.GroupId && m.UserId == request.PaidByUserId, ct);

            if (!payerIsMember)
                return Result<SharedExpenseRespModel>.ValidationError("The selected payer is not a member of this group.");

            // Determine share participants
            List<long> shareUserIds;

            if (request.ShareAmongUserIds is { Count: > 0 })
            {
                shareUserIds = request.ShareAmongUserIds.Distinct().ToList();

                // Validate all selected share members are group members
                var groupMemberIds = await _dbContext.TblGroupMembers
                    .AsNoTracking()
                    .Where(m => m.GroupId == list.GroupId)
                    .Select(m => m.UserId)
                    .ToListAsync(ct);

                var invalid = shareUserIds.Except(groupMemberIds).ToList();
                if (invalid.Any())
                    return Result<SharedExpenseRespModel>.ValidationError("Some selected share members are not in this group.");
            }
            else
            {
                // Default: all group members share
                shareUserIds = await _dbContext.TblGroupMembers
                    .AsNoTracking()
                    .Where(m => m.GroupId == list.GroupId)
                    .Select(m => m.UserId)
                    .ToListAsync(ct);
            }

            // If ExcludePayerFromShare is false, ensure payer is included in equal split
            if (!request.ExcludePayerFromShare && !shareUserIds.Contains(request.PaidByUserId))
            {
                shareUserIds.Add(request.PaidByUserId);
            }

            if (shareUserIds.Count == 0)
                return Result<SharedExpenseRespModel>.ValidationError("At least one participant must be selected.");

            // Calculate equal share per person (0 if payer treats others, otherwise amount / participants)
            var sharePerPerson = request.ExcludePayerFromShare
                ? 0m
                : Math.Round(request.Amount / shareUserIds.Count, 2);

            // Create the shared expense record
            var expense = new TblSharedExpense
            {
                ExpenseListId         = listId,
                Name                  = request.Name,
                Description           = request.Description,
                Amount                = request.Amount,
                PaidByUserId          = request.PaidByUserId,
                ExcludePayerFromShare = request.ExcludePayerFromShare,
                SharePerPerson        = sharePerPerson,
                CreatedUserId         = userId,
                CreatedAt             = DateTime.UtcNow
            };

            _dbContext.TblSharedExpenses.Add(expense);
            await _dbContext.SaveChangesAsync(ct);

            // Generate individual share records for each participant
            var shareRecords = new List<TblShareRecord>();

            if (request.ExcludePayerFromShare)
            {
                // ── Payer Treats Others ───────────────────────────────────────────────
                // The payer pays 100% of the expense as a treat.
                // Other members do NOT split the amount or have any remaining debt.
                shareRecords.Add(new TblShareRecord
                {
                    SharedExpenseId   = expense.Id,
                    UserId            = request.PaidByUserId,
                    Amount            = request.Amount,
                    IsPaidFirst       = true,
                    Status            = ShareRecordStatus.Paid,
                    CreatedAt         = DateTime.UtcNow
                });

                // Other members are marked as Treated/Settled with 0 ks debt
                foreach (var participantId in shareUserIds.Where(id => id != request.PaidByUserId))
                {
                    shareRecords.Add(new TblShareRecord
                    {
                        SharedExpenseId   = expense.Id,
                        UserId            = participantId,
                        Amount            = 0m,
                        IsPaidFirst       = false,
                        Status            = ShareRecordStatus.Settled,
                        SettledAt         = DateTime.UtcNow,
                        ConfirmedByUserId = request.PaidByUserId,
                        CreatedAt         = DateTime.UtcNow
                    });
                }
            }
            else
            {
                // ── Standard Equal Split ──────────────────────────────────────────────
                // Payer's own share is paid upfront
                shareRecords.Add(new TblShareRecord
                {
                    SharedExpenseId   = expense.Id,
                    UserId            = request.PaidByUserId,
                    Amount            = sharePerPerson,
                    IsPaidFirst       = true,
                    Status            = ShareRecordStatus.Paid,
                    CreatedAt         = DateTime.UtcNow
                });

                // Other participants owe their equal share (Status = Remaining)
                foreach (var participantId in shareUserIds.Where(id => id != request.PaidByUserId))
                {
                    shareRecords.Add(new TblShareRecord
                    {
                        SharedExpenseId   = expense.Id,
                        UserId            = participantId,
                        Amount            = sharePerPerson,
                        IsPaidFirst       = false,
                        Status            = ShareRecordStatus.Remaining,
                        CreatedAt         = DateTime.UtcNow
                    });
                }
            }

            _dbContext.TblShareRecords.AddRange(shareRecords);
            await _dbContext.SaveChangesAsync(ct);

            // Load user info for response
            var payerName = await _dbContext.TblUsers
                .AsNoTracking()
                .Where(u => u.Id == request.PaidByUserId)
                .Select(u => u.FullName)
                .FirstOrDefaultAsync(ct) ?? "Unknown";

            var participantUsers = await _dbContext.TblUsers
                .AsNoTracking()
                .Where(u => shareRecords.Select(r => r.UserId).Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.FullName, ct);

            return Result<SharedExpenseRespModel>.Success(MapToRespModel(expense, payerName, shareRecords, participantUsers), "Expense added successfully.");
        }
        catch (Exception ex)
        {
            return Result<SharedExpenseRespModel>.SystemError($"An error occurred: {ex.Message}");
        }
    }

    // ── Get Expenses By List ──────────────────────────────────────────────────
    public async Task<Result<List<SharedExpenseRespModel>>> GetExpensesByListAsync(
        long listId, long userId, CancellationToken ct = default)
    {
        try
        {
            var list = await _dbContext.TblExpenseLists
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.Id == listId, ct);

            if (list is null)
                return Result<List<SharedExpenseRespModel>>.NotFound("Expense list not found.");

            var isMember = await _dbContext.TblGroupMembers
                .AsNoTracking()
                .AnyAsync(m => m.GroupId == list.GroupId && m.UserId == userId, ct);

            if (!isMember)
                return Result<List<SharedExpenseRespModel>>.ValidationError("You are not a member of this group.");

            var expenses = await _dbContext.TblSharedExpenses
                .AsNoTracking()
                .Include(e => e.PaidByUser)
                .Include(e => e.TblShareRecords)
                    .ThenInclude(r => r.User)
                .Where(e => e.ExpenseListId == listId)
                .OrderByDescending(e => e.CreatedAt)
                .ToListAsync(ct);

            var result = expenses.Select(e => MapToRespModel(
                e,
                e.PaidByUser.FullName,
                e.TblShareRecords.ToList(),
                e.TblShareRecords.ToDictionary(r => r.UserId, r => r.User.FullName)
            )).ToList();

            return Result<List<SharedExpenseRespModel>>.Success(result);
        }
        catch (Exception ex)
        {
            return Result<List<SharedExpenseRespModel>>.SystemError($"An error occurred: {ex.Message}");
        }
    }

    // ── Settle Share Record ───────────────────────────────────────────────────
    public async Task<Result<ShareRecordRespModel>> SettleShareAsync(
        long shareRecordId, long confirmerUserId, CancellationToken ct = default)
    {
        try
        {
            var record = await _dbContext.TblShareRecords
                .Include(r => r.SharedExpense)
                    .ThenInclude(e => e.ExpenseList)
                .Include(r => r.User)
                .FirstOrDefaultAsync(r => r.Id == shareRecordId, ct);

            if (record is null)
                return Result<ShareRecordRespModel>.NotFound("Share record not found.");

            if (record.Status == ShareRecordStatus.Paid)
                return Result<ShareRecordRespModel>.ValidationError("This is the payer's record — nothing to settle.");

            if (record.Status == ShareRecordStatus.Settled)
                return Result<ShareRecordRespModel>.ValidationError("This share has already been settled.");

            // Only the original payer or a group admin (creator) can confirm settlement
            var groupId = record.SharedExpense.ExpenseList.GroupId;
            var originalPayerId = record.SharedExpense.PaidByUserId;

            var isGroupCreator = await _dbContext.TblGroups
                .AsNoTracking()
                .AnyAsync(g => g.Id == groupId && g.CreatedUserId == confirmerUserId, ct);

            if (confirmerUserId != originalPayerId && !isGroupCreator)
                return Result<ShareRecordRespModel>.ValidationError("Only the original payer or group admin can confirm settlement.");

            // Mark as settled
            record.Status           = ShareRecordStatus.Settled;
            record.SettledAt        = DateTime.UtcNow;
            record.ConfirmedByUserId = confirmerUserId;

            await _dbContext.SaveChangesAsync(ct);

            return Result<ShareRecordRespModel>.Success(new ShareRecordRespModel
            {
                Id               = record.Id,
                SharedExpenseId  = record.SharedExpenseId,
                UserId           = record.UserId,
                UserFullName     = record.User.FullName,
                Amount           = record.Amount,
                IsPaidFirst      = record.IsPaidFirst,
                Status           = record.Status,
                CreatedAt        = record.CreatedAt,
                SettledAt        = record.SettledAt
            }, "Share settled successfully.");
        }
        catch (Exception ex)
        {
            return Result<ShareRecordRespModel>.SystemError($"An error occurred: {ex.Message}");
        }
    }

    // ── Summary ───────────────────────────────────────────────────────────────
    public async Task<Result<ExpenseSummaryRespModel>> GetSummaryAsync(
        long listId, long userId, CancellationToken ct = default)
    {
        try
        {
            var list = await _dbContext.TblExpenseLists
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.Id == listId, ct);

            if (list is null)
                return Result<ExpenseSummaryRespModel>.NotFound("Expense list not found.");

            var isMember = await _dbContext.TblGroupMembers
                .AsNoTracking()
                .AnyAsync(m => m.GroupId == list.GroupId && m.UserId == userId, ct);

            if (!isMember)
                return Result<ExpenseSummaryRespModel>.ValidationError("You are not a member of this group.");

            var expenses = await _dbContext.TblSharedExpenses
                .AsNoTracking()
                .Include(e => e.PaidByUser)
                .Include(e => e.TblShareRecords)
                    .ThenInclude(r => r.User)
                .Where(e => e.ExpenseListId == listId)
                .OrderByDescending(e => e.CreatedAt)
                .ToListAsync(ct);

            int remainingCount  = expenses.SelectMany(e => e.TblShareRecords)
                                          .Count(r => r.Status == ShareRecordStatus.Remaining);
            decimal remainingAmt = expenses.SelectMany(e => e.TblShareRecords)
                                           .Where(r => r.Status == ShareRecordStatus.Remaining)
                                           .Sum(r => r.Amount);

            var mapped = expenses.Select(e => MapToRespModel(
                e,
                e.PaidByUser.FullName,
                e.TblShareRecords.ToList(),
                e.TblShareRecords.ToDictionary(r => r.UserId, r => r.User.FullName)
            )).ToList();

            var summary = new ExpenseSummaryRespModel
            {
                TotalExpenseCount    = expenses.Count,
                TotalAmount          = expenses.Sum(e => e.Amount),
                RemainingShareCount  = remainingCount,
                TotalRemainingAmount = remainingAmt,
                Expenses             = mapped
            };

            return Result<ExpenseSummaryRespModel>.Success(summary);
        }
        catch (Exception ex)
        {
            return Result<ExpenseSummaryRespModel>.SystemError($"An error occurred: {ex.Message}");
        }
    }

    // ── Mapper ────────────────────────────────────────────────────────────────
    private static SharedExpenseRespModel MapToRespModel(
        TblSharedExpense e,
        string payerName,
        List<TblShareRecord> records,
        Dictionary<long, string> userNames) => new()
    {
        Id                   = e.Id,
        ExpenseListId        = e.ExpenseListId,
        Name                 = e.Name,
        Description          = e.Description,
        Amount               = e.Amount,
        SharePerPerson       = e.SharePerPerson,
        PaidByUserId         = e.PaidByUserId,
        PaidByUserName       = payerName,
        ExcludePayerFromShare = e.ExcludePayerFromShare,
        CreatedUserId        = e.CreatedUserId,
        CreatedAt            = e.CreatedAt,
        UpdatedAt            = e.UpdatedAt,
        ShareRecords         = records.Select(r => new ShareRecordRespModel
        {
            Id              = r.Id,
            SharedExpenseId = r.SharedExpenseId,
            UserId          = r.UserId,
            UserFullName    = userNames.TryGetValue(r.UserId, out var n) ? n : "Unknown",
            Amount          = r.Amount,
            IsPaidFirst     = r.IsPaidFirst,
            Status          = r.Status,
            CreatedAt       = r.CreatedAt,
            SettledAt       = r.SettledAt
        }).ToList()
    };
}
