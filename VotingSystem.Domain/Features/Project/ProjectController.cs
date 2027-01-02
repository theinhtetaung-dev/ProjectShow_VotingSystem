using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using VotingSystem.Domain.Features.Auth;
using VotingSystem.Domain.Features.Project;
using VotingSystem.Shared;

namespace VotingSystem.WebAPI.Controllers;

[Route("api/[controller]")]
[ApiController]
[Authorize]
public class ProjectController : ControllerBase
{
    private readonly IProjectService _projectService;

    public ProjectController(IProjectService projectService)
    {
        _projectService = projectService;
    }

    [HttpGet]
    [Permission(Permissions.ProjectView)]
    public async Task<ActionResult<Result<PageResult<ProjectResponseModel>>>> GetProjects(
        int pageNumber = 1,
        int pageSize = 10,
        string? status = null)
    {
        var response = await _projectService.GetProjectlist(pageNumber, pageSize, status);
        return response.ToActionResult();
    }

    [HttpGet("statuses")]
    [Permission(Permissions.ProjectView)]
    public ActionResult<IReadOnlyList<string>> GetProjectStatuses()
    {
        return Ok(Enum.GetNames<Enums.EventStatus>());
    }

    [HttpGet("{id:long}")]
    [Permission(Permissions.ProjectView)]
    public async Task<ActionResult<Result<ProjectResponseModel>>> GetProjectById(long id)
    {
        var response = await _projectService.GetProjectByID(id);
        return response.ToActionResult();
    }

    [HttpPost]
    [Permission(Permissions.ProjectCreate)]
    [Consumes("multipart/form-data")]
    public async Task<ActionResult<Result<ProjectResponseModel>>> CreateProject(
        [FromForm] ProjectCreateRequestModel request,
        CancellationToken cancellationToken)
    {
        var response = await _projectService.CreateProjectAsync(request, cancellationToken);
        return response.ToActionResult();
    }

    [HttpPatch]
    [Permission(Permissions.ProjectUpdate)]
    [Consumes("multipart/form-data")]
    public async Task<ActionResult<Result<ProjectResponseModel>>> UpdateProject(
        [FromForm] ProjectUpdateRequestModel request,
        CancellationToken cancellationToken)
    {
        var response = await _projectService.UpdateProject(request, cancellationToken);
        return response.ToActionResult();
    }

    [HttpDelete("{id:long}")]
    [Permission(Permissions.ProjectDelete, checkFromDb: true)]
    public async Task<ActionResult<Result<ProjectResponseModel>>> DeleteProject(
        long id,
        long? eventId = null)
    {
        var response = await _projectService.DeleteProject(id, eventId);
        return response.ToActionResult();
    }
}
