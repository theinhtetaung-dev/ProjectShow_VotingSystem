using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VotingSystem.MVC.Models;

namespace VotingSystem.MVC.Controllers;

[AllowAnonymous]
public class PublicVotingController : Controller
{
    private const string VotingApiUrl = "api/Voting/public";
    private const string AccessSessionPrefix = "PublicVoteAccess:";
    private const string DraftSessionPrefix = "PublicVoteDraft:";
    private const string ReceiptTempKey = "PublicBallotReceipt";

    private readonly HttpClient _httpClient;
    private readonly ILogger<PublicVotingController> _logger;

    public PublicVotingController(
        IHttpClientFactory httpClientFactory,
        ILogger<PublicVotingController> logger)
    {
        _httpClient = httpClientFactory.CreateClient("VotingSystemAuthApi");
        _logger = logger;
    }

    [HttpGet]
    public IActionResult Index(string? code = null)
    {
        return View(new PublicEventLookupModel
        {
            EventCode = code?.Trim() ?? string.Empty
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(
        PublicEventLookupModel model,
        CancellationToken cancellationToken)
    {
        model.EventCode = model.EventCode?.Trim() ?? string.Empty;
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var eventResult = await FetchPublicEventAsync(model.EventCode, cancellationToken);
        if (eventResult?.IsSuccess != true || eventResult.Data == null)
        {
            ModelState.AddModelError(
                nameof(model.EventCode),
                eventResult?.Message ?? "Unable to find an active event with that code.");
            return View(model);
        }

        return RedirectToAction(nameof(Event), new { code = eventResult.Data.Code });
    }

    [HttpGet("vote/{code}")]
    public async Task<IActionResult> Event(string code, CancellationToken cancellationToken)
    {
        var eventResult = await FetchPublicEventAsync(code, cancellationToken);
        if (eventResult?.IsSuccess != true || eventResult.Data == null)
        {
            TempData["ErrorMessage"] = eventResult?.Message ?? "Event not found.";
            return RedirectToAction(nameof(Index), new { code });
        }

        ViewBag.HasVerifiedAccess = !string.IsNullOrWhiteSpace(
            HttpContext.Session.GetString(GetAccessKey(eventResult.Data.Code)));

        return View(eventResult.Data);
    }

    [HttpGet("vote/{code}/access")]
    public async Task<IActionResult> Access(string code, CancellationToken cancellationToken)
    {
        var eventResult = await FetchPublicEventAsync(code, cancellationToken);
        if (eventResult?.IsSuccess != true || eventResult.Data == null)
        {
            TempData["ErrorMessage"] = eventResult?.Message ?? "Event not found.";
            return RedirectToAction(nameof(Index));
        }

        if (!eventResult.Data.IsVotingOpen)
        {
            TempData["ErrorMessage"] = "Voting is not currently open for this event.";
            return RedirectToAction(nameof(Event), new { code = eventResult.Data.Code });
        }

        return View(new PublicAccessFormModel
        {
            EventCode = eventResult.Data.Code,
            EventName = eventResult.Data.Name
        });
    }

    [HttpPost("vote/{code}/access")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Access(
        string code,
        PublicAccessFormModel model,
        CancellationToken cancellationToken)
    {
        var eventResult = await FetchPublicEventAsync(code, cancellationToken);
        if (eventResult?.IsSuccess != true || eventResult.Data == null)
        {
            TempData["ErrorMessage"] = eventResult?.Message ?? "Event not found.";
            return RedirectToAction(nameof(Index));
        }

        model.EventCode = eventResult.Data.Code;
        model.EventName = eventResult.Data.Name;
        model.AccessCode = model.AccessCode?.Trim() ?? string.Empty;

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var verifyResult = await VerifyAccessAsync(
            model.EventCode,
            model.AccessCode,
            cancellationToken);
        if (verifyResult?.IsSuccess != true || verifyResult.Data == null)
        {
            ModelState.AddModelError(
                nameof(model.AccessCode),
                verifyResult?.Message ?? "Invalid access code.");
            return View(model);
        }

        HttpContext.Session.SetString(GetAccessKey(model.EventCode), model.AccessCode);
        HttpContext.Session.Remove(GetDraftKey(model.EventCode));

        return RedirectToAction(nameof(Ballot), new { code = model.EventCode, step = 0 });
    }

    [HttpGet("vote/{code}/ballot")]
    public async Task<IActionResult> Ballot(
        string code,
        int step = 0,
        CancellationToken cancellationToken = default)
    {
        var accessCode = HttpContext.Session.GetString(GetAccessKey(code));
        if (string.IsNullOrWhiteSpace(accessCode))
        {
            return RedirectToAction(nameof(Access), new { code });
        }

        var verifyResult = await VerifyAccessAsync(code, accessCode, cancellationToken);
        if (verifyResult?.IsSuccess != true || verifyResult.Data == null)
        {
            ClearEventSession(code);
            TempData["ErrorMessage"] = verifyResult?.Message ?? "Your voting access could not be verified.";
            return RedirectToAction(nameof(Event), new { code });
        }

        var session = verifyResult.Data;
        if (session.Categories.Count == 0)
        {
            TempData["ErrorMessage"] = "No projects are available for voting in this event yet.";
            return RedirectToAction(nameof(Event), new { code = session.EventCode });
        }

        var draft = LoadSanitizedDraft(session);
        SaveDraft(session.EventCode, draft);

        return View(BuildWizardModel(session, step, draft));
    }

    [HttpPost("vote/{code}/ballot/step")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveBallotStep(
        string code,
        int step,
        int projectTypeId,
        List<long>? selectedProjectIds,
        string direction = "next",
        CancellationToken cancellationToken = default)
    {
        var accessCode = HttpContext.Session.GetString(GetAccessKey(code));
        if (string.IsNullOrWhiteSpace(accessCode))
        {
            return RedirectToAction(nameof(Access), new { code });
        }

        var verifyResult = await VerifyAccessAsync(code, accessCode, cancellationToken);
        if (verifyResult?.IsSuccess != true || verifyResult.Data == null)
        {
            ClearEventSession(code);
            TempData["ErrorMessage"] = verifyResult?.Message ?? "Your voting access could not be verified.";
            return RedirectToAction(nameof(Event), new { code });
        }

        var session = verifyResult.Data;
        var draft = LoadSanitizedDraft(session);
        var category = session.Categories.FirstOrDefault(c => c.ProjectTypeId == projectTypeId);

        if (category != null)
        {
            var chosen = (selectedProjectIds ?? [])
                .Where(id => id > 0)
                .Distinct()
                .ToList();

            var validProjectIds = category.Projects
                .Select(p => p.Id)
                .Except(category.VotedProjectIds)
                .ToHashSet();

            if (chosen.Any(id => !validProjectIds.Contains(id)))
            {
                TempData["ErrorMessage"] = "One or more selected projects are not eligible for voting.";
                return RedirectToAction(nameof(Ballot), new { code = session.EventCode, step });
            }

            if (chosen.Count > category.RemainingVotes)
            {
                TempData["ErrorMessage"] =
                    $"You can select at most {category.RemainingVotes} project(s) for {category.ProjectTypeName}.";
                return RedirectToAction(nameof(Ballot), new { code = session.EventCode, step });
            }

            draft[category.ProjectTypeId] = chosen;
            SaveDraft(session.EventCode, draft);
        }

        var nextStep = ResolveTargetStep(step, direction, session.Categories.Count);
        return RedirectToAction(nameof(Ballot), new { code = session.EventCode, step = nextStep });
    }

    [HttpPost("vote/{code}/ballot/submit")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SubmitBallot(
        string code,
        CancellationToken cancellationToken)
    {
        var accessCode = HttpContext.Session.GetString(GetAccessKey(code));
        if (string.IsNullOrWhiteSpace(accessCode))
        {
            return RedirectToAction(nameof(Access), new { code });
        }

        var verifyResult = await VerifyAccessAsync(code, accessCode, cancellationToken);
        if (verifyResult?.IsSuccess != true || verifyResult.Data == null)
        {
            ClearEventSession(code);
            TempData["ErrorMessage"] = verifyResult?.Message ?? "Your voting access could not be verified.";
            return RedirectToAction(nameof(Event), new { code });
        }

        var session = verifyResult.Data;
        var draft = LoadSanitizedDraft(session);
        var projectIds = draft.Values
            .SelectMany(ids => ids)
            .Distinct()
            .ToList();

        if (projectIds.Count == 0)
        {
            TempData["ErrorMessage"] = "Please select at least one project before submitting your ballot.";
            return RedirectToAction(nameof(Ballot), new { code = session.EventCode, step = 0 });
        }

        var submitResult = await SubmitBallotAsync(
            session.EventCode,
            accessCode,
            projectIds,
            cancellationToken);
        if (submitResult?.IsSuccess != true || submitResult.Data == null)
        {
            TempData["ErrorMessage"] = submitResult?.Message ?? "Unable to submit your ballot.";
            return RedirectToAction(nameof(Ballot), new
            {
                code = session.EventCode,
                step = session.Categories.Count
            });
        }

        HttpContext.Session.Remove(GetDraftKey(session.EventCode));
        TempData[ReceiptTempKey] = JsonSerializer.Serialize(submitResult.Data);
        TempData["SuccessMessage"] = submitResult.Message ?? "Votes recorded successfully.";

        return RedirectToAction(nameof(Receipt), new { code = session.EventCode });
    }

    [HttpGet("vote/{code}/receipt")]
    public IActionResult Receipt(string code)
    {
        var json = TempData[ReceiptTempKey] as string;
        if (string.IsNullOrWhiteSpace(json))
        {
            return RedirectToAction(nameof(Event), new { code });
        }

        var receipt = JsonSerializer.Deserialize<PublicBallotSubmitResponseModel>(json);
        if (receipt == null)
        {
            return RedirectToAction(nameof(Event), new { code });
        }

        return View(receipt);
    }

    [HttpPost("vote/{code}/exit")]
    [ValidateAntiForgeryToken]
    public IActionResult ExitVoting(string code)
    {
        ClearEventSession(code);
        return RedirectToAction(nameof(Event), new { code });
    }

    private async Task<ApiResult<PublicEventShowcaseResponseModel>?> FetchPublicEventAsync(
        string eventCode,
        CancellationToken cancellationToken)
    {
        try
        {
            var encoded = Uri.EscapeDataString(eventCode.Trim());
            return await _httpClient.GetFromJsonAsync<ApiResult<PublicEventShowcaseResponseModel>>(
                $"{VotingApiUrl}/event/{encoded}",
                cancellationToken);
        }
        catch (Exception ex) when (IsApiException(ex))
        {
            _logger.LogError(ex, "Failed to fetch public event for code {EventCode}.", eventCode);
            return new ApiResult<PublicEventShowcaseResponseModel>
            {
                IsSuccess = false,
                Message = "Unable to connect to the Voting API. Please try again."
            };
        }
    }

    private async Task<ApiResult<PublicVoterSessionResponseModel>?> VerifyAccessAsync(
        string eventCode,
        string accessCode,
        CancellationToken cancellationToken)
    {
        try
        {
            using var response = await _httpClient.PostAsJsonAsync(
                $"{VotingApiUrl}/verify-access",
                new { EventCode = eventCode.Trim(), AccessCode = accessCode.Trim() },
                cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResult<PublicVoterSessionResponseModel>>(
                cancellationToken);
        }
        catch (Exception ex) when (IsApiException(ex))
        {
            _logger.LogError(ex, "Failed to verify access code for event {EventCode}.", eventCode);
            return new ApiResult<PublicVoterSessionResponseModel>
            {
                IsSuccess = false,
                Message = "Unable to connect to the Voting API. Please try again."
            };
        }
    }

    private async Task<ApiResult<PublicBallotSubmitResponseModel>?> SubmitBallotAsync(
        string eventCode,
        string accessCode,
        List<long> projectIds,
        CancellationToken cancellationToken)
    {
        try
        {
            using var response = await _httpClient.PostAsJsonAsync(
                $"{VotingApiUrl}/submit-ballot",
                new { EventCode = eventCode, AccessCode = accessCode, ProjectIds = projectIds },
                cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResult<PublicBallotSubmitResponseModel>>(
                cancellationToken);
        }
        catch (Exception ex) when (IsApiException(ex))
        {
            _logger.LogError(ex, "Failed to submit public ballot for event {EventCode}.", eventCode);
            return new ApiResult<PublicBallotSubmitResponseModel>
            {
                IsSuccess = false,
                Message = "Unable to connect to the Voting API. Please try again."
            };
        }
    }

    private Dictionary<int, List<long>> LoadSanitizedDraft(PublicVoterSessionResponseModel session)
    {
        var raw = HttpContext.Session.GetString(GetDraftKey(session.EventCode));
        var stored = string.IsNullOrWhiteSpace(raw)
            ? new Dictionary<int, List<long>>()
            : JsonSerializer.Deserialize<Dictionary<int, List<long>>>(raw) ?? new();

        var sanitized = new Dictionary<int, List<long>>();
        foreach (var category in session.Categories)
        {
            if (!stored.TryGetValue(category.ProjectTypeId, out var ids) || ids == null)
            {
                continue;
            }

            var eligibleIds = category.Projects
                .Select(p => p.Id)
                .Except(category.VotedProjectIds)
                .ToHashSet();

            var filtered = ids
                .Where(eligibleIds.Contains)
                .Distinct()
                .Take(category.RemainingVotes)
                .ToList();

            if (filtered.Count > 0)
            {
                sanitized[category.ProjectTypeId] = filtered;
            }
        }

        return sanitized;
    }

    private void SaveDraft(string eventCode, Dictionary<int, List<long>> draft)
    {
        HttpContext.Session.SetString(
            GetDraftKey(eventCode),
            JsonSerializer.Serialize(draft));
    }

    private void ClearEventSession(string eventCode)
    {
        HttpContext.Session.Remove(GetAccessKey(eventCode));
        HttpContext.Session.Remove(GetDraftKey(eventCode));
    }

    private static PublicBallotWizardViewModel BuildWizardModel(
        PublicVoterSessionResponseModel session,
        int step,
        Dictionary<int, List<long>> draft)
    {
        var clampedStep = Math.Clamp(step, 0, session.Categories.Count);
        var currentCategory = clampedStep < session.Categories.Count
            ? session.Categories[clampedStep]
            : null;

        var reviewGroups = session.Categories
            .Select(category =>
            {
                var chosenIds = draft.TryGetValue(category.ProjectTypeId, out var ids)
                    ? ids.ToHashSet()
                    : [];
                return new PublicBallotReviewGroup
                {
                    Category = category,
                    SelectedProjects = category.Projects
                        .Where(p => chosenIds.Contains(p.Id))
                        .ToList()
                };
            })
            .ToList();

        return new PublicBallotWizardViewModel
        {
            Session = session,
            StepIndex = clampedStep,
            CurrentCategory = currentCategory,
            SelectedByType = draft,
            ReviewGroups = reviewGroups,
            TotalSelectedCount = reviewGroups.Sum(g => g.SelectedProjects.Count)
        };
    }

    private static int ResolveTargetStep(int currentStep, string direction, int categoryCount)
    {
        if (direction.StartsWith("jump:", StringComparison.OrdinalIgnoreCase) &&
            int.TryParse(direction.AsSpan(5), out var jumpStep))
        {
            return Math.Clamp(jumpStep, 0, categoryCount);
        }

        if (string.Equals(direction, "prev", StringComparison.OrdinalIgnoreCase))
        {
            return Math.Clamp(currentStep - 1, 0, categoryCount);
        }

        return Math.Clamp(currentStep + 1, 0, categoryCount);
    }

    private static string GetAccessKey(string eventCode) =>
        AccessSessionPrefix + eventCode.Trim().ToUpperInvariant();

    private static string GetDraftKey(string eventCode) =>
        DraftSessionPrefix + eventCode.Trim().ToUpperInvariant();

    private static bool IsApiException(Exception ex) =>
        ex is HttpRequestException or TaskCanceledException or JsonException;
}
