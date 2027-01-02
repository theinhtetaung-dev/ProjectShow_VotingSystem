using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VotingSystem.Domain.Features.Auth;
using VotingSystem.Domain.Features.Dashboard;
using VotingSystem.Shared;

namespace VotingSystem.WebAPI.Controllers;

[Route("api/[controller]")]
[ApiController]
[Authorize]
public class DashboardController : ControllerBase
{
    private readonly IDashboardService _dashboardService;

    public DashboardController(IDashboardService dashboardService)
    {
        _dashboardService = dashboardService;
    }

    [HttpGet]
    public async Task<ActionResult<Result<DashboardSummaryResponseModel>>> GetSummary(CancellationToken cancellationToken)
    {
        var subject = User.FindFirstValue(JwtRegisteredClaimNames.Sub) ??
            User.FindFirstValue(ClaimTypes.NameIdentifier);
        var isValidUserId = long.TryParse(subject, out var userId);
        if (!isValidUserId)
        {
            return Unauthorized();
        }

        var permissions = new HashSet<string>(StringComparer.Ordinal);
        foreach (var claim in User.Claims)
        {
            if (claim.Type == AuthService.PermissionClaimType &&
                !string.IsNullOrWhiteSpace(claim.Value))
            {
                permissions.Add(claim.Value);
            }
        }

        var response = await _dashboardService.GetSummaryAsync(
            userId,
            permissions,
            cancellationToken);
        return response.ToActionResult();
    }
}
