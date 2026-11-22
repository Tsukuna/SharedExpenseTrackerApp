using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using SharedExpenseTrackerApp.Domain.Features.Auth;
using SharedExpenseTrackerApp.Domain.Models.Auth;
using SharedExpenseTrackerApp.WebMvcApp.Helpers;
using System.Security.Claims;

namespace SharedExpenseTrackerApp.WebMvcApp.Controllers;

public class AuthController : Controller
{
    private readonly IAuthService _authService;

    public AuthController(IAuthService authService)
    {
        _authService = authService;
    }

    // ─── GET /Auth/Login ─────────────────────────────────────────────────────
    public IActionResult Login()
    {
        if (HttpContext.Session.IsAuthenticated() || User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Groups");

        return View();
    }

    // ─── POST /Auth/Login ────────────────────────────────────────────────────
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginReqModel request)
    {
        var result = await _authService.LoginAsync(request);

        if (!result.IsSuccess)
        {
            ViewData["Error"] = result.Message;
            ViewData["PhoneNumber"] = request.PhoneNumber;
            return View();
        }

        // Store session
        HttpContext.Session.SetUserId(result.Data!.Id);
        HttpContext.Session.SetFullName(result.Data.FullName);
        HttpContext.Session.SetPhoneNumber(result.Data.PhoneNumber);

        // Sign in with persistent cookie for app restart persistence
        await SignInUserAsync(result.Data);

        return RedirectToAction("Index", "Groups");
    }

    // ─── GET /Auth/Register ──────────────────────────────────────────────────
    public IActionResult Register()
    {
        if (HttpContext.Session.IsAuthenticated() || User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Groups");

        return View();
    }

    // ─── POST /Auth/Register ─────────────────────────────────────────────────
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterReqModel request)
    {
        var result = await _authService.RegisterAsync(request);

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

    // ─── GET /Auth/ForgotPassword ─────────────────────────────────────────────
    public IActionResult ForgotPassword()
    {
        if (HttpContext.Session.IsAuthenticated() || User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Groups");

        return View();
    }

    // ─── POST /Auth/ForgotPassword ────────────────────────────────────────────
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordReqModel request)
    {
        var result = await _authService.ForgotPasswordAsync(request);

        if (!result.IsSuccess)
        {
            ViewData["Error"] = result.Message;
            ViewData["PhoneNumber"] = request.PhoneNumber;
            return View();
        }

        TempData["Success"] = result.Data;
        return RedirectToAction("Login");
    }

    // ─── POST /Auth/Logout ───────────────────────────────────────────────────
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        HttpContext.Session.ClearUser();
        return RedirectToAction("Login");
    }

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
            ExpiresUtc = DateTimeOffset.UtcNow.AddDays(7)
        };

        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal, authProperties);
    }
}

