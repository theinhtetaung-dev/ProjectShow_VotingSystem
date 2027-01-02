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
        model.Email = model.Email?.Trim() ?? string.Empty;
        model.AccessCode = model.AccessCode?.Trim() ?? string.Empty;

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var verifyResult = await VerifyAccessAsync(
            model.EventCode,
            model.Email,
            model.AccessCode,
            cancellationToken);
        if (verifyResult?.IsSuccess != true ||
            verifyResult.Data == null)
        {
            ModelState.AddModelError(
                string.Empty,
                verifyResult?.Message ?? "Unable to verify your voting access.");
            return View(model);
        }

        var session = verifyResult.Data;
        SaveCredentials(session.EventCode, session.ParticipantEmail, model.AccessCode);

        return RedirectToAction(nameof(Profile), new { code = session.EventCode });
    }

    [HttpGet("vote/{code}")]
    public async Task<IActionResult> Event(
        string code,
        CancellationToken cancellationToken)
    {
        var eventResult = await FetchPublicEventAsync(code, cancellationToken);
        if (eventResult?.IsSuccess != true ||
            eventResult.Data == null)
        {
            TempData["ErrorMessage"] = eventResult?.Message ?? "Event not found.";
            return RedirectToAction(nameof(Index), new { code });
        }

        var existingCredentials = LoadCredentials(eventResult.Data.Code);
        ViewBag.HasVerifiedAccess = existingCredentials != null;

        return View(eventResult.Data);
    }

    [HttpGet("vote/{code}/access")]
    public IActionResult Access(string code)
    {
        return RedirectToAction(nameof(Index), new { code });
    }

    [HttpGet("vote/{code}/profile")]
    public async Task<IActionResult> Profile(
        string code,
        CancellationToken cancellationToken = default)
    {
        var (session, _, redirect) = await LoadVerifiedSessionAsync(code, cancellationToken);
        if (redirect != null ||
            session == null)
        {
            return redirect!;
        }

        return View(session);
    }

    [HttpGet("vote/{code}/ballot")]
    public async Task<IActionResult> Ballot(
        string code,
        int? projectTypeId = null,
        int? step = null,
        CancellationToken cancellationToken = default)
    {
        var (session, _, redirect) = await LoadVerifiedSessionAsync(code, cancellationToken);
        if (redirect != null ||
            session == null)
        {
            return redirect!;
        }

        var eligibilityRedirect = EnsureVotingEligible(session);
        if (eligibilityRedirect != null)
        {
            return eligibilityRedirect;
        }

        var activeCategory = ResolveActiveCategory(session.Categories, projectTypeId, step);
        return View(new PublicBallotViewModel
        {
            Session = session,
            ActiveCategory = activeCategory
        });
    }

    [HttpPost("vote/{code}/ballot/submit")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SubmitBallot(
        string code,
        int projectTypeId,
        List<long>? selectedProjectIds,
        CancellationToken cancellationToken = default)
    {
        var (session, credentials, redirect) = await LoadVerifiedSessionAsync(code, cancellationToken);
        if (redirect != null ||
            session == null ||
            credentials == null)
        {
            return redirect!;
        }

        var eligibilityRedirect = EnsureVotingEligible(session);
        if (eligibilityRedirect != null)
        {
            return eligibilityRedirect;
        }

        PublicProjectCategoryModel? category = null;
        foreach (var item in session.Categories)
        {
            if (item.ProjectTypeId == projectTypeId)
            {
                category = item;
                break;
            }
        }

        if (category == null)
        {
            TempData["ErrorMessage"] = "Selected category was not found for this event.";
            return RedirectToAction(nameof(Ballot), new { code = session.EventCode });
        }

        var rawIds = selectedProjectIds ?? [];
        if (rawIds.Count == 0)
        {
            TempData["ErrorMessage"] = $"Please select at least one project in {category.ProjectTypeName}.";
            return RedirectToAction(
                nameof(Ballot),
                new
                {
                    code = session.EventCode,
                    projectTypeId = category.ProjectTypeId
                });
        }

        var uniqueSelectedIds = new HashSet<long>();
        foreach (var id in rawIds)
        {
            if (id <= 0)
            {
                TempData["ErrorMessage"] = "One or more selected projects are invalid.";
                return RedirectToAction(
                    nameof(Ballot),
                    new
                    {
                        code = session.EventCode,
                        projectTypeId = category.ProjectTypeId
                    });
            }

            if (!uniqueSelectedIds.Add(id))
            {
                TempData["ErrorMessage"] = "Duplicate project selection is not allowed.";
                return RedirectToAction(
                    nameof(Ballot),
                    new
                    {
                        code = session.EventCode,
                        projectTypeId = category.ProjectTypeId
                    });
            }
        }

        if (category.RemainingVotes <= 0)
        {
            TempData["ErrorMessage"] = $"You have already used all {category.VoteLimit} vote(s) in {category.ProjectTypeName}.";
            return RedirectToAction(
                nameof(Ballot),
                new
                {
                    code = session.EventCode,
                    projectTypeId = category.ProjectTypeId
                });
        }

        var categoryProjectIds = new HashSet<long>();
        var projectLookup = new Dictionary<long, PublicProjectItemModel>();
        foreach (var project in category.Projects)
        {
            categoryProjectIds.Add(project.Id);
            projectLookup[project.Id] = project;
        }

        foreach (var id in rawIds)
        {
            if (!categoryProjectIds.Contains(id))
            {
                TempData["ErrorMessage"] = $"All selected projects must belong to {category.ProjectTypeName}.";
                return RedirectToAction(
                    nameof(Ballot),
                    new
                    {
                        code = session.EventCode,
                        projectTypeId = category.ProjectTypeId
                    });
            }
        }

        var alreadyVotedSet = new HashSet<long>(category.VotedProjectIds);
        PublicProjectItemModel? duplicateProject = null;
        foreach (var project in category.Projects)
        {
            if (uniqueSelectedIds.Contains(project.Id) &&
                alreadyVotedSet.Contains(project.Id))
            {
                duplicateProject = project;
                break;
            }
        }

        if (duplicateProject != null)
        {
            TempData["ErrorMessage"] = $"You have already voted for '{duplicateProject.Name}'. Duplicate voting is not allowed.";
            return RedirectToAction(
                nameof(Ballot),
                new
                {
                    code = session.EventCode,
                    projectTypeId = category.ProjectTypeId
                });
        }

        if (rawIds.Count > category.RemainingVotes)
        {
            TempData["ErrorMessage"] = $"You can select at most {category.RemainingVotes} project(s) for {category.ProjectTypeName}.";
            return RedirectToAction(
                nameof(Ballot),
                new
                {
                    code = session.EventCode,
                    projectTypeId = category.ProjectTypeId
                });
        }

        var submitResult = await SubmitBallotAsync(
            session.EventCode,
            credentials.Email,
            credentials.AccessCode,
            category.ProjectTypeId,
            rawIds,
            cancellationToken);
        if (submitResult?.IsSuccess != true ||
            submitResult.Data == null)
        {
            TempData["ErrorMessage"] = submitResult?.Message ?? "Unable to submit your ballot.";
            return RedirectToAction(
                nameof(Ballot),
                new
                {
                    code = session.EventCode,
                    projectTypeId = category.ProjectTypeId
                });
        }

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
            return RedirectToAction(nameof(Profile), new { code });
        }

        var receipt = JsonSerializer.Deserialize<PublicBallotSubmitResponseModel>(json);
        if (receipt == null)
        {
            return RedirectToAction(nameof(Profile), new { code });
        }

        return View(receipt);
    }

    [HttpPost("vote/{code}/exit")]
    [ValidateAntiForgeryToken]
    public IActionResult ExitVoting(string code)
    {
        ClearEventSession(code);
        return RedirectToAction(nameof(Index));
    }

    private async Task<(
        PublicVoterSessionResponseModel? Session,
        PublicVoterCredentials? Credentials,
        IActionResult? Redirect)> LoadVerifiedSessionAsync(
            string code,
            CancellationToken cancellationToken)
    {
        var credentials = LoadCredentials(code);
        if (credentials == null)
        {
            return (null, null, RedirectToAction(nameof(Index), new { code }));
        }

        var verifyResult = await VerifyAccessAsync(
            code,
            credentials.Email,
            credentials.AccessCode,
            cancellationToken);
        if (verifyResult?.IsSuccess != true ||
            verifyResult.Data == null)
        {
            ClearEventSession(code);
            TempData["ErrorMessage"] = verifyResult?.Message ?? "Your voting access could not be verified.";
            return (null, null, RedirectToAction(nameof(Index), new { code }));
        }

        return (verifyResult.Data, credentials, null);
    }

    private IActionResult? EnsureVotingEligible(PublicVoterSessionResponseModel session)
    {
        if (!session.IsVotingOpen)
        {
            TempData["ErrorMessage"] = "Voting is not currently open for this event.";
            return RedirectToAction(nameof(Profile), new { code = session.EventCode });
        }

        if (session.IsAccessExpired)
        {
            TempData["ErrorMessage"] = "Your voting access code has expired.";
            return RedirectToAction(nameof(Profile), new { code = session.EventCode });
        }

        if (session.Categories.Count == 0)
        {
            TempData["ErrorMessage"] = "No projects are available for voting in this event yet.";
            return RedirectToAction(nameof(Profile), new { code = session.EventCode });
        }

        return null;
    }

    private async Task<ApiResult<PublicEventShowcaseResponseModel>?> FetchPublicEventAsync(
        string eventCode,
        CancellationToken cancellationToken)
    {
        try
        {
            var encoded = Uri.EscapeDataString(eventCode.Trim());
            return await _httpClient
                .GetFromJsonAsync<ApiResult<PublicEventShowcaseResponseModel>>($"{VotingApiUrl}/event/{encoded}", cancellationToken);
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
        string email,
        string accessCode,
        CancellationToken cancellationToken)
    {
        try
        {
            using var response = await _httpClient.PostAsJsonAsync(
                $"{VotingApiUrl}/verify-access",
                new
                {
                    EventCode = eventCode.Trim(),
                    Email = email.Trim(),
                    AccessCode = accessCode.Trim()
                },
                cancellationToken);
            return await response.Content
                .ReadFromJsonAsync<ApiResult<PublicVoterSessionResponseModel>>(cancellationToken);
        }
        catch (Exception ex) when (IsApiException(ex))
        {
            _logger.LogError(
                ex,
                "Failed to verify access code for event {EventCode} and email {Email}.",
                eventCode,
                email);
            return new ApiResult<PublicVoterSessionResponseModel>
            {
                IsSuccess = false,
                Message = "Unable to connect to the Voting API. Please try again."
            };
        }
    }

    private async Task<ApiResult<PublicBallotSubmitResponseModel>?> SubmitBallotAsync(
        string eventCode,
        string email,
        string accessCode,
        int projectTypeId,
        List<long> projectIds,
        CancellationToken cancellationToken)
    {
        try
        {
            using var response = await _httpClient.PostAsJsonAsync(
                $"{VotingApiUrl}/submit-ballot",
                new
                {
                    EventCode = eventCode,
                    Email = email,
                    AccessCode = accessCode,
                    ProjectTypeId = projectTypeId,
                    ProjectIds = projectIds
                },
                cancellationToken);
            return await response.Content
                .ReadFromJsonAsync<ApiResult<PublicBallotSubmitResponseModel>>(cancellationToken);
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

    private void SaveCredentials(
        string eventCode,
        string email,
        string accessCode)
    {
        var payload = JsonSerializer.Serialize(new PublicVoterCredentials
        {
            Email = email,
            AccessCode = accessCode
        });
        HttpContext.Session.SetString(GetAccessKey(eventCode), payload);
    }

    private PublicVoterCredentials? LoadCredentials(string eventCode)
    {
        if (string.IsNullOrWhiteSpace(eventCode))
        {
            return null;
        }

        var raw = HttpContext.Session.GetString(GetAccessKey(eventCode));
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        try
        {
            var creds = JsonSerializer.Deserialize<PublicVoterCredentials>(raw);
            if (creds == null ||
                string.IsNullOrWhiteSpace(creds.Email) ||
                string.IsNullOrWhiteSpace(creds.AccessCode))
            {
                return null;
            }

            return creds;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private void ClearEventSession(string eventCode)
    {
        HttpContext.Session.Remove(GetAccessKey(eventCode));
    }

    private static PublicProjectCategoryModel ResolveActiveCategory(
        List<PublicProjectCategoryModel> categories,
        int? projectTypeId,
        int? step)
    {
        if (projectTypeId.HasValue)
        {
            foreach (var category in categories)
            {
                if (category.ProjectTypeId == projectTypeId.Value)
                {
                    return category;
                }
            }
        }

        if (step.HasValue)
        {
            var clamped = Math.Clamp(step.Value, 0, categories.Count - 1);
            return categories[clamped];
        }

        foreach (var category in categories)
        {
            if (category.RemainingVotes <= 0)
            {
                continue;
            }

            var hasUnvotedProject = false;
            foreach (var project in category.Projects)
            {
                if (!category.VotedProjectIds.Contains(project.Id))
                {
                    hasUnvotedProject = true;
                    break;
                }
            }

            if (hasUnvotedProject)
            {
                return category;
            }
        }

        foreach (var category in categories)
        {
            if (category.RemainingVotes > 0)
            {
                return category;
            }
        }

        return categories[0];
    }

    private static string GetAccessKey(string eventCode)
    {
        var normalizedCode = eventCode
            .Trim()
            .ToUpperInvariant();
        return AccessSessionPrefix + normalizedCode;
    }

    private static bool IsApiException(Exception ex)
    {
        return ex is HttpRequestException or
            TaskCanceledException or
            JsonException;
    }

    private sealed class PublicVoterCredentials
    {
        public string Email { get; set; } = string.Empty;
        public string AccessCode { get; set; } = string.Empty;
    }
}
