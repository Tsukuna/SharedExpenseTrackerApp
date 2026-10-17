using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SharedExpenseTrackerApp.Domain.Features.Expense;
using SharedExpenseTrackerApp.Domain.Models.Expense;
using SharedExpenseTrackerApp.Domain.Shared;
using System.Security.Claims;

namespace SharedExpenseTrackerApp.WebApi.Controllers;

[ApiController]
[Authorize]
public class ExpensesController : BaseController
{
    private readonly IExpenseService _expenseService;

    public ExpensesController(IExpenseService expenseService)
    {
        _expenseService = expenseService;
    }

    private long GetUserId() =>
        long.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    /// <summary>Add a shared expense to a list. Auto-calculates equal shares and generates share records.</summary>
    [HttpPost("lists/{listId}/expenses")]
    public async Task<IActionResult> AddExpense(long listId, [FromBody] CreateSharedExpenseReqModel request, CancellationToken ct)
    {
        var result = await _expenseService.AddSharedExpenseAsync(listId, GetUserId(), request, ct);
        return Execute(result);
    }

    /// <summary>Get all shared expenses in a list (with share records per participant).</summary>
    [HttpGet("lists/{listId}/expenses")]
    public async Task<IActionResult> GetExpenses(long listId, CancellationToken ct)
    {
        var result = await _expenseService.GetExpensesByListAsync(listId, GetUserId(), ct);
        return Execute(result);
    }

    /// <summary>
    /// Confirm cash settlement for a share record.
    /// Only the original payer or group admin can confirm.
    /// Changes status: REMAINING → SETTLED.
    /// </summary>
    [HttpPatch("share-records/{shareRecordId}/settle")]
    public async Task<IActionResult> SettleShare(long shareRecordId, CancellationToken ct)
    {
        var result = await _expenseService.SettleShareAsync(shareRecordId, GetUserId(), ct);
        return Execute(result);
    }

    /// <summary>Get expense summary (total amounts, remaining shares) for a list.</summary>
    [HttpGet("lists/{listId}/expenses/summary")]
    public async Task<IActionResult> GetSummary(long listId, CancellationToken ct)
    {
        var result = await _expenseService.GetSummaryAsync(listId, GetUserId(), ct);
        return Execute(result);
    }
}
