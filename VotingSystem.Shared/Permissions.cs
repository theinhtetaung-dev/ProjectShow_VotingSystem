namespace VotingSystem.Shared;

public sealed class PermissionDefinition
{
    public string Name { get; }
    public string Description { get; }
    public string[] DefaultRoles { get; }

    public PermissionDefinition(
        string name,
        string description,
        params string[] defaultRoles)
    {
        Name = name;
        Description = description;
        DefaultRoles = defaultRoles;
    }
}

public static class Permissions
{
    public const string EventView = "Event.View";
    public const string EventCreate = "Event.Create";
    public const string EventUpdate = "Event.Update";
    public const string EventDelete = "Event.Delete";

    public const string ProjectView = "Project.View";
    public const string ProjectCreate = "Project.Create";
    public const string ProjectUpdate = "Project.Update";
    public const string ProjectDelete = "Project.Delete";

    public const string ProjectTypeView = "ProjectType.View";
    public const string ProjectTypeCreate = "ProjectType.Create";
    public const string ProjectTypeUpdate = "ProjectType.Update";
    public const string ProjectTypeDelete = "ProjectType.Delete";

    public const string UserView = "User.View";
    public const string UserCreate = "User.Create";
    public const string UserUpdate = "User.Update";
    public const string UserDelete = "User.Delete";
    public const string UserAssignEvent = "User.AssignEvent";
    public const string UserAssignAdmin = "User.AssignAdmin";

    public const string RoleView = "Role.View";
    public const string RoleCreate = "Role.Create";
    public const string RoleUpdate = "Role.Update";
    public const string RoleDelete = "Role.Delete";

    public const string PermissionView = "Permission.View";
    public const string PermissionCreate = "Permission.Create";
    public const string PermissionUpdate = "Permission.Update";
    public const string PermissionDelete = "Permission.Delete";

    public const string RolePermissionView = "RolePermission.View";
    public const string RolePermissionAssign = "RolePermission.Assign";
    public const string RolePermissionRemove = "RolePermission.Remove";

    public const string EmailAccountView = "EmailAccount.View";
    public const string EmailAccountCreate = "EmailAccount.Create";
    public const string EmailAccountUpdate = "EmailAccount.Update";
    public const string EmailAccountDelete = "EmailAccount.Delete";

    public const string EmailSend = "Email.Send";

    public const string VotingView = "Voting.View";
    public const string VotingCast = "Voting.Cast";
    public const string VotingUpdateLimit = "Voting.UpdateLimit";

    public const string ResultView = "Result.View";
    public const string ResultCreate = "Result.Create";
    public const string ResultUpdate = "Result.Update";

    public static IReadOnlyList<PermissionDefinition> Catalog { get; } =
    [
        new(EventView, "View events and event dashboards", "SuperAdmin", "Admin"),
        new(EventCreate, "Create events", "SuperAdmin", "Admin"),
        new(EventUpdate, "Update events", "SuperAdmin", "Admin"),
        new(EventDelete, "Delete events", "SuperAdmin", "Admin"),

        new(ProjectView, "View projects", "SuperAdmin", "Admin"),
        new(ProjectCreate, "Create projects", "SuperAdmin", "Admin"),
        new(ProjectUpdate, "Update projects", "SuperAdmin", "Admin"),
        new(ProjectDelete, "Delete projects", "SuperAdmin", "Admin"),

        new(ProjectTypeView, "View project types", "SuperAdmin", "Admin"),
        new(ProjectTypeCreate, "Create project types", "SuperAdmin", "Admin"),
        new(ProjectTypeUpdate, "Update project types", "SuperAdmin", "Admin"),
        new(ProjectTypeDelete, "Delete project types", "SuperAdmin", "Admin"),

        new(UserView, "View users", "SuperAdmin", "Admin"),
        new(UserCreate, "Create users", "SuperAdmin", "Admin"),
        new(UserUpdate, "Update users", "SuperAdmin", "Admin"),
        new(UserDelete, "Delete users", "SuperAdmin", "Admin"),
        new(UserAssignEvent, "Assign or remove event participants", "SuperAdmin", "Admin"),
        new(UserAssignAdmin, "Assign or remove event administrators", "SuperAdmin"),

        new(RoleView, "View roles", "SuperAdmin"),
        new(RoleCreate, "Create roles", "SuperAdmin"),
        new(RoleUpdate, "Update roles", "SuperAdmin"),
        new(RoleDelete, "Delete roles", "SuperAdmin"),

        new(PermissionView, "View permissions", "SuperAdmin"),
        new(PermissionCreate, "Create permissions", "SuperAdmin"),
        new(PermissionUpdate, "Update permissions", "SuperAdmin"),
        new(PermissionDelete, "Delete permissions", "SuperAdmin"),

        new(RolePermissionView, "View role-permission mappings", "SuperAdmin"),
        new(RolePermissionAssign, "Assign permissions to roles", "SuperAdmin"),
        new(RolePermissionRemove, "Remove permissions from roles", "SuperAdmin"),

        new(EmailAccountView, "View email sender accounts", "SuperAdmin", "Admin"),
        new(EmailAccountCreate, "Create email sender accounts", "SuperAdmin", "Admin"),
        new(EmailAccountUpdate, "Update or toggle email sender accounts", "SuperAdmin", "Admin"),
        new(EmailAccountDelete, "Delete email sender accounts", "SuperAdmin", "Admin"),

        new(EmailSend, "Send emails through the Round Robin pool", "SuperAdmin", "Admin"),

        new(VotingView, "View voting records", "SuperAdmin", "Admin", "User"),
        new(VotingCast, "Cast votes in assigned events", "SuperAdmin", "Admin", "User"),
        new(VotingUpdateLimit, "Update voter voting limits", "SuperAdmin", "Admin"),

        new(ResultView, "View published results", "SuperAdmin", "Admin", "User"),
        new(ResultCreate, "Publish event results", "SuperAdmin", "Admin"),
        new(ResultUpdate, "Update event results", "SuperAdmin", "Admin")
    ];
}
