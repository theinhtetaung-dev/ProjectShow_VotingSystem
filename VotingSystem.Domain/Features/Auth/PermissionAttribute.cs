using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using VotingSystem.DataAccess.AppDbContextModels;

namespace VotingSystem.Domain.Features.Auth;

[AttributeUsage(
    AttributeTargets.Class | AttributeTargets.Method,
    AllowMultiple = true)]
public sealed class PermissionAttribute : TypeFilterAttribute
{
    public PermissionAttribute(string permission, bool checkFromDb = false)
        : base(typeof(PermissionFilter))
    {
        Arguments = [permission, checkFromDb];
    }
}

public sealed class PermissionFilter : IAsyncAuthorizationFilter
{
    private readonly string _permission;
    private readonly bool _checkFromDb;
    private readonly AppDbContext _dbContext;

    public PermissionFilter(
        string permission,
        bool checkFromDb,
        AppDbContext dbContext)
    {
        _permission = permission;
        _checkFromDb = checkFromDb;
        _dbContext = dbContext;
    }

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var user = context.HttpContext.User;
        if (user.Identity?.IsAuthenticated != true)
        {
            context.Result = new UnauthorizedResult();
            return;
        }

        bool hasPermission;
        if (_checkFromDb)
        {
            hasPermission = await HasDbPermissionAsync(user, context.HttpContext.RequestAborted);
        }
        else
        {
            hasPermission = HasClaimPermission(user);
        }

        if (!hasPermission)
        {
            context.Result = new ForbidResult();
        }
    }

    private bool HasClaimPermission(ClaimsPrincipal user)
    {
        foreach (var claim in user.Claims)
        {
            var isMatchingType = claim.Type == AuthService.PermissionClaimType;
            var isMatchingValue = string.Equals(
                claim.Value,
                _permission,
                StringComparison.Ordinal);

            if (isMatchingType &&
                isMatchingValue)
            {
                return true;
            }
        }

        return false;
    }

    private async Task<bool> HasDbPermissionAsync(
        ClaimsPrincipal user,
        CancellationToken cancellationToken)
    {
        var userIdValue = user.FindFirstValue(JwtRegisteredClaimNames.Sub) ??
            user.FindFirstValue(ClaimTypes.NameIdentifier);
        var isValidUserId = long.TryParse(userIdValue, out var userId);
        if (!isValidUserId)
        {
            return false;
        }

        var roleId = await _dbContext.TblUsers
            .AsNoTracking()
            .Where(u =>
                u.Id == userId &&
                u.IsActive &&
                !u.DeleteFlag &&
                u.Role.IsActive &&
                !u.Role.DeleteFlag)
            .Select(u => (int?)u.RoleId)
            .FirstOrDefaultAsync(cancellationToken);

        if (!roleId.HasValue)
        {
            return false;
        }

        return await _dbContext.TblRolePermissions
            .AsNoTracking()
            .AnyAsync(
                rp =>
                    rp.RoleId == roleId.Value &&
                    !rp.DeleteFlag &&
                    rp.Permission.IsActive &&
                    !rp.Permission.DeleteFlag &&
                    rp.Permission.Name == _permission,
                cancellationToken);
    }
}
