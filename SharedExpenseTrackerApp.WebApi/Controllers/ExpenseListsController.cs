using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SharedExpenseTrackerApp.Domain.Features.ExpenseList;
using SharedExpenseTrackerApp.Domain.Models.ExpenseList;
using SharedExpenseTrackerApp.Domain.Shared;

namespace SharedExpenseTrackerApp.WebApi.Controllers;

[ApiController]
[Authorize]
public class ExpenseListsController : BaseController
{
    private readonly IExpenseListService expenseListService;

    public ExpenseListsController(IExpenseListService expenseListService)
    {
        this.expenseListService = expenseListService;
    }

    [HttpGet("groups/{groupId}/lists")]
    public async Task<IActionResult> GetGroupLists(long groupId, CancellationToken ct)
    {
        if (!TryGetCurrentUserId(out var userId))
            return Unauthorized();

        var result = await expenseListService.GetGroupListsAsync(groupId, userId, ct);
        return Execute(result);
    }

    [HttpPost("groups/{groupId}/lists")]
    public async Task<IActionResult> CreateExpenseList(long groupId, [FromBody] CreateExpenseListReqModel request, CancellationToken ct)
    {
        if (!TryGetCurrentUserId(out var userId))
            return Unauthorized();

        var result = await expenseListService.CreateExpenseListAsync(groupId, userId, request, ct);
        return Execute(result);
    }

    [HttpGet("lists/{listId}")]
    public async Task<IActionResult> GetExpenseListById(long listId, CancellationToken ct)
    {
        if (!TryGetCurrentUserId(out var userId))
            return Unauthorized();

        var result = await expenseListService.GetExpenseListByIdAsync(listId, userId, ct);
        return Execute(result);
    }

    [HttpPut("lists/{listId}")]
    public async Task<IActionResult> UpdateExpenseList(long listId, [FromBody] UpdateExpenseListReqModel request, CancellationToken ct)
    {
        if (!TryGetCurrentUserId(out var userId))
            return Unauthorized();

        var result = await expenseListService.UpdateExpenseListAsync(listId, userId, request, ct);
        return Execute(result);
    }

    [HttpDelete("lists/{listId}")]
    public async Task<IActionResult> DeleteExpenseList(long listId, CancellationToken ct)
    {
        if (!TryGetCurrentUserId(out var userId))
            return Unauthorized();

        var result = await expenseListService.DeleteExpenseListAsync(listId, userId, ct);
        return Execute(result);
    }
}
