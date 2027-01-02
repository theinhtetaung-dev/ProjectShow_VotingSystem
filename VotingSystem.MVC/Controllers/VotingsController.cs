using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VotingSystem.MVC.Authentication;
using VotingSystem.MVC.Models;
using PermissionCodes = VotingSystem.Shared.Permissions;

namespace VotingSystem.MVC.Controllers;

[Authorize]
public class VotingsController : Controller
{
    private const string VotingApiUrl = "api/Voting";
    private readonly HttpClient _httpClient;
    private readonly ILogger<VotingsController> _logger;

    public VotingsController(
        IHttpClientFactory httpClientFactory,
        ILogger<VotingsController> logger)
    {
        _httpClient = httpClientFactory.CreateClient("VotingSystemApi");
        _logger = logger;
    }

    [Permission(PermissionCodes.VotingView)]
    public async Task<IActionResult> Index(
        int pageNumber = 1,
        int pageSize = 10)
    {
        ViewBag.Projects = new List<ProjectResponseModel>();
        try
        {
            var votingUrl = $"{VotingApiUrl}?pageNumber={pageNumber}&pageSize={pageSize}";
            var votingTask = _httpClient
                .GetFromJsonAsync<ApiResult<PageResult<VotingResponseModel>>>(votingUrl);
            Task<ApiResult<PageResult<ProjectResponseModel>>?>? projectsTask = null;
            if (User.HasPermission(PermissionCodes.ProjectView))
            {
                projectsTask = _httpClient
                    .GetFromJsonAsync<ApiResult<PageResult<ProjectResponseModel>>>("api/Project?pageNumber=1&pageSize=100");
            }

            await votingTask;
            if (projectsTask != null)
            {
                try
                {
                    var projectsResult = await projectsTask;
                    if (projectsResult?.IsSuccess == true &&
                        projectsResult.Data?.Items != null)
                    {
                        ViewBag.Projects = projectsResult.Data.Items;
                    }
                }
                catch (Exception ex) when (IsApiException(ex))
                {
                    LogApiError(ex);
                }
            }

            var result = votingTask.Result;
            if (result?.IsSuccess != true)
            {
                TempData["ErrorMessage"] = result?.Message ?? "Unable to load voting records.";
            }

            return View(result?.Data ?? new PageResult<VotingResponseModel>());
        }
        catch (Exception ex) when (IsApiException(ex))
        {
            LogApiError(ex);
            TempData["ErrorMessage"] = "Unable to connect to the Voting API. Please try again.";
            return View(new PageResult<VotingResponseModel>());
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Permission(PermissionCodes.VotingCast)]
    public async Task<IActionResult> Vote(VoteRequestModel model)
    {
        await SendOperation(
            HttpMethod.Post,
            $"{VotingApiUrl}/vote",
            model,
            "Unable to cast the vote.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Permission(PermissionCodes.VotingUpdateLimit)]
    public async Task<IActionResult> UpdateLimit(
        VotingLimitUpdateRequestModel model)
    {
        await SendOperation(
            HttpMethod.Patch,
            $"{VotingApiUrl}/limit",
            model,
            "Unable to update the voting limit.");
        return RedirectToAction(nameof(Index));
    }

    private async Task SendOperation(
        HttpMethod method,
        string url,
        object model,
        string defaultError)
    {
        try
        {
            using var request = new HttpRequestMessage(method, url)
            {
                Content = JsonContent.Create(model)
            };
            using var response = await _httpClient.SendAsync(request);
            var result = await response.Content
                .ReadFromJsonAsync<ApiResult<JsonElement>>();
            var messageKey = result?.IsSuccess == true
                ? "SuccessMessage"
                : "ErrorMessage";
            TempData[messageKey] = result?.Message ?? defaultError;
        }
        catch (Exception ex) when (IsApiException(ex))
        {
            LogApiError(ex);
            TempData["ErrorMessage"] =
                "Unable to connect to the Voting API. Please try again.";
        }
    }

    private static bool IsApiException(Exception ex)
    {
        return ex is HttpRequestException or
            TaskCanceledException or
            JsonException;
    }

    private void LogApiError(Exception ex)
    {
        _logger.LogError(ex, "A Voting API request failed.");
    }
}
