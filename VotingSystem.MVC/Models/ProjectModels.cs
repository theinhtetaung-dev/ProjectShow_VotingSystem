using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace VotingSystem.MVC.Models;

public abstract class ProjectRequestBase
{
    [Range(1, long.MaxValue)]
    public long EventId { get; set; }

    [Range(1, int.MaxValue)]
    public int ProjectTypeId { get; set; }

    [Required]
    [StringLength(200)]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Team name is required.")]
    [StringLength(200)]
    [Display(Name = "Team name")]
    public string TeamName { get; set; } = string.Empty;

    [StringLength(1000)]
    public string? Description { get; set; }
}

public class ProjectCreateRequestModel : ProjectRequestBase
{
    [Required(ErrorMessage = "Please upload a project photo.")]
    [Display(Name = "Project photo")]
    public IFormFile? PhotoFile { get; set; }
}

public class ProjectUpdateRequestModel : ProjectRequestBase
{
    public long Id { get; set; }
    public long? ExpectedEventId { get; set; }
    public string? ExistingPhotoUrl { get; set; }

    [Display(Name = "Project photo")]
    public IFormFile? PhotoFile { get; set; }
}

public class ProjectResponseModel
{
    public long Id { get; set; }
    public long EventId { get; set; }
    public int ProjectTypeId { get; set; }
    public string EventCode { get; set; } = string.Empty;
    public string ProjectTypeName { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? TeamName { get; set; }
    public string? Description { get; set; }
    public string? PhotoUrl { get; set; }
    public int VoteCounts { get; set; }
}
