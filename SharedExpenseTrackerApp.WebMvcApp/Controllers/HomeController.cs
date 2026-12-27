using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using SharedExpenseTrackerApp.WebMvcApp.Helpers;
using SharedExpenseTrackerApp.WebMvcApp.Models;

namespace SharedExpenseTrackerApp.WebMvcApp.Controllers;

public class HomeController : Controller
{
    public IActionResult Index()
    {
        ViewData["FullName"] = HttpContext.Session.GetFullName();
        return View();
    }

    public IActionResult Privacy()
    {
        ViewData["FullName"] = HttpContext.Session.GetFullName();
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() =>
        View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
}
