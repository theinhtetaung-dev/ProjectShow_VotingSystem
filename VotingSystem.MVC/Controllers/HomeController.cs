using System.Diagnostics;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VotingSystem.MVC.Models;

namespace VotingSystem.MVC.Controllers;

[Authorize]
public class HomeController : Controller
{
    private readonly ILogger<HomeController> _logger;

    public HomeController(ILogger<HomeController> logger)
    {
        _logger = logger;
    }

    public async Task<IActionResult> Index(
        [FromServices] IHttpClientFactory clients,
        CancellationToken cancellationToken)
    {
        var api = clients.CreateClient("VotingSystemApi");
        var model = new DashboardSummaryViewModel();

        try
        {
            var result = await api
                .GetFromJsonAsync<ApiResult<DashboardSummaryViewModel>>("api/Dashboard", cancellationToken);
            if (result?.IsSuccess == true &&
                result.Data != null)
            {
                model = result.Data;
            }
            else if (result != null &&
                !string.IsNullOrWhiteSpace(result.Message))
            {
                TempData["ErrorMessage"] = result.Message;
            }
        }
        catch (Exception ex) when (
            ex is HttpRequestException or
                System.Text.Json.JsonException or
                TaskCanceledException)
        {
            _logger.LogWarning(ex, "Could not load dashboard summary");
            TempData["ErrorMessage"] = "Unable to connect to the Voting API. Please try again.";
        }

        return View(model);
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(
        Duration = 0,
        Location = ResponseCacheLocation.None,
        NoStore = true)]
    [AllowAnonymous]
    public IActionResult Error()
    {
        var model = new ErrorViewModel
        {
            RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier
        };

        return View(model);
    }
}
