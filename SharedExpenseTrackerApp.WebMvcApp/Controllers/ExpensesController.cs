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
    private readonly IExpenseService _expenseService;
    private readonly IExpenseListService _listService;
    private readonly IGroupService _groupService;
    private readonly IHubContext<ExpenseHub> _hubContext;

    public ExpensesController(
        IExpenseService expenseService,
        IExpenseListService listService,
        IGroupService groupService,
        IHubContext<ExpenseHub> hubContext)
    {
        _expenseService = expenseService;
        _listService    = listService;
        _groupService   = groupService;
        _hubContext     = hubContext;
    }

    private long CurrentUserId => HttpContext.Session.GetUserId()!.Value;

    // ─── GET /Expenses/Create?listId={listId} (Full-Page Form) ────────────────
    public async Task<IActionResult> Create(long id = 0, long listId = 0)
    {
        var targetListId = id != 0 ? id : listId;
        var listResult = await _listService.GetExpenseListByIdAsync(targetListId, CurrentUserId);
        if (!listResult.IsSuccess)
            return RedirectToAction("Index", "Groups");

        var members = await GetGroupMembersForView(listResult.Data!.GroupId);

        ViewData["Title"]         = "Add Expense";
        ViewData["FullName"]      = HttpContext.Session.GetFullName();
        ViewData["ListId"]        = targetListId;
        ViewData["ListName"]      = listResult.Data.Name;
        ViewData["GroupId"]       = listResult.Data.GroupId;
        ViewData["Members"]       = members;
        ViewData["CurrentUserId"] = CurrentUserId;
        return View();
    }

    // ─── POST /Expenses/Create (Axios JSON) ───────────────────────────────────
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateExpenseRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Name))
            return BadRequest(new { message = "Expense name is required." });
        if (req.Amount <= 0)
            return BadRequest(new { message = "Amount must be greater than zero." });
        if (req.PaidByUserId <= 0)
            return BadRequest(new { message = "Please select who paid." });

        var result = await _expenseService.AddSharedExpenseAsync(req.ListId, CurrentUserId,
            new CreateSharedExpenseReqModel
            {
                Name                  = req.Name,
                Description           = req.Description,
                Category              = req.Category,
                Amount                = req.Amount,
                PaidByUserId          = req.PaidByUserId,
                ShareAmongUserIds     = req.ShareAmongUserIds,
                ExcludePayerFromShare = req.ExcludePayerFromShare,
                TreatedAmount         = req.TreatedAmount
            });

        if (!result.IsSuccess)
            return BadRequest(new { message = result.Message });

        await BroadcastRemainingCount(req.ListId, req.GroupId);

        return Ok(new
        {
            message   = "Expense added.",
            expenseId = result.Data!.Id,
            listId    = req.ListId
        });
    }

    // ─── GET /Expenses/Details/{id} (Dedicated Full Page) ─────────────────────
    public async Task<IActionResult> Details(long id)
    {
        var result = await _expenseService.GetExpenseDetailAsync(id, CurrentUserId);
        if (!result.IsSuccess)
            return RedirectToAction("Index", "Groups");

        var exp = result.Data!;
        var listResult = await _listService.GetExpenseListByIdAsync(exp.ExpenseListId, CurrentUserId);

        ViewData["Title"]         = exp.Name;
        ViewData["FullName"]      = HttpContext.Session.GetFullName();
        ViewData["CurrentUserId"] = CurrentUserId;
        ViewData["Expense"]       = exp;
        ViewData["ListName"]      = listResult.IsSuccess ? listResult.Data!.Name : "Expense List";
        ViewData["GroupId"]       = listResult.IsSuccess ? listResult.Data!.GroupId : 0L;
        ViewData["IsCreator"]     = exp.CreatedUserId == CurrentUserId || exp.PaidByUserId == CurrentUserId;

        return View();
    }

    // ─── GET /Expenses/Edit/{id} (Full-Page Edit Form) ────────────────────────
    public async Task<IActionResult> Edit(long id)
    {
        var result = await _expenseService.GetExpenseDetailAsync(id, CurrentUserId);
        if (!result.IsSuccess)
            return RedirectToAction("Index", "Groups");

        var exp = result.Data!;
        var listResult = await _listService.GetExpenseListByIdAsync(exp.ExpenseListId, CurrentUserId);
        if (!listResult.IsSuccess)
            return RedirectToAction("Index", "Groups");

        var members = await GetGroupMembersForView(listResult.Data!.GroupId);

        ViewData["Title"]         = $"Edit {exp.Name}";
        ViewData["FullName"]      = HttpContext.Session.GetFullName();
        ViewData["CurrentUserId"] = CurrentUserId;
        ViewData["Expense"]       = exp;
        ViewData["ListId"]        = exp.ExpenseListId;
        ViewData["ListName"]      = listResult.Data.Name;
        ViewData["GroupId"]       = listResult.Data.GroupId;
        ViewData["Members"]       = members;

        return View();
    }

    // ─── POST /Expenses/Edit/{id} (Axios JSON) ────────────────────────────────
    [HttpPost]
    public async Task<IActionResult> Edit(long id, [FromBody] UpdateExpenseRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Name))
            return BadRequest(new { message = "Expense name is required." });
        if (req.Amount <= 0)
            return BadRequest(new { message = "Amount must be greater than zero." });
        if (req.PaidByUserId <= 0)
            return BadRequest(new { message = "Please select who paid." });

        var result = await _expenseService.UpdateSharedExpenseAsync(id, CurrentUserId,
            new UpdateSharedExpenseReqModel
            {
                Name                  = req.Name,
                Description           = req.Description,
                Category              = req.Category,
                Amount                = req.Amount,
                PaidByUserId          = req.PaidByUserId,
                ShareAmongUserIds     = req.ShareAmongUserIds,
                ExcludePayerFromShare = req.ExcludePayerFromShare,
                TreatedAmount         = req.TreatedAmount
            });

        if (!result.IsSuccess)
            return BadRequest(new { message = result.Message });

        await BroadcastRemainingCount(req.ListId, req.GroupId);

        return Ok(new
        {
            message   = "Expense updated successfully.",
            expenseId = id,
            listId    = req.ListId
        });
    }

    // ─── POST /Expenses/Delete/{id} (Axios JSON) ──────────────────────────────
    [HttpPost]
    public async Task<IActionResult> Delete(long id, [FromBody] DeleteExpenseRequest req)
    {
        var result = await _expenseService.DeleteSharedExpenseAsync(id, CurrentUserId);
        if (!result.IsSuccess)
            return BadRequest(new { message = result.Message });

        await BroadcastRemainingCount(req.ListId, req.GroupId);

        return Ok(new { message = "Expense deleted." });
    }

    // ─── POST /Expenses/Settle (Axios JSON) ──────────────────────────────────
    [HttpPost]
    public async Task<IActionResult> Settle([FromBody] SettleShareRequest req)
    {
        var result = await _expenseService.SettleShareAsync(req.ShareRecordId, CurrentUserId);
        if (!result.IsSuccess)
            return BadRequest(new { message = result.Message });

        var record = result.Data!;
        await BroadcastShareSettled(record.ExpenseListId, record.GroupId, record);

        return Ok(new
        {
            message       = result.Message,
            shareRecordId = req.ShareRecordId,
            status        = record.Status
        });
    }

    // ─── GET /Expenses/GetPagedList ──────────────────────────────────────────
    [HttpGet]
    public async Task<IActionResult> GetPagedList([FromQuery] ExpenseListFilterReqModel filter)
    {
        if (filter.ListId <= 0)
            return BadRequest(new { message = "Invalid list ID." });

        var result = await _expenseService.GetPagedExpensesAsync(filter, CurrentUserId);
        if (!result.IsSuccess)
            return BadRequest(new { message = result.Message });

        var paged = result.Data!;

        var items = paged.Items.Select(exp =>
        {
            var nonPayerRecords = exp.ShareRecords.Where(r => !r.IsPaidFirst).ToList();
            var remainingShares = nonPayerRecords.Where(r => string.Equals(r.Status, "Remaining", StringComparison.OrdinalIgnoreCase)).ToList();
            var settledShares   = nonPayerRecords.Where(r => string.Equals(r.Status, "Settled", StringComparison.OrdinalIgnoreCase)).ToList();

            bool isAllSettled       = nonPayerRecords.Any() && !remainingShares.Any();
            bool isPartiallySettled = remainingShares.Any() && settledShares.Any();
            bool isUnsettled        = !isAllSettled && !isPartiallySettled;

            string statusLabel = isAllSettled ? "Settled" : (isPartiallySettled ? "Partially Settled" : "Unsettled");
            string statusBadgeClass = isAllSettled
                ? "bg-emerald-50 text-emerald-700 border-emerald-200"
                : (isPartiallySettled ? "bg-blue-50 text-blue-700 border-blue-200" : "bg-amber-50 text-amber-700 border-amber-200");
            string borderAccent = isAllSettled
                ? "border-l-4 border-l-emerald-500"
                : (isPartiallySettled ? "border-l-4 border-l-blue-500" : "border-l-4 border-l-amber-500");

            var myShare = exp.ShareRecords.FirstOrDefault(r => r.UserId == CurrentUserId);
            bool amIPayer = exp.PaidByUserId == CurrentUserId;
            decimal remainingOwedToMe = amIPayer ? remainingShares.Sum(r => r.Amount) : 0m;

            string relativeDate = GetRelativeDate(exp.CreatedAt);

            string userSplitSummary;
            string userSplitClass;
            if (amIPayer)
            {
                if (remainingOwedToMe > 0)
                {
                    userSplitSummary = $"You are owed {remainingOwedToMe:N0} MMK ({remainingShares.Count} pending)";
                    userSplitClass = "font-bold text-emerald-600";
                }
                else
                {
                    userSplitSummary = "All member shares reimbursed";
                    userSplitClass = "font-semibold text-slate-400";
                }
            }
            else if (myShare != null)
            {
                if (string.Equals(myShare.Status, "Remaining", StringComparison.OrdinalIgnoreCase))
                {
                    userSplitSummary = $"You owe {myShare.Amount:N0} MMK";
                    userSplitClass = "font-bold text-amber-600";
                }
                else if (string.Equals(myShare.Status, "Settled", StringComparison.OrdinalIgnoreCase))
                {
                    userSplitSummary = $"Your share of {myShare.Amount:N0} MMK is settled";
                    userSplitClass = "font-semibold text-emerald-600";
                }
                else
                {
                    userSplitSummary = $"Paid share of {myShare.Amount:N0} MMK";
                    userSplitClass = "text-slate-500";
                }
            }
            else
            {
                userSplitSummary = "Not part of this split";
                userSplitClass = "text-slate-400";
            }

            string? treatBadge = null;
            if (exp.TreatedAmount > 0)
            {
                treatBadge = $"Treat {exp.TreatedAmount:N0} MMK";
            }
            else if (exp.ExcludePayerFromShare)
            {
                treatBadge = "Payer Treats";
            }

            long? singleRemainingRecordId = (amIPayer && remainingShares.Count == 1) ? remainingShares.First().Id : null;
            string? singleRemainingUserName = (amIPayer && remainingShares.Count == 1) ? remainingShares.First().UserFullName : null;
            decimal? singleRemainingAmount = (amIPayer && remainingShares.Count == 1) ? remainingShares.First().Amount : null;

            var iconContent = IconHelper.RenderCategoryIcon(exp.Category, exp.Name, "h-10 w-10 sm:h-11 sm:w-11", "h-5 w-5 sm:h-5.5 sm:w-5.5");
            using var sw = new System.IO.StringWriter();
            iconContent.WriteTo(sw, System.Text.Encodings.Web.HtmlEncoder.Default);
            string categoryIconHtml = sw.ToString();

            return new
            {
                id                      = exp.Id,
                name                    = exp.Name,
                category                = exp.Category,
                categoryIconHtml,
                amount                  = exp.Amount,
                amountFormatted         = exp.Amount.ToString("N0"),
                paidByUserId            = exp.PaidByUserId,
                paidByUserName          = exp.PaidByUserName,
                paidByUserInitial       = string.IsNullOrWhiteSpace(exp.PaidByUserName) ? "?" : exp.PaidByUserName.Trim()[0].ToString().ToUpper(),
                createdAt               = exp.CreatedAt.ToString("yyyy-MM-ddTHH:mm:ss"),
                relativeDate,
                statusLabel,
                statusBadgeClass,
                borderAccent,
                treatBadge,
                userSplitSummary,
                userSplitClass,
                amIPayer,
                isAllSettled,
                isPartiallySettled,
                isUnsettled,
                remainingSharesCount    = remainingShares.Count,
                singleRemainingRecordId,
                singleRemainingUserName,
                singleRemainingAmount
            };
        });

        return Ok(new
        {
            items,
            totalCount          = paged.TotalCount,
            pageNumber          = paged.PageNumber,
            pageSize            = paged.PageSize,
            totalPages          = paged.TotalPages,
            allCount            = paged.AllCount,
            unsettledCount      = paged.UnsettledCount,
            settledCount        = paged.SettledCount,
            totalSpent          = paged.TotalSpent,
            totalSpentFormatted = paged.TotalSpent.ToString("N0")
        });
    }

    private static string GetRelativeDate(DateTime dt)
    {
        var diff = DateTime.UtcNow.Date - dt.Date;
        if (diff.Days == 0) return "Today";
        if (diff.Days == 1) return "Yesterday";
        if (diff.Days < 7 && diff.Days > 1) return $"{diff.Days} days ago";
        return dt.ToString("MMM d");
    }

    // ─── GET /Expenses/Summary/{listId} ──────────────────────────────────────
    public async Task<IActionResult> Summary(long id = 0, long listId = 0)
    {
        var targetListId = id != 0 ? id : listId;
        var listResult = await _listService.GetExpenseListByIdAsync(targetListId, CurrentUserId);
        if (!listResult.IsSuccess)
            return RedirectToAction("Index", "Groups");

        var summaryResult = await _expenseService.GetSummaryAsync(targetListId, CurrentUserId);
        if (!summaryResult.IsSuccess)
            return RedirectToAction("Details", "Lists", new { id = targetListId });

        var summary = summaryResult.Data!;
        var list    = listResult.Data!;

        decimal settledAmount   = summary.TotalAmount - summary.TotalRemainingAmount;
        int     settledCount    = summary.Expenses
                                         .SelectMany(e => e.ShareRecords)
                                         .Count(r => string.Equals(r.Status, "Settled", StringComparison.OrdinalIgnoreCase));

        ViewData["Title"]               = $"Summary — {list.Name}";
        ViewData["FullName"]            = HttpContext.Session.GetFullName();
        ViewData["CurrentUserId"]       = CurrentUserId;
        ViewData["ListId"]              = targetListId;
        ViewData["ListName"]            = list.Name;
        ViewData["GroupId"]             = list.GroupId;
        ViewData["TotalExpenseCount"]   = summary.TotalExpenseCount;
        ViewData["TotalAmount"]         = summary.TotalAmount;
        ViewData["RemainingShareCount"] = summary.RemainingShareCount;
        ViewData["RemainingAmount"]     = summary.TotalRemainingAmount;
        ViewData["SettledAmount"]       = settledAmount;
        ViewData["SettledCount"]        = settledCount;
        ViewData["Expenses"]            = summary.Expenses;

        return View();
    }

    // ─── Private: Broadcast settlement and counts via SignalR ──────────────────
    private async Task BroadcastShareSettled(long listId, long groupId, ShareRecordRespModel settledRecord)
    {
        var summaryResult = await _expenseService.GetSummaryAsync(listId, CurrentUserId);
        var remainingCount  = summaryResult.IsSuccess ? summaryResult.Data!.RemainingShareCount : 0;
        var remainingAmount = summaryResult.IsSuccess ? summaryResult.Data!.TotalRemainingAmount : 0m;

        var expense = summaryResult.IsSuccess
            ? summaryResult.Data!.Expenses.FirstOrDefault(e => e.Id == settledRecord.SharedExpenseId)
            : null;

        var isExpenseAllSettled = expense != null && expense.ShareRecords.All(r => r.Status != ShareRecordStatus.Remaining);

        var groupKey = ExpenseHub.ListGroupKey(groupId, listId);

        var payload = new
        {
            groupId,
            listId,
            expenseId           = settledRecord.SharedExpenseId,
            shareRecordId       = settledRecord.Id,
            userId              = settledRecord.UserId,
            userFullName        = settledRecord.UserFullName,
            amount              = settledRecord.Amount,
            settledAtFormatted  = settledRecord.SettledAt?.ToString("MMM d") ?? DateTime.UtcNow.ToString("MMM d"),
            isExpenseAllSettled,
            remainingCount,
            remainingAmount,
            settledByUserId     = CurrentUserId
        };

        await _hubContext.Clients.Group(groupKey).SendAsync("ShareSettled", payload);
        await _hubContext.Clients.Group(groupKey)
            .SendAsync("RemainingCountChanged", groupId, listId, remainingCount, remainingAmount);
    }

    // ─── Private: Broadcast remaining count via SignalR ───────────────────────
    private async Task BroadcastRemainingCount(long listId, long groupId)
    {
        var summaryResult = await _expenseService.GetSummaryAsync(listId, CurrentUserId);
        if (!summaryResult.IsSuccess) return;

        var groupKey = ExpenseHub.ListGroupKey(groupId, listId);
        await _hubContext.Clients.Group(groupKey)
            .SendAsync("RemainingCountChanged", groupId, listId,
                summaryResult.Data!.RemainingShareCount,
                summaryResult.Data.TotalRemainingAmount);
    }

    // ─── Private: Load group members for view selectors ──────────────────────
    private async Task<List<GroupMemberRespModel>> GetGroupMembersForView(long groupId)
    {
        var result = await _groupService.GetGroupMembersAsync(groupId, CurrentUserId);
        return result.IsSuccess ? result.Data! : new List<GroupMemberRespModel>();
    }
}

// ─── Request DTOs ─────────────────────────────────────────────────────────────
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
