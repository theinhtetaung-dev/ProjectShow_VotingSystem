using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using VotingSystem.Domain.Features.Auth;
using VotingSystem.Domain.Features.Permission;
using VotingSystem.Shared;

namespace VotingSystem.WebAPI.Controllers;

[Route("api/[controller]")]
[ApiController]
[Authorize]
public class PermissionController : ControllerBase
{
    private readonly IPermissionService _permissionService;

    public PermissionController(IPermissionService permissionService)
    {
        _permissionService = permissionService;
    }

    [HttpGet]
    [Permission(Permissions.PermissionView)]
    public async Task<ActionResult<Result<PageResult<PermissionResponseModel>>>> GetPermissions(
        int pageNumber = 1,
        int pageSize = 10)
    {
        var response = await _permissionService.GetPermissionlist();
        return response
            .ToPageResult(pageNumber, pageSize)
            .ToActionResult();
    }

    [HttpGet("{id:int}")]
    [Permission(Permissions.PermissionView)]
    public async Task<ActionResult<Result<PermissionResponseModel>>> GetPermissionById(int id)
    {
        var response = await _permissionService.GetPermissionByID(id);
        return response.ToActionResult();
    }

    [HttpPost]
    [Permission(Permissions.PermissionCreate, checkFromDb: true)]
    public async Task<ActionResult<Result<PermissionResponseModel>>> CreatePermission([FromBody] PermissionCreateRequestModel request)
    {
        var response = await _permissionService.CreatePermissionAsync(request);
        return response.ToActionResult();
    }

    [HttpPatch]
    [Permission(Permissions.PermissionUpdate, checkFromDb: true)]
    public async Task<ActionResult<Result<PermissionResponseModel>>> UpdatePermission([FromBody] PermissionUpdateRequestModel request)
    {
        var response = await _permissionService.UpdatePermission(request);
        return response.ToActionResult();
    }

    [HttpDelete("{id:int}")]
    [Permission(Permissions.PermissionDelete, checkFromDb: true)]
    public async Task<ActionResult<Result<PermissionResponseModel>>> DeletePermission(int id)
    {
        var response = await _permissionService.DeletePermission(id);
        return response.ToActionResult();
    }
}
