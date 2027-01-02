using System.Net.Http.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VotingSystem.MVC.Authentication;
using VotingSystem.MVC.Models;
using VotingSystem.MVC.Services;
using PermissionCodes = VotingSystem.Shared.Permissions;

namespace VotingSystem.MVC.Controllers;

[Authorize]
public class EventsController : Controller
{
    private const string EventApiUrl = "api/Event";
    private readonly HttpClient _httpClient;
    private readonly ILogger<EventsController> _logger;

    public EventsController(
        IHttpClientFactory httpClientFactory,
        ILogger<EventsController> logger)
    {
        _httpClient = httpClientFactory.CreateClient("VotingSystemApi");
        _logger = logger;
    }

    [ActionName("Index")]
    [Permission(PermissionCodes.EventView)]
    public async Task<IActionResult> EventIndex(
        int pageNumber = 1,
        int pageSize = 10)
    {
        try
        {
            var url = $"{EventApiUrl}?pageNumber={pageNumber}&pageSize={pageSize}";
            var result = await _httpClient
                .GetFromJsonAsync<ApiResult<PageResult<EventResponseModel>>>(url);

            if (result is null ||
                !result.IsSuccess)
            {
                TempData["ErrorMessage"] = result?.Message ?? "Unable to load events.";
                return View("EventIndex", new PageResult<EventResponseModel>());
            }

            return View("EventIndex", result.Data ?? new PageResult<EventResponseModel>());
        }
        catch (Exception ex) when (IsApiException(ex))
        {
            LogApiError(ex);
            TempData["ErrorMessage"] = "Unable to connect to the Event API. Please try again.";
            return View("EventIndex", new PageResult<EventResponseModel>());
        }
    }

    [Permission(PermissionCodes.EventView)]
    public async Task<IActionResult> Details(long id)
    {
        ApiResult<EventDashboardViewModel>? result;
        try
        {
            result = await _httpClient
                .GetFromJsonAsync<ApiResult<EventDashboardViewModel>>($"{EventApiUrl}/{id}/dashboard");
        }
        catch (Exception ex) when (IsApiException(ex))
        {
            LogApiError(ex);
            return RedirectToIndexWithError("Unable to load the event dashboard.");
        }

        if (result?.IsSuccess != true ||
            result.Data is null)
        {
            return RedirectToIndexWithError(result?.Message ?? "Event not found.");
        }

        return View(result.Data);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Permission(PermissionCodes.UserAssignEvent)]
    public async Task<IActionResult> AssignEventUser(
        AssignUserToEventRequestModel model)
    {
        return await RunDashboardOperation(
            HttpMethod.Post,
            "api/User/assign-user-to-event",
            model,
            model.EventId,
            "people");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Permission(PermissionCodes.EmailSend)]
    public async Task<IActionResult> SendParticipantEmail(
        SendEventAccessEmailRequestModel model)
    {
        return await RunDashboardOperation(
            HttpMethod.Post,
            "api/User/send-event-access-email",
            model,
            model.EventId,
            "people");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Permission(PermissionCodes.UserAssignEvent)]
    public async Task<IActionResult> RemoveEventUser(
        RemoveUserFromEventRequestModel model)
    {
        return await RunDashboardOperation(
            HttpMethod.Post,
            "api/User/remove-user-from-event",
            model,
            model.EventId,
            "people");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Permission(PermissionCodes.UserAssignAdmin)]
    public async Task<IActionResult> AssignEventAdmin(
        AssignAdminToEventRequestModel model)
    {
        return await RunDashboardOperation(
            HttpMethod.Post,
            "api/User/assign-admin-to-event",
            model,
            model.EventId,
            "people");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Permission(PermissionCodes.UserAssignAdmin)]
    public async Task<IActionResult> RemoveEventAdmin(
        RemoveAdminFromEventRequestModel model)
    {
        return await RunDashboardOperation(
            HttpMethod.Post,
            "api/User/remove-admin-from-event",
            model,
            model.EventId,
            "people");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Permission(PermissionCodes.VotingUpdateLimit)]
    public async Task<IActionResult> UpdateVotingAllocation(
        long eventId,
        VotingLimitUpdateRequestModel model)
    {
        return await RunDashboardOperation(
            HttpMethod.Patch,
            "api/Voting/limit",
            model,
            eventId,
            "allocations");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Permission(PermissionCodes.ProjectCreate)]
    public async Task<IActionResult> CreateEventProject(
        long eventId,
        int projectTypeId,
        string name,
        string teamName,
        string? description,
        IFormFile? photoFile)
    {
        using var formData = ProjectMedia.BuildProjectFormContent(
            id: null,
            expectedEventId: null,
            eventId: eventId,
            projectTypeId: projectTypeId,
            name: name,
            teamName: teamName,
            description: description,
            photoFile: photoFile);

        return await RunDashboardOperation(
            HttpMethod.Post,
            "api/Project",
            formData,
            eventId,
            "projects");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Permission(PermissionCodes.ProjectUpdate)]
    public async Task<IActionResult> EditEventProject(
        long eventId,
        long id,
        int projectTypeId,
        string name,
        string teamName,
        string? description,
        IFormFile? photoFile)
    {
        using var formData = ProjectMedia.BuildProjectFormContent(
            id: id,
            expectedEventId: eventId,
            eventId: eventId,
            projectTypeId: projectTypeId,
            name: name,
            teamName: teamName,
            description: description,
            photoFile: photoFile);

        return await RunDashboardOperation(
            HttpMethod.Patch,
            "api/Project",
            formData,
            eventId,
            "projects");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Permission(PermissionCodes.ProjectDelete)]
    public async Task<IActionResult> DeleteEventProject(long eventId, long id)
    {
        return await RunDashboardOperation(
            HttpMethod.Delete,
            $"api/Project/{id}?eventId={eventId}",
            null,
            eventId,
            "projects");
    }

    [Permission(PermissionCodes.EventCreate)]
    public IActionResult Create()
    {
        var start = RoundUpToNextHalfHour(DateTime.Now);
        var model = new EventCreateRequestModel
        {
            StartDate = start,
            EndDate = start.AddDays(1),
            VotingStartAt = start,
            VotingEndAt = start.AddDays(1),
            Status = "Upcoming"
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Permission(PermissionCodes.EventCreate)]
    public async Task<IActionResult> Create(EventCreateRequestModel model)
    {
        model.Status = "Upcoming";
        ModelState.Remove(nameof(model.Status));

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        try
        {
            var response = await _httpClient.PostAsJsonAsync(EventApiUrl, model);
            var result = await response.Content
                .ReadFromJsonAsync<ApiResult<EventResponseModel>>();

            if (result?.IsSuccess != true)
            {
                ModelState.AddModelError(string.Empty, result?.Message ?? "Unable to create the event.");
                return View(model);
            }

            TempData["SuccessMessage"] = result.Message ?? "Event created successfully.";
            return RedirectToAction("Index");
        }
        catch (Exception ex) when (IsApiException(ex))
        {
            LogApiError(ex);
            ModelState.AddModelError(string.Empty, "Unable to connect to the Event API. Please try again.");
            return View(model);
        }
    }

    [Permission(PermissionCodes.EventUpdate)]
    public async Task<IActionResult> Edit(long id)
    {
        var result = await GetEventById(id);
        if (result?.IsSuccess != true ||
            result.Data is null)
        {
            return RedirectToIndexWithError(result?.Message ?? "Event not found.");
        }

        var model = new EventUpdateRequestModel
        {
            Id = result.Data.Id,
            Name = result.Data.Name,
            Code = result.Data.Code,
            Description = result.Data.Description,
            StartDate = result.Data.EventStartAt,
            EndDate = result.Data.EventEndAt,
            VotingStartAt = result.Data.VotingStartAt,
            VotingEndAt = result.Data.VotingEndAt,
            ResultShowStartAt = result.Data.ResultShowStartAt,
            ResultShowEndAt = result.Data.ResultShowEndAt,
            Status = result.Data.Status
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Permission(PermissionCodes.EventUpdate)]
    public async Task<IActionResult> Edit(
        long id,
        EventUpdateRequestModel model)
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
            var response = await _httpClient.PatchAsJsonAsync(EventApiUrl, model);
            var result = await response.Content
                .ReadFromJsonAsync<ApiResult<EventResponseModel>>();

            if (result?.IsSuccess != true)
            {
                ModelState.AddModelError(string.Empty, result?.Message ?? "Unable to update the event.");
                return View(model);
            }

            TempData["SuccessMessage"] = result.Message ?? "Event updated successfully.";
            return RedirectToAction("Index");
        }
        catch (Exception ex) when (IsApiException(ex))
        {
            LogApiError(ex);
            ModelState.AddModelError(string.Empty, "Unable to connect to the Event API. Please try again.");
            return View(model);
        }
    }

    [Permission(PermissionCodes.EventDelete)]
    public async Task<IActionResult> Delete(long id)
    {
        var result = await GetEventById(id);
        if (result?.IsSuccess != true ||
            result.Data is null)
        {
            return RedirectToIndexWithError(result?.Message ?? "Event not found.");
        }

        return View(result.Data);
    }

    [HttpPost]
    [ActionName("Delete")]
    [ValidateAntiForgeryToken]
    [Permission(PermissionCodes.EventDelete)]
    public async Task<IActionResult> DeleteConfirmed(long id)
    {
        try
        {
            var response = await _httpClient.DeleteAsync($"{EventApiUrl}/{id}");
            var result = await response.Content
                .ReadFromJsonAsync<ApiResult<EventResponseModel>>();

            var messageKey = result?.IsSuccess == true
                ? "SuccessMessage"
                : "ErrorMessage";
            TempData[messageKey] = result?.Message ?? "Unable to delete the event.";
        }
        catch (Exception ex) when (IsApiException(ex))
        {
            LogApiError(ex);
            TempData["ErrorMessage"] = "Unable to connect to the Event API. Please try again.";
        }

        return RedirectToAction("Index");
    }

    private async Task<ApiResult<EventResponseModel>?> GetEventById(long id)
    {
        try
        {
            return await _httpClient
                .GetFromJsonAsync<ApiResult<EventResponseModel>>($"{EventApiUrl}/{id}");
        }
        catch (Exception ex) when (IsApiException(ex))
        {
            LogApiError(ex);
            return null;
        }
    }

    private async Task<IActionResult> RunDashboardOperation(
        HttpMethod method,
        string url,
        object? model,
        long eventId,
        string tab)
    {
        try
        {
            using var request = new HttpRequestMessage(method, url);
            if (model is HttpContent httpContent)
            {
                request.Content = httpContent;
            }
            else if (model != null)
            {
                request.Content = JsonContent.Create(model);
            }

            using var response = await _httpClient.SendAsync(request);
            var result = await response.Content
                .ReadFromJsonAsync<ApiResult<System.Text.Json.JsonElement>>();
            var messageKey = result?.IsSuccess == true
                ? "SuccessMessage"
                : "ErrorMessage";
            TempData[messageKey] = result?.Message ??
                "The event operation failed.";
        }
        catch (Exception ex) when (IsApiException(ex))
        {
            LogApiError(ex);
            TempData["ErrorMessage"] =
                "Unable to connect to the API. Please try again.";
        }

        return RedirectToAction(
            nameof(Details),
            new
            {
                id = eventId,
                tab
            });
    }

    private IActionResult RedirectToIndexWithError(string message)
    {
        TempData["ErrorMessage"] = message;
        return RedirectToAction("Index");
    }

    private static bool IsApiException(Exception ex)
    {
        return ex is HttpRequestException or
            TaskCanceledException or
            System.Text.Json.JsonException;
    }

    private void LogApiError(Exception ex)
    {
        _logger.LogError(ex, "An Event API request failed.");
    }

    private static DateTime RoundUpToNextHalfHour(DateTime value)
    {
        var baseHour = new DateTime(
            value.Year,
            value.Month,
            value.Day,
            value.Hour,
            0,
            0,
            value.Kind);
        if (value.Minute == 0 &&
            value.Second == 0 &&
            value.Millisecond == 0)
        {
            return baseHour;
        }

        return value.Minute < 30
            ? baseHour.AddMinutes(30)
            : baseHour.AddHours(1);
    }
}
