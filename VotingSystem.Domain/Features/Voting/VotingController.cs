using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using System.IdentityModel.Tokens.Jwt;
using VotingSystem.Domain.Features.Auth;
using VotingSystem.Domain.Features.Voting;
using VotingSystem.Shared;

namespace VotingSystem.WebAPI.Controllers;

[Route("api/[controller]")]
[ApiController]
[Authorize]
public class VotingController : ControllerBase
{
    private readonly IVotingService _votingService;

    public VotingController(IVotingService votingService)
    {
        _votingService = votingService;
    }

    [HttpGet]
    [Permission(Permissions.VotingView)]
    public async Task<ActionResult<Result<PageResult<VotingResponseModel>>>> GetVotings(
        int pageNumber = 1,
        int pageSize = 10)
    {
        var response = await _votingService.GetVotinglist();
        return response.ToPageResult(pageNumber, pageSize).ToActionResult();
    }

    [HttpPost("vote")]
    [Permission(Permissions.VotingCast, checkFromDb: true)]
    public async Task<ActionResult<Result<VoteResponseModel>>> Vote(
        [FromBody] VoteRequestModel request)
    {
        var subject = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (!long.TryParse(subject, out var userId))
        {
            return Unauthorized();
        }

        var response = await _votingService.VoteAsync(request, userId);
        return response.ToActionResult();
    }

    [HttpPatch("limit")]
    [Permission(Permissions.VotingUpdateLimit, checkFromDb: true)]
    public async Task<ActionResult<Result<VotingLimitResponseModel>>> UpdateVotingLimit(
        [FromBody] VotingLimitUpdateRequestModel request)
    {
        var response = await _votingService.UpdateVotingLimitAsync(request);
        return response.ToActionResult();
    }

    [HttpGet("public/event/{eventCode}")]
    [AllowAnonymous]
    public async Task<ActionResult<Result<PublicEventShowcaseResponseModel>>> GetPublicEvent(
        string eventCode,
        CancellationToken cancellationToken)
    {
        var response = await _votingService.GetPublicEventByCodeAsync(
            eventCode,
            cancellationToken);
        return response.ToActionResult();
    }

    [HttpPost("public/verify-access")]
    [AllowAnonymous]
    public async Task<ActionResult<Result<PublicVoterSessionResponseModel>>> VerifyPublicAccess(
        [FromBody] PublicAccessVerifyRequestModel request,
        CancellationToken cancellationToken)
    {
        var response = await _votingService.VerifyPublicAccessAsync(
            request,
            cancellationToken);
        return response.ToActionResult();
    }

    [HttpPost("public/submit-ballot")]
    [AllowAnonymous]
    public async Task<ActionResult<Result<PublicBallotSubmitResponseModel>>> SubmitPublicBallot(
        [FromBody] PublicBallotSubmitRequestModel request,
        CancellationToken cancellationToken)
    {
        var response = await _votingService.SubmitPublicBallotAsync(
            request,
            cancellationToken);
        return response.ToActionResult();
    }
}
