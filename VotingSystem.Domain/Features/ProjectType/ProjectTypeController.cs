using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using VotingSystem.Domain.Features.Auth;
using VotingSystem.Domain.Features.ProjectType;
using VotingSystem.Shared;

namespace VotingSystem.WebAPI.Controllers;

[Route("api/[controller]")]
[ApiController]
[Authorize]
public class ProjectTypeController : ControllerBase
{
    private readonly IProjectTypeService _projectTypeService;

    public ProjectTypeController(IProjectTypeService projectTypeService)
    {
        _projectTypeService = projectTypeService;
    }

    [HttpGet]
    [Permission(Permissions.ProjectTypeView)]
    public async Task<ActionResult<Result<PageResult<ProjectTypeResponseModel>>>> GetProjectTypes(
        int pageNumber = 1,
        int pageSize = 10)
    {
        var response = await _projectTypeService.GetProjectTypelist();
        return response
            .ToPageResult(pageNumber, pageSize)
            .ToActionResult();
    }

    [HttpGet("{id:int}")]
    [Permission(Permissions.ProjectTypeView)]
    public async Task<ActionResult<Result<ProjectTypeResponseModel>>> GetProjectTypeById(int id)
    {
        var response = await _projectTypeService.GetProjectTypeByID(id);
        return response.ToActionResult();
    }

    [HttpPost]
    [Permission(Permissions.ProjectTypeCreate)]
    public async Task<ActionResult<Result<ProjectTypeResponseModel>>> CreateProjectType([FromBody] ProjectTypeCreateRequestModel request)
    {
        var response = await _projectTypeService.CreateProjectTypeAsync(request);
        return response.ToActionResult();
    }

    [HttpPatch]
    [Permission(Permissions.ProjectTypeUpdate)]
    public async Task<ActionResult<Result<ProjectTypeResponseModel>>> UpdateProjectType([FromBody] ProjectTypeUpdateRequestModel request)
    {
        var response = await _projectTypeService.UpdateProjectType(request);
        return response.ToActionResult();
    }

    [HttpDelete("{id:int}")]
    [Permission(Permissions.ProjectTypeDelete, checkFromDb: true)]
    public async Task<ActionResult<Result<ProjectTypeResponseModel>>> DeleteProjectType(int id)
    {
        var response = await _projectTypeService.DeleteProjectType(id);
        return response.ToActionResult();
    }
}
