using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using VotingSystem.Domain.Features.Auth;
using VotingSystem.Domain.Features.Role;
using VotingSystem.Domain.Features.User;
using VotingSystem.Shared;

namespace VotingSystem.WebAPI.Controllers;

[Route("api/[controller]")]
[ApiController]
[Authorize]
public class UserController : ControllerBase
{
    private readonly IUserService _userService;

    public UserController(IUserService userService)
    {
        _userService = userService;
    }

    [HttpGet]
    [Permission(Permissions.UserView)]
    public async Task<ActionResult<Result<PageResult<UserResponseModel>>>> GetUsers(
        int pageNumber = 1,
        int pageSize = 10)
    {
        var response = await _userService.GetUserlist();
        return response.ToPageResult(pageNumber, pageSize).ToActionResult();
    }

    [HttpGet("roles")]
    [Permission(Permissions.UserView)]
    public async Task<ActionResult<Result<List<RoleResponseModel>>>> GetRoleOptions()
    {
        var response = await _userService.GetRoleOptionsAsync();
        return response.ToActionResult();
    }

    [HttpGet("{id:long}")]
    [Permission(Permissions.UserView)]
    public async Task<ActionResult<Result<UserResponseModel>>> GetUserById(long id)
    {
        var response = await _userService.GetUserByID(id);
        return response.ToActionResult();
    }

    [HttpPost]
    [Permission(Permissions.UserCreate)]
    public async Task<ActionResult<Result<UserResponseModel>>> CreateUser(
        [FromBody] UserCreateRequestModel request)
    {
        var response = await _userService.CreateUserAsync(request);
        return response.ToActionResult();
    }

    [HttpPatch]
    [Permission(Permissions.UserUpdate, checkFromDb: true)]
    public async Task<ActionResult<Result<UserResponseModel>>> UpdateUser(
        [FromBody] UserUpdateRequestModel request)
    {
        var response = await _userService.UpdateUser(request);
        return response.ToActionResult();
    }

    [HttpDelete("{id:long}")]
    [Permission(Permissions.UserDelete, checkFromDb: true)]
    public async Task<ActionResult<Result<UserResponseModel>>> DeleteUser(long id)
    {
        var response = await _userService.DeleteUser(id);
        return response.ToActionResult();
    }

    [HttpPost("assign-user-to-event")]
    [Permission(Permissions.UserAssignEvent, checkFromDb: true)]
    public async Task<ActionResult<Result<UserEventResponseModel>>> AssignUserToEvent(
        [FromBody] AssignUserToEventRequestModel request)
    {
        var response = await _userService.AssignUserToEventAsync(request);
        return response.ToActionResult();
    }

    [HttpPost("send-event-access-email")]
    [Permission(Permissions.EmailSend, checkFromDb: true)]
    public async Task<ActionResult<Result<UserEventResponseModel>>> SendEventAccessEmail(
        [FromBody] SendEventAccessEmailRequestModel request,
        CancellationToken cancellationToken = default)
    {
        var response = await _userService.SendEventAccessEmailAsync(request, cancellationToken);
        return response.ToActionResult();
    }

    [HttpPost("remove-user-from-event")]
    [Permission(Permissions.UserAssignEvent, checkFromDb: true)]
    public async Task<ActionResult<Result<UserEventResponseModel>>> RemoveUserFromEvent(
        [FromBody] RemoveUserFromEventRequestModel request)
    {
        var response = await _userService.RemoveUserFromEventAsync(request);
        return response.ToActionResult();
    }

    [HttpPost("assign-admin-to-event")]
    [Permission(Permissions.UserAssignAdmin, checkFromDb: true)]
    public async Task<ActionResult<Result<AdminEventResponseModel>>> AssignAdminToEvent(
        [FromBody] AssignAdminToEventRequestModel request)
    {
        var response = await _userService.AssignAdminToEventAsync(request);
        return response.ToActionResult();
    }

    [HttpPost("remove-admin-from-event")]
    [Permission(Permissions.UserAssignAdmin, checkFromDb: true)]
    public async Task<ActionResult<Result<AdminEventResponseModel>>> RemoveAdminFromEvent(
        [FromBody] RemoveAdminFromEventRequestModel request)
    {
        var response = await _userService.RemoveAdminFromEventAsync(request);
        return response.ToActionResult();
    }
}
