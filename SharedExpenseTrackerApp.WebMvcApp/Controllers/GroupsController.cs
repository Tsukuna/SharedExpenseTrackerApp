using Microsoft.AspNetCore.Mvc;
using SharedExpenseTrackerApp.Domain.Features.Group;
using SharedExpenseTrackerApp.Domain.Models.Group;
using SharedExpenseTrackerApp.WebMvcApp.Filters;
using SharedExpenseTrackerApp.WebMvcApp.Helpers;

namespace SharedExpenseTrackerApp.WebMvcApp.Controllers;

[RequireLogin]
public class GroupsController : Controller
{
    private readonly IGroupService groupService;

    public GroupsController(IGroupService groupService)
    {
        this.groupService = groupService;
    }

    private long CurrentUserId => HttpContext.Session.GetUserId()!.Value;

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var result = await groupService.GetUserGroupsAsync(CurrentUserId, ct);

        ViewData["Title"] = "My Groups";
        ViewData["FullName"] = HttpContext.Session.GetFullName();
        ViewData["Groups"] = result.IsSuccess ? result.Data : new List<GroupRespModel>();
        ViewData["Error"] = result.IsError ? result.Message : null;

        return View();
    }

    public IActionResult Create()
    {
        ViewData["Title"] = "Create Group";
        ViewData["FullName"] = HttpContext.Session.GetFullName();
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(string name, CancellationToken ct)
    {
        var result = await groupService.CreateGroupAsync(CurrentUserId, new CreateGroupReqModel { Name = name }, ct);
        if (!result.IsSuccess || result.Data is null)
        {
            ViewData["Error"] = result.Message;
            ViewData["Name"] = name;
            return View();
        }

        return RedirectToAction("Create", "Lists", new { groupId = result.Data.Id, isFirst = true });
    }

    public IActionResult Join()
    {
        ViewData["Title"] = "Join Group";
        ViewData["FullName"] = HttpContext.Session.GetFullName();
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Join(string shareCode, CancellationToken ct)
    {
        var result = await groupService.JoinGroupAsync(CurrentUserId, new JoinGroupReqModel { ShareCode = shareCode }, ct);
        if (!result.IsSuccess)
        {
            ViewData["Error"] = result.Message;
            ViewData["ShareCode"] = shareCode;
            return View();
        }

        return RedirectToAction("Index");
    }

    public async Task<IActionResult> Details(long id, CancellationToken ct)
    {
        var result = await groupService.GetGroupDetailAsync(id, CurrentUserId, ct);
        if (!result.IsSuccess || result.Data is null)
        {
            ViewData["Error"] = result.Message;
            return RedirectToAction("Index");
        }

        var group = result.Data;
        ViewData["Title"] = group.Name;
        ViewData["FullName"] = HttpContext.Session.GetFullName();
        ViewData["CurrentUserId"] = CurrentUserId;
        ViewData["Group"] = group;
        ViewData["GroupId"] = group.Id;
        ViewData["GroupName"] = group.Name;
        ViewData["ShareCode"] = group.ShareCode;
        ViewData["Members"] = group.Members;
        ViewData["IsCreator"] = group.CreatedUserId == CurrentUserId;

        return View();
    }

    [HttpGet]
    public async Task<IActionResult> Members([FromQuery] long groupId, CancellationToken ct)
    {
        if (groupId <= 0)
            return BadRequest(new { message = "Invalid group ID." });

        var result = await groupService.GetGroupMembersAsync(groupId, CurrentUserId, ct);
        if (!result.IsSuccess)
            return BadRequest(new { message = result.Message });

        return Ok(result.Data);
    }
}
