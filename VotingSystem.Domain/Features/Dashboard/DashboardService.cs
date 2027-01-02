using Microsoft.EntityFrameworkCore;
using VotingSystem.DataAccess.AppDbContextModels;
using VotingSystem.Shared;

namespace VotingSystem.Domain.Features.Dashboard;

public class DashboardService : IDashboardService
{
    private readonly AppDbContext _dbContext;

    public DashboardService(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<Result<DashboardSummaryResponseModel>> GetSummaryAsync(
        long userId,
        IReadOnlySet<string> permissions,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (!userId.IsPositive())
            {
                return Result<DashboardSummaryResponseModel>
                    .ValidationError("Invalid authenticated user.");
            }

            var roleName = await _dbContext.TblUsers
                .AsNoTracking()
                .Where(u =>
                    u.Id == userId &&
                    u.IsActive &&
                    !u.DeleteFlag &&
                    u.Role.IsActive &&
                    !u.Role.DeleteFlag)
                .Select(u => u.Role.Name)
                .FirstOrDefaultAsync(cancellationToken);

            if (roleName == null)
            {
                return Result<DashboardSummaryResponseModel>
                    .ValidationError("Authenticated user is not active.");
            }

            var isSuperAdmin = string.Equals(roleName, "SuperAdmin", StringComparison.OrdinalIgnoreCase);
            var isAdmin = string.Equals(roleName, "Admin", StringComparison.OrdinalIgnoreCase);

            var eventsQuery = _dbContext.TblEvents
                .AsNoTracking()
                .Where(e => !e.DeleteFlag);

            var projectsQuery = _dbContext.TblProjects
                .AsNoTracking()
                .Where(p =>
                    !p.DeleteFlag &&
                    !p.Event.DeleteFlag &&
                    !p.ProjectType.DeleteFlag);

            var votesQuery = _dbContext.TblVotes
                .AsNoTracking()
                .Where(v =>
                    !v.Project.DeleteFlag &&
                    !v.Project.Event.DeleteFlag &&
                    !v.UserEvent.DeleteFlag);

            var resultsQuery = _dbContext.TblResults
                .AsNoTracking()
                .Where(r =>
                    !r.DeleteFlag &&
                    !r.Event.DeleteFlag &&
                    !r.Project.DeleteFlag);

            var participantsQuery = _dbContext.TblUserEvents
                .AsNoTracking()
                .Where(ue => !ue.DeleteFlag && !ue.Event.DeleteFlag);

            if (isAdmin)
            {
                var assignedEventIds = _dbContext.TblAdminEvents
                    .AsNoTracking()
                    .Where(ae =>
                        ae.AdminUserId == userId &&
                        ae.IsActive &&
                        !ae.DeleteFlag)
                    .Select(ae => ae.EventId);

                eventsQuery = eventsQuery.Where(e => assignedEventIds.Contains(e.Id));
                projectsQuery = projectsQuery.Where(p => assignedEventIds.Contains(p.EventId));
                votesQuery = votesQuery.Where(v => assignedEventIds.Contains(v.Project.EventId));
                resultsQuery = resultsQuery.Where(r => assignedEventIds.Contains(r.EventId));
                participantsQuery = participantsQuery.Where(ue => assignedEventIds.Contains(ue.EventId));
            }
            else if (!isSuperAdmin)
            {
                var participantEventIds = _dbContext.TblUserEvents
                    .AsNoTracking()
                    .Where(ue =>
                        ue.UserId == userId &&
                        ue.IsActive &&
                        !ue.DeleteFlag)
                    .Select(ue => ue.EventId);

                eventsQuery = eventsQuery.Where(e => participantEventIds.Contains(e.Id));
                projectsQuery = projectsQuery.Where(p => participantEventIds.Contains(p.EventId));
                votesQuery = votesQuery.Where(v => v.UserEvent.UserId == userId);
                resultsQuery = resultsQuery.Where(r => participantEventIds.Contains(r.EventId));
                participantsQuery = participantsQuery.Where(ue => ue.UserId == userId);
            }

            var canViewEvents = permissions.Contains(Permissions.EventView);
            var canViewProjects = permissions.Contains(Permissions.ProjectView);
            var canViewVotings = permissions.Contains(Permissions.VotingView);
            var canViewResults = permissions.Contains(Permissions.ResultView);

            int? eventCount = canViewEvents
                ? await eventsQuery.CountAsync(cancellationToken)
                : null;
            int? projectCount = canViewProjects
                ? await projectsQuery.CountAsync(cancellationToken)
                : null;
            int? voteCount = canViewVotings
                ? await votesQuery.CountAsync(cancellationToken)
                : null;
            int? resultCount = canViewResults
                ? await resultsQuery.CountAsync(cancellationToken)
                : null;

            List<DashboardTopProjectModel> topProjects = [];
            List<DashboardCategoryCountModel> categories = [];

            if (canViewProjects)
            {
                topProjects = await projectsQuery
                    .OrderByDescending(p => p.VoteCounts)
                    .ThenBy(p => p.Name)
                    .Take(5)
                    .Select(p => new DashboardTopProjectModel
                    {
                        Id = p.Id,
                        Name = p.Name,
                        ProjectTypeName = p.ProjectType.Name,
                        EventCode = p.Event.Code,
                        VoteCounts = p.VoteCounts
                    })
                    .ToListAsync(cancellationToken);

                categories = await projectsQuery
                    .GroupBy(p => p.ProjectType.Name)
                    .Select(g => new DashboardCategoryCountModel
                    {
                        ProjectTypeName = g.Key,
                        ProjectCount = g.Count()
                    })
                    .OrderByDescending(c => c.ProjectCount)
                    .ThenBy(c => c.ProjectTypeName)
                    .ToListAsync(cancellationToken);
            }

            var now = DateTime.Now;
            var hasEvents = await eventsQuery.AnyAsync(cancellationToken);

            var hasRegistrations = false;
            var hasVotingActivity = false;
            var hasPublishedResults = false;
            if (hasEvents)
            {
                var hasProjects = await projectsQuery.AnyAsync(cancellationToken);
                if (hasProjects)
                {
                    hasRegistrations = true;
                }
                else
                {
                    hasRegistrations = await participantsQuery.AnyAsync(cancellationToken);
                }

                var hasVotes = await votesQuery.AnyAsync(cancellationToken);
                if (hasVotes)
                {
                    hasVotingActivity = true;
                }
                else
                {
                    hasVotingActivity = await eventsQuery.AnyAsync(
                        e => e.IsActive &&
                            (e.Status == "Active" ||
                                (e.VotingStartAt <= now &&
                                    now <= e.VotingEndAt)),
                        cancellationToken);
                }

                var hasPublishedResultRows = await resultsQuery.AnyAsync(
                    r => r.PublishedAt != null,
                    cancellationToken);
                if (hasPublishedResultRows)
                {
                    hasPublishedResults = true;
                }
                else
                {
                    hasPublishedResults = await eventsQuery.AnyAsync(
                        e => e.Status == "Published",
                        cancellationToken);
                }
            }

            var summary = new DashboardSummaryResponseModel
            {
                IsScopedToAssignedEvents = isAdmin,
                EventCount = eventCount,
                ProjectCount = projectCount,
                VoteCount = voteCount,
                ResultCount = resultCount,
                TopProjects = topProjects,
                Categories = categories,
                Workflow = new DashboardWorkflowModel
                {
                    HasEvents = hasEvents,
                    HasRegistrations = hasRegistrations,
                    HasVotingActivity = hasVotingActivity,
                    HasPublishedResults = hasPublishedResults
                }
            };

            return Result<DashboardSummaryResponseModel>.Success(summary);
        }
        catch (Exception ex)
        {
            return Result<DashboardSummaryResponseModel>.SystemError(ex.Message);
        }
    }
}
