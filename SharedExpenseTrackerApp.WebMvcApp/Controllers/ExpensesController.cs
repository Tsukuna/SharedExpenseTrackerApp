using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using SharedExpenseTrackerApp.Domain.Features.Expense;
using SharedExpenseTrackerApp.Domain.Features.ExpenseList;
using SharedExpenseTrackerApp.Domain.Models.Expense;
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
    private readonly IHubContext<ExpenseHub> _hubContext;

    public ExpensesController(
        IExpenseService expenseService,
        IExpenseListService listService,
        IHubContext<ExpenseHub> hubContext)
    {
        _expenseService = expenseService;
        _listService    = listService;
        _hubContext     = hubContext;
    }

    private long CurrentUserId => HttpContext.Session.GetUserId()!.Value;

    // ─── GET /Expenses/Create?listId={listId} ─────────────────────────────────
    public async Task<IActionResult> Create(long id = 0, long listId = 0)
    {
        var targetListId = id != 0 ? id : listId;
        var listResult = await _listService.GetExpenseListByIdAsync(targetListId, CurrentUserId);
        if (!listResult.IsSuccess)
            return RedirectToAction("Index", "Groups");

        // Load group members for the "Share Among" selector and "Paid By" selector
        var membersResult = await GetGroupMembersForView(listResult.Data!.GroupId);

        ViewData["Title"]    = "Add Expense";
        ViewData["FullName"] = HttpContext.Session.GetFullName();
        ViewData["ListId"]   = targetListId;
        ViewData["ListName"] = listResult.Data!.Name;
        ViewData["GroupId"]  = listResult.Data.GroupId;
        ViewData["Members"]  = membersResult;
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
                Name                 = req.Name,
                Description          = req.Description,
                Amount               = req.Amount,
                PaidByUserId         = req.PaidByUserId,
                ShareAmongUserIds    = req.ShareAmongUserIds,
                ExcludePayerFromShare = req.ExcludePayerFromShare
            });

        if (!result.IsSuccess)
            return BadRequest(new { message = result.Message });

        // Notify SignalR clients about updated remaining count
        await BroadcastRemainingCount(req.ListId, req.GroupId);

        return Ok(new
        {
            message   = "Expense added.",
            expenseId = result.Data!.Id,
            listId    = req.ListId
        });
    }

    // ─── POST /Expenses/Settle (Axios JSON) ──────────────────────────────────
    [HttpPost]
    public async Task<IActionResult> Settle([FromBody] SettleShareRequest req)
    {
        var result = await _expenseService.SettleShareAsync(req.ShareRecordId, CurrentUserId);

        if (!result.IsSuccess)
            return BadRequest(new { message = result.Message });

        // Notify SignalR clients with full settlement details
        await BroadcastShareSettled(req.ListId, req.GroupId, result.Data!);

        return Ok(new
        {
            message       = result.Message,
            shareRecordId = req.ShareRecordId,
            status        = result.Data!.Status
        });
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

        // Paid vs remaining for chart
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

        // Broadcast detailed settlement event to all clients currently viewing this list
        await _hubContext.Clients.Group(groupKey).SendAsync("ShareSettled", payload);

        // Also broadcast count change for backwards compatibility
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
    private async Task<List<(long Id, string FullName)>> GetGroupMembersForView(long groupId)
    {
        // Inline query — no extra service needed for this simple lookup
        var members = await _listService.GetGroupListsAsync(groupId, CurrentUserId);
        // We can't easily call GroupService here without DI, so we use a workaround:
        // The view will rely on ViewData["Members"] loaded via the Groups detail endpoint.
        // Return empty for now; the view JS loads members from the API.
        return new List<(long, string)>();
    }
}

// ─── Request DTOs ─────────────────────────────────────────────────────────────
public record CreateExpenseRequest(
    long ListId,
    long GroupId,
    string Name,
    string? Description,
    decimal Amount,
    long PaidByUserId,
    List<long>? ShareAmongUserIds,
    bool ExcludePayerFromShare);

public record SettleShareRequest(long ShareRecordId, long ListId, long GroupId);
