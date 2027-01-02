using System.Net.Http.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VotingSystem.MVC.Authentication;
using VotingSystem.MVC.Models;
using PermissionCodes = VotingSystem.Shared.Permissions;

namespace VotingSystem.MVC.Controllers;

[Authorize]
public class RolesController : Controller
{
    private const string RoleApiUrl = "api/Role";
    private readonly HttpClient _httpClient;
    private readonly ILogger<RolesController> _logger;

    public RolesController(
        IHttpClientFactory httpClientFactory,
        ILogger<RolesController> logger)
    {
        _httpClient = httpClientFactory.CreateClient("VotingSystemApi");
        _logger = logger;
    }

    [Permission(PermissionCodes.RoleView)]
    public async Task<IActionResult> Index(
        int pageNumber = 1,
        int pageSize = 10)
    {
        try
        {
            var url = $"{RoleApiUrl}?pageNumber={pageNumber}&pageSize={pageSize}";
            var result = await _httpClient
                .GetFromJsonAsync<ApiResult<PageResult<RoleResponseModel>>>(url);
            if (result?.IsSuccess != true)
            {
                TempData["ErrorMessage"] = result?.Message ?? "Unable to load roles.";
                return View(new PageResult<RoleResponseModel>());
            }

            return View(result.Data ?? new PageResult<RoleResponseModel>());
        }
        catch (Exception ex) when (IsApiException(ex))
        {
            LogApiError(ex);
            TempData["ErrorMessage"] = "Unable to connect to the Role API. Please try again.";
            return View(new PageResult<RoleResponseModel>());
        }
    }

    [Permission(PermissionCodes.RoleCreate)]
    public IActionResult Create()
    {
        return View(new RoleCreateRequestModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Permission(PermissionCodes.RoleCreate)]
    public async Task<IActionResult> Create(RoleCreateRequestModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        try
        {
            var response = await _httpClient.PostAsJsonAsync(RoleApiUrl, model);
            var result = await response.Content
                .ReadFromJsonAsync<ApiResult<RoleResponseModel>>();
            if (result?.IsSuccess != true)
            {
                ModelState.AddModelError(string.Empty, result?.Message ?? "Unable to create the role.");
                return View(model);
            }

            TempData["SuccessMessage"] = result.Message ?? "Role created successfully.";
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex) when (IsApiException(ex))
        {
            LogApiError(ex);
            ModelState.AddModelError(string.Empty, "Unable to connect to the Role API. Please try again.");
            return View(model);
        }
    }

    [Permission(PermissionCodes.RoleUpdate)]
    public async Task<IActionResult> Edit(int id)
    {
        var result = await GetById(id);
        if (result?.IsSuccess != true ||
            result.Data is null)
        {
            return RedirectToIndexWithError(result?.Message ?? "Role not found.");
        }

        var model = new RoleUpdateRequestModel
        {
            Id = result.Data.Id,
            Name = result.Data.Name,
            Description = result.Data.Description
        };
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Permission(PermissionCodes.RoleUpdate)]
    public async Task<IActionResult> Edit(int id, RoleUpdateRequestModel model)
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
            var response = await _httpClient.PatchAsJsonAsync(RoleApiUrl, model);
            var result = await response.Content
                .ReadFromJsonAsync<ApiResult<RoleResponseModel>>();
            if (result?.IsSuccess != true)
            {
                ModelState.AddModelError(string.Empty, result?.Message ?? "Unable to update the role.");
                return View(model);
            }

            TempData["SuccessMessage"] = result.Message ?? "Role updated successfully.";
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex) when (IsApiException(ex))
        {
            LogApiError(ex);
            ModelState.AddModelError(string.Empty, "Unable to connect to the Role API. Please try again.");
            return View(model);
        }
    }

    [Permission(PermissionCodes.RoleDelete)]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await GetById(id);
        if (result?.IsSuccess != true ||
            result.Data is null)
        {
            return RedirectToIndexWithError(result?.Message ?? "Role not found.");
        }

        return View(result.Data);
    }

    [HttpPost]
    [ActionName("Delete")]
    [ValidateAntiForgeryToken]
    [Permission(PermissionCodes.RoleDelete)]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        try
        {
            var response = await _httpClient.DeleteAsync($"{RoleApiUrl}/{id}");
            var result = await response.Content
                .ReadFromJsonAsync<ApiResult<RoleResponseModel>>();
            var messageKey = result?.IsSuccess == true
                ? "SuccessMessage"
                : "ErrorMessage";
            TempData[messageKey] = result?.Message ?? "Unable to delete the role.";
        }
        catch (Exception ex) when (IsApiException(ex))
        {
            LogApiError(ex);
            TempData["ErrorMessage"] = "Unable to connect to the Role API. Please try again.";
        }

        return RedirectToAction(nameof(Index));
    }

    private async Task<ApiResult<RoleResponseModel>?> GetById(int id)
    {
        try
        {
            return await _httpClient
                .GetFromJsonAsync<ApiResult<RoleResponseModel>>($"{RoleApiUrl}/{id}");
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
        _logger.LogError(ex, "A Role API request failed.");
    }
}

