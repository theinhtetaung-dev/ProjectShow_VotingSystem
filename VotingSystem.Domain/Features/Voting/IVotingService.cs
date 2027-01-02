using VotingSystem.Shared;

namespace VotingSystem.Domain.Features.Voting;

public interface IVotingService
{
    Task<Result<List<VotingResponseModel>>> GetVotinglist();
    Task<Result<VoteResponseModel>> VoteAsync(
        VoteRequestModel request,
        long authenticatedUserId);
    Task<Result<VotingLimitResponseModel>> UpdateVotingLimitAsync(VotingLimitUpdateRequestModel request);
    Task<Result<PublicEventShowcaseResponseModel>> GetPublicEventByCodeAsync(
        string eventCode,
        CancellationToken cancellationToken = default);
    Task<Result<PublicVoterSessionResponseModel>> VerifyPublicAccessAsync(
        PublicAccessVerifyRequestModel request,
        CancellationToken cancellationToken = default);
    Task<Result<PublicBallotSubmitResponseModel>> SubmitPublicBallotAsync(
        PublicBallotSubmitRequestModel request,
        CancellationToken cancellationToken = default);
}
