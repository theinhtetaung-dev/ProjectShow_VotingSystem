using Microsoft.EntityFrameworkCore;
using VotingSystem.DataAccess.AppDbContextModels;
using VotingSystem.Shared;

namespace VotingSystem.Domain.Features.Event;

public class EventService : IEventService
{
    private readonly AppDbContext _dbContext;

    public EventService(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    #region Get Event List
    public async Task<Result<List<EventResponseModel>>> GetEventlist()
    {
        try
        {
            var events = await _dbContext.TblEvents
                .Where(x => !x.DeleteFlag)
                .ToListAsync();
            var resModel = new List<EventResponseModel>();

            foreach (var ev in events)
            {
                resModel.Add(new EventResponseModel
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
                    Status = ev.Status
                });
            }

            string message = events.Count == 0
                ? "No events found."
                : "Success";

            return Result<List<EventResponseModel>>.Success(resModel, message);
        }
        catch (Exception ex)
        {
            return Result<List<EventResponseModel>>.SystemError(ex.Message);
        }
    }
    #endregion

    #region Get Event By ID
    public async Task<Result<EventResponseModel>> GetEventByID(long id)
    {
        try
        {
            var _event = await _dbContext.TblEvents
                .FirstOrDefaultAsync(x => x.Id == id && !x.DeleteFlag);
            if (_event == null)
            {
                return Result<EventResponseModel>.NotFound("Item Not Found!");
            }

            var resModel = new EventResponseModel
            {
                Id = _event.Id,
                Name = _event.Name,
                Code = _event.Code,
                Description = _event.Description,
                EventStartAt = _event.EventStartAt,
                EventEndAt = _event.EventEndAt,
                VotingStartAt = _event.VotingStartAt,
                VotingEndAt = _event.VotingEndAt,
                ResultShowStartAt = _event.ResultShowStartAt,
                ResultShowEndAt = _event.ResultShowEndAt,
                Status = _event.Status
            };
            return Result<EventResponseModel>.Success(resModel, "Success");
        }
        catch (Exception ex)
        {
            return Result<EventResponseModel>.SystemError(ex.Message);
        }
    }
    #endregion

    #region Create Event
    public async Task<Result<EventResponseModel>> CreateEventAsync(EventCreateRequestModel request)
    {
        try
        {
            if (!request.Name.IsValidRequiredString(200))
            {
                return Result<EventResponseModel>
                    .ValidationError("Name is required and must not exceed 200 characters.");
            }

            if (!request.Description.IsValidOptionalString(1000))
            {
                return Result<EventResponseModel>
                    .ValidationError("Description must not exceed 1000 characters.");
            }

            if (!request.StartDate.IsHalfHourSlot())
            {
                return Result<EventResponseModel>
                    .ValidationError("Event dates and times must be on the hour or half-hour (:00 or :30).");
            }

            if (!request.EndDate.IsHalfHourSlot())
            {
                return Result<EventResponseModel>
                    .ValidationError("Event dates and times must be on the hour or half-hour (:00 or :30).");
            }

            if (!request.VotingStartAt.IsHalfHourSlot())
            {
                return Result<EventResponseModel>
                    .ValidationError("Event dates and times must be on the hour or half-hour (:00 or :30).");
            }

            if (!request.VotingEndAt.IsHalfHourSlot())
            {
                return Result<EventResponseModel>
                    .ValidationError("Event dates and times must be on the hour or half-hour (:00 or :30).");
            }

            if (request.ResultShowStartAt.HasValue &&
                !request.ResultShowStartAt.Value.IsHalfHourSlot())
            {
                return Result<EventResponseModel>
                    .ValidationError("Event dates and times must be on the hour or half-hour (:00 or :30).");
            }

            if (request.ResultShowEndAt.HasValue &&
                !request.ResultShowEndAt.Value.IsHalfHourSlot())
            {
                return Result<EventResponseModel>
                    .ValidationError("Event dates and times must be on the hour or half-hour (:00 or :30).");
            }

            if (!request.EndDate.IsValidEventDate(request.StartDate))
            {
                return Result<EventResponseModel>
                    .ValidationError("Event end date must be later than event start date.");
            }

            if (!request.VotingEndAt.IsValidVotingDate(request.VotingStartAt))
            {
                return Result<EventResponseModel>
                    .ValidationError("Voting end date must be later than voting start date.");
            }

            var isVotingInsideEvent = request.VotingStartAt.IsVotingInsideEvent(
                request.VotingEndAt,
                request.StartDate,
                request.EndDate);
            if (!isVotingInsideEvent)
            {
                return Result<EventResponseModel>
                    .ValidationError("Voting dates must be within the event date range.");
            }

            if (request.ResultShowStartAt.HasValue != request.ResultShowEndAt.HasValue)
            {
                return Result<EventResponseModel>
                    .ValidationError("Both result show dates are required when either one is entered.");
            }

            if (!request.ResultShowEndAt.IsValidResultShowDate(request.ResultShowStartAt))
            {
                return Result<EventResponseModel>
                    .ValidationError("Result show end date must be later than result show start date.");
            }

            if (!request.Code.IsValidRequiredString(100))
            {
                return Result<EventResponseModel>
                    .ValidationError("Code is required and must not exceed 100 characters.");
            }

            var codeExists = await _dbContext.TblEvents
                .AnyAsync(x => x.Code == request.Code);
            if (codeExists)
            {
                return Result<EventResponseModel>
                    .ValidationError("Event code already exists.");
            }

            var newEvent = new TblEvent
            {
                Name = request.Name,
                Code = request.Code,
                Description = request.Description,
                EventStartAt = request.StartDate,
                EventEndAt = request.EndDate,
                VotingStartAt = request.VotingStartAt,
                VotingEndAt = request.VotingEndAt,
                ResultShowStartAt = request.ResultShowStartAt,
                ResultShowEndAt = request.ResultShowEndAt,
                Status = Enums.EventStatus.Upcoming.ToString(),
                IsActive = true,
                DeleteFlag = false,
                CreatedAt = DateTime.UtcNow
            };
            _dbContext.TblEvents.Add(newEvent);
            await _dbContext.SaveChangesAsync();

            var resModel = new EventResponseModel
            {
                Id = newEvent.Id,
                Name = newEvent.Name,
                Code = newEvent.Code,
                Description = newEvent.Description,
                EventStartAt = newEvent.EventStartAt,
                EventEndAt = newEvent.EventEndAt,
                VotingStartAt = newEvent.VotingStartAt,
                VotingEndAt = newEvent.VotingEndAt,
                ResultShowStartAt = newEvent.ResultShowStartAt,
                ResultShowEndAt = newEvent.ResultShowEndAt,
                Status = newEvent.Status
            };
            return Result<EventResponseModel>
                .Success(resModel, "Event created successfully.");
        }
        catch (Exception ex)
        {
            return Result<EventResponseModel>.SystemError(ex.Message);
        }
    }
    #endregion

    #region Update Event
    public async Task<Result<EventResponseModel>> UpdateEvent(EventUpdateRequestModel request)
    {
        try
        {
            var _event = await _dbContext.TblEvents
                .FirstOrDefaultAsync(x => x.Id == request.Id && !x.DeleteFlag);
            if (_event == null)
            {
                return Result<EventResponseModel>.NotFound("Item Not Found!");
            }

            var eventStatus = request.Status.ToEventStatus();
            if (request.Name != null &&
                !request.Name.IsValidRequiredString(200))
            {
                return Result<EventResponseModel>
                    .ValidationError("Name is required and must not exceed 200 characters.");
            }

            if (request.Description != null &&
                !request.Description.IsValidOptionalString(1000))
            {
                return Result<EventResponseModel>
                    .ValidationError("Description must not exceed 1000 characters.");
            }

            if (request.StartDate.HasValue &&
                !request.StartDate.Value.IsHalfHourSlot())
            {
                return Result<EventResponseModel>
                    .ValidationError("Event dates and times must be on the hour or half-hour (:00 or :30).");
            }

            if (request.EndDate.HasValue &&
                !request.EndDate.Value.IsHalfHourSlot())
            {
                return Result<EventResponseModel>
                    .ValidationError("Event dates and times must be on the hour or half-hour (:00 or :30).");
            }

            if (request.VotingStartAt.HasValue &&
                !request.VotingStartAt.Value.IsHalfHourSlot())
            {
                return Result<EventResponseModel>
                    .ValidationError("Event dates and times must be on the hour or half-hour (:00 or :30).");
            }

            if (request.VotingEndAt.HasValue &&
                !request.VotingEndAt.Value.IsHalfHourSlot())
            {
                return Result<EventResponseModel>
                    .ValidationError("Event dates and times must be on the hour or half-hour (:00 or :30).");
            }

            if (request.ResultShowStartAt.HasValue &&
                !request.ResultShowStartAt.Value.IsHalfHourSlot())
            {
                return Result<EventResponseModel>
                    .ValidationError("Event dates and times must be on the hour or half-hour (:00 or :30).");
            }

            if (request.ResultShowEndAt.HasValue &&
                !request.ResultShowEndAt.Value.IsHalfHourSlot())
            {
                return Result<EventResponseModel>
                    .ValidationError("Event dates and times must be on the hour or half-hour (:00 or :30).");
            }

            var eventStartAt = request.StartDate ?? _event.EventStartAt;
            var eventEndAt = request.EndDate ?? _event.EventEndAt;
            var hasEventDateUpdate = request.StartDate.HasValue ||
                request.EndDate.HasValue;
            if (hasEventDateUpdate &&
                !eventEndAt.IsValidEventDate(eventStartAt))
            {
                return Result<EventResponseModel>
                    .ValidationError("Event end date must be later than event start date.");
            }

            var votingStartAt = request.VotingStartAt ?? _event.VotingStartAt;
            var votingEndAt = request.VotingEndAt ?? _event.VotingEndAt;
            var hasVotingDateUpdate = request.VotingStartAt.HasValue ||
                request.VotingEndAt.HasValue;
            if (hasVotingDateUpdate &&
                !votingEndAt.IsValidVotingDate(votingStartAt))
            {
                return Result<EventResponseModel>
                    .ValidationError("Voting end date must be later than voting start date.");
            }

            var hasScheduleUpdate = request.StartDate.HasValue ||
                request.EndDate.HasValue ||
                request.VotingStartAt.HasValue ||
                request.VotingEndAt.HasValue;
            var isVotingInsideEvent = votingStartAt.IsVotingInsideEvent(
                votingEndAt,
                eventStartAt,
                eventEndAt);
            if (hasScheduleUpdate &&
                !isVotingInsideEvent)
            {
                return Result<EventResponseModel>
                    .ValidationError("Voting dates must be within the event date range.");
            }

            var resultShowStartAt = request.ResultShowStartAt ?? _event.ResultShowStartAt;
            var resultShowEndAt = request.ResultShowEndAt ?? _event.ResultShowEndAt;
            var hasResultShowUpdate = request.ResultShowStartAt.HasValue ||
                request.ResultShowEndAt.HasValue;
            if (hasResultShowUpdate &&
                resultShowStartAt.HasValue != resultShowEndAt.HasValue)
            {
                return Result<EventResponseModel>
                    .ValidationError("Both result show dates are required when either one is entered.");
            }

            if (hasResultShowUpdate &&
                !resultShowEndAt.IsValidResultShowDate(resultShowStartAt))
            {
                return Result<EventResponseModel>
                    .ValidationError("Result show end date must be later than result show start date.");
            }

            if (request.Status != null &&
                !eventStatus.IsValidEventStatus())
            {
                return Result<EventResponseModel>
                    .ValidationError("Status must be Upcoming, Active, Ended, or Published.");
            }

            if (request.Code != null &&
                !request.Code.IsValidRequiredString(100))
            {
                return Result<EventResponseModel>
                    .ValidationError("Code is required and must not exceed 100 characters.");
            }

            var codeExists = await _dbContext.TblEvents
                .AnyAsync(x => x.Code == request.Code && x.Id != request.Id);
            if (request.Code != null &&
                codeExists)
            {
                return Result<EventResponseModel>
                    .ValidationError("Event code already exists.");
            }

            if (request.Name != null)
            {
                _event.Name = request.Name;
            }

            if (request.Code != null)
            {
                _event.Code = request.Code;
            }

            if (request.Description != null)
            {
                _event.Description = request.Description;
            }

            if (request.StartDate.HasValue)
            {
                _event.EventStartAt = request.StartDate.Value;
            }

            if (request.EndDate.HasValue)
            {
                _event.EventEndAt = request.EndDate.Value;
            }

            if (request.VotingStartAt.HasValue)
            {
                _event.VotingStartAt = request.VotingStartAt.Value;
            }

            if (request.VotingEndAt.HasValue)
            {
                _event.VotingEndAt = request.VotingEndAt.Value;
            }

            if (request.ResultShowStartAt.HasValue)
            {
                _event.ResultShowStartAt = request.ResultShowStartAt.Value;
            }

            if (request.ResultShowEndAt.HasValue)
            {
                _event.ResultShowEndAt = request.ResultShowEndAt.Value;
            }

            if (request.Status != null)
            {
                _event.Status = eventStatus!.Value.ToString();
            }

            var hasUpdates = request.Name != null ||
                request.Code != null ||
                request.Description != null ||
                request.StartDate.HasValue ||
                request.EndDate.HasValue ||
                request.VotingStartAt.HasValue ||
                request.VotingEndAt.HasValue ||
                request.ResultShowStartAt.HasValue ||
                request.ResultShowEndAt.HasValue ||
                request.Status != null;
            if (hasUpdates)
            {
                _event.ModifiedAt = DateTime.UtcNow;
                await _dbContext.SaveChangesAsync();
            }

            var resModel = new EventResponseModel
            {
                Id = _event.Id,
                Name = _event.Name,
                Code = _event.Code,
                Description = _event.Description,
                EventStartAt = _event.EventStartAt,
                EventEndAt = _event.EventEndAt,
                VotingStartAt = _event.VotingStartAt,
                VotingEndAt = _event.VotingEndAt,
                ResultShowStartAt = _event.ResultShowStartAt,
                ResultShowEndAt = _event.ResultShowEndAt,
                Status = _event.Status
            };

            return Result<EventResponseModel>
                .Success(resModel, "Event updated successfully.");
        }
        catch (Exception ex)
        {
            return Result<EventResponseModel>.SystemError(ex.Message);
        }
    }
    #endregion

    #region Event Dashboard
    public async Task<Result<EventDashboardResponseModel>> GetEventDashboard(long id)
    {
        try
        {
            var eventModel = await _dbContext.TblEvents
                .AsNoTracking()
                .Where(ev => ev.Id == id && !ev.DeleteFlag)
                .Select(ev => new EventResponseModel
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
                    IsActive = ev.IsActive
                })
                .FirstOrDefaultAsync();

            if (eventModel == null)
            {
                return Result<EventDashboardResponseModel>.NotFound("Event not found.");
            }

            var eventUsers = await _dbContext.TblUserEvents
                .AsNoTracking()
                .Where(item =>
                    item.EventId == id &&
                    item.IsActive &&
                    !item.DeleteFlag)
                .Select(item => new EventPersonResponseModel
                {
                    UserId = item.UserId,
                    UserEventId = item.Id,
                    Name = item.User.Name,
                    Email = item.User.Email,
                    Role = item.User.Role.Name,
                    AssignmentType = "User",
                    AccessStatus = item.AccessStatus,
                    AssignedAt = item.AssignedAt,
                    EmailSent = item.EmailSent,
                    EmailSentAt = item.EmailSentAt
                })
                .ToListAsync();

            var eventAdmins = await _dbContext.TblAdminEvents
                .AsNoTracking()
                .Where(item =>
                    item.EventId == id &&
                    item.IsActive &&
                    !item.DeleteFlag)
                .Select(item => new EventPersonResponseModel
                {
                    UserId = item.AdminUserId,
                    Name = item.AdminUser.Name,
                    Email = item.AdminUser.Email,
                    Role = item.AdminUser.Role.Name,
                    AssignmentType = "Admin",
                    AssignedAt = item.AssignedAt
                })
                .ToListAsync();

            var availableUsers = await _dbContext.TblUsers
                .AsNoTracking()
                .Where(user =>
                    user.IsActive &&
                    !user.DeleteFlag &&
                    user.Role.Name == "User" &&
                    !user.TblUserEventUsers.Any(item =>
                        item.EventId == id &&
                        !item.DeleteFlag))
                .OrderBy(user => user.Name)
                .Select(user => new EventUserOptionResponseModel
                {
                    Id = user.Id,
                    Name = user.Name,
                    Email = user.Email,
                    Role = user.Role.Name
                })
                .ToListAsync();

            var availableAdmins = await _dbContext.TblUsers
                .AsNoTracking()
                .Where(user =>
                    user.IsActive &&
                    !user.DeleteFlag &&
                    (user.Role.Name == "Admin" ||
                        user.Role.Name == "SuperAdmin") &&
                    !user.TblAdminEventAdminUsers.Any(item =>
                        item.EventId == id &&
                        !item.DeleteFlag))
                .OrderBy(user => user.Name)
                .Select(user => new EventUserOptionResponseModel
                {
                    Id = user.Id,
                    Name = user.Name,
                    Email = user.Email,
                    Role = user.Role.Name
                })
                .ToListAsync();

            var projectTypes = await _dbContext.TblProjectTypes
                .AsNoTracking()
                .Where(type => type.IsActive && !type.DeleteFlag)
                .OrderBy(type => type.Name)
                .Select(type => new EventProjectTypeResponseModel
                {
                    Id = type.Id,
                    Name = type.Name
                })
                .ToListAsync();

            var activeParticipants = await _dbContext.TblUserEvents
                .AsNoTracking()
                .Where(userEvent =>
                    userEvent.EventId == id &&
                    userEvent.IsActive &&
                    !userEvent.DeleteFlag)
                .OrderBy(userEvent => userEvent.User.Name)
                .Select(userEvent => new
                {
                    userEvent.Id,
                    userEvent.UserId,
                    UserName = userEvent.User.Name
                })
                .ToListAsync();

            var participantIds = new List<long>();
            foreach (var participant in activeParticipants)
            {
                participantIds.Add(participant.Id);
            }

            var limitRows = await _dbContext.TblVotingLimits
                .AsNoTracking()
                .Where(limit =>
                    participantIds.Contains(limit.UserEventId) &&
                    !limit.DeleteFlag)
                .ToListAsync();

            var limitLookup = new Dictionary<(long, int), TblVotingLimit>();
            foreach (var limitRow in limitRows)
            {
                var key = (limitRow.UserEventId, limitRow.ProjectTypeId);
                limitLookup[key] = limitRow;
            }

            var allocations = new List<EventVotingAllocationResponseModel>();
            foreach (var participant in activeParticipants)
            {
                var tracks = new List<EventTrackAllocationResponseModel>();
                var distinctLimits = new HashSet<int>();
                var maxVoteLimit = 0;
                var maxVoteUsed = 0;

                foreach (var projectType in projectTypes)
                {
                    limitLookup.TryGetValue((participant.Id, projectType.Id), out var limit);
                    var voteLimit = limit?.VoteLimit ?? 0;
                    var voteUsed = limit?.VoteUsed ?? 0;

                    if (tracks.Count == 0 ||
                        voteLimit > maxVoteLimit)
                    {
                        maxVoteLimit = voteLimit;
                    }

                    if (tracks.Count == 0 ||
                        voteUsed > maxVoteUsed)
                    {
                        maxVoteUsed = voteUsed;
                    }

                    distinctLimits.Add(voteLimit);
                    tracks.Add(new EventTrackAllocationResponseModel
                    {
                        ProjectTypeId = projectType.Id,
                        ProjectTypeName = projectType.Name,
                        VoteLimit = voteLimit,
                        VoteUsed = voteUsed,
                        VoteRemaining = Math.Max(0, voteLimit - voteUsed)
                    });
                }

                allocations.Add(new EventVotingAllocationResponseModel
                {
                    UserEventId = participant.Id,
                    UserId = participant.UserId,
                    UserName = participant.UserName,
                    VoteLimit = maxVoteLimit,
                    MaxVoteUsed = maxVoteUsed,
                    HasMixedLimits = distinctLimits.Count > 1,
                    Tracks = tracks
                });
            }

            var projects = await _dbContext.TblProjects
                .AsNoTracking()
                .Where(project =>
                    project.EventId == id &&
                    !project.DeleteFlag &&
                    !project.ProjectType.DeleteFlag)
                .OrderBy(project => project.Name)
                .Select(project => new EventProjectResponseModel
                {
                    Id = project.Id,
                    Name = project.Name,
                    TeamName = project.TeamName,
                    Description = project.Description,
                    PhotoUrl = project.PhotoUrl,
                    ProjectTypeName = project.ProjectType.Name,
                    Status = project.Event.Status,
                    VoteCounts = project.VoteCounts
                })
                .ToListAsync();

            eventUsers.AddRange(eventAdmins);
            eventUsers.Sort(CompareEventPeople);

            var dashboard = new EventDashboardResponseModel
            {
                Event = eventModel,
                People = eventUsers,
                AvailableUsers = availableUsers,
                AvailableAdmins = availableAdmins,
                VotingAllocations = allocations,
                Projects = projects,
                ProjectTypes = projectTypes
            };

            return Result<EventDashboardResponseModel>.Success(dashboard);
        }
        catch (Exception ex)
        {
            return Result<EventDashboardResponseModel>.SystemError(ex.Message);
        }
    }
    #endregion

    #region Delete Event
    public async Task<Result<EventResponseModel>> DeleteEvent(long id)
    {
        try
        {
            var _event = await _dbContext.TblEvents
                .FirstOrDefaultAsync(x => x.Id == id && !x.DeleteFlag);
            if (_event == null)
            {
                return Result<EventResponseModel>.NotFound("Item Not Found!");
            }

            _event.DeleteFlag = true;
            _event.IsActive = false;
            _event.ModifiedAt = DateTime.UtcNow;
            await _dbContext.SaveChangesAsync();

            return Result<EventResponseModel>
                .DeleteSuccess("Event deleted successfully.");
        }
        catch (Exception ex)
        {
            return Result<EventResponseModel>.SystemError(ex.Message);
        }
    }
    #endregion

    private static int CompareEventPeople(
        EventPersonResponseModel left,
        EventPersonResponseModel right)
    {
        return string.Compare(left.Name, right.Name, StringComparison.Ordinal);
    }
}
