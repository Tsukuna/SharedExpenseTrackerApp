using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using SharedExpenseTrackerApp.Domain.Features.Auth;
using SharedExpenseTrackerApp.Domain.Models.Auth;
using SharedExpenseTrackerApp.WebMvcApp.Helpers;

namespace SharedExpenseTrackerApp.WebMvcApp.Controllers;

public class AuthController : Controller
{
    private const int AuthCookieExpirationDays = 7;

    private readonly IAuthService authService;

    public AuthController(IAuthService authService)
    {
        this.authService = authService;
    }

    public IActionResult Login()
    {
        if (IsSignedIn())
            return RedirectToAction("Index", "Groups");

        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginReqModel request, CancellationToken ct)
    {
        var result = await authService.LoginAsync(request, ct);
        if (!result.IsSuccess || result.Data is null)
        {
            ViewData["Error"] = result.Message;
            ViewData["PhoneNumber"] = request.PhoneNumber;
            return View();
        }

        HttpContext.Session.SetUserId(result.Data.Id);
        HttpContext.Session.SetFullName(result.Data.FullName);
        HttpContext.Session.SetPhoneNumber(result.Data.PhoneNumber);

        await SignInUserAsync(result.Data);

        return RedirectToAction("Index", "Groups");
    }

    public IActionResult Register()
    {
        if (IsSignedIn())
            return RedirectToAction("Index", "Groups");

        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterReqModel request, CancellationToken ct)
    {
        var result = await authService.RegisterAsync(request, ct);
        if (!result.IsSuccess)
        {
            ViewData["Error"] = result.Message;
            ViewData["FullName"] = request.FullName;
            ViewData["PhoneNumber"] = request.PhoneNumber;
            return View();
        }

        TempData["Success"] = "Registration successful! Please sign in.";
        return RedirectToAction("Login");
    }

    public IActionResult ForgotPassword()
    {
        if (IsSignedIn())
            return RedirectToAction("Index", "Groups");

        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordReqModel request, CancellationToken ct)
    {
        var result = await authService.ForgotPasswordAsync(request, ct);
        if (!result.IsSuccess)
        {
            ViewData["Error"] = result.Message;
            ViewData["PhoneNumber"] = request.PhoneNumber;
            return View();
        }

        TempData["Success"] = result.Data;
        return RedirectToAction("Login");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        HttpContext.Session.ClearUser();
        return RedirectToAction("Login");
    }

    private bool IsSignedIn() =>
        HttpContext.Session.IsAuthenticated() || User.Identity?.IsAuthenticated == true;

    private async Task SignInUserAsync(LoginRespModel user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.FullName),
            new("phone", user.PhoneNumber)
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);
        var authProperties = new AuthenticationProperties
        {
            IsPersistent = true,
            ExpiresUtc = DateTimeOffset.UtcNow.AddDays(AuthCookieExpirationDays)
        };

        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal, authProperties);
    }
}
