using System.Net.Http.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VotingSystem.MVC.Authentication;
using VotingSystem.MVC.Models;
using VotingSystem.MVC.Services;
using PermissionCodes = VotingSystem.Shared.Permissions;

namespace VotingSystem.MVC.Controllers;

[Authorize]
public class ProjectsController : Controller
{
    private const string ProjectApiUrl = "api/Project";
    private readonly HttpClient _httpClient;
    private readonly ILogger<ProjectsController> _logger;

    public ProjectsController(
        IHttpClientFactory httpClientFactory,
        ILogger<ProjectsController> logger)
    {
        _httpClient = httpClientFactory.CreateClient("VotingSystemApi");
        _logger = logger;
    }

    [Permission(PermissionCodes.ProjectView)]
    public async Task<IActionResult> Index(
        int pageNumber = 1,
        int pageSize = 10,
        string? status = null)
    {
        try
        {
            var query = $"{ProjectApiUrl}?pageNumber={pageNumber}&pageSize={pageSize}";
            if (!string.IsNullOrWhiteSpace(status))
            {
                query += $"&status={Uri.EscapeDataString(status)}";
            }

            var statusesTask = _httpClient.GetFromJsonAsync<List<string>>($"{ProjectApiUrl}/statuses");
            var resultTask = _httpClient.GetFromJsonAsync<ApiResult<PageResult<ProjectResponseModel>>>(query);
            await Task.WhenAll(statusesTask, resultTask);

            ViewBag.Statuses = statusesTask.Result ?? [];
            ViewBag.SelectedStatus = status;

            var result = resultTask.Result;
            if (result?.IsSuccess != true)
            {
                TempData["ErrorMessage"] = result?.Message ?? "Unable to load projects.";
                return View(new PageResult<ProjectResponseModel>());
            }

            return View(result.Data ?? new PageResult<ProjectResponseModel>());
        }
        catch (Exception ex) when (IsApiException(ex))
        {
            LogApiError(ex);
            ViewBag.Statuses = new List<string>();
            ViewBag.SelectedStatus = status;
            TempData["ErrorMessage"] = "Unable to connect to the Project API. Please try again.";
            return View(new PageResult<ProjectResponseModel>());
        }
    }

    [Permission(PermissionCodes.ProjectCreate)]
    public async Task<IActionResult> Create()
    {
        await PopulateFormOptionsAsync();
        return View(new ProjectCreateRequestModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Permission(PermissionCodes.ProjectCreate)]
    public async Task<IActionResult> Create(
        ProjectCreateRequestModel model,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            await PopulateFormOptionsAsync();
            return View(model);
        }

        try
        {
            using var formData = ProjectMedia.BuildProjectFormContent(
                id: null,
                expectedEventId: null,
                eventId: model.EventId,
                projectTypeId: model.ProjectTypeId,
                name: model.Name,
                teamName: model.TeamName,
                description: model.Description,
                photoFile: model.PhotoFile);
            using var response = await _httpClient.PostAsync(ProjectApiUrl, formData, cancellationToken);
            var result = await response.Content
                .ReadFromJsonAsync<ApiResult<ProjectResponseModel>>(cancellationToken);
            if (result?.IsSuccess != true)
            {
                ModelState.AddModelError(string.Empty, result?.Message ?? "Unable to create the project.");
                await PopulateFormOptionsAsync();
                return View(model);
            }

            TempData["SuccessMessage"] = result.Message ?? "Project created successfully.";
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex) when (IsApiException(ex))
        {
            LogApiError(ex);
            ModelState.AddModelError(string.Empty, "Unable to connect to the Project API. Please try again.");
            await PopulateFormOptionsAsync();
            return View(model);
        }
    }

    [Permission(PermissionCodes.ProjectUpdate)]
    public async Task<IActionResult> Edit(long id)
    {
        var result = await GetById(id);
        if (result?.IsSuccess != true ||
            result.Data is null)
        {
            return RedirectToIndexWithError(result?.Message ?? "Project not found.");
        }

        await PopulateFormOptionsAsync();
        var model = new ProjectUpdateRequestModel
        {
            Id = result.Data.Id,
            EventId = result.Data.EventId,
            ProjectTypeId = result.Data.ProjectTypeId,
            Name = result.Data.Name,
            TeamName = result.Data.TeamName ?? string.Empty,
            Description = result.Data.Description,
            ExistingPhotoUrl = result.Data.PhotoUrl
        };
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Permission(PermissionCodes.ProjectUpdate)]
    public async Task<IActionResult> Edit(
        long id,
        ProjectUpdateRequestModel model,
        CancellationToken cancellationToken)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        var hasUploadedPhoto = model.PhotoFile != null &&
            model.PhotoFile.Length > 0;
        if (string.IsNullOrWhiteSpace(model.ExistingPhotoUrl) &&
            !hasUploadedPhoto)
        {
            ModelState.AddModelError(nameof(model.PhotoFile), "Please upload a project photo.");
        }

        if (!ModelState.IsValid)
        {
            await PopulateFormOptionsAsync();
            return View(model);
        }

        try
        {
            using var formData = ProjectMedia.BuildProjectFormContent(
                id: model.Id,
                expectedEventId: model.ExpectedEventId,
                eventId: model.EventId,
                projectTypeId: model.ProjectTypeId,
                name: model.Name,
                teamName: model.TeamName,
                description: model.Description,
                photoFile: model.PhotoFile);
            using var request = new HttpRequestMessage(HttpMethod.Patch, ProjectApiUrl)
            {
                Content = formData
            };
            using var response = await _httpClient.SendAsync(request, cancellationToken);
            var result = await response.Content
                .ReadFromJsonAsync<ApiResult<ProjectResponseModel>>(cancellationToken);
            if (result?.IsSuccess != true)
            {
                ModelState.AddModelError(string.Empty, result?.Message ?? "Unable to update the project.");
                await PopulateFormOptionsAsync();
                return View(model);
            }

            TempData["SuccessMessage"] = result.Message ?? "Project updated successfully.";
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex) when (IsApiException(ex))
        {
            LogApiError(ex);
            ModelState.AddModelError(string.Empty, "Unable to connect to the Project API. Please try again.");
            await PopulateFormOptionsAsync();
            return View(model);
        }
    }

    [Permission(PermissionCodes.ProjectDelete)]
    public async Task<IActionResult> Delete(long id)
    {
        var result = await GetById(id);
        if (result?.IsSuccess != true ||
            result.Data is null)
        {
            return RedirectToIndexWithError(result?.Message ?? "Project not found.");
        }

        return View(result.Data);
    }

    [HttpPost]
    [ActionName("Delete")]
    [ValidateAntiForgeryToken]
    [Permission(PermissionCodes.ProjectDelete)]
    public async Task<IActionResult> DeleteConfirmed(long id)
    {
        try
        {
            var response = await _httpClient.DeleteAsync($"{ProjectApiUrl}/{id}");
            var result = await response.Content
                .ReadFromJsonAsync<ApiResult<ProjectResponseModel>>();
            var messageKey = result?.IsSuccess == true
                ? "SuccessMessage"
                : "ErrorMessage";
            TempData[messageKey] = result?.Message ?? "Unable to delete the project.";
        }
        catch (Exception ex) when (IsApiException(ex))
        {
            LogApiError(ex);
            TempData["ErrorMessage"] = "Unable to connect to the Project API. Please try again.";
        }

        return RedirectToAction(nameof(Index));
    }

    private async Task PopulateFormOptionsAsync()
    {
        ViewBag.Events = new List<EventResponseModel>();
        ViewBag.ProjectTypes = new List<ProjectTypeResponseModel>();

        try
        {
            if (User.HasPermission(PermissionCodes.EventView))
            {
                var eventsResult = await _httpClient
                    .GetFromJsonAsync<ApiResult<PageResult<EventResponseModel>>>("api/Event?pageNumber=1&pageSize=100");
                var hasEvents = eventsResult?.IsSuccess == true &&
                    eventsResult.Data?.Items != null;
                ViewBag.Events = hasEvents
                    ? eventsResult!.Data!.Items
                    : new List<EventResponseModel>();
            }
        }
        catch (Exception ex) when (IsApiException(ex))
        {
            LogApiError(ex);
        }

        try
        {
            if (User.HasPermission(PermissionCodes.ProjectTypeView))
            {
                var typesResult = await _httpClient
                    .GetFromJsonAsync<ApiResult<PageResult<ProjectTypeResponseModel>>>("api/ProjectType?pageNumber=1&pageSize=100");
                var hasTypes = typesResult?.IsSuccess == true &&
                    typesResult.Data?.Items != null;
                ViewBag.ProjectTypes = hasTypes
                    ? typesResult!.Data!.Items
                    : new List<ProjectTypeResponseModel>();
            }
        }
        catch (Exception ex) when (IsApiException(ex))
        {
            LogApiError(ex);
        }
    }

    private async Task<ApiResult<ProjectResponseModel>?> GetById(long id)
    {
        try
        {
            return await _httpClient
                .GetFromJsonAsync<ApiResult<ProjectResponseModel>>($"{ProjectApiUrl}/{id}");
        }
        catch (Exception ex) when (IsApiException(ex))
        {
            LogApiError(ex);
            return null;
        }
    }

    private IActionResult RedirectToIndexWithError(string message)
    {
        TempData["ErrorMessage"] = message;
        return RedirectToAction(nameof(Index));
    }

    private static bool IsApiException(Exception ex)
    {
        return ex is HttpRequestException or
            TaskCanceledException or
            System.Text.Json.JsonException;
    }

    private void LogApiError(Exception ex)
    {
        _logger.LogError(ex, "A Project API request failed.");
    }
}

