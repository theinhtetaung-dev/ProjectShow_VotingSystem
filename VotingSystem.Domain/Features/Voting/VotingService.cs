using System.Data;
using Microsoft.EntityFrameworkCore;
using VotingSystem.DataAccess.AppDbContextModels;
using VotingSystem.Shared;

namespace VotingSystem.Domain.Features.Voting;

public class VotingService : IVotingService
{
    private readonly AppDbContext _dbContext;

    public VotingService(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    #region Get Voting List
    public async Task<Result<List<VotingResponseModel>>> GetVotinglist()
    {
        try
        {
            var resModel = await _dbContext.TblVotes
                .OrderBy(x => x.Id)
                .Select(vote => new VotingResponseModel
                {
                    Id = vote.Id,
                    UserEventId = vote.UserEventId,
                    ProjectId = vote.ProjectId,
                    VotedAt = vote.VotedAt
                })
                .ToListAsync();

            string message = resModel.Count == 0 ? "No votes found." : "Success";
            return Result<List<VotingResponseModel>>.Success(resModel, message);
        }
        catch (Exception ex)
        {
            return Result<List<VotingResponseModel>>.SystemError(ex.Message);
        }
    }
    #endregion

    #region Update Voting Limit
    public async Task<Result<VotingLimitResponseModel>> UpdateVotingLimitAsync(
        VotingLimitUpdateRequestModel request)
    {
        try
        {
            if (!request.UserEventId.IsPositive())
            {
                return Result<VotingLimitResponseModel>.ValidationError(
                    "User event ID must be greater than zero.");
            }

            if (!request.VoteLimit.IsNonNegative())
            {
                return Result<VotingLimitResponseModel>.ValidationError(
                    "Vote limit must be zero or greater.");
            }

            var userEvent = await _dbContext.TblUserEvents
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == request.UserEventId && !x.DeleteFlag);
            if (userEvent == null)
            {
                return Result<VotingLimitResponseModel>.ValidationError("User event not found.");
            }

            if (request.EventId.HasValue && userEvent.EventId != request.EventId.Value)
            {
                return Result<VotingLimitResponseModel>.ValidationError(
                    "User does not belong to the selected event.");
            }

            var activeProjectTypeIds = await _dbContext.TblProjectTypes
                .AsNoTracking()
                .Where(x => x.IsActive && !x.DeleteFlag)
                .OrderBy(x => x.Id)
                .Select(x => x.Id)
                .ToListAsync();
            if (activeProjectTypeIds.Count == 0)
            {
                return Result<VotingLimitResponseModel>.ValidationError(
                    "No active project types found.");
            }

            var existingLimits = await _dbContext.TblVotingLimits
                .Where(x => x.UserEventId == request.UserEventId)
                .ToListAsync();

            var maxVoteUsed = existingLimits
                .Where(x => !x.DeleteFlag)
                .Select(x => x.VoteUsed)
                .DefaultIfEmpty(0)
                .Max();

            if (request.VoteLimit < maxVoteUsed)
            {
                return Result<VotingLimitResponseModel>.ValidationError(
                    $"Vote limit cannot be less than votes already used ({maxVoteUsed}).");
            }

            var currentTime = DateTime.UtcNow;
            var limitsByType = existingLimits.ToDictionary(x => x.ProjectTypeId);
            TblVotingLimit? primaryLimit = null;

            foreach (var projectTypeId in activeProjectTypeIds)
            {
                if (limitsByType.TryGetValue(projectTypeId, out var votingLimit))
                {
                    votingLimit.VoteLimit = request.VoteLimit;
                    votingLimit.ModifiedAt = currentTime;
                    votingLimit.DeleteFlag = false;
                }
                else
                {
                    votingLimit = new TblVotingLimit
                    {
                        UserEventId = request.UserEventId,
                        ProjectTypeId = projectTypeId,
                        VoteLimit = request.VoteLimit,
                        VoteUsed = 0,
                        CreatedAt = currentTime,
                        DeleteFlag = false
                    };
                    _dbContext.TblVotingLimits.Add(votingLimit);
                }

                primaryLimit ??= votingLimit;
            }

            await _dbContext.SaveChangesAsync();

            var resModel = new VotingLimitResponseModel
            {
                Id = primaryLimit!.Id,
                UserEventId = request.UserEventId,
                ProjectTypeId = primaryLimit.ProjectTypeId,
                VoteLimit = request.VoteLimit,
                VoteUsed = maxVoteUsed
            };
            return Result<VotingLimitResponseModel>.Success(
                resModel,
                "Voting limit updated across all project types.");
        }
        catch (Exception ex)
        {
            return Result<VotingLimitResponseModel>.SystemError(ex.Message);
        }
    }
    #endregion

    #region Vote
    public async Task<Result<VoteResponseModel>> VoteAsync(
        VoteRequestModel request,
        long authenticatedUserId)
    {
        try
        {
            await using var transaction = await _dbContext.Database
                .BeginTransactionAsync(IsolationLevel.Serializable);

            if (!request.UserEventId.IsPositive())
            {
                return Result<VoteResponseModel>.ValidationError(
                    "User event ID must be greater than zero.");
            }

            if (!request.ProjectId.IsPositive())
            {
                return Result<VoteResponseModel>.ValidationError(
                    "Project ID must be greater than zero.");
            }

            var userEvent = await _dbContext.TblUserEvents
                .FirstOrDefaultAsync(x =>
                    x.Id == request.UserEventId &&
                    x.UserId == authenticatedUserId &&
                    !x.DeleteFlag);
            if (userEvent == null)
            {
                return Result<VoteResponseModel>.ValidationError("User event not found.");
            }

            var currentTime = DateTime.UtcNow;
            if (!userEvent.IsActive ||
                userEvent.AccessStatus != "valid" ||
                userEvent.PasswordExpiresAt < currentTime)
            {
                return Result<VoteResponseModel>.ValidationError(
                    "User event is inactive or expired.");
            }

            var project = await _dbContext.TblProjects
                .FirstOrDefaultAsync(x =>
                    x.Id == request.ProjectId &&
                    x.IsActive &&
                    !x.DeleteFlag);
            if (project == null)
            {
                return Result<VoteResponseModel>.ValidationError("Project not found.");
            }

            if (project.EventId != userEvent.EventId)
            {
                return Result<VoteResponseModel>.ValidationError(
                    "Project does not belong to the user's event.");
            }

            var votingEvent = await _dbContext.TblEvents
                .FirstOrDefaultAsync(x =>
                    x.Id == userEvent.EventId &&
                    x.IsActive &&
                    !x.DeleteFlag);
            if (votingEvent == null)
            {
                return Result<VoteResponseModel>.ValidationError("Event not found.");
            }

            if (currentTime < votingEvent.VotingStartAt ||
                currentTime > votingEvent.VotingEndAt)
            {
                return Result<VoteResponseModel>.ValidationError("Voting is not currently open.");
            }

            var votingLimit = await _dbContext.TblVotingLimits
                .FirstOrDefaultAsync(x =>
                    x.UserEventId == request.UserEventId &&
                    x.ProjectTypeId == project.ProjectTypeId &&
                    !x.DeleteFlag);
            if (votingLimit == null)
            {
                return Result<VoteResponseModel>.ValidationError("Voting limit not found.");
            }

            if (votingLimit.VoteUsed >= votingLimit.VoteLimit)
            {
                return Result<VoteResponseModel>.ValidationError("Voting limit has been reached.");
            }

            var voteExists = await _dbContext.TblVotes
                .AnyAsync(x =>
                    x.UserEventId == request.UserEventId &&
                    x.ProjectId == request.ProjectId);
            if (voteExists)
            {
                return Result<VoteResponseModel>.ValidationError(
                    "User has already voted for this project.");
            }

            var vote = new TblVote
            {
                UserEventId = request.UserEventId,
                ProjectId = request.ProjectId,
                VotedAt = currentTime
            };
            votingLimit.VoteUsed++;
            votingLimit.ModifiedAt = currentTime;
            project.VoteCounts++;
            project.ModifiedAt = currentTime;
            _dbContext.TblVotes.Add(vote);

            await _dbContext.SaveChangesAsync();
            await transaction.CommitAsync();

            var resModel = new VoteResponseModel
            {
                Id = vote.Id,
                UserEventId = vote.UserEventId,
                ProjectId = vote.ProjectId,
                VotedAt = vote.VotedAt,
                VoteLimit = votingLimit.VoteLimit,
                VoteUsed = votingLimit.VoteUsed,
                ProjectVoteCounts = project.VoteCounts
            };
            return Result<VoteResponseModel>.Success(resModel, "Voting successful.");
        }
        catch (Exception ex)
        {
            return Result<VoteResponseModel>.SystemError(ex.Message);
        }
    }
    #endregion
}
