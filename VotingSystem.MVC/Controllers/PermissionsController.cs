using System.Net.Http.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VotingSystem.MVC.Authentication;
using VotingSystem.MVC.Models;
using PermissionCodes = VotingSystem.Shared.Permissions;

namespace VotingSystem.MVC.Controllers;

[Authorize]
public class PermissionsController : Controller
{
    private const string PermissionApiUrl = "api/Permission";
    private readonly HttpClient _httpClient;
    private readonly ILogger<PermissionsController> _logger;

    public PermissionsController(
        IHttpClientFactory httpClientFactory,
        ILogger<PermissionsController> logger)
    {
        _httpClient = httpClientFactory.CreateClient("VotingSystemApi");
        _logger = logger;
    }

    [Permission(PermissionCodes.PermissionView)]
    public async Task<IActionResult> Index(int pageNumber = 1, int pageSize = 10)
    {
        try
        {
            var result = await _httpClient
                .GetFromJsonAsync<ApiResult<PageResult<PermissionResponseModel>>>(
                    $"{PermissionApiUrl}?pageNumber={pageNumber}&pageSize={pageSize}");
            if (result?.IsSuccess != true)
            {
                TempData["ErrorMessage"] = result?.Message ?? "Unable to load permissions.";
                return View(new PageResult<PermissionResponseModel>());
            }

            return View(result.Data ?? new PageResult<PermissionResponseModel>());
        }
        catch (Exception ex) when (IsApiException(ex))
        {
            LogApiError(ex);
            TempData["ErrorMessage"] =
                "Unable to connect to the Permission API. Please try again.";
            return View(new PageResult<PermissionResponseModel>());
        }
    }

    [Permission(PermissionCodes.PermissionCreate)]
    public IActionResult Create() => View(new PermissionCreateRequestModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Permission(PermissionCodes.PermissionCreate)]
    public async Task<IActionResult> Create(PermissionCreateRequestModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        try
        {
            var response = await _httpClient.PostAsJsonAsync(PermissionApiUrl, model);
            var result = await response.Content
                .ReadFromJsonAsync<ApiResult<PermissionResponseModel>>();
            if (result?.IsSuccess != true)
            {
                ModelState.AddModelError(
                    string.Empty,
                    result?.Message ?? "Unable to create the permission.");
                return View(model);
            }

            TempData["SuccessMessage"] = result.Message ?? "Permission created successfully.";
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex) when (IsApiException(ex))
        {
            LogApiError(ex);
            ModelState.AddModelError(
                string.Empty,
                "Unable to connect to the Permission API. Please try again.");
            return View(model);
        }
    }

    [Permission(PermissionCodes.PermissionUpdate)]
    public async Task<IActionResult> Edit(int id)
    {
        var result = await GetById(id);
        if (result?.IsSuccess != true || result.Data is null)
        {
            return RedirectToIndexWithError(result?.Message ?? "Permission not found.");
        }

        var model = new PermissionUpdateRequestModel
        {
            Id = result.Data.Id,
            Name = result.Data.Name,
            Description = result.Data.Description
        };
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Permission(PermissionCodes.PermissionUpdate)]
    public async Task<IActionResult> Edit(int id, PermissionUpdateRequestModel model)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        try
        {
            var response = await _httpClient.PatchAsJsonAsync(PermissionApiUrl, model);
            var result = await response.Content
                .ReadFromJsonAsync<ApiResult<PermissionResponseModel>>();
            if (result?.IsSuccess != true)
            {
                ModelState.AddModelError(
                    string.Empty,
                    result?.Message ?? "Unable to update the permission.");
                return View(model);
            }

            TempData["SuccessMessage"] = result.Message ?? "Permission updated successfully.";
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex) when (IsApiException(ex))
        {
            LogApiError(ex);
            ModelState.AddModelError(
                string.Empty,
                "Unable to connect to the Permission API. Please try again.");
            return View(model);
        }
    }

    [Permission(PermissionCodes.PermissionDelete)]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await GetById(id);
        if (result?.IsSuccess != true || result.Data is null)
        {
            return RedirectToIndexWithError(result?.Message ?? "Permission not found.");
        }

        return View(result.Data);
    }

    [HttpPost]
    [ActionName("Delete")]
    [ValidateAntiForgeryToken]
    [Permission(PermissionCodes.PermissionDelete)]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        try
        {
            var response = await _httpClient.DeleteAsync($"{PermissionApiUrl}/{id}");
            var result = await response.Content
                .ReadFromJsonAsync<ApiResult<PermissionResponseModel>>();
            var messageKey = result?.IsSuccess == true ? "SuccessMessage" : "ErrorMessage";
            TempData[messageKey] = result?.Message ?? "Unable to delete the permission.";
        }
        catch (Exception ex) when (IsApiException(ex))
        {
            LogApiError(ex);
            TempData["ErrorMessage"] =
                "Unable to connect to the Permission API. Please try again.";
        }

        return RedirectToAction(nameof(Index));
    }

    private async Task<ApiResult<PermissionResponseModel>?> GetById(int id)
    {
        try
        {
            return await _httpClient
                .GetFromJsonAsync<ApiResult<PermissionResponseModel>>($"{PermissionApiUrl}/{id}");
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

    private static bool IsApiException(Exception ex) =>
        ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException;

    private void LogApiError(Exception ex)
    {
        _logger.LogError(ex, "A Permission API request failed.");
    }
}

