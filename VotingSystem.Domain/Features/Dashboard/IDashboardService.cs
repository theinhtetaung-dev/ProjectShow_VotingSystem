using VotingSystem.Shared;

namespace VotingSystem.Domain.Features.Dashboard;

public interface IDashboardService
{
    Task<Result<DashboardSummaryResponseModel>> GetSummaryAsync(
        long userId,
        IReadOnlySet<string> permissions,
        CancellationToken cancellationToken = default);
}
