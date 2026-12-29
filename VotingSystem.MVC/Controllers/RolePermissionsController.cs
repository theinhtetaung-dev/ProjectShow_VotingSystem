using System.Net.Http.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VotingSystem.MVC.Authentication;
using VotingSystem.MVC.Models;
using PermissionCodes = VotingSystem.Shared.Permissions;

namespace VotingSystem.MVC.Controllers;

[Authorize]
public class RolePermissionsController : Controller
{
    private const string RolePermissionApiUrl = "api/RolePermission";
    private readonly HttpClient _httpClient;
    private readonly ILogger<RolePermissionsController> _logger;

    public RolePermissionsController(
        IHttpClientFactory httpClientFactory,
        ILogger<RolePermissionsController> logger)
    {
        _httpClient = httpClientFactory.CreateClient("VotingSystemApi");
        _logger = logger;
    }

    [Permission(PermissionCodes.RolePermissionView)]
    public async Task<IActionResult> Index(
        int? roleId = null,
        int pageNumber = 1,
        int pageSize = 10)
    {
        var viewModel = new RolePermissionMatrixViewModel();

        try
        {
            var rolesTask = User.HasPermission(PermissionCodes.RoleView)
                ? _httpClient.GetFromJsonAsync<ApiResult<PageResult<RoleResponseModel>>>(
                    "api/Role?pageNumber=1&pageSize=100")
                : Task.FromResult<ApiResult<PageResult<RoleResponseModel>>?>(null);

            var permissionsTask = User.HasPermission(PermissionCodes.PermissionView)
                ? _httpClient.GetFromJsonAsync<ApiResult<PageResult<PermissionResponseModel>>>(
                    "api/Permission?pageNumber=1&pageSize=200")
                : Task.FromResult<ApiResult<PageResult<PermissionResponseModel>>?>(null);

            var mappingsTask = _httpClient
                .GetFromJsonAsync<ApiResult<PageResult<RolePermissionResponseModel>>>(
                    $"{RolePermissionApiUrl}?pageNumber={pageNumber}&pageSize={pageSize}");

            await Task.WhenAll(rolesTask, permissionsTask, mappingsTask);

            viewModel.Roles = rolesTask.Result?.Data?.Items ?? [];
            viewModel.Permissions = (permissionsTask.Result?.Data?.Items ?? [])
                .OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var mappingsResult = mappingsTask.Result;
            if (mappingsResult?.IsSuccess != true)
            {
                TempData["ErrorMessage"] =
                    mappingsResult?.Message ?? "Unable to load role permissions.";
            }

            viewModel.Mappings = mappingsResult?.Data ?? new PageResult<RolePermissionResponseModel>();

            var selectedRoleId = roleId ?? viewModel.Roles.FirstOrDefault()?.Id ?? 0;
            viewModel.SelectedRoleId = selectedRoleId;

            if (selectedRoleId > 0)
            {
                var roleMappings = await _httpClient
                    .GetFromJsonAsync<ApiResult<List<RolePermissionResponseModel>>>(
                        $"{RolePermissionApiUrl}/role/{selectedRoleId}");
                if (roleMappings?.IsSuccess == true && roleMappings.Data is not null)
                {
                    viewModel.AssignedPermissionIds = roleMappings.Data
                        .Select(x => x.PermissionId)
                        .ToHashSet();
                }
            }
        }
        catch (Exception ex) when (IsApiException(ex))
        {
            LogApiError(ex);
            TempData["ErrorMessage"] =
                "Unable to connect to the Role Permission API. Please try again.";
        }

        return View(viewModel);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Permission(PermissionCodes.RolePermissionAssign)]
    public async Task<IActionResult> Sync(SyncRolePermissionsRequestModel model)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync(
                $"{RolePermissionApiUrl}/sync",
                model);
            var result = await response.Content
                .ReadFromJsonAsync<ApiResult<List<RolePermissionResponseModel>>>();
            var messageKey = response.IsSuccessStatusCode && result?.IsSuccess == true
                ? "SuccessMessage"
                : "ErrorMessage";
            TempData[messageKey] = result?.IsSuccess == true
                ? "Role permissions updated successfully."
                : (result?.Message ?? "Unable to update role permissions.");
        }
        catch (Exception ex) when (IsApiException(ex))
        {
            LogApiError(ex);
            TempData["ErrorMessage"] =
                "Unable to connect to the Role Permission API. Please try again.";
        }

        return RedirectToAction(nameof(Index), new { roleId = model.RoleId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Permission(PermissionCodes.RolePermissionAssign)]
    public async Task<IActionResult> Assign(AssignPermissionToRoleRequestModel model)
    {
        await PostOperation($"{RolePermissionApiUrl}/assign", model, "assign the permission");
        return RedirectToAction(nameof(Index), new { roleId = model.RoleId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Permission(PermissionCodes.RolePermissionRemove)]
    public async Task<IActionResult> Remove(RemovePermissionFromRoleRequestModel model)
    {
        await PostOperation($"{RolePermissionApiUrl}/remove", model, "remove the permission");
        return RedirectToAction(nameof(Index), new { roleId = model.RoleId });
    }

    private async Task PostOperation(string url, object model, string operation)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync(url, model);
            var result = await response.Content
                .ReadFromJsonAsync<ApiResult<RolePermissionResponseModel>>();
            var messageKey = result?.IsSuccess == true ? "SuccessMessage" : "ErrorMessage";
            TempData[messageKey] = result?.Message ?? $"Unable to {operation}.";
        }
        catch (Exception ex) when (IsApiException(ex))
        {
            LogApiError(ex);
            TempData["ErrorMessage"] =
                "Unable to connect to the Role Permission API. Please try again.";
        }
    }

    private static bool IsApiException(Exception ex) =>
        ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException;

    private void LogApiError(Exception ex) =>
        _logger.LogError(ex, "A Role Permission API request failed.");
}
