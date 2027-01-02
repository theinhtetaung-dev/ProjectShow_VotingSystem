using Microsoft.AspNetCore.Http;
using VotingSystem.Shared;

namespace VotingSystem.Domain.Features.Project;

public interface IPhotoStorageService
{
    Task<Result<string>> SaveProjectPhotoAsync(
        IFormFile? file,
        CancellationToken cancellationToken = default);

    Task DeleteProjectPhotoAsync(
        string? photoUrl,
        CancellationToken cancellationToken = default);
}
