using System.Text.RegularExpressions;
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
            if (string.IsNullOrWhiteSpace(request.Name))
                return Result<SharedExpenseRespModel>.ValidationError("Expense name is required.");

            if (request.Amount <= 0)
                return Result<SharedExpenseRespModel>.ValidationError("Amount must be greater than zero.");

            if (request.PaidByUserId <= 0)
                return Result<SharedExpenseRespModel>.ValidationError("PaidBy user is required.");

            var list = await _dbContext.TblExpenseLists
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.Id == listId, ct);

            if (list is null)
                return Result<SharedExpenseRespModel>.NotFound("Expense list not found.");

            var isMember = await _dbContext.TblGroupMembers
                .AsNoTracking()
                .AnyAsync(m => m.GroupId == list.GroupId && m.UserId == userId, ct);

            if (!isMember)
                return Result<SharedExpenseRespModel>.ValidationError("You are not a member of this group.");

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
                shareUserIds = await _dbContext.TblGroupMembers
                    .AsNoTracking()
                    .Where(m => m.GroupId == list.GroupId)
                    .Select(m => m.UserId)
                    .ToListAsync(ct);
            }

            // Treat calculation
            decimal treatedAmount = 0m;
            if (request.TreatedAmount.HasValue && request.TreatedAmount.Value > 0)
            {
                treatedAmount = Math.Min(request.Amount, request.TreatedAmount.Value);
            }
            else if (request.ExcludePayerFromShare)
            {
                treatedAmount = request.Amount;
            }

            bool hasTreat = treatedAmount > 0;
            decimal remainingAmount = Math.Max(0m, request.Amount - treatedAmount);

            // If treating, payer is excluded from sharing the remainder
            List<long> splitMembers;
            if (hasTreat || request.ExcludePayerFromShare)
            {
                splitMembers = shareUserIds.Where(id => id != request.PaidByUserId).ToList();
            }
            else
            {
                splitMembers = shareUserIds.ToList();
                if (!splitMembers.Contains(request.PaidByUserId))
                {
                    splitMembers.Add(request.PaidByUserId);
                }
            }

            if (splitMembers.Count == 0 && remainingAmount > 0)
                return Result<SharedExpenseRespModel>.ValidationError("At least one participant must be selected to share the expense.");

            // Smart friendly rounding distribution
            var friendlyShares = CalculateFriendlyShares(remainingAmount, splitMembers.Count);
            decimal sharePerPerson = splitMembers.Count > 0 ? Math.Round(remainingAmount / splitMembers.Count, 2) : 0m;

            // Pack treat metadata in description if present
            string storedDescription = FormatDescriptionWithMetadata(request.Description, treatedAmount);

            var expense = new TblSharedExpense
            {
                ExpenseListId         = listId,
                Name                  = request.Name.Trim(),
                Description           = storedDescription,
                Category              = request.Category?.Trim(),
                Amount                = request.Amount,
                PaidByUserId          = request.PaidByUserId,
                ExcludePayerFromShare = hasTreat || request.ExcludePayerFromShare,
                SharePerPerson        = sharePerPerson,
                CreatedUserId         = userId,
                CreatedAt             = DateTime.UtcNow
            };

            // Generate Share Records
            var shareRecords = new List<TblShareRecord>();

            if (hasTreat && remainingAmount <= 0)
            {
                // Fully treated by payer
                shareRecords.Add(new TblShareRecord
                {
                    UserId            = request.PaidByUserId,
                    Amount            = request.Amount,
                    IsPaidFirst       = true,
                    Status            = ShareRecordStatus.Paid,
                    CreatedAt         = DateTime.UtcNow
                });

                foreach (var participantId in splitMembers)
                {
                    shareRecords.Add(new TblShareRecord
                    {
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
                // Payer record
                decimal payerPaidAmount = request.Amount;
                bool payerParticipatesInSplit = splitMembers.Contains(request.PaidByUserId);

                shareRecords.Add(new TblShareRecord
                {
                    UserId            = request.PaidByUserId,
                    Amount            = payerPaidAmount,
                    IsPaidFirst       = true,
                    Status            = ShareRecordStatus.Paid,
                    CreatedAt         = DateTime.UtcNow
                });

                // Other members' shares (excluding payer's own split if already recorded as paid)
                for (int i = 0; i < splitMembers.Count; i++)
                {
                    var memberId = splitMembers[i];
                    if (memberId == request.PaidByUserId) continue;

                    var shareAmount = i < friendlyShares.Count ? friendlyShares[i] : sharePerPerson;

                    shareRecords.Add(new TblShareRecord
                    {
                        UserId            = memberId,
                        Amount            = shareAmount,
                        IsPaidFirst       = false,
                        Status            = ShareRecordStatus.Remaining,
                        CreatedAt         = DateTime.UtcNow
                    });
                }
            }

            expense.TblShareRecords = shareRecords;
            _dbContext.TblSharedExpenses.Add(expense);
            await _dbContext.SaveChangesAsync(ct);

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

    // ── Get Single Expense Detail ─────────────────────────────────────────────
    public async Task<Result<SharedExpenseRespModel>> GetExpenseDetailAsync(
        long expenseId, long userId, CancellationToken ct = default)
    {
        try
        {
            var expense = await _dbContext.TblSharedExpenses
                .AsNoTracking()
                .Include(e => e.ExpenseList)
                .Include(e => e.PaidByUser)
                .Include(e => e.TblShareRecords)
                    .ThenInclude(r => r.User)
                .FirstOrDefaultAsync(e => e.Id == expenseId, ct);

            if (expense is null)
                return Result<SharedExpenseRespModel>.NotFound("Expense not found.");

            var isMember = await _dbContext.TblGroupMembers
                .AsNoTracking()
                .AnyAsync(m => m.GroupId == expense.ExpenseList.GroupId && m.UserId == userId, ct);

            if (!isMember)
                return Result<SharedExpenseRespModel>.ValidationError("You are not a member of this group.");

            var participantUsers = expense.TblShareRecords.ToDictionary(r => r.UserId, r => r.User.FullName);
            return Result<SharedExpenseRespModel>.Success(MapToRespModel(expense, expense.PaidByUser.FullName, expense.TblShareRecords.ToList(), participantUsers));
        }
        catch (Exception ex)
        {
            return Result<SharedExpenseRespModel>.SystemError($"An error occurred: {ex.Message}");
        }
    }

    // ── Update Shared Expense ─────────────────────────────────────────────────
    public async Task<Result<SharedExpenseRespModel>> UpdateSharedExpenseAsync(
        long expenseId, long userId, UpdateSharedExpenseReqModel request, CancellationToken ct = default)
    {
        try
        {
            var expense = await _dbContext.TblSharedExpenses
                .Include(e => e.ExpenseList)
                    .ThenInclude(l => l.Group)
                .Include(e => e.TblShareRecords)
                .FirstOrDefaultAsync(e => e.Id == expenseId, ct);

            if (expense is null)
                return Result<SharedExpenseRespModel>.NotFound("Expense not found.");

            // Only original payer, expense creator, or group creator can edit
            bool isGroupCreator = expense.ExpenseList.Group.CreatedUserId == userId;
            if (expense.CreatedUserId != userId && expense.PaidByUserId != userId && !isGroupCreator)
                return Result<SharedExpenseRespModel>.ValidationError("Only the creator or payer can edit this expense.");

            if (string.IsNullOrWhiteSpace(request.Name))
                return Result<SharedExpenseRespModel>.ValidationError("Expense name is required.");

            if (request.Amount <= 0)
                return Result<SharedExpenseRespModel>.ValidationError("Amount must be greater than zero.");

            var groupId = expense.ExpenseList.GroupId;
            var groupMemberIds = await _dbContext.TblGroupMembers
                .AsNoTracking()
                .Where(m => m.GroupId == groupId)
                .Select(m => m.UserId)
                .ToListAsync(ct);

            if (!groupMemberIds.Contains(request.PaidByUserId))
                return Result<SharedExpenseRespModel>.ValidationError("The selected payer is not a member of this group.");

            List<long> shareUserIds = request.ShareAmongUserIds is { Count: > 0 }
                ? request.ShareAmongUserIds.Distinct().Intersect(groupMemberIds).ToList()
                : groupMemberIds;

            decimal treatedAmount = 0m;
            if (request.TreatedAmount.HasValue && request.TreatedAmount.Value > 0)
            {
                treatedAmount = Math.Min(request.Amount, request.TreatedAmount.Value);
            }
            else if (request.ExcludePayerFromShare)
            {
                treatedAmount = request.Amount;
            }

            bool hasTreat = treatedAmount > 0;
            decimal remainingAmount = Math.Max(0m, request.Amount - treatedAmount);

            List<long> splitMembers = (hasTreat || request.ExcludePayerFromShare)
                ? shareUserIds.Where(id => id != request.PaidByUserId).ToList()
                : shareUserIds.ToList();

            if (!hasTreat && !request.ExcludePayerFromShare && !splitMembers.Contains(request.PaidByUserId))
            {
                splitMembers.Add(request.PaidByUserId);
            }

            if (splitMembers.Count == 0 && remainingAmount > 0)
                return Result<SharedExpenseRespModel>.ValidationError("At least one participant must be selected.");

            var friendlyShares = CalculateFriendlyShares(remainingAmount, splitMembers.Count);
            decimal sharePerPerson = splitMembers.Count > 0 ? Math.Round(remainingAmount / splitMembers.Count, 2) : 0m;

            // Preserve existing settlement status per participant to avoid wiping cash records on edit
            var existingSettled = expense.TblShareRecords
                .Where(r => !r.IsPaidFirst && r.Status == ShareRecordStatus.Settled)
                .ToDictionary(r => r.UserId);

            // Update expense properties
            expense.Name                  = request.Name.Trim();
            expense.Description           = FormatDescriptionWithMetadata(request.Description, treatedAmount);
            expense.Category              = request.Category?.Trim();
            expense.Amount                = request.Amount;
            expense.PaidByUserId          = request.PaidByUserId;
            expense.ExcludePayerFromShare = hasTreat || request.ExcludePayerFromShare;
            expense.SharePerPerson        = sharePerPerson;
            expense.UpdatedAt             = DateTime.UtcNow;

            // Remove existing share records and replace with new calculation
            _dbContext.TblShareRecords.RemoveRange(expense.TblShareRecords);

            var newShareRecords = new List<TblShareRecord>();
            newShareRecords.Add(new TblShareRecord
            {
                SharedExpenseId = expense.Id,
                UserId          = request.PaidByUserId,
                Amount          = request.Amount,
                IsPaidFirst     = true,
                Status          = ShareRecordStatus.Paid,
                CreatedAt       = DateTime.UtcNow
            });

            if (hasTreat && remainingAmount <= 0)
            {
                foreach (var participantId in splitMembers)
                {
                    newShareRecords.Add(new TblShareRecord
                    {
                        SharedExpenseId   = expense.Id,
                        UserId            = participantId,
                        Amount            = 0m,
                        IsPaidFirst       = false,
                        Status            = ShareRecordStatus.Settled,
                        SettledAt         = existingSettled.TryGetValue(participantId, out var prev) ? prev.SettledAt ?? DateTime.UtcNow : DateTime.UtcNow,
                        ConfirmedByUserId = existingSettled.TryGetValue(participantId, out var prevConf) ? prevConf.ConfirmedByUserId : request.PaidByUserId,
                        CreatedAt         = DateTime.UtcNow
                    });
                }
            }
            else
            {
                for (int i = 0; i < splitMembers.Count; i++)
                {
                    var memberId = splitMembers[i];
                    if (memberId == request.PaidByUserId) continue;

                    var shareAmount = i < friendlyShares.Count ? friendlyShares[i] : sharePerPerson;
                    bool wasSettled = existingSettled.TryGetValue(memberId, out var prevSettled);

                    newShareRecords.Add(new TblShareRecord
                    {
                        SharedExpenseId   = expense.Id,
                        UserId            = memberId,
                        Amount            = shareAmount,
                        IsPaidFirst       = false,
                        Status            = wasSettled ? ShareRecordStatus.Settled : ShareRecordStatus.Remaining,
                        SettledAt         = wasSettled ? prevSettled!.SettledAt : null,
                        ConfirmedByUserId = wasSettled ? prevSettled!.ConfirmedByUserId : null,
                        CreatedAt         = DateTime.UtcNow
                    });
                }
            }

            _dbContext.TblShareRecords.AddRange(newShareRecords);
            await _dbContext.SaveChangesAsync(ct);

            var payerName = await _dbContext.TblUsers
                .AsNoTracking()
                .Where(u => u.Id == request.PaidByUserId)
                .Select(u => u.FullName)
                .FirstOrDefaultAsync(ct) ?? "Unknown";

            var participantUsers = await _dbContext.TblUsers
                .AsNoTracking()
                .Where(u => newShareRecords.Select(r => r.UserId).Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.FullName, ct);

            return Result<SharedExpenseRespModel>.Success(MapToRespModel(expense, payerName, newShareRecords, participantUsers), "Expense updated successfully.");
        }
        catch (Exception ex)
        {
            return Result<SharedExpenseRespModel>.SystemError($"An error occurred: {ex.Message}");
        }
    }

    // ── Delete Shared Expense ─────────────────────────────────────────────────
    public async Task<Result<bool>> DeleteSharedExpenseAsync(
        long expenseId, long userId, CancellationToken ct = default)
    {
        try
        {
            var expense = await _dbContext.TblSharedExpenses
                .Include(e => e.ExpenseList)
                    .ThenInclude(l => l.Group)
                .Include(e => e.TblShareRecords)
                .FirstOrDefaultAsync(e => e.Id == expenseId, ct);

            if (expense is null)
                return Result<bool>.NotFound("Expense not found.");

            bool isGroupCreator = expense.ExpenseList.Group.CreatedUserId == userId;
            if (expense.CreatedUserId != userId && expense.PaidByUserId != userId && !isGroupCreator)
                return Result<bool>.ValidationError("Only the creator or payer can delete this expense.");

            _dbContext.TblShareRecords.RemoveRange(expense.TblShareRecords);
            _dbContext.TblSharedExpenses.Remove(expense);
            await _dbContext.SaveChangesAsync(ct);

            return Result<bool>.Success(true, "Expense deleted successfully.");
        }
        catch (Exception ex)
        {
            return Result<bool>.SystemError($"An error occurred: {ex.Message}");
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

    // ── Get Filtered and Paged Expenses By List ──────────────────────────────
    public async Task<Result<PagedExpenseListRespModel>> GetPagedExpensesAsync(
        ExpenseListFilterReqModel filter, long currentUserId, CancellationToken ct = default)
    {
        try
        {
            var list = await _dbContext.TblExpenseLists
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.Id == filter.ListId, ct);

            if (list is null)
                return Result<PagedExpenseListRespModel>.NotFound("Expense list not found.");

            var isMember = await _dbContext.TblGroupMembers
                .AsNoTracking()
                .AnyAsync(m => m.GroupId == list.GroupId && m.UserId == currentUserId, ct);

            if (!isMember)
                return Result<PagedExpenseListRespModel>.ValidationError("You are not a member of this group.");

            // Base query for all expenses in this list
            var query = _dbContext.TblSharedExpenses
                .AsNoTracking()
                .Where(e => e.ExpenseListId == filter.ListId);

            int allCount = await query.CountAsync(ct);
            decimal totalSpent = await query.SumAsync(e => (decimal?)e.Amount, ct) ?? 0m;
            int unsettledCount = await query.CountAsync(e => e.TblShareRecords.Any(r => !r.IsPaidFirst && r.Status == ShareRecordStatus.Remaining), ct);
            int settledCount = allCount - unsettledCount;

            // Apply Status Filter directly in SQL
            var filteredQuery = query;
            if (!string.IsNullOrWhiteSpace(filter.Status) && !filter.Status.Equals("all", StringComparison.OrdinalIgnoreCase))
            {
                if (filter.Status.Equals("settled", StringComparison.OrdinalIgnoreCase))
                {
                    filteredQuery = filteredQuery.Where(e => !e.TblShareRecords.Any(r => !r.IsPaidFirst && r.Status == ShareRecordStatus.Remaining));
                }
                else if (filter.Status.Equals("unsettled", StringComparison.OrdinalIgnoreCase))
                {
                    filteredQuery = filteredQuery.Where(e => e.TblShareRecords.Any(r => !r.IsPaidFirst && r.Status == ShareRecordStatus.Remaining));
                }
            }

            // Apply Search Filter directly in SQL
            if (!string.IsNullOrWhiteSpace(filter.Search))
            {
                var term = filter.Search.Trim();
                filteredQuery = filteredQuery.Where(e =>
                    e.Name.Contains(term) ||
                    (e.Category != null && e.Category.Contains(term)) ||
                    (e.PaidByUser != null && e.PaidByUser.FullName.Contains(term)) ||
                    (e.Description != null && e.Description.Contains(term)));
            }

            int totalFilteredCount = await filteredQuery.CountAsync(ct);

            int pageNumber = filter.PageNumber <= 0 ? 1 : filter.PageNumber;
            int pageSize = filter.PageSize <= 0 ? 10 : filter.PageSize;

            var pagedExpenses = await filteredQuery
                .OrderByDescending(e => e.CreatedAt)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .Include(e => e.PaidByUser)
                .Include(e => e.TblShareRecords)
                    .ThenInclude(r => r.User)
                .ToListAsync(ct);


            var items = pagedExpenses.Select(e =>
            {
                var userDict = new Dictionary<long, string>();
                foreach (var r in e.TblShareRecords)
                {
                    if (r.User != null && !userDict.ContainsKey(r.UserId))
                    {
                        userDict[r.UserId] = r.User.FullName;
                    }
                }

                return MapToRespModel(
                    e,
                    e.PaidByUser?.FullName ?? "Unknown",
                    e.TblShareRecords.ToList(),
                    userDict
                );
            }).ToList();

            var response = new PagedExpenseListRespModel
            {
                Items = items,
                TotalCount = totalFilteredCount,
                PageNumber = pageNumber,
                PageSize = pageSize,
                AllCount = allCount,
                UnsettledCount = unsettledCount,
                SettledCount = settledCount,
                TotalSpent = totalSpent
            };

            return Result<PagedExpenseListRespModel>.Success(response);
        }
        catch (Exception ex)
        {
            return Result<PagedExpenseListRespModel>.SystemError($"An error occurred: {ex.Message}");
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

            var groupId = record.SharedExpense.ExpenseList.GroupId;
            var originalPayerId = record.SharedExpense.PaidByUserId;

            var isGroupCreator = await _dbContext.TblGroups
                .AsNoTracking()
                .AnyAsync(g => g.Id == groupId && g.CreatedUserId == confirmerUserId, ct);

            if (confirmerUserId != originalPayerId && !isGroupCreator)
                return Result<ShareRecordRespModel>.ValidationError("Only the original payer or group admin can confirm settlement.");

            record.Status            = ShareRecordStatus.Settled;
            record.SettledAt         = DateTime.UtcNow;
            record.ConfirmedByUserId = confirmerUserId;

            await _dbContext.SaveChangesAsync(ct);

            return Result<ShareRecordRespModel>.Success(new ShareRecordRespModel
            {
                Id               = record.Id,
                SharedExpenseId  = record.SharedExpenseId,
                ExpenseListId    = record.SharedExpense.ExpenseListId,
                GroupId          = record.SharedExpense.ExpenseList.GroupId,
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

    // ── Smart Money Friendly Rounding ─────────────────────────────────────────
    private static List<decimal> CalculateFriendlyShares(decimal amount, int count)
    {
        if (count <= 0 || amount <= 0) return new List<decimal>();
        if (count == 1) return new List<decimal> { amount };

        var exact = amount / count;
        decimal step = 100m;
        if (amount < 1000m) step = 10m;
        if (amount < 100m) step = 1m;

        var baseShare = Math.Round(exact / step, MidpointRounding.AwayFromZero) * step;
        var totalBase = baseShare * count;
        var diff = amount - totalBase;

        var shares = Enumerable.Repeat(baseShare, count).ToList();
        var units = (int)Math.Round(diff / step, MidpointRounding.AwayFromZero);

        int i = 0;
        while (units > 0)
        {
            shares[i % count] += step;
            units--;
            i++;
        }
        while (units < 0)
        {
            shares[i % count] -= step;
            units++;
            i++;
        }

        return shares;
    }

    // ── Metadata Format & Extraction ──────────────────────────────────────────
    private static string FormatDescriptionWithMetadata(string? rawDescription, decimal treatedAmount)
    {
        // Strip any existing metadata header prefix first to avoid duplicate tags on edits
        var (cleanDesc, _, _) = ParseMetadata(rawDescription);

        var parts = new List<string>();
        if (treatedAmount > 0)
        {
            parts.Add($"[Treat: {treatedAmount:0.##}]");
        }
        if (!string.IsNullOrWhiteSpace(cleanDesc))
        {
            parts.Add(cleanDesc.Trim());
        }
        return string.Join(" ", parts);
    }

    private static (string? CleanDesc, string? LegacyCategory, decimal TreatedAmount) ParseMetadata(string? fullDescription)
    {
        if (string.IsNullOrWhiteSpace(fullDescription))
            return (null, null, 0m);

        string desc = fullDescription.Trim();
        string? legacyCat = null;
        decimal treated = 0m;

        // Parse metadata tags strictly anchored to the start of the description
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
                if (treated == 0m && decimal.TryParse(treatMatch.Groups[1].Value, out var t))
                {
                    treated = t;
                }
                desc = desc.Substring(treatMatch.Length);
                matched = true;
            }
        } while (matched);

        return (string.IsNullOrWhiteSpace(desc) ? null : desc, legacyCat, treated);
    }

    // ── Mapper ────────────────────────────────────────────────────────────────
    private static SharedExpenseRespModel MapToRespModel(
        TblSharedExpense e,
        string payerName,
        List<TblShareRecord> records,
        Dictionary<long, string> userNames)
    {
        var (cleanDesc, legacyCat, treatedAmount) = ParseMetadata(e.Description);

        return new SharedExpenseRespModel
        {
            Id                   = e.Id,
            ExpenseListId        = e.ExpenseListId,
            Name                 = e.Name,
            Description          = cleanDesc,
            Category             = !string.IsNullOrWhiteSpace(e.Category) ? e.Category : legacyCat,
            TreatedAmount        = treatedAmount,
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
                ExpenseListId   = e.ExpenseListId,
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
}
