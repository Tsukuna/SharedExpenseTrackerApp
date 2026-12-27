using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using SharedExpenseTrackerApp.Domain.Features.Expense;
using SharedExpenseTrackerApp.Domain.Features.ExpenseList;
using SharedExpenseTrackerApp.Domain.Features.Group;
using SharedExpenseTrackerApp.Domain.Models.Expense;
using SharedExpenseTrackerApp.Domain.Models.Group;
using SharedExpenseTrackerApp.Domain.Shared;
using SharedExpenseTrackerApp.WebMvcApp.Filters;
using SharedExpenseTrackerApp.WebMvcApp.Helpers;
using SharedExpenseTrackerApp.WebMvcApp.Hubs;

namespace SharedExpenseTrackerApp.WebMvcApp.Controllers;

[RequireLogin]
public class ExpensesController : Controller
{
    private const string ShareSettledEvent = "ShareSettled";
    private const string RemainingCountChangedEvent = "RemainingCountChanged";

    private readonly IExpenseService expenseService;
    private readonly IExpenseListService listService;
    private readonly IGroupService groupService;
    private readonly IHubContext<ExpenseHub> hubContext;

    public ExpensesController(
        IExpenseService expenseService,
        IExpenseListService listService,
        IGroupService groupService,
        IHubContext<ExpenseHub> hubContext)
    {
        this.expenseService = expenseService;
        this.listService = listService;
        this.groupService = groupService;
        this.hubContext = hubContext;
    }

    private long CurrentUserId => HttpContext.Session.GetUserId()!.Value;

    public async Task<IActionResult> Create(long id = 0, long listId = 0, CancellationToken ct = default)
    {
        var targetListId = id != 0 ? id : listId;
        var listResult = await listService.GetExpenseListByIdAsync(targetListId, CurrentUserId, ct);
        if (!listResult.IsSuccess || listResult.Data is null)
            return RedirectToAction("Index", "Groups");

        var members = await GetGroupMembersForViewAsync(listResult.Data.GroupId, ct);

        ViewData["Title"] = "Add Expense";
        ViewData["FullName"] = HttpContext.Session.GetFullName();
        ViewData["ListId"] = targetListId;
        ViewData["ListName"] = listResult.Data.Name;
        ViewData["GroupId"] = listResult.Data.GroupId;
        ViewData["Members"] = members;
        ViewData["CurrentUserId"] = CurrentUserId;
        return View();
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateExpenseRequest req, CancellationToken ct)
    {
        var validationError = ValidateExpenseRequest(req?.Name, req?.Amount ?? 0m, req?.PaidByUserId ?? 0);
        if (req is null || validationError is not null)
            return BadRequest(new { message = validationError ?? "Invalid request." });

        var result = await expenseService.AddSharedExpenseAsync(
            req.ListId,
            CurrentUserId,
            new CreateSharedExpenseReqModel
            {
                Name = req.Name,
                Description = req.Description,
                Category = req.Category,
                Amount = req.Amount,
                PaidByUserId = req.PaidByUserId,
                ShareAmongUserIds = req.ShareAmongUserIds,
                ExcludePayerFromShare = req.ExcludePayerFromShare,
                TreatedAmount = req.TreatedAmount
            },
            ct);

        if (!result.IsSuccess || result.Data is null)
            return BadRequest(new { message = result.Message });

        await BroadcastRemainingCountAsync(req.ListId, req.GroupId, ct);

        return Ok(new
        {
            message = "Expense added.",
            expenseId = result.Data.Id,
            listId = req.ListId
        });
    }

    public async Task<IActionResult> Details(long id, CancellationToken ct)
    {
        var result = await expenseService.GetExpenseDetailAsync(id, CurrentUserId, ct);
        if (!result.IsSuccess || result.Data is null)
            return RedirectToAction("Index", "Groups");

        var expense = result.Data;
        var listResult = await listService.GetExpenseListByIdAsync(expense.ExpenseListId, CurrentUserId, ct);

        ViewData["Title"] = expense.Name;
        ViewData["FullName"] = HttpContext.Session.GetFullName();
        ViewData["CurrentUserId"] = CurrentUserId;
        ViewData["Expense"] = expense;
        ViewData["ListName"] = listResult.IsSuccess && listResult.Data is not null ? listResult.Data.Name : "Expense List";
        ViewData["GroupId"] = listResult.IsSuccess && listResult.Data is not null ? listResult.Data.GroupId : 0L;
        ViewData["IsCreator"] = expense.CreatedUserId == CurrentUserId || expense.PaidByUserId == CurrentUserId;

        return View();
    }

    public async Task<IActionResult> Edit(long id, CancellationToken ct)
    {
        var result = await expenseService.GetExpenseDetailAsync(id, CurrentUserId, ct);
        if (!result.IsSuccess || result.Data is null)
            return RedirectToAction("Index", "Groups");

        var expense = result.Data;
        var listResult = await listService.GetExpenseListByIdAsync(expense.ExpenseListId, CurrentUserId, ct);
        if (!listResult.IsSuccess || listResult.Data is null)
            return RedirectToAction("Index", "Groups");

        var members = await GetGroupMembersForViewAsync(listResult.Data.GroupId, ct);

        ViewData["Title"] = $"Edit {expense.Name}";
        ViewData["FullName"] = HttpContext.Session.GetFullName();
        ViewData["CurrentUserId"] = CurrentUserId;
        ViewData["Expense"] = expense;
        ViewData["ListId"] = expense.ExpenseListId;
        ViewData["ListName"] = listResult.Data.Name;
        ViewData["GroupId"] = listResult.Data.GroupId;
        ViewData["Members"] = members;

        return View();
    }

    [HttpPost]
    public async Task<IActionResult> Edit(long id, [FromBody] UpdateExpenseRequest req, CancellationToken ct)
    {
        var validationError = ValidateExpenseRequest(req?.Name, req?.Amount ?? 0m, req?.PaidByUserId ?? 0);
        if (req is null || validationError is not null)
            return BadRequest(new { message = validationError ?? "Invalid request." });

        var result = await expenseService.UpdateSharedExpenseAsync(
            id,
            CurrentUserId,
            new UpdateSharedExpenseReqModel
            {
                Name = req.Name,
                Description = req.Description,
                Category = req.Category,
                Amount = req.Amount,
                PaidByUserId = req.PaidByUserId,
                ShareAmongUserIds = req.ShareAmongUserIds,
                ExcludePayerFromShare = req.ExcludePayerFromShare,
                TreatedAmount = req.TreatedAmount
            },
            ct);

        if (!result.IsSuccess)
            return BadRequest(new { message = result.Message });

        await BroadcastRemainingCountAsync(req.ListId, req.GroupId, ct);

        return Ok(new
        {
            message = "Expense updated successfully.",
            expenseId = id,
            listId = req.ListId
        });
    }

    [HttpPost]
    public async Task<IActionResult> Delete(long id, [FromBody] DeleteExpenseRequest req, CancellationToken ct)
    {
        if (req is null)
            return BadRequest(new { message = "Invalid request." });

        var result = await expenseService.DeleteSharedExpenseAsync(id, CurrentUserId, ct);
        if (!result.IsSuccess)
            return BadRequest(new { message = result.Message });

        await BroadcastRemainingCountAsync(req.ListId, req.GroupId, ct);

        return Ok(new { message = "Expense deleted." });
    }

    [HttpPost]
    public async Task<IActionResult> Settle([FromBody] SettleShareRequest req, CancellationToken ct)
    {
        if (req is null)
            return BadRequest(new { message = "Invalid request." });

        var result = await expenseService.SettleShareAsync(req.ShareRecordId, CurrentUserId, ct);
        if (!result.IsSuccess || result.Data is null)
            return BadRequest(new { message = result.Message });

        var record = result.Data;
        await BroadcastShareSettledAsync(record.ExpenseListId, record.GroupId, record, ct);

        return Ok(new
        {
            message = result.Message,
            shareRecordId = req.ShareRecordId,
            status = record.Status
        });
    }

    [HttpGet]
    public async Task<IActionResult> GetPagedList([FromQuery] ExpenseListFilterReqModel filter, CancellationToken ct)
    {
        if (filter.ListId <= 0)
            return BadRequest(new { message = "Invalid list ID." });

        var result = await expenseService.GetPagedExpensesAsync(filter, CurrentUserId, ct);
        if (!result.IsSuccess || result.Data is null)
            return BadRequest(new { message = result.Message });

        var paged = result.Data;
        var items = paged.Items.Select(MapPagedExpenseItem);

        return Ok(new
        {
            items,
            totalCount = paged.TotalCount,
            pageNumber = paged.PageNumber,
            pageSize = paged.PageSize,
            totalPages = paged.TotalPages,
            allCount = paged.AllCount,
            unsettledCount = paged.UnsettledCount,
            settledCount = paged.SettledCount,
            totalSpent = paged.TotalSpent,
            totalSpentFormatted = paged.TotalSpent.ToString("N0")
        });
    }

    public async Task<IActionResult> Summary(long id = 0, long listId = 0, CancellationToken ct = default)
    {
        var targetListId = id != 0 ? id : listId;
        var listResult = await listService.GetExpenseListByIdAsync(targetListId, CurrentUserId, ct);
        if (!listResult.IsSuccess || listResult.Data is null)
            return RedirectToAction("Index", "Groups");

        var summaryResult = await expenseService.GetSummaryAsync(targetListId, CurrentUserId, ct);
        if (!summaryResult.IsSuccess || summaryResult.Data is null)
            return RedirectToAction("Details", "Lists", new { id = targetListId });

        var summary = summaryResult.Data;
        var list = listResult.Data;
        var settledAmount = summary.TotalAmount - summary.TotalRemainingAmount;
        var settledCount = summary.Expenses
            .SelectMany(e => e.ShareRecords)
            .Count(r => ShareRecordStatus.IsSettled(r.Status));

        ViewData["Title"] = $"Summary — {list.Name}";
        ViewData["FullName"] = HttpContext.Session.GetFullName();
        ViewData["CurrentUserId"] = CurrentUserId;
        ViewData["ListId"] = targetListId;
        ViewData["ListName"] = list.Name;
        ViewData["GroupId"] = list.GroupId;
        ViewData["TotalExpenseCount"] = summary.TotalExpenseCount;
        ViewData["TotalAmount"] = summary.TotalAmount;
        ViewData["RemainingShareCount"] = summary.RemainingShareCount;
        ViewData["RemainingAmount"] = summary.TotalRemainingAmount;
        ViewData["SettledAmount"] = settledAmount;
        ViewData["SettledCount"] = settledCount;
        ViewData["Expenses"] = summary.Expenses;

        return View();
    }

    private object MapPagedExpenseItem(SharedExpenseRespModel exp)
    {
        var nonPayerRecords = exp.ShareRecords.Where(r => !r.IsPaidFirst).ToList();
        var remainingShares = nonPayerRecords.Where(r => ShareRecordStatus.IsRemaining(r.Status)).ToList();
        var settledShares = nonPayerRecords.Where(r => ShareRecordStatus.IsSettled(r.Status)).ToList();

        var isAllSettled = nonPayerRecords.Any() && !remainingShares.Any();
        var isPartiallySettled = remainingShares.Any() && settledShares.Any();
        var isUnsettled = !isAllSettled && !isPartiallySettled;

        var statusLabel = isAllSettled ? "Settled" : (isPartiallySettled ? "Partially Settled" : "Unsettled");
        var statusBadgeClass = isAllSettled
            ? "bg-emerald-50 text-emerald-700 border-emerald-200"
            : (isPartiallySettled ? "bg-blue-50 text-blue-700 border-blue-200" : "bg-amber-50 text-amber-700 border-amber-200");
        var borderAccent = isAllSettled
            ? "border-l-4 border-l-emerald-500"
            : (isPartiallySettled ? "border-l-4 border-l-blue-500" : "border-l-4 border-l-amber-500");

        var isCurrentUserPayer = exp.PaidByUserId == CurrentUserId;
        var (userSplitSummary, userSplitClass) = BuildUserSplitSummary(exp, remainingShares, isCurrentUserPayer);

        string? treatBadge = exp.TreatedAmount > 0m
            ? $"Treat {exp.TreatedAmount:N0} MMK"
            : (exp.ExcludePayerFromShare ? "Payer Treats" : null);

        var singleRemaining = isCurrentUserPayer && remainingShares.Count == 1 ? remainingShares[0] : null;

        return new
        {
            id = exp.Id,
            name = exp.Name,
            category = exp.Category,
            categoryIconHtml = RenderCategoryIconHtml(exp.Category, exp.Name),
            amount = exp.Amount,
            amountFormatted = exp.Amount.ToString("N0"),
            paidByUserId = exp.PaidByUserId,
            paidByUserName = exp.PaidByUserName,
            paidByUserInitial = string.IsNullOrWhiteSpace(exp.PaidByUserName) ? "?" : exp.PaidByUserName.Trim()[0].ToString().ToUpperInvariant(),
            createdAt = exp.CreatedAt.ToString("yyyy-MM-ddTHH:mm:ss"),
            relativeDate = GetRelativeDate(exp.CreatedAt),
            statusLabel,
            statusBadgeClass,
            borderAccent,
            treatBadge,
            userSplitSummary,
            userSplitClass,
            amIPayer = isCurrentUserPayer,
            isAllSettled,
            isPartiallySettled,
            isUnsettled,
            remainingSharesCount = remainingShares.Count,
            singleRemainingRecordId = singleRemaining?.Id,
            singleRemainingUserName = singleRemaining?.UserFullName,
            singleRemainingAmount = singleRemaining?.Amount
        };
    }

    private (string Summary, string CssClass) BuildUserSplitSummary(
        SharedExpenseRespModel exp, List<ShareRecordRespModel> remainingShares, bool isCurrentUserPayer)
    {
        if (isCurrentUserPayer)
        {
            var remainingOwedToMe = remainingShares.Sum(r => r.Amount);
            return remainingOwedToMe > 0m
                ? ($"You are owed {remainingOwedToMe:N0} MMK ({remainingShares.Count} pending)", "font-bold text-emerald-600")
                : ("All member shares reimbursed", "font-semibold text-slate-400");
        }

        var myShare = exp.ShareRecords.FirstOrDefault(r => r.UserId == CurrentUserId);
        if (myShare is null)
            return ("Not part of this split", "text-slate-400");

        if (ShareRecordStatus.IsRemaining(myShare.Status))
            return ($"You owe {myShare.Amount:N0} MMK", "font-bold text-amber-600");

        if (ShareRecordStatus.IsSettled(myShare.Status))
            return ($"Your share of {myShare.Amount:N0} MMK is settled", "font-semibold text-emerald-600");

        return ($"Paid share of {myShare.Amount:N0} MMK", "text-slate-500");
    }

    private static string RenderCategoryIconHtml(string? category, string? expenseName)
    {
        var iconContent = IconHelper.RenderCategoryIcon(category, expenseName, "h-10 w-10 sm:h-11 sm:w-11", "h-5 w-5 sm:h-5.5 sm:w-5.5");
        using var writer = new StringWriter();
        iconContent.WriteTo(writer, HtmlEncoder.Default);
        return writer.ToString();
    }

    private static string? ValidateExpenseRequest(string? name, decimal amount, long paidByUserId)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "Expense name is required.";

        if (amount <= 0m)
            return "Amount must be greater than zero.";

        if (paidByUserId <= 0)
            return "Please select who paid.";

        return null;
    }

    private static string GetRelativeDate(DateTime dt)
    {
        var days = (DateTime.UtcNow.Date - dt.Date).Days;
        if (days == 0) return "Today";
        if (days == 1) return "Yesterday";
        if (days > 1 && days < 7) return $"{days} days ago";
        return dt.ToString("MMM d");
    }

    private async Task BroadcastShareSettledAsync(
        long listId, long groupId, ShareRecordRespModel settledRecord, CancellationToken ct)
    {
        var summaryResult = await expenseService.GetSummaryAsync(listId, CurrentUserId, ct);
        var remainingCount = summaryResult.IsSuccess && summaryResult.Data is not null ? summaryResult.Data.RemainingShareCount : 0;
        var remainingAmount = summaryResult.IsSuccess && summaryResult.Data is not null ? summaryResult.Data.TotalRemainingAmount : 0m;

        var expense = summaryResult.IsSuccess && summaryResult.Data is not null
            ? summaryResult.Data.Expenses.FirstOrDefault(e => e.Id == settledRecord.SharedExpenseId)
            : null;

        var isExpenseAllSettled = expense is not null
            && expense.ShareRecords.All(r => !ShareRecordStatus.IsRemaining(r.Status));

        var groupKey = ExpenseHub.ListGroupKey(groupId, listId);
        var payload = new
        {
            groupId,
            listId,
            expenseId = settledRecord.SharedExpenseId,
            shareRecordId = settledRecord.Id,
            userId = settledRecord.UserId,
            userFullName = settledRecord.UserFullName,
            amount = settledRecord.Amount,
            settledAtFormatted = settledRecord.SettledAt?.ToString("MMM d") ?? DateTime.UtcNow.ToString("MMM d"),
            isExpenseAllSettled,
            remainingCount,
            remainingAmount,
            settledByUserId = CurrentUserId
        };

        await hubContext.Clients.Group(groupKey).SendAsync(ShareSettledEvent, payload, ct);
        await hubContext.Clients.Group(groupKey)
            .SendAsync(RemainingCountChangedEvent, groupId, listId, remainingCount, remainingAmount, ct);
    }

    private async Task BroadcastRemainingCountAsync(long listId, long groupId, CancellationToken ct)
    {
        var summaryResult = await expenseService.GetSummaryAsync(listId, CurrentUserId, ct);
        if (!summaryResult.IsSuccess || summaryResult.Data is null)
            return;

        var groupKey = ExpenseHub.ListGroupKey(groupId, listId);
        await hubContext.Clients.Group(groupKey)
            .SendAsync(RemainingCountChangedEvent, groupId, listId,
                summaryResult.Data.RemainingShareCount,
                summaryResult.Data.TotalRemainingAmount,
                ct);
    }

    private async Task<List<GroupMemberRespModel>> GetGroupMembersForViewAsync(long groupId, CancellationToken ct)
    {
        var result = await groupService.GetGroupMembersAsync(groupId, CurrentUserId, ct);
        return result.IsSuccess && result.Data is not null ? result.Data : new List<GroupMemberRespModel>();
    }
}

public record CreateExpenseRequest(
    long ListId,
    long GroupId,
    string Name,
    string? Description,
    string? Category,
    decimal Amount,
    long PaidByUserId,
    List<long>? ShareAmongUserIds,
    bool ExcludePayerFromShare,
    decimal? TreatedAmount = null);

public record UpdateExpenseRequest(
    long ListId,
    long GroupId,
    string Name,
    string? Description,
    string? Category,
    decimal Amount,
    long PaidByUserId,
    List<long>? ShareAmongUserIds,
    bool ExcludePayerFromShare,
    decimal? TreatedAmount = null);

public record DeleteExpenseRequest(long ListId, long GroupId);

public record SettleShareRequest(long ShareRecordId, long ListId, long GroupId);
