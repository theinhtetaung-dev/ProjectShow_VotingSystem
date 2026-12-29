using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using VotingSystem.MVC.Models;

namespace VotingSystem.MVC.Authentication;

public static class ClaimsPrincipalExtensions
{
    public static bool HasPermission(this ClaimsPrincipal? user, string permission)
    {
        if (user?.Identity?.IsAuthenticated != true || string.IsNullOrWhiteSpace(permission))
        {
            return false;
        }

        return user.HasClaim(c =>
            c.Type == AuthSession.PermissionClaimType &&
            string.Equals(c.Value, permission, StringComparison.Ordinal));
    }

    public static bool HasAnyPermission(
        this ClaimsPrincipal? user,
        params string[] permissions)
    {
        if (permissions == null || permissions.Length == 0)
        {
            return false;
        }

        foreach (var permission in permissions)
        {
            if (user.HasPermission(permission))
            {
                return true;
            }
        }

        return false;
    }
}

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class PermissionAttribute : TypeFilterAttribute
{
    public PermissionAttribute(string permission)
        : base(typeof(PermissionFilter))
    {
        Arguments = [permission];
    }
}

public sealed class PermissionFilter : IAuthorizationFilter
{
    private readonly string _permission;

    public PermissionFilter(string permission)
    {
        _permission = permission;
    }

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var user = context.HttpContext.User;
        if (user.Identity?.IsAuthenticated != true)
        {
            context.Result = new ChallengeResult();
            return;
        }

        if (!user.HasPermission(_permission))
        {
            context.Result = new ForbidResult();
        }
    }
}

public sealed class PermissionSyncMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<PermissionSyncMiddleware> _logger;

    public PermissionSyncMiddleware(
        RequestDelegate next,
        ILogger<PermissionSyncMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(
        HttpContext context,
        IHttpClientFactory httpClientFactory)
    {
        if (IsAnonymousEndpoint(context) ||
            context.User.Identity?.IsAuthenticated != true)
        {
            await _next(context);
            return;
        }

        if (!SessionAuthenticationFilter.AccessTokenIsValid(context.Session))
        {
            var refreshed = await SessionAuthenticationFilter.TryRefreshTokenAsync(
                context,
                httpClientFactory,
                _logger);
            if (!refreshed)
            {
                await SignOutAndRedirectAsync(context);
                return;
            }
        }

        await SyncLivePermissionsAsync(context, httpClientFactory);
        await _next(context);
    }

    private async Task SyncLivePermissionsAsync(
        HttpContext context,
        IHttpClientFactory httpClientFactory)
    {
        try
        {
            var client = httpClientFactory.CreateClient("VotingSystemApi");
            using var response = await client.GetAsync(
                "api/Auth/me/permissions",
                context.RequestAborted);

            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                var refreshed = await SessionAuthenticationFilter.TryRefreshTokenAsync(
                    context,
                    httpClientFactory,
                    _logger);
                if (!refreshed)
                {
                    await SignOutAsync(context);
                    return;
                }

                using var retryResponse = await client.GetAsync(
                    "api/Auth/me/permissions",
                    context.RequestAborted);
                await ApplyPermissionsResponseAsync(context, retryResponse);
                return;
            }

            await ApplyPermissionsResponseAsync(context, response);
        }
        catch (Exception ex) when (
            ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            _logger.LogWarning(ex, "Live permission sync could not reach the API.");
        }
    }

    private static async Task ApplyPermissionsResponseAsync(
        HttpContext context,
        HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode)
        {
            return;
        }

        var result = await response.Content
            .ReadFromJsonAsync<ApiResult<List<string>>>(context.RequestAborted);
        if (result?.IsSuccess != true || result.Data is null)
        {
            return;
        }

        var livePermissions = result.Data
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToList();

        var existingPermissions = context.User.Claims
            .Where(c => c.Type == AuthSession.PermissionClaimType)
            .Select(c => c.Value)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToList();

        if (livePermissions.SequenceEqual(existingPermissions, StringComparer.Ordinal))
        {
            return;
        }

        if (context.User.Identity is not ClaimsIdentity currentIdentity)
        {
            return;
        }

        var updatedIdentity = new ClaimsIdentity(
            currentIdentity.Claims.Where(c => c.Type != AuthSession.PermissionClaimType),
            currentIdentity.AuthenticationType ?? CookieAuthenticationDefaults.AuthenticationScheme);
        foreach (var permission in livePermissions)
        {
            updatedIdentity.AddClaim(new Claim(AuthSession.PermissionClaimType, permission));
        }

        var updatedPrincipal = new ClaimsPrincipal(updatedIdentity);
        context.User = updatedPrincipal;

        await context.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            updatedPrincipal);
    }

    private static bool IsAnonymousEndpoint(HttpContext context)
    {
        return context.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() != null;
    }

    private static async Task SignOutAndRedirectAsync(HttpContext context)
    {
        await SignOutAsync(context);
        context.Response.Redirect(
            $"/Account?returnUrl={Uri.EscapeDataString(context.Request.Path)}");
    }

    private static async Task SignOutAsync(HttpContext context)
    {
        context.Session.Clear();
        await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    }
}
