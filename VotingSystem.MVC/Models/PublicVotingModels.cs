using System.ComponentModel.DataAnnotations;

namespace VotingSystem.MVC.Models;

public class PublicEventLookupModel
{
    [Required(ErrorMessage = "Please enter an event code.")]
    [StringLength(100)]
    public string EventCode { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please enter your email address.")]
    [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
    [StringLength(255)]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please enter your access code.")]
    [StringLength(256)]
    public string AccessCode { get; set; } = string.Empty;
}

public class PublicProjectItemModel
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int ProjectTypeId { get; set; }
    public string ProjectTypeName { get; set; } = string.Empty;
    public int VoteCounts { get; set; }
}

public class PublicProjectCategoryModel
{
    public int ProjectTypeId { get; set; }
    public string ProjectTypeName { get; set; } = string.Empty;
    public string ProjectTypeCode { get; set; } = string.Empty;
    public int VoteLimit { get; set; }
    public int VoteUsed { get; set; }
    public int RemainingVotes { get; set; }
    public List<long> VotedProjectIds { get; set; } = [];
    public List<PublicProjectItemModel> Projects { get; set; } = [];
}

public class PublicEventShowcaseResponseModel
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DateTime EventStartAt { get; set; }
    public DateTime EventEndAt { get; set; }
    public DateTime VotingStartAt { get; set; }
    public DateTime VotingEndAt { get; set; }
    public DateTime? ResultShowStartAt { get; set; }
    public DateTime? ResultShowEndAt { get; set; }
    public string Status { get; set; } = string.Empty;
    public bool IsVotingOpen { get; set; }
    public List<PublicProjectCategoryModel> Categories { get; set; } = [];
}

public class PublicVoteRecordModel
{
    public long VoteId { get; set; }
    public long ProjectId { get; set; }
    public string ProjectName { get; set; } = string.Empty;
    public int ProjectTypeId { get; set; }
    public string ProjectTypeName { get; set; } = string.Empty;
    public DateTime VotedAt { get; set; }
}

public class PublicVoterSessionResponseModel
{
    public long UserId { get; set; }
    public long UserEventId { get; set; }
    public string ParticipantName { get; set; } = string.Empty;
    public string ParticipantEmail { get; set; } = string.Empty;
    public long EventId { get; set; }
    public string EventName { get; set; } = string.Empty;
    public string EventCode { get; set; } = string.Empty;
    public string EventStatus { get; set; } = string.Empty;
    public bool IsVotingOpen { get; set; }
    public bool IsAccessExpired { get; set; }
    public DateTime EventStartAt { get; set; }
    public DateTime EventEndAt { get; set; }
    public DateTime VotingStartAt { get; set; }
    public DateTime VotingEndAt { get; set; }
    public DateTime AccessExpiresAt { get; set; }
    public string AccessStatus { get; set; } = string.Empty;
    public int TotalVoteLimit { get; set; }
    public int TotalVoteUsed { get; set; }
    public int TotalRemainingVotes { get; set; }
    public List<PublicProjectCategoryModel> Categories { get; set; } = [];
    public List<PublicVoteRecordModel> VoteRecords { get; set; } = [];
}

public class PublicVotedProjectSummaryModel
{
    public long ProjectId { get; set; }
    public string ProjectName { get; set; } = string.Empty;
    public string ProjectTypeName { get; set; } = string.Empty;
}

public class PublicBallotSubmitResponseModel
{
    public string ParticipantName { get; set; } = string.Empty;
    public string ParticipantEmail { get; set; } = string.Empty;
    public string EventName { get; set; } = string.Empty;
    public string EventCode { get; set; } = string.Empty;
    public int VotesRecorded { get; set; }
    public DateTime VotedAt { get; set; }
    public List<PublicVotedProjectSummaryModel> VotedProjects { get; set; } = [];
    public List<PublicProjectCategoryModel> Categories { get; set; } = [];
}

public class PublicBallotReviewGroup
{
    public PublicProjectCategoryModel Category { get; set; } = null!;
    public List<PublicProjectItemModel> SelectedProjects { get; set; } = [];
}

public class PublicBallotWizardViewModel
{
    public PublicVoterSessionResponseModel Session { get; set; } = null!;
    public int StepIndex { get; set; }
    public PublicProjectCategoryModel? CurrentCategory { get; set; }
    public Dictionary<int, List<long>> SelectedByType { get; set; } = new();
    public List<PublicBallotReviewGroup> ReviewGroups { get; set; } = [];
    public int TotalSelectedCount { get; set; }
}
