using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VotingSystem.MVC.Authentication;
using VotingSystem.MVC.Models;
using PermissionCodes = VotingSystem.Shared.Permissions;

namespace VotingSystem.MVC.Controllers;

[Authorize]
public class UsersController : Controller
{
    private const string UserApiUrl = "api/User";
    private readonly HttpClient _httpClient;
    private readonly ILogger<UsersController> _logger;

    public UsersController(
        IHttpClientFactory httpClientFactory,
        ILogger<UsersController> logger)
    {
        _httpClient = httpClientFactory.CreateClient("VotingSystemApi");
        _logger = logger;
    }

    [Permission(PermissionCodes.UserView)]
    public async Task<IActionResult> Index(
        int pageNumber = 1,
        int pageSize = 10)
    {
        try
        {
            var url = $"{UserApiUrl}?pageNumber={pageNumber}&pageSize={pageSize}";
            var result = await _httpClient
                .GetFromJsonAsync<ApiResult<PageResult<UserResponseModel>>>(url);
            if (result?.IsSuccess != true)
            {
                TempData["ErrorMessage"] = result?.Message ?? "Unable to load users.";
            }

            return View(result?.Data ?? new PageResult<UserResponseModel>());
        }
        catch (Exception ex) when (IsApiException(ex))
        {
            LogApiError(ex);
            TempData["ErrorMessage"] = "Unable to connect to the User API. Please try again.";
            return View(new PageResult<UserResponseModel>());
        }
    }

    [Permission(PermissionCodes.UserCreate)]
    public async Task<IActionResult> Create()
    {
        await LoadRolesAsync();
        return View(new UserCreateRequestModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Permission(PermissionCodes.UserCreate)]
    public async Task<IActionResult> Create(UserCreateRequestModel model)
    {
        if (!ModelState.IsValid)
        {
            await LoadRolesAsync();
            return View(model);
        }

        return await SaveUser(model, HttpMethod.Post, "create");
    }

    [Permission(PermissionCodes.UserUpdate)]
    public async Task<IActionResult> Edit(long id)
    {
        var result = await GetUserById(id);
        if (result?.IsSuccess != true ||
            result.Data is null)
        {
            return RedirectToIndexWithError(result?.Message ?? "User not found.");
        }

        await LoadRolesAsync();
        var model = new UserUpdateRequestModel
        {
            Id = result.Data.Id,
            Email = result.Data.Email,
            Name = result.Data.Name,
            RoleId = result.Data.RoleId
        };
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Permission(PermissionCodes.UserUpdate)]
    public async Task<IActionResult> Edit(long id, UserUpdateRequestModel model)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        if (!ModelState.IsValid)
        {
            await LoadRolesAsync();
            return View(model);
        }

        return await SaveUser(model, HttpMethod.Patch, "update");
    }

    [Permission(PermissionCodes.UserDelete)]
    public async Task<IActionResult> Delete(long id)
    {
        var result = await GetUserById(id);
        if (result?.IsSuccess != true ||
            result.Data is null)
        {
            return RedirectToIndexWithError(result?.Message ?? "User not found.");
        }

        return View(result.Data);
    }

    [HttpPost]
    [ActionName("Delete")]
    [ValidateAntiForgeryToken]
    [Permission(PermissionCodes.UserDelete)]
    public async Task<IActionResult> DeleteConfirmed(long id)
    {
        try
        {
            var response = await _httpClient.DeleteAsync($"{UserApiUrl}/{id}");
            var result = await response.Content
                .ReadFromJsonAsync<ApiResult<UserResponseModel>>();
            var messageKey = result?.IsSuccess == true
                ? "SuccessMessage"
                : "ErrorMessage";
            TempData[messageKey] = result?.Message ?? "Unable to delete the user.";
        }
        catch (Exception ex) when (IsApiException(ex))
        {
            LogApiError(ex);
            TempData["ErrorMessage"] = "Unable to connect to the User API.";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Permission(PermissionCodes.UserAssignEvent)]
    public async Task<IActionResult> AssignUser(AssignUserToEventRequestModel model)
    {
        return await RunUserOperation("assign-user-to-event", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Permission(PermissionCodes.UserAssignEvent)]
    public async Task<IActionResult> RemoveUser(RemoveUserFromEventRequestModel model)
    {
        return await RunUserOperation("remove-user-from-event", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Permission(PermissionCodes.UserAssignAdmin)]
    public async Task<IActionResult> AssignAdmin(AssignAdminToEventRequestModel model)
    {
        return await RunUserOperation("assign-admin-to-event", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Permission(PermissionCodes.UserAssignAdmin)]
    public async Task<IActionResult> RemoveAdmin(RemoveAdminFromEventRequestModel model)
    {
        return await RunUserOperation("remove-admin-from-event", model);
    }

    private async Task<IActionResult> SaveUser(
        object model,
        HttpMethod method,
        string operation)
    {
        try
        {
            using var request = new HttpRequestMessage(method, UserApiUrl)
            {
                Content = JsonContent.Create(model)
            };
            using var response = await _httpClient.SendAsync(request);
            var result = await response.Content
                .ReadFromJsonAsync<ApiResult<UserResponseModel>>();
            if (result?.IsSuccess == true)
            {
                TempData["SuccessMessage"] = result.Message ?? $"User {operation}d successfully.";
                return RedirectToAction(nameof(Index));
            }

            ModelState.AddModelError(string.Empty, result?.Message ?? $"Unable to {operation} the user.");
        }
        catch (Exception ex) when (IsApiException(ex))
        {
            LogApiError(ex);
            ModelState.AddModelError(string.Empty, "Unable to connect to the User API.");
        }

        await LoadRolesAsync();
        return View(model);
    }

    private async Task LoadRolesAsync()
    {
        try
        {
            var result = await _httpClient
                .GetFromJsonAsync<ApiResult<List<RoleResponseModel>>>($"{UserApiUrl}/roles");
            var hasRoles = result?.IsSuccess == true &&
                result.Data is not null;
            ViewBag.Roles = hasRoles
                ? result!.Data
                : new List<RoleResponseModel>();
        }
        catch (Exception ex) when (IsApiException(ex))
        {
            LogApiError(ex);
            ViewBag.Roles = new List<RoleResponseModel>();
        }
    }

    private async Task<IActionResult> RunUserOperation(
        string route,
        object model)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync($"{UserApiUrl}/{route}", model);
            var result = await response.Content
                .ReadFromJsonAsync<ApiResult<JsonElement>>();
            var messageKey = result?.IsSuccess == true
                ? "SuccessMessage"
                : "ErrorMessage";
            TempData[messageKey] = result?.Message ?? "The user operation failed.";
        }
        catch (Exception ex) when (IsApiException(ex))
        {
            LogApiError(ex);
            TempData["ErrorMessage"] = "Unable to connect to the User API.";
        }

        return RedirectToAction(nameof(Index));
    }

    private async Task<ApiResult<UserResponseModel>?> GetUserById(long id)
    {
        try
        {
            return await _httpClient
                .GetFromJsonAsync<ApiResult<UserResponseModel>>($"{UserApiUrl}/{id}");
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
            JsonException;
    }

    private void LogApiError(Exception ex)
    {
        _logger.LogError(ex, "A User API request failed.");
    }
}
