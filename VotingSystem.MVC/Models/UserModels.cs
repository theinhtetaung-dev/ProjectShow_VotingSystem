using System.ComponentModel.DataAnnotations;

namespace VotingSystem.MVC.Models;

public class UserCreateRequestModel
{
    [Required]
    [EmailAddress]
    [StringLength(255)]
    public string Email { get; set; } = string.Empty;

    [Required]
    [StringLength(150)]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please select a role.")]
    [Range(1, int.MaxValue, ErrorMessage = "Please select a role.")]
    public int RoleId { get; set; }
}

public class UserUpdateRequestModel : UserCreateRequestModel
{
    public long Id { get; set; }
}

public class UserResponseModel
{
    public long Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int RoleId { get; set; }
    public string RoleName { get; set; } = string.Empty;
}

public class AssignUserToEventRequestModel
{
    public long UserId { get; set; }
    public long EventId { get; set; }

    [Required]
    public string EventPasswordHash { get; set; } = string.Empty;

    public DateTime PasswordExpiresAt { get; set; }
    public long? AssignedBy { get; set; }
}

public class RemoveUserFromEventRequestModel
{
    public long UserId { get; set; }
    public long EventId { get; set; }
    public long? RemovedBy { get; set; }
}

public class AssignAdminToEventRequestModel
{
    public long AdminUserId { get; set; }
    public long EventId { get; set; }
    public long? AssignedBy { get; set; }
}

public class RemoveAdminFromEventRequestModel
{
    public long AdminUserId { get; set; }
    public long EventId { get; set; }
}
