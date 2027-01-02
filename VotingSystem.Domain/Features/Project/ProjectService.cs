using Microsoft.EntityFrameworkCore;
using VotingSystem.DataAccess.AppDbContextModels;
using VotingSystem.Shared;

namespace VotingSystem.Domain.Features.Project;

public class ProjectService : IProjectService
{
    private readonly AppDbContext _dbContext;
    private readonly IPhotoStorageService _photoStorageService;

    public ProjectService(
        AppDbContext dbContext,
        IPhotoStorageService photoStorageService)
    {
        _dbContext = dbContext;
        _photoStorageService = photoStorageService;
    }

    #region Get Project List
    public async Task<Result<PageResult<ProjectResponseModel>>> GetProjectlist(
        int pageNumber,
        int pageSize,
        string? status)
    {
        try
        {
            pageNumber = Math.Max(1, pageNumber);
            pageSize = Math.Clamp(pageSize, 1, 100);

            Enums.EventStatus? eventStatus = null;
            if (!string.IsNullOrWhiteSpace(status))
            {
                eventStatus = status.ToEventStatus();
                if (!eventStatus.IsValidEventStatus())
                {
                    return Result<PageResult<ProjectResponseModel>>
                        .ValidationError("Status must be Upcoming, Active, Ended, or Published.");
                }
            }

            var query = _dbContext.TblProjects
                .AsNoTracking()
                .Where(project =>
                    !project.DeleteFlag &&
                    !project.Event.DeleteFlag &&
                    !project.ProjectType.DeleteFlag);

            if (eventStatus.HasValue)
            {
                var statusValue = eventStatus.Value.ToString();
                query = query.Where(project => project.Event.Status == statusValue);
            }

            var totalCount = await query.CountAsync();
            var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
            pageNumber = Math.Min(pageNumber, totalPages);

            var projects = await query
                .OrderBy(project => project.Id)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .Select(project => new ProjectResponseModel
                {
                    Id = project.Id,
                    EventId = project.EventId,
                    ProjectTypeId = project.ProjectTypeId,
                    EventCode = project.Event.Code,
                    ProjectTypeName = project.ProjectType.Name,
                    Status = project.Event.Status,
                    Name = project.Name,
                    TeamName = project.TeamName,
                    Description = project.Description,
                    PhotoUrl = project.PhotoUrl,
                    VoteCounts = project.VoteCounts
                })
                .ToListAsync();

            var pageResult = new PageResult<ProjectResponseModel>
            {
                Items = projects,
                PageNumber = pageNumber,
                PageSize = pageSize,
                TotalCount = totalCount,
                TotalPages = totalPages
            };

            var message = totalCount == 0 ? "No projects found." : "Success";
            return Result<PageResult<ProjectResponseModel>>.Success(pageResult, message);
        }
        catch (Exception ex)
        {
            return Result<PageResult<ProjectResponseModel>>.SystemError(ex.Message);
        }
    }
    #endregion

    #region Get Project By ID
    public async Task<Result<ProjectResponseModel>> GetProjectByID(long id)
    {
        try
        {
            var project = await GetResponseModelAsync(id);
            if (project == null)
            {
                return Result<ProjectResponseModel>.NotFound("Item Not Found!");
            }

            return Result<ProjectResponseModel>.Success(project, "Success");
        }
        catch (Exception ex)
        {
            return Result<ProjectResponseModel>.SystemError(ex.Message);
        }
    }
    #endregion

    #region Create Project
    public async Task<Result<ProjectResponseModel>> CreateProjectAsync(
        ProjectCreateRequestModel request,
        CancellationToken cancellationToken = default)
    {
        string? savedPhotoUrl = null;
        try
        {
            if (!request.Name.IsValidRequiredString(200))
            {
                return Result<ProjectResponseModel>
                    .ValidationError("Name is required and must not exceed 200 characters.");
            }

            if (!request.TeamName.IsValidRequiredString(200))
            {
                return Result<ProjectResponseModel>
                    .ValidationError("Team name is required and must not exceed 200 characters.");
            }

            if (!request.Description.IsValidOptionalString(1000))
            {
                return Result<ProjectResponseModel>
                    .ValidationError("Description must not exceed 1000 characters.");
            }

            if (!request.EventId.IsPositive())
            {
                return Result<ProjectResponseModel>
                    .ValidationError("Event ID must be greater than zero.");
            }

            if (!request.ProjectTypeId.IsPositive())
            {
                return Result<ProjectResponseModel>
                    .ValidationError("Project type ID must be greater than zero.");
            }

            if (request.PhotoFile == null ||
                request.PhotoFile.Length <= 0)
            {
                return Result<ProjectResponseModel>
                    .ValidationError("Project photo is required.");
            }

            var eventExists = await _dbContext.TblEvents
                .AnyAsync(x => x.Id == request.EventId && !x.DeleteFlag, cancellationToken);
            if (!eventExists)
            {
                return Result<ProjectResponseModel>.ValidationError("Event not found.");
            }

            var projectTypeExists = await _dbContext.TblProjectTypes
                .AnyAsync(x => x.Id == request.ProjectTypeId && !x.DeleteFlag, cancellationToken);
            if (!projectTypeExists)
            {
                return Result<ProjectResponseModel>.ValidationError("Project type not found.");
            }

            var photoResult = await _photoStorageService.SaveProjectPhotoAsync(request.PhotoFile, cancellationToken);
            if (!photoResult.IsSuccess ||
                string.IsNullOrWhiteSpace(photoResult.Data))
            {
                return Result<ProjectResponseModel>
                    .ValidationError(photoResult.Message ?? "Unable to save project photo.");
            }

            savedPhotoUrl = photoResult.Data;

            var newProject = new TblProject
            {
                EventId = request.EventId,
                ProjectTypeId = request.ProjectTypeId,
                Name = request.Name.Trim(),
                TeamName = request.TeamName.Trim(),
                Description = request.Description,
                PhotoUrl = savedPhotoUrl,
                VoteCounts = 0,
                IsActive = true,
                DeleteFlag = false,
                CreatedAt = DateTime.UtcNow
            };
            _dbContext.TblProjects.Add(newProject);
            await _dbContext.SaveChangesAsync(cancellationToken);

            var resModel = await GetResponseModelAsync(newProject.Id);
            if (resModel == null)
            {
                return Result<ProjectResponseModel>
                    .SystemError("Unable to load the created project.");
            }

            return Result<ProjectResponseModel>
                .Success(resModel, "Project created successfully.");
        }
        catch (Exception ex)
        {
            if (!string.IsNullOrWhiteSpace(savedPhotoUrl))
            {
                await _photoStorageService.DeleteProjectPhotoAsync(savedPhotoUrl, CancellationToken.None);
            }

            return Result<ProjectResponseModel>.SystemError(ex.Message);
        }
    }
    #endregion

    #region Update Project
    public async Task<Result<ProjectResponseModel>> UpdateProject(
        ProjectUpdateRequestModel request,
        CancellationToken cancellationToken = default)
    {
        string? newPhotoUrl = null;
        try
        {
            var project = await _dbContext.TblProjects
                .FirstOrDefaultAsync(x => x.Id == request.Id && !x.DeleteFlag, cancellationToken);
            if (project == null)
            {
                return Result<ProjectResponseModel>.NotFound("Item Not Found!");
            }

            if (request.ExpectedEventId.HasValue &&
                project.EventId != request.ExpectedEventId.Value)
            {
                return Result<ProjectResponseModel>
                    .ValidationError("Project does not belong to the selected event.");
            }

            if (request.Name != null &&
                !request.Name.IsValidRequiredString(200))
            {
                return Result<ProjectResponseModel>
                    .ValidationError("Name is required and must not exceed 200 characters.");
            }

            if (request.TeamName != null &&
                !request.TeamName.IsValidRequiredString(200))
            {
                return Result<ProjectResponseModel>
                    .ValidationError("Team name is required and must not exceed 200 characters.");
            }

            if (request.TeamName == null &&
                string.IsNullOrWhiteSpace(project.TeamName))
            {
                return Result<ProjectResponseModel>
                    .ValidationError("Team name is required and must not exceed 200 characters.");
            }

            if (request.Description != null &&
                !request.Description.IsValidOptionalString(1000))
            {
                return Result<ProjectResponseModel>
                    .ValidationError("Description must not exceed 1000 characters.");
            }

            if (request.EventId.HasValue &&
                !request.EventId.Value.IsPositive())
            {
                return Result<ProjectResponseModel>
                    .ValidationError("Event ID must be greater than zero.");
            }

            if (request.ProjectTypeId.HasValue &&
                !request.ProjectTypeId.Value.IsPositive())
            {
                return Result<ProjectResponseModel>
                    .ValidationError("Project type ID must be greater than zero.");
            }

            if (request.EventId.HasValue)
            {
                var eventExists = await _dbContext.TblEvents
                    .AnyAsync(x => x.Id == request.EventId && !x.DeleteFlag, cancellationToken);
                if (!eventExists)
                {
                    return Result<ProjectResponseModel>.ValidationError("Event not found.");
                }
            }

            if (request.ProjectTypeId.HasValue)
            {
                var projectTypeExists = await _dbContext.TblProjectTypes
                    .AnyAsync(x => x.Id == request.ProjectTypeId && !x.DeleteFlag, cancellationToken);
                if (!projectTypeExists)
                {
                    return Result<ProjectResponseModel>.ValidationError("Project type not found.");
                }
            }

            string? oldPhotoUrl = null;
            if (request.PhotoFile != null &&
                request.PhotoFile.Length > 0)
            {
                var photoResult = await _photoStorageService.SaveProjectPhotoAsync(request.PhotoFile, cancellationToken);
                if (!photoResult.IsSuccess ||
                    string.IsNullOrWhiteSpace(photoResult.Data))
                {
                    return Result<ProjectResponseModel>
                        .ValidationError(photoResult.Message ?? "Unable to save project photo.");
                }

                newPhotoUrl = photoResult.Data;
                oldPhotoUrl = project.PhotoUrl;
            }
            else if (string.IsNullOrWhiteSpace(project.PhotoUrl))
            {
                return Result<ProjectResponseModel>
                    .ValidationError("Project photo is required.");
            }

            if (request.EventId.HasValue)
            {
                project.EventId = request.EventId.Value;
            }

            if (request.ProjectTypeId.HasValue)
            {
                project.ProjectTypeId = request.ProjectTypeId.Value;
            }

            if (request.Name != null)
            {
                project.Name = request.Name.Trim();
            }

            if (request.TeamName != null)
            {
                project.TeamName = request.TeamName.Trim();
            }

            if (request.Description != null)
            {
                project.Description = string.IsNullOrWhiteSpace(request.Description)
                    ? null
                    : request.Description.Trim();
            }

            if (newPhotoUrl != null)
            {
                project.PhotoUrl = newPhotoUrl;
            }

            var hasUpdates = request.EventId.HasValue ||
                request.ProjectTypeId.HasValue ||
                request.Name != null ||
                request.TeamName != null ||
                request.Description != null ||
                newPhotoUrl != null;
            if (hasUpdates)
            {
                project.ModifiedAt = DateTime.UtcNow;
                await _dbContext.SaveChangesAsync(cancellationToken);
            }

            if (!string.IsNullOrWhiteSpace(oldPhotoUrl))
            {
                await _photoStorageService.DeleteProjectPhotoAsync(oldPhotoUrl, CancellationToken.None);
            }

            var resModel = await GetResponseModelAsync(project.Id);
            if (resModel == null)
            {
                return Result<ProjectResponseModel>
                    .SystemError("Unable to load the updated project.");
            }

            return Result<ProjectResponseModel>
                .Success(resModel, "Project updated successfully.");
        }
        catch (Exception ex)
        {
            if (!string.IsNullOrWhiteSpace(newPhotoUrl))
            {
                await _photoStorageService.DeleteProjectPhotoAsync(newPhotoUrl, CancellationToken.None);
            }

            return Result<ProjectResponseModel>.SystemError(ex.Message);
        }
    }
    #endregion

    #region Delete Project
    public async Task<Result<ProjectResponseModel>> DeleteProject(
        long id,
        long? eventId = null)
    {
        try
        {
            var project = await _dbContext.TblProjects
                .FirstOrDefaultAsync(x => x.Id == id && !x.DeleteFlag);
            if (project == null)
            {
                return Result<ProjectResponseModel>.NotFound("Item Not Found!");
            }

            if (eventId.HasValue &&
                project.EventId != eventId.Value)
            {
                return Result<ProjectResponseModel>
                    .ValidationError("Project does not belong to the selected event.");
            }

            project.DeleteFlag = true;
            project.IsActive = false;
            project.ModifiedAt = DateTime.UtcNow;
            await _dbContext.SaveChangesAsync();

            return Result<ProjectResponseModel>
                .DeleteSuccess("Project deleted successfully.");
        }
        catch (Exception ex)
        {
            return Result<ProjectResponseModel>.SystemError(ex.Message);
        }
    }
    #endregion

    private Task<ProjectResponseModel?> GetResponseModelAsync(long id)
    {
        return _dbContext.TblProjects
            .AsNoTracking()
            .Where(project =>
                project.Id == id &&
                !project.DeleteFlag &&
                !project.Event.DeleteFlag &&
                !project.ProjectType.DeleteFlag)
            .Select(project => new ProjectResponseModel
            {
                Id = project.Id,
                EventId = project.EventId,
                ProjectTypeId = project.ProjectTypeId,
                EventCode = project.Event.Code,
                ProjectTypeName = project.ProjectType.Name,
                Status = project.Event.Status,
                Name = project.Name,
                TeamName = project.TeamName,
                Description = project.Description,
                PhotoUrl = project.PhotoUrl,
                VoteCounts = project.VoteCounts
            })
            .FirstOrDefaultAsync();
    }
}
