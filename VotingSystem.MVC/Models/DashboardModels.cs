namespace VotingSystem.MVC.Models;

public class DashboardSummaryViewModel
{
    public bool IsScopedToAssignedEvents { get; set; }
    public int? EventCount { get; set; }
    public int? ProjectCount { get; set; }
    public int? VoteCount { get; set; }
    public int? ResultCount { get; set; }
    public List<DashboardTopProjectViewModel> TopProjects { get; set; } = [];
    public List<DashboardCategoryCountViewModel> Categories { get; set; } = [];
    public DashboardWorkflowViewModel Workflow { get; set; } = new();
}

public class DashboardTopProjectViewModel
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string ProjectTypeName { get; set; } = string.Empty;
    public string EventCode { get; set; } = string.Empty;
    public int VoteCounts { get; set; }
}

public class DashboardCategoryCountViewModel
{
    public string ProjectTypeName { get; set; } = string.Empty;
    public int ProjectCount { get; set; }
}

public class DashboardWorkflowViewModel
{
    public bool HasEvents { get; set; }
    public bool HasRegistrations { get; set; }
    public bool HasVotingActivity { get; set; }
    public bool HasPublishedResults { get; set; }
}
