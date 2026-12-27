using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SharedExpenseTrackerApp.Domain.Features.Group;
using SharedExpenseTrackerApp.Domain.Models.Group;
using SharedExpenseTrackerApp.Domain.Shared;

namespace SharedExpenseTrackerApp.WebApi.Controllers;

[ApiController]
[Route("api/v1/groups")]
[Authorize]
public class GroupsController : BaseController
{
    private readonly IGroupService groupService;

    public GroupsController(IGroupService groupService)
    {
        this.groupService = groupService;
    }

    [HttpPost]
    public async Task<IActionResult> CreateGroup([FromBody] CreateGroupReqModel request, CancellationToken ct)
    {
        if (!TryGetCurrentUserId(out var userId))
            return Unauthorized();

        var result = await groupService.CreateGroupAsync(userId, request, ct);
        return Execute(result);
    }

    [HttpGet]
    public async Task<IActionResult> GetUserGroups(CancellationToken ct)
    {
        if (!TryGetCurrentUserId(out var userId))
            return Unauthorized();

        var result = await groupService.GetUserGroupsAsync(userId, ct);
        return Execute(result);
    }

    [HttpGet("{groupId}")]
    public async Task<IActionResult> GetGroupDetail(long groupId, CancellationToken ct)
    {
        if (!TryGetCurrentUserId(out var userId))
            return Unauthorized();

        var result = await groupService.GetGroupDetailAsync(groupId, userId, ct);
        return Execute(result);
    }

    [HttpPost("join")]
    public async Task<IActionResult> JoinGroup([FromBody] JoinGroupReqModel request, CancellationToken ct)
    {
        if (!TryGetCurrentUserId(out var userId))
            return Unauthorized();

        var result = await groupService.JoinGroupAsync(userId, request, ct);
        return Execute(result);
    }

    [HttpGet("{groupId}/members")]
    public async Task<IActionResult> GetGroupMembers(long groupId, CancellationToken ct)
    {
        if (!TryGetCurrentUserId(out var userId))
            return Unauthorized();

        var result = await groupService.GetGroupMembersAsync(groupId, userId, ct);
        return Execute(result);
    }
}
