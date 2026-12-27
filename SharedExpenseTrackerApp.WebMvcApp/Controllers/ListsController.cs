using Microsoft.AspNetCore.Mvc;
using SharedExpenseTrackerApp.Domain.Features.ExpenseList;
using SharedExpenseTrackerApp.Domain.Models.ExpenseList;
using SharedExpenseTrackerApp.Domain.Shared;
using SharedExpenseTrackerApp.WebMvcApp.Filters;
using SharedExpenseTrackerApp.WebMvcApp.Helpers;

namespace SharedExpenseTrackerApp.WebMvcApp.Controllers;

[RequireLogin]
public class ListsController : Controller
{
    private readonly IExpenseListService listService;

    public ListsController(IExpenseListService listService)
    {
        this.listService = listService;
    }

    private long CurrentUserId => HttpContext.Session.GetUserId()!.Value;

    public IActionResult Create(long id = 0, long groupId = 0, bool isFirst = false)
    {
        var targetGroupId = id != 0 ? id : groupId;
        ViewData["Title"] = isFirst ? "Create Your First List" : "Create New List";
        ViewData["FullName"] = HttpContext.Session.GetFullName();
        ViewData["GroupId"] = targetGroupId;
        ViewData["IsFirst"] = isFirst;
        return View();
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateListRequest req, CancellationToken ct)
    {
        if (req is null || string.IsNullOrWhiteSpace(req.Name))
            return BadRequest(new { message = "List name is required." });

        var result = await listService.CreateExpenseListAsync(
            req.GroupId,
            CurrentUserId,
            new CreateExpenseListReqModel { Name = req.Name },
            ct);

        if (!result.IsSuccess || result.Data is null)
            return BadRequest(new { message = result.Message });

        return Ok(new
        {
            message = result.Message,
            listId = result.Data.Id,
            groupId = result.Data.GroupId,
            isDefault = result.Data.IsDefault
        });
    }

    public async Task<IActionResult> Details(long id, CancellationToken ct)
    {
        var result = await listService.GetExpenseListByIdAsync(id, CurrentUserId, ct);
        if (!result.IsSuccess || result.Data is null)
        {
            TempData["Error"] = result.Message;
            return RedirectToAction("Index", "Groups");
        }

        var list = result.Data;
        var remainingCount = list.Expenses
            .SelectMany(e => e.ShareRecords)
            .Count(r => ShareRecordStatus.IsRemaining(r.Status));

        ViewData["Title"] = list.Name;
        ViewData["FullName"] = HttpContext.Session.GetFullName();
        ViewData["CurrentUserId"] = CurrentUserId;
        ViewData["ListId"] = list.Id;
        ViewData["ListName"] = list.Name;
        ViewData["GroupId"] = list.GroupId;
        ViewData["IsDefault"] = list.IsDefault;
        ViewData["CreatedUserId"] = list.CreatedUserId;
        ViewData["IsCreator"] = list.CreatedUserId == CurrentUserId;
        ViewData["Expenses"] = list.Expenses;
        ViewData["UnpaidCount"] = remainingCount;

        return View();
    }

    public async Task<IActionResult> Edit(long id, CancellationToken ct)
    {
        var result = await listService.GetExpenseListByIdAsync(id, CurrentUserId, ct);
        if (!result.IsSuccess || result.Data is null)
            return RedirectToAction("Index", "Groups");

        var list = result.Data;
        if (list.CreatedUserId != CurrentUserId)
        {
            TempData["Error"] = "Only the creator of this list can edit it.";
            return RedirectToAction("Details", new { id });
        }

        ViewData["Title"] = "Edit List";
        ViewData["FullName"] = HttpContext.Session.GetFullName();
        ViewData["ListId"] = list.Id;
        ViewData["ListName"] = list.Name;
        ViewData["GroupId"] = list.GroupId;
        ViewData["IsDefault"] = list.IsDefault;
        ViewData["CreatedUserId"] = list.CreatedUserId;
        ViewData["IsCreator"] = true;
        return View();
    }

    [HttpPost]
    public async Task<IActionResult> Edit([FromBody] EditListRequest req, CancellationToken ct)
    {
        if (req is null || string.IsNullOrWhiteSpace(req.Name))
            return BadRequest(new { message = "List name is required." });

        var result = await listService.UpdateExpenseListAsync(
            req.ListId,
            CurrentUserId,
            new UpdateExpenseListReqModel { Name = req.Name },
            ct);

        if (!result.IsSuccess)
            return BadRequest(new { message = result.Message });

        return Ok(new { message = "List updated.", listId = req.ListId });
    }

    [HttpPost]
    public async Task<IActionResult> Delete([FromBody] DeleteListRequest req, CancellationToken ct)
    {
        if (req is null)
            return BadRequest(new { message = "Invalid request." });

        var result = await listService.DeleteExpenseListAsync(req.ListId, CurrentUserId, ct);
        if (!result.IsSuccess)
            return BadRequest(new { message = result.Message });

        return Ok(new { message = "List deleted.", groupId = req.GroupId });
    }

    [HttpGet]
    public async Task<IActionResult> GroupLists([FromQuery] long groupId, CancellationToken ct)
    {
        if (groupId <= 0)
            return BadRequest(new { message = "Invalid group ID." });

        var result = await listService.GetGroupListsAsync(groupId, CurrentUserId, ct);
        if (!result.IsSuccess)
            return BadRequest(new { message = result.Message });

        return Ok(result.Data);
    }
}

public record CreateListRequest(long GroupId, string Name);
public record EditListRequest(long ListId, string Name);
public record DeleteListRequest(long ListId, long GroupId);
