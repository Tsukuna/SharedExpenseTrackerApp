using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SharedExpenseTrackerApp.Domain.Features.Expense;
using SharedExpenseTrackerApp.Domain.Models.Expense;
using SharedExpenseTrackerApp.Domain.Shared;

namespace SharedExpenseTrackerApp.WebApi.Controllers;

[ApiController]
[Authorize]
public class ExpensesController : BaseController
{
    private readonly IExpenseService expenseService;

    public ExpensesController(IExpenseService expenseService)
    {
        this.expenseService = expenseService;
    }

    [HttpPost("lists/{listId}/expenses")]
    public async Task<IActionResult> AddExpense(long listId, [FromBody] CreateSharedExpenseReqModel request, CancellationToken ct)
    {
        if (!TryGetCurrentUserId(out var userId))
            return Unauthorized();

        var result = await expenseService.AddSharedExpenseAsync(listId, userId, request, ct);
        return Execute(result);
    }

    [HttpGet("lists/{listId}/expenses")]
    public async Task<IActionResult> GetExpenses(long listId, CancellationToken ct)
    {
        if (!TryGetCurrentUserId(out var userId))
            return Unauthorized();

        var result = await expenseService.GetExpensesByListAsync(listId, userId, ct);
        return Execute(result);
    }

    [HttpPatch("share-records/{shareRecordId}/settle")]
    public async Task<IActionResult> SettleShare(long shareRecordId, CancellationToken ct)
    {
        if (!TryGetCurrentUserId(out var userId))
            return Unauthorized();

        var result = await expenseService.SettleShareAsync(shareRecordId, userId, ct);
        return Execute(result);
    }

    [HttpGet("lists/{listId}/expenses/summary")]
    public async Task<IActionResult> GetSummary(long listId, CancellationToken ct)
    {
        if (!TryGetCurrentUserId(out var userId))
            return Unauthorized();

        var result = await expenseService.GetSummaryAsync(listId, userId, ct);
        return Execute(result);
    }
}
