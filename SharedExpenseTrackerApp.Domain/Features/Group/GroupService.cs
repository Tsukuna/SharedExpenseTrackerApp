using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using SharedExpenseTrackerApp.Database.AppDbContextModels;
using SharedExpenseTrackerApp.Database.DataStore;
using SharedExpenseTrackerApp.Domain.Models.Group;
using SharedExpenseTrackerApp.Domain.Shared;

namespace SharedExpenseTrackerApp.Domain.Features.Group;

public class GroupService : IGroupService
{
    private const int ShareCodeLength = 8;
    private const string ShareCodeCharacters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";

    private readonly IAppDataStore dataStore;
    private readonly ILogger<GroupService> logger;

    public GroupService(IAppDataStore dataStore, ILogger<GroupService> logger)
    {
        this.dataStore = dataStore;
        this.logger = logger;
    }

    public async Task<Result<GroupRespModel>> CreateGroupAsync(long userId, CreateGroupReqModel request, CancellationToken ct = default)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.Name))
            return Result<GroupRespModel>.ValidationError("Group name is required.");

        try
        {
            var group = await dataStore.AddGroupAsync(new TblGroup
            {
                Name = request.Name,
                ShareCode = GenerateShareCode(),
                CreatedUserId = userId,
                CreatedAt = DateTime.UtcNow
            }, ct);

            await dataStore.AddGroupMemberAsync(new TblGroupMember
            {
                GroupId = group.Id,
                UserId = userId,
                JoinedAt = DateTime.UtcNow
            }, ct);

            return Result<GroupRespModel>.Success(MapToRespModel(group), "Group created successfully.");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "CreateGroupAsync failed unexpectedly for UserId {UserId}.", userId);
            return Result<GroupRespModel>.SystemError("An unexpected error occurred while creating the group.");
        }
    }

    public async Task<Result<List<GroupRespModel>>> GetUserGroupsAsync(long userId, CancellationToken ct = default)
    {
        try
        {
            var groups = await dataStore.GetUserGroupsAsync(userId, ct);
            return Result<List<GroupRespModel>>.Success(groups.Select(MapToRespModel).ToList());
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "GetUserGroupsAsync failed unexpectedly for UserId {UserId}.", userId);
            return Result<List<GroupRespModel>>.SystemError("An unexpected error occurred while loading groups.");
        }
    }

    public async Task<Result<GroupDetailRespModel>> GetGroupDetailAsync(long groupId, long userId, CancellationToken ct = default)
    {
        try
        {
            if (!await dataStore.IsGroupMemberAsync(groupId, userId, ct))
                return Result<GroupDetailRespModel>.ValidationError("You are not a member of this group.");

            var group = await dataStore.GetGroupByIdAsync(groupId, includeMembersWithUsers: true, ct);
            if (group is null)
                return Result<GroupDetailRespModel>.NotFound("Group not found.");

            var detail = new GroupDetailRespModel
            {
                Id = group.Id,
                Name = group.Name,
                ShareCode = group.ShareCode,
                CreatedUserId = group.CreatedUserId,
                CreatedAt = group.CreatedAt,
                Members = group.TblGroupMembers.Select(MapToMemberRespModel).ToList()
            };

            return Result<GroupDetailRespModel>.Success(detail);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "GetGroupDetailAsync failed unexpectedly for GroupId {GroupId}, UserId {UserId}.", groupId, userId);
            return Result<GroupDetailRespModel>.SystemError("An unexpected error occurred while loading group details.");
        }
    }

    public async Task<Result<string>> JoinGroupAsync(long userId, JoinGroupReqModel request, CancellationToken ct = default)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.ShareCode))
            return Result<string>.ValidationError("Share code is required.");

        try
        {
            var group = await dataStore.GetGroupByShareCodeAsync(request.ShareCode, ct);
            if (group is null)
                return Result<string>.ValidationError("Invalid share code.");

            if (await dataStore.IsGroupMemberAsync(group.Id, userId, ct))
                return Result<string>.ValidationError("You are already a member of this group.");

            await dataStore.AddGroupMemberAsync(new TblGroupMember
            {
                GroupId = group.Id,
                UserId = userId,
                JoinedAt = DateTime.UtcNow
            }, ct);

            return Result<string>.Success("Joined group successfully.");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "JoinGroupAsync failed unexpectedly for UserId {UserId}.", userId);
            return Result<string>.SystemError("An unexpected error occurred while joining the group.");
        }
    }

    public async Task<Result<List<GroupMemberRespModel>>> GetGroupMembersAsync(long groupId, long userId, CancellationToken ct = default)
    {
        try
        {
            if (!await dataStore.IsGroupMemberAsync(groupId, userId, ct))
                return Result<List<GroupMemberRespModel>>.ValidationError("You are not a member of this group.");

            var members = await dataStore.GetGroupMembersWithUsersAsync(groupId, ct);
            return Result<List<GroupMemberRespModel>>.Success(members.Select(MapToMemberRespModel).ToList());
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "GetGroupMembersAsync failed unexpectedly for GroupId {GroupId}, UserId {UserId}.", groupId, userId);
            return Result<List<GroupMemberRespModel>>.SystemError("An unexpected error occurred while loading group members.");
        }
    }

    private static GroupRespModel MapToRespModel(TblGroup group) => new()
    {
        Id = group.Id,
        Name = group.Name,
        ShareCode = group.ShareCode,
        CreatedUserId = group.CreatedUserId,
        CreatedAt = group.CreatedAt
    };

    private static GroupMemberRespModel MapToMemberRespModel(TblGroupMember member) => new()
    {
        Id = member.Id,
        UserId = member.UserId,
        FullName = member.User.FullName,
        PhoneNumber = member.User.PhoneNumber,
        JoinedAt = member.JoinedAt
    };

    private static string GenerateShareCode() =>
        RandomNumberGenerator.GetString(ShareCodeCharacters, ShareCodeLength);
}
