using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using VotingSystem.Domain.Features.Auth;
using VotingSystem.Domain.Features.Result;
using VotingSystem.Shared;

namespace VotingSystem.WebAPI.Controllers;

[Route("api/[controller]")]
[ApiController]
[Authorize]
public class ResultController : ControllerBase
{
    private readonly IResultService _resultService;

    public ResultController(IResultService resultService)
    {
        _resultService = resultService;
    }

    [HttpGet]
    [Permission(Permissions.ResultView)]
    public async Task<ActionResult<Result<PageResult<ResultResponseModel>>>> GetResults(
        int pageNumber = 1,
        int pageSize = 10)
    {
        var response = await _resultService.GetResultlist();
        return response
            .ToPageResult(pageNumber, pageSize)
            .ToActionResult();
    }

    [HttpGet("{id:long}")]
    [Permission(Permissions.ResultView)]
    public async Task<ActionResult<Result<ResultResponseModel>>> GetResultById(long id)
    {
        var response = await _resultService.GetResultByID(id);
        return response.ToActionResult();
    }

    [HttpPost]
    [Permission(Permissions.ResultCreate)]
    public async Task<ActionResult<Result<ResultResponseModel>>> CreateResult(
        [FromBody] ResultCreateRequestModel request)
    {
        var response = await _resultService.CreateResultAsync(request);
        return response.ToActionResult();
    }

    [HttpPatch]
    [Permission(Permissions.ResultUpdate)]
    public async Task<ActionResult<Result<ResultResponseModel>>> UpdateResult(
        [FromBody] ResultUpdateRequestModel request)
    {
        var response = await _resultService.UpdateResult(request);
        return response.ToActionResult();
    }
}
