using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;

namespace SharedExpenseTrackerApp.Domain.Shared;

public class BaseController : ControllerBase
{
    protected bool TryGetCurrentUserId(out long userId)
    {
        var claimValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return long.TryParse(claimValue, out userId);
    }

    public IActionResult Execute<T>(Result<T> result)
    {
        return result.GetEnumType() switch
        {
            EnumResType.Success => Ok(result),
            EnumResType.ValidationError => BadRequest(result),
            EnumResType.SystemError => StatusCode(500, result),
            EnumResType.NotFound => NotFound(result),
            _ => throw new InvalidOperationException($"Unsupported result type: {result.GetEnumType()}.")
        };
    }
}
