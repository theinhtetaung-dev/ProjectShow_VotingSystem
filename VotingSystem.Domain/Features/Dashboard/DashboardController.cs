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
    public async Task<ActionResult<Result<DashboardSummaryResponseModel>>> GetSummary(
        CancellationToken cancellationToken)
    {
        var subject = User.FindFirstValue(JwtRegisteredClaimNames.Sub)
            ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!long.TryParse(subject, out var userId))
        {
            return Unauthorized();
        }

        var permissions = User.Claims
            .Where(c => c.Type == AuthService.PermissionClaimType && !string.IsNullOrWhiteSpace(c.Value))
            .Select(c => c.Value)
            .ToHashSet(StringComparer.Ordinal);

        var response = await _dashboardService.GetSummaryAsync(
            userId,
            permissions,
            cancellationToken);
        return response.ToActionResult();
    }
}
