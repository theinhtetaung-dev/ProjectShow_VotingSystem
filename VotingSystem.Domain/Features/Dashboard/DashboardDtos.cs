namespace VotingSystem.Domain.Features.Dashboard;

public class DashboardSummaryResponseModel
{
    public bool IsScopedToAssignedEvents { get; set; }
    public int? EventCount { get; set; }
    public int? ProjectCount { get; set; }
    public int? VoteCount { get; set; }
    public int? ResultCount { get; set; }
    public List<DashboardTopProjectModel> TopProjects { get; set; } = [];
    public List<DashboardCategoryCountModel> Categories { get; set; } = [];
    public DashboardWorkflowModel Workflow { get; set; } = new();
}

public class DashboardTopProjectModel
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string ProjectTypeName { get; set; } = string.Empty;
    public string EventCode { get; set; } = string.Empty;
    public int VoteCounts { get; set; }
}

public class DashboardCategoryCountModel
{
    public string ProjectTypeName { get; set; } = string.Empty;
    public int ProjectCount { get; set; }
}

public class DashboardWorkflowModel
{
    public bool HasEvents { get; set; }
    public bool HasRegistrations { get; set; }
    public bool HasVotingActivity { get; set; }
    public bool HasPublishedResults { get; set; }
}
