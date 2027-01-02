using System.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VotingSystem.DataAccess.AppDbContextModels;
using VotingSystem.Shared;

namespace VotingSystem.Domain.Features.Voting;

public class VotingService : IVotingService
{
    private readonly AppDbContext _dbContext;
    private readonly IPasswordHasher<TblUser> _passwordHasher;

    public VotingService(
        AppDbContext dbContext,
        IPasswordHasher<TblUser> passwordHasher)
    {
        _dbContext = dbContext;
        _passwordHasher = passwordHasher;
    }

    #region Get Voting List
    public async Task<Result<List<VotingResponseModel>>> GetVotinglist()
    {
        try
        {
            var resModel = await _dbContext.TblVotes
                .AsNoTracking()
                .Where(vote =>
                    !vote.Project.DeleteFlag &&
                    !vote.Project.Event.DeleteFlag &&
                    !vote.UserEvent.DeleteFlag)
                .OrderBy(x => x.Id)
                .Select(vote => new VotingResponseModel
                {
                    Id = vote.Id,
                    UserEventId = vote.UserEventId,
                    ProjectId = vote.ProjectId,
                    VotedAt = vote.VotedAt
                })
                .ToListAsync();

            string message = resModel.Count == 0
                ? "No votes found."
                : "Success";
            return Result<List<VotingResponseModel>>.Success(resModel, message);
        }
        catch (Exception ex)
        {
            return Result<List<VotingResponseModel>>.SystemError(ex.Message);
        }
    }
    #endregion

    #region Update Voting Limit
    public async Task<Result<VotingLimitResponseModel>> UpdateVotingLimitAsync(VotingLimitUpdateRequestModel request)
    {
        try
        {
            if (!request.UserEventId.IsPositive())
            {
                return Result<VotingLimitResponseModel>
                    .ValidationError("User event ID must be greater than zero.");
            }

            if (!request.VoteLimit.IsNonNegative())
            {
                return Result<VotingLimitResponseModel>
                    .ValidationError("Vote limit must be zero or greater.");
            }

            var userEvent = await _dbContext.TblUserEvents
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == request.UserEventId && !x.DeleteFlag);
            if (userEvent == null)
            {
                return Result<VotingLimitResponseModel>.ValidationError("User event not found.");
            }

            if (request.EventId.HasValue &&
                userEvent.EventId != request.EventId.Value)
            {
                return Result<VotingLimitResponseModel>
                    .ValidationError("User does not belong to the selected event.");
            }

            var activeProjectTypeIds = await _dbContext.TblProjectTypes
                .AsNoTracking()
                .Where(x => x.IsActive && !x.DeleteFlag)
                .OrderBy(x => x.Id)
                .Select(x => x.Id)
                .ToListAsync();
            if (activeProjectTypeIds.Count == 0)
            {
                return Result<VotingLimitResponseModel>
                    .ValidationError("No active project types found.");
            }

            var existingLimits = await _dbContext.TblVotingLimits
                .Where(x => x.UserEventId == request.UserEventId)
                .ToListAsync();

            var maxVoteUsed = 0;
            var limitsByType = new Dictionary<int, TblVotingLimit>();
            foreach (var existingLimit in existingLimits)
            {
                limitsByType[existingLimit.ProjectTypeId] = existingLimit;
                if (!existingLimit.DeleteFlag &&
                    existingLimit.VoteUsed > maxVoteUsed)
                {
                    maxVoteUsed = existingLimit.VoteUsed;
                }
            }

            if (request.VoteLimit < maxVoteUsed)
            {
                return Result<VotingLimitResponseModel>
                    .ValidationError($"Vote limit cannot be less than votes already used ({maxVoteUsed}).");
            }

            var currentTime = DateTime.UtcNow;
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
            return Result<VotingLimitResponseModel>
                .Success(resModel, "Voting limit updated across all project types.");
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
                return Result<VoteResponseModel>
                    .ValidationError("User event ID must be greater than zero.");
            }

            if (!request.ProjectId.IsPositive())
            {
                return Result<VoteResponseModel>
                    .ValidationError("Project ID must be greater than zero.");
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

            var currentTime = DateTime.Now;
            var isInvalidUserEvent = !userEvent.IsActive ||
                userEvent.AccessStatus != "valid" ||
                userEvent.PasswordExpiresAt < currentTime;
            if (isInvalidUserEvent)
            {
                return Result<VoteResponseModel>
                    .ValidationError("User event is inactive or expired.");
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
                return Result<VoteResponseModel>
                    .ValidationError("Project does not belong to the user's event.");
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
                return Result<VoteResponseModel>
                    .ValidationError("User has already voted for this project.");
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

    #region Public Voting
    public async Task<Result<PublicEventShowcaseResponseModel>> GetPublicEventByCodeAsync(
        string eventCode,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var normalizedCode = eventCode?.Trim();
            if (!normalizedCode.IsValidRequiredString(100))
            {
                return Result<PublicEventShowcaseResponseModel>
                    .ValidationError("Please enter a valid event code.");
            }

            var ev = await _dbContext.TblEvents
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x => x.Code == normalizedCode &&
                        x.IsActive &&
                        !x.DeleteFlag,
                    cancellationToken);
            if (ev == null)
            {
                return Result<PublicEventShowcaseResponseModel>
                    .NotFound($"No active event found for code '{normalizedCode}'.");
            }

            var now = DateTime.Now;
            var categories = await BuildCategoriesAsync(ev.Id, null, cancellationToken);

            var response = new PublicEventShowcaseResponseModel
            {
                Id = ev.Id,
                Name = ev.Name,
                Code = ev.Code,
                Description = ev.Description,
                EventStartAt = ev.EventStartAt,
                EventEndAt = ev.EventEndAt,
                VotingStartAt = ev.VotingStartAt,
                VotingEndAt = ev.VotingEndAt,
                ResultShowStartAt = ev.ResultShowStartAt,
                ResultShowEndAt = ev.ResultShowEndAt,
                Status = ev.Status,
                IsVotingOpen = now >= ev.VotingStartAt &&
                    now <= ev.VotingEndAt,
                Categories = categories
            };

            return Result<PublicEventShowcaseResponseModel>.Success(response, "Success");
        }
        catch (Exception ex)
        {
            return Result<PublicEventShowcaseResponseModel>.SystemError(ex.Message);
        }
    }

    public async Task<Result<PublicVoterSessionResponseModel>> VerifyPublicAccessAsync(
        PublicAccessVerifyRequestModel request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (request == null)
            {
                return Result<PublicVoterSessionResponseModel>
                    .ValidationError("Access verification payload is required.");
            }

            var now = DateTime.Now;
            var resolved = await ResolveEventAndParticipantAsync(
                request.EventCode,
                request.Email,
                request.AccessCode,
                now,
                requireVotingOpen: false,
                cancellationToken);
            if (!resolved.IsSuccess)
            {
                if (resolved.IsNotFound())
                {
                    return Result<PublicVoterSessionResponseModel>.NotFound(resolved.Message);
                }

                return Result<PublicVoterSessionResponseModel>.ValidationError(resolved.Message);
            }

            var (ev, userEvent) = resolved.Data;
            var categories = await BuildCategoriesAsync(ev.Id, userEvent.Id, cancellationToken);
            var voteRecords = await BuildVoteRecordsAsync(userEvent.Id, cancellationToken);
            var isVotingOpen = now >= ev.VotingStartAt &&
                now <= ev.VotingEndAt;

            var totalVoteLimit = 0;
            var totalVoteUsed = 0;
            var totalRemainingVotes = 0;
            foreach (var category in categories)
            {
                totalVoteLimit += category.VoteLimit;
                totalVoteUsed += category.VoteUsed;
                totalRemainingVotes += category.RemainingVotes;
            }

            var response = new PublicVoterSessionResponseModel
            {
                UserId = userEvent.UserId,
                UserEventId = userEvent.Id,
                ParticipantName = userEvent.User.Name,
                ParticipantEmail = userEvent.User.Email,
                EventId = ev.Id,
                EventName = ev.Name,
                EventCode = ev.Code,
                EventStatus = ev.Status,
                IsVotingOpen = isVotingOpen,
                IsAccessExpired = userEvent.PasswordExpiresAt < now,
                EventStartAt = ev.EventStartAt,
                EventEndAt = ev.EventEndAt,
                VotingStartAt = ev.VotingStartAt,
                VotingEndAt = ev.VotingEndAt,
                AccessExpiresAt = userEvent.PasswordExpiresAt,
                AccessStatus = userEvent.AccessStatus,
                TotalVoteLimit = totalVoteLimit,
                TotalVoteUsed = totalVoteUsed,
                TotalRemainingVotes = totalRemainingVotes,
                Categories = categories,
                VoteRecords = voteRecords
            };

            return Result<PublicVoterSessionResponseModel>
                .Success(response, "Access code verified.");
        }
        catch (Exception ex)
        {
            return Result<PublicVoterSessionResponseModel>.SystemError(ex.Message);
        }
    }

    public async Task<Result<PublicBallotSubmitResponseModel>> SubmitPublicBallotAsync(
        PublicBallotSubmitRequestModel request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (request == null)
            {
                return Result<PublicBallotSubmitResponseModel>
                    .ValidationError("Ballot submission payload is required.");
            }

            var rawIds = request.ProjectIds ?? [];
            if (rawIds.Count == 0)
            {
                return Result<PublicBallotSubmitResponseModel>
                    .ValidationError("Please select at least one project before submitting.");
            }

            var selectedIds = new List<long>();
            var uniqueIds = new HashSet<long>();
            foreach (var rawId in rawIds)
            {
                if (rawId <= 0)
                {
                    return Result<PublicBallotSubmitResponseModel>
                        .ValidationError("One or more selected project IDs are invalid.");
                }

                if (!uniqueIds.Add(rawId))
                {
                    return Result<PublicBallotSubmitResponseModel>
                        .ValidationError("Duplicate project selection is not allowed.");
                }

                selectedIds.Add(rawId);
            }

            if (request.ProjectTypeId.HasValue &&
                request.ProjectTypeId.Value <= 0)
            {
                return Result<PublicBallotSubmitResponseModel>
                    .ValidationError("Invalid project category selected.");
            }

            await using var transaction = await _dbContext.Database
                .BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

            var now = DateTime.Now;
            var resolved = await ResolveEventAndParticipantAsync(
                request.EventCode,
                request.Email,
                request.AccessCode,
                now,
                requireVotingOpen: true,
                cancellationToken);
            if (!resolved.IsSuccess)
            {
                if (resolved.IsNotFound())
                {
                    return Result<PublicBallotSubmitResponseModel>.NotFound(resolved.Message);
                }

                return Result<PublicBallotSubmitResponseModel>.ValidationError(resolved.Message);
            }

            var (ev, userEvent) = resolved.Data;

            var projects = await _dbContext.TblProjects
                .Include(x => x.ProjectType)
                .Where(x =>
                    selectedIds.Contains(x.Id) &&
                    x.IsActive &&
                    !x.DeleteFlag)
                .ToListAsync(cancellationToken);

            var hasInvalidProject = projects.Count != selectedIds.Count;
            if (!hasInvalidProject)
            {
                foreach (var project in projects)
                {
                    if (project.EventId != ev.Id ||
                        !project.ProjectType.IsActive ||
                        project.ProjectType.DeleteFlag)
                    {
                        hasInvalidProject = true;
                        break;
                    }
                }
            }

            if (hasInvalidProject)
            {
                return Result<PublicBallotSubmitResponseModel>
                    .ValidationError("One or more selected projects are invalid for this event.");
            }

            if (request.ProjectTypeId.HasValue)
            {
                foreach (var project in projects)
                {
                    if (project.ProjectTypeId != request.ProjectTypeId.Value)
                    {
                        return Result<PublicBallotSubmitResponseModel>
                            .ValidationError("All selected projects must belong to the chosen category.");
                    }
                }
            }

            var existingVotes = await _dbContext.TblVotes
                .Where(x =>
                    x.UserEventId == userEvent.Id &&
                    selectedIds.Contains(x.ProjectId))
                .Select(x => x.ProjectId)
                .ToListAsync(cancellationToken);
            if (existingVotes.Count > 0)
            {
                var existingVoteSet = new HashSet<long>(existingVotes);
                TblProject? duplicateProject = null;
                foreach (var project in projects)
                {
                    if (existingVoteSet.Contains(project.Id))
                    {
                        duplicateProject = project;
                        break;
                    }
                }

                return Result<PublicBallotSubmitResponseModel>
                    .ValidationError($"You have already voted for '{duplicateProject!.Name}'. Duplicate voting is not allowed.");
            }

            var limitsByType = await _dbContext.TblVotingLimits
                .Where(x => x.UserEventId == userEvent.Id && !x.DeleteFlag)
                .ToDictionaryAsync(x => x.ProjectTypeId, cancellationToken);

            var countsByType = new Dictionary<int, int>();
            var typeNamesById = new Dictionary<int, string>();
            foreach (var project in projects)
            {
                typeNamesById[project.ProjectTypeId] = project.ProjectType.Name;
                if (countsByType.TryGetValue(project.ProjectTypeId, out var count))
                {
                    countsByType[project.ProjectTypeId] = count + 1;
                }
                else
                {
                    countsByType[project.ProjectTypeId] = 1;
                }
            }

            foreach (var entry in countsByType)
            {
                var typeName = typeNamesById[entry.Key];
                if (!limitsByType.TryGetValue(entry.Key, out var limit))
                {
                    return Result<PublicBallotSubmitResponseModel>
                        .ValidationError($"Voting limit is not configured for {typeName}.");
                }

                var remaining = Math.Max(0, limit.VoteLimit - limit.VoteUsed);
                if (entry.Value > remaining)
                {
                    return Result<PublicBallotSubmitResponseModel>
                        .ValidationError($"You can only cast {remaining} more vote(s) for {typeName}.");
                }
            }

            projects.Sort(CompareProjectsByTypeAndId);
            var auditUtc = DateTime.UtcNow;
            var votedSummaries = new List<PublicVotedProjectSummaryModel>();
            foreach (var project in projects)
            {
                var limit = limitsByType[project.ProjectTypeId];
                limit.VoteUsed++;
                limit.ModifiedAt = auditUtc;
                project.VoteCounts++;
                project.ModifiedAt = auditUtc;

                _dbContext.TblVotes.Add(new TblVote
                {
                    UserEventId = userEvent.Id,
                    ProjectId = project.Id,
                    VotedAt = now
                });

                votedSummaries.Add(new PublicVotedProjectSummaryModel
                {
                    ProjectId = project.Id,
                    ProjectName = project.Name,
                    ProjectTypeName = project.ProjectType.Name
                });
            }

            await _dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            var updatedCategories = await BuildCategoriesAsync(ev.Id, userEvent.Id, cancellationToken);
            var response = new PublicBallotSubmitResponseModel
            {
                ParticipantName = userEvent.User.Name,
                ParticipantEmail = userEvent.User.Email,
                EventName = ev.Name,
                EventCode = ev.Code,
                VotesRecorded = votedSummaries.Count,
                VotedAt = now,
                VotedProjects = votedSummaries,
                Categories = updatedCategories
            };

            return Result<PublicBallotSubmitResponseModel>
                .Success(response, $"Recorded {votedSummaries.Count} vote(s) successfully.");
        }
        catch (DbUpdateException)
        {
            return Result<PublicBallotSubmitResponseModel>
                .ValidationError("One or more selected projects have already been voted on or exceeded your voting limit. Please refresh and try again.");
        }
        catch (Exception ex)
        {
            return Result<PublicBallotSubmitResponseModel>.SystemError(ex.Message);
        }
    }

    private async Task<Result<(TblEvent Event, TblUserEvent UserEvent)>> ResolveEventAndParticipantAsync(
        string? eventCode,
        string? email,
        string? accessCode,
        DateTime localNow,
        bool requireVotingOpen,
        CancellationToken cancellationToken)
    {
        var normalizedEventCode = eventCode?.Trim();
        if (!normalizedEventCode.IsValidRequiredString(100))
        {
            return Result<(TblEvent, TblUserEvent)>.ValidationError("Event code is required.");
        }

        var normalizedEmail = email?.Trim();
        if (!normalizedEmail.IsValidEmail(255))
        {
            return Result<(TblEvent, TblUserEvent)>.ValidationError("Please enter a valid email address.");
        }

        var trimmedAccessCode = accessCode?.Trim();
        if (!trimmedAccessCode.IsValidRequiredString(256))
        {
            return Result<(TblEvent, TblUserEvent)>.ValidationError("Access code is required.");
        }

        var ev = await _dbContext.TblEvents
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.Code == normalizedEventCode &&
                    x.IsActive &&
                    !x.DeleteFlag,
                cancellationToken);
        if (ev == null)
        {
            return Result<(TblEvent, TblUserEvent)>
                .NotFound($"No active event found for code '{normalizedEventCode}'.");
        }

        if (requireVotingOpen &&
            localNow < ev.VotingStartAt)
        {
            var opensAtText = ev.VotingStartAt.ToString("dd MMM yyyy, hh:mm tt");
            return Result<(TblEvent, TblUserEvent)>
                .ValidationError($"Voting opens on {opensAtText}.");
        }

        if (requireVotingOpen &&
            localNow > ev.VotingEndAt)
        {
            return Result<(TblEvent, TblUserEvent)>
                .ValidationError("Voting has ended for this event.");
        }

        var user = await _dbContext.TblUsers
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.Email == normalizedEmail &&
                    x.IsActive &&
                    !x.DeleteFlag,
                cancellationToken);
        if (user == null)
        {
            return Result<(TblEvent, TblUserEvent)>
                .ValidationError("This email is not registered in the system.");
        }

        var userEvent = await _dbContext.TblUserEvents
            .AsNoTracking()
            .Include(x => x.User)
            .FirstOrDefaultAsync(
                x => x.UserId == user.Id &&
                    x.EventId == ev.Id &&
                    x.IsActive &&
                    !x.DeleteFlag,
                cancellationToken);
        if (userEvent == null)
        {
            return Result<(TblEvent, TblUserEvent)>
                .ValidationError("This email is not registered for this event.");
        }

        if (userEvent.AccessStatus != "valid" ||
            string.IsNullOrWhiteSpace(userEvent.EventPasswordHash))
        {
            return Result<(TblEvent, TblUserEvent)>
                .ValidationError("Your voting access for this event is not active.");
        }

        if (requireVotingOpen &&
            userEvent.PasswordExpiresAt < localNow)
        {
            return Result<(TblEvent, TblUserEvent)>.ValidationError("This access code has expired.");
        }

        PasswordVerificationResult verificationResult;
        try
        {
            verificationResult = _passwordHasher.VerifyHashedPassword(
                userEvent.User,
                userEvent.EventPasswordHash,
                trimmedAccessCode!);
        }
        catch (FormatException)
        {
            verificationResult = PasswordVerificationResult.Failed;
        }

        if (verificationResult == PasswordVerificationResult.Failed)
        {
            return Result<(TblEvent, TblUserEvent)>
                .ValidationError("Invalid access code for this email and event.");
        }

        return Result<(TblEvent, TblUserEvent)>.Success((ev, userEvent));
    }

    private async Task<List<PublicVoteRecordModel>> BuildVoteRecordsAsync(
        long userEventId,
        CancellationToken cancellationToken)
    {
        return await _dbContext.TblVotes
            .AsNoTracking()
            .Where(x => x.UserEventId == userEventId)
            .OrderByDescending(x => x.VotedAt)
            .ThenByDescending(x => x.Id)
            .Select(x => new PublicVoteRecordModel
            {
                VoteId = x.Id,
                ProjectId = x.ProjectId,
                ProjectName = x.Project.Name,
                ProjectTypeId = x.Project.ProjectTypeId,
                ProjectTypeName = x.Project.ProjectType.Name,
                VotedAt = x.VotedAt
            })
            .ToListAsync(cancellationToken);
    }

    private async Task<List<PublicProjectCategoryModel>> BuildCategoriesAsync(
        long eventId,
        long? userEventId,
        CancellationToken cancellationToken)
    {
        var projects = await _dbContext.TblProjects
            .AsNoTracking()
            .Include(x => x.ProjectType)
            .Where(x =>
                x.EventId == eventId &&
                x.IsActive &&
                !x.DeleteFlag &&
                x.ProjectType.IsActive &&
                !x.ProjectType.DeleteFlag)
            .OrderBy(x => x.ProjectTypeId)
            .ThenBy(x => x.Id)
            .ToListAsync(cancellationToken);

        var limits = new Dictionary<int, (int VoteLimit, int VoteUsed)>();
        var votedIds = new HashSet<long>();

        if (userEventId.HasValue)
        {
            var limitRows = await _dbContext.TblVotingLimits
                .AsNoTracking()
                .Where(x =>
                    x.UserEventId == userEventId.Value && !x.DeleteFlag)
                .Select(x => new
                {
                    x.ProjectTypeId,
                    x.VoteLimit,
                    x.VoteUsed
                })
                .ToListAsync(cancellationToken);
            foreach (var limitRow in limitRows)
            {
                limits[limitRow.ProjectTypeId] = (
                    limitRow.VoteLimit,
                    limitRow.VoteUsed);
            }

            var votedProjectIds = await _dbContext.TblVotes
                .AsNoTracking()
                .Where(x => x.UserEventId == userEventId.Value)
                .Select(x => x.ProjectId)
                .ToListAsync(cancellationToken);
            foreach (var votedProjectId in votedProjectIds)
            {
                votedIds.Add(votedProjectId);
            }
        }

        var categoryLookup = new Dictionary<int, PublicProjectCategoryModel>();
        var categories = new List<PublicProjectCategoryModel>();

        foreach (var project in projects)
        {
            if (!categoryLookup.TryGetValue(project.ProjectTypeId, out var category))
            {
                var type = project.ProjectType;
                var hasLimit = limits.TryGetValue(type.Id, out var limitInfo);
                var voteLimit = hasLimit ? limitInfo.VoteLimit : 0;
                var voteUsed = hasLimit ? limitInfo.VoteUsed : 0;
                var remaining = Math.Max(0, voteLimit - voteUsed);

                category = new PublicProjectCategoryModel
                {
                    ProjectTypeId = type.Id,
                    ProjectTypeName = type.Name,
                    ProjectTypeCode = type.Code,
                    VoteLimit = voteLimit,
                    VoteUsed = voteUsed,
                    RemainingVotes = remaining,
                    VotedProjectIds = new List<long>(),
                    Projects = new List<PublicProjectItemModel>()
                };
                categoryLookup[project.ProjectTypeId] = category;
                categories.Add(category);
            }

            if (votedIds.Contains(project.Id))
            {
                category.VotedProjectIds.Add(project.Id);
            }

            category.Projects.Add(new PublicProjectItemModel
            {
                Id = project.Id,
                Name = project.Name,
                TeamName = project.TeamName,
                Description = project.Description,
                PhotoUrl = project.PhotoUrl,
                ProjectTypeId = project.ProjectTypeId,
                ProjectTypeName = category.ProjectTypeName,
                VoteCounts = project.VoteCounts
            });
        }

        return categories;
    }

    private static int CompareProjectsByTypeAndId(
        TblProject left,
        TblProject right)
    {
        var typeCompare = left.ProjectTypeId.CompareTo(right.ProjectTypeId);
        if (typeCompare != 0)
        {
            return typeCompare;
        }

        return left.Id.CompareTo(right.Id);
    }
    #endregion
}
