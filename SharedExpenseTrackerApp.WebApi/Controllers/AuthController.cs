using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using SharedExpenseTrackerApp.Domain.Features.Auth;
using SharedExpenseTrackerApp.Domain.Models.Auth;
using SharedExpenseTrackerApp.Domain.Shared;

namespace SharedExpenseTrackerApp.WebApi.Controllers;

[ApiController]
[Route("api/v1/auth")]
public class AuthController : BaseController
{
    private const int JwtExpirationDays = 7;

    private readonly IAuthService authService;
    private readonly IConfiguration configuration;

    public AuthController(IAuthService authService, IConfiguration configuration)
    {
        this.authService = authService;
        this.configuration = configuration;
    }

    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterReqModel request, CancellationToken ct)
    {
        var result = await authService.RegisterAsync(request, ct);
        return Execute(result);
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginReqModel request, CancellationToken ct)
    {
        var result = await authService.LoginAsync(request, ct);
        if (!result.IsSuccess || result.Data is null)
            return Execute(result);

        var user = result.Data;
        var token = GenerateJwtToken(user);

        return Ok(new
        {
            isSuccess = true,
            message = result.Message,
            data = new
            {
                id = user.Id,
                fullName = user.FullName,
                phoneNumber = user.PhoneNumber,
                token
            }
        });
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> GetCurrentUser(CancellationToken ct)
    {
        if (!TryGetCurrentUserId(out var userId))
            return Unauthorized();

        var result = await authService.GetCurrentUserAsync(userId, ct);
        return Execute(result);
    }

    private string GenerateJwtToken(LoginRespModel user)
    {
        var jwtKey = configuration["Jwt:Key"]
            ?? throw new InvalidOperationException("Configuration key 'Jwt:Key' is missing.");

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.FullName),
            new Claim("phone", user.PhoneNumber)
        };

        var token = new JwtSecurityToken(
            issuer: configuration["Jwt:Issuer"],
            audience: configuration["Jwt:Audience"],
            claims: claims,
            expires: DateTime.UtcNow.AddDays(JwtExpirationDays),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
