using System.Net;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VotingSystem.DataAccess.AppDbContextModels;
using VotingSystem.Domain.Features.Email;
using VotingSystem.Domain.Features.Role;
using VotingSystem.Shared;

namespace VotingSystem.Domain.Features.User;

public class UserService : IUserService
{
    private const string AccessTokenAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghjkmnpqrstuvwxyz23456789";

    private readonly AppDbContext _dbContext;
    private readonly IPasswordHasher<TblUser> _passwordHasher;
    private readonly IEmailService _emailService;

    public UserService(
        AppDbContext dbContext,
        IPasswordHasher<TblUser> passwordHasher,
        IEmailService emailService)
    {
        _dbContext = dbContext;
        _passwordHasher = passwordHasher;
        _emailService = emailService;
    }

    #region Get User List
    public async Task<Result<List<UserResponseModel>>> GetUserlist()
    {
        try
        {
            var resModel = await _dbContext.TblUsers
                .Where(x => !x.DeleteFlag)
                .Select(user => new UserResponseModel
                {
                    Id = user.Id,
                    Email = user.Email,
                    Name = user.Name,
                    RoleId = user.RoleId,
                    RoleName = user.Role.Name
                })
                .ToListAsync();

            string message = resModel.Count == 0
                ? "No users found."
                : "Success";
            return Result<List<UserResponseModel>>.Success(resModel, message);
        }
        catch (Exception ex)
        {
            return Result<List<UserResponseModel>>.SystemError(ex.Message);
        }
    }
    #endregion

    #region Get Role Options
    public async Task<Result<List<RoleResponseModel>>> GetRoleOptionsAsync()
    {
        try
        {
            var roles = await _dbContext.TblRoles
                .Where(x => x.IsActive && !x.DeleteFlag)
                .OrderBy(x => x.Id)
                .Select(x => new RoleResponseModel
                {
                    Id = x.Id,
                    Name = x.Name,
                    Description = x.Description
                })
                .ToListAsync();

            return Result<List<RoleResponseModel>>.Success(roles, "Success");
        }
        catch (Exception ex)
        {
            return Result<List<RoleResponseModel>>.SystemError(ex.Message);
        }
    }
    #endregion

    #region Get User By ID
    public async Task<Result<UserResponseModel>> GetUserByID(long id)
    {
        try
        {
            var resModel = await _dbContext.TblUsers
                .Where(x => x.Id == id && !x.DeleteFlag)
                .Select(user => new UserResponseModel
                {
                    Id = user.Id,
                    Email = user.Email,
                    Name = user.Name,
                    RoleId = user.RoleId,
                    RoleName = user.Role.Name
                })
                .FirstOrDefaultAsync();
            if (resModel == null)
            {
                return Result<UserResponseModel>.NotFound("Item Not Found!");
            }

            return Result<UserResponseModel>.Success(resModel, "Success");
        }
        catch (Exception ex)
        {
            return Result<UserResponseModel>.SystemError(ex.Message);
        }
    }
    #endregion

    #region Create User
    public async Task<Result<UserResponseModel>> CreateUserAsync(UserCreateRequestModel request)
    {
        try
        {
            if (!request.Email.IsValidEmail(255))
            {
                return Result<UserResponseModel>
                    .ValidationError("Email is required, must be valid, and must not exceed 255 characters.");
            }

            if (!request.Name.IsValidRequiredString(150))
            {
                return Result<UserResponseModel>
                    .ValidationError("Name is required and must not exceed 150 characters.");
            }

            if (!request.RoleId.IsPositive())
            {
                return Result<UserResponseModel>
                    .ValidationError("Role ID must be greater than zero.");
            }

            var emailExists = await _dbContext.TblUsers
                .AnyAsync(x => x.Email == request.Email);
            if (emailExists)
            {
                return Result<UserResponseModel>.ValidationError("Email already exists.");
            }

            var role = await _dbContext.TblRoles
                .FirstOrDefaultAsync(x =>
                    x.Id == request.RoleId &&
                    x.IsActive &&
                    !x.DeleteFlag);
            if (role == null)
            {
                return Result<UserResponseModel>.ValidationError("Role not found.");
            }

            var newUser = new TblUser
            {
                Email = request.Email,
                Name = request.Name,
                RoleId = request.RoleId,
                IsActive = true,
                DeleteFlag = false,
                CreatedAt = DateTime.UtcNow
            };
            _dbContext.TblUsers.Add(newUser);
            await _dbContext.SaveChangesAsync();

            var resModel = new UserResponseModel
            {
                Id = newUser.Id,
                Email = newUser.Email,
                Name = newUser.Name,
                RoleId = newUser.RoleId,
                RoleName = role.Name
            };
            return Result<UserResponseModel>
                .Success(resModel, "User created successfully.");
        }
        catch (Exception ex)
        {
            return Result<UserResponseModel>.SystemError(ex.Message);
        }
    }
    #endregion

    #region Update User
    public async Task<Result<UserResponseModel>> UpdateUser(UserUpdateRequestModel request)
    {
        try
        {
            var user = await _dbContext.TblUsers
                .Include(x => x.Role)
                .FirstOrDefaultAsync(x => x.Id == request.Id && !x.DeleteFlag);
            if (user == null)
            {
                return Result<UserResponseModel>.NotFound("Item Not Found!");
            }

            if (request.Email != null &&
                !request.Email.IsValidEmail(255))
            {
                return Result<UserResponseModel>
                    .ValidationError("Email is required, must be valid, and must not exceed 255 characters.");
            }

            if (request.Name != null &&
                !request.Name.IsValidRequiredString(150))
            {
                return Result<UserResponseModel>
                    .ValidationError("Name is required and must not exceed 150 characters.");
            }

            if (request.RoleId.HasValue &&
                !request.RoleId.Value.IsPositive())
            {
                return Result<UserResponseModel>
                    .ValidationError("Role ID must be greater than zero.");
            }

            var emailExists = await _dbContext.TblUsers
                .AnyAsync(x => x.Email == request.Email && x.Id != request.Id);
            if (request.Email != null &&
                emailExists)
            {
                return Result<UserResponseModel>.ValidationError("Email already exists.");
            }

            var role = user.Role;
            if (request.RoleId.HasValue)
            {
                role = await _dbContext.TblRoles
                    .FirstOrDefaultAsync(x =>
                        x.Id == request.RoleId.Value &&
                        x.IsActive &&
                        !x.DeleteFlag);
                if (role == null)
                {
                    return Result<UserResponseModel>.ValidationError("Role not found.");
                }
            }

            if (request.Email != null)
            {
                user.Email = request.Email;
            }

            if (request.Name != null)
            {
                user.Name = request.Name;
            }

            if (request.RoleId.HasValue)
            {
                user.RoleId = request.RoleId.Value;
            }

            var hasUpdates = request.Email != null ||
                request.Name != null ||
                request.RoleId.HasValue;
            if (hasUpdates)
            {
                user.ModifiedAt = DateTime.UtcNow;
                await _dbContext.SaveChangesAsync();
            }

            var resModel = new UserResponseModel
            {
                Id = user.Id,
                Email = user.Email,
                Name = user.Name,
                RoleId = user.RoleId,
                RoleName = role.Name
            };
            return Result<UserResponseModel>
                .Success(resModel, "User updated successfully.");
        }
        catch (Exception ex)
        {
            return Result<UserResponseModel>.SystemError(ex.Message);
        }
    }
    #endregion

    #region Delete User
    public async Task<Result<UserResponseModel>> DeleteUser(long id)
    {
        try
        {
            var user = await _dbContext.TblUsers
                .FirstOrDefaultAsync(x => x.Id == id && !x.DeleteFlag);
            if (user == null)
            {
                return Result<UserResponseModel>.NotFound("Item Not Found!");
            }

            user.DeleteFlag = true;
            user.IsActive = false;
            user.ModifiedAt = DateTime.UtcNow;
            await _dbContext.SaveChangesAsync();
            return Result<UserResponseModel>.DeleteSuccess("User deleted successfully.");
        }
        catch (Exception ex)
        {
            return Result<UserResponseModel>.SystemError(ex.Message);
        }
    }
    #endregion

    #region Assign User To Event
    public async Task<Result<UserEventResponseModel>> AssignUserToEventAsync(AssignUserToEventRequestModel request)
    {
        try
        {
            if (!request.UserId.IsPositive())
            {
                return Result<UserEventResponseModel>
                    .ValidationError("User ID must be greater than zero.");
            }

            if (!request.EventId.IsPositive())
            {
                return Result<UserEventResponseModel>
                    .ValidationError("Event ID must be greater than zero.");
            }

            var currentTime = DateTime.UtcNow;

            var user = await _dbContext.TblUsers
                .Include(x => x.Role)
                .FirstOrDefaultAsync(x =>
                    x.Id == request.UserId &&
                    x.IsActive &&
                    !x.DeleteFlag);
            if (user == null)
            {
                return Result<UserEventResponseModel>.ValidationError("User not found.");
            }

            if (user.Role.Name != "User")
            {
                return Result<UserEventResponseModel>
                    .ValidationError("Only users with the User role can be assigned as event users.");
            }

            var eventEntity = await _dbContext.TblEvents
                .AsNoTracking()
                .FirstOrDefaultAsync(x =>
                    x.Id == request.EventId &&
                    x.IsActive &&
                    !x.DeleteFlag);
            if (eventEntity == null)
            {
                return Result<UserEventResponseModel>.ValidationError("Event not found.");
            }

            if (eventEntity.EventEndAt <= currentTime)
            {
                return Result<UserEventResponseModel>
                    .ValidationError("Cannot assign participants to an event that has already ended.");
            }

            var assignedByExists = await _dbContext.TblUsers
                .AnyAsync(x =>
                    x.Id == request.AssignedBy &&
                    x.IsActive &&
                    !x.DeleteFlag);
            if (request.AssignedBy.HasValue &&
                !assignedByExists)
            {
                return Result<UserEventResponseModel>
                    .ValidationError("Assigned by user not found.");
            }

            var userEvent = await _dbContext.TblUserEvents
                .FirstOrDefaultAsync(x =>
                    x.UserId == request.UserId &&
                    x.EventId == request.EventId);
            if (userEvent != null &&
                !userEvent.DeleteFlag)
            {
                return Result<UserEventResponseModel>
                    .ValidationError("User is already assigned to this event.");
            }

            if (userEvent == null)
            {
                userEvent = new TblUserEvent
                {
                    UserId = request.UserId,
                    EventId = request.EventId
                };
                _dbContext.TblUserEvents.Add(userEvent);
            }

            var generatedToken = GenerateAccessCredential();
            userEvent.EventPasswordHash = _passwordHasher.HashPassword(user, generatedToken);
            userEvent.AssignedAt = currentTime;
            userEvent.AssignedBy = request.AssignedBy;
            userEvent.PasswordGeneratedAt = currentTime;
            userEvent.PasswordExpiresAt = eventEntity.EventEndAt;
            userEvent.AccessStatus = "valid";
            userEvent.EmailSent = false;
            userEvent.EmailSentAt = null;
            userEvent.RemovedAt = null;
            userEvent.RemovedBy = null;
            userEvent.IsActive = true;
            userEvent.DeleteFlag = false;

            var activeProjectTypeIds = await _dbContext.TblProjectTypes
                .AsNoTracking()
                .Where(x => x.IsActive && !x.DeleteFlag)
                .Select(x => x.Id)
                .ToListAsync();

            Dictionary<int, TblVotingLimit> existingLimitsByType;
            if (userEvent.Id > 0)
            {
                existingLimitsByType = await _dbContext.TblVotingLimits
                    .Where(x => x.UserEventId == userEvent.Id)
                    .ToDictionaryAsync(x => x.ProjectTypeId);
            }
            else
            {
                existingLimitsByType = new Dictionary<int, TblVotingLimit>();
            }

            foreach (var projectTypeId in activeProjectTypeIds)
            {
                if (existingLimitsByType.TryGetValue(projectTypeId, out var existingLimit))
                {
                    existingLimit.VoteLimit = Math.Max(1, existingLimit.VoteUsed);
                    existingLimit.ModifiedAt = currentTime;
                    existingLimit.ModifiedBy = request.AssignedBy;
                    existingLimit.DeleteFlag = false;
                }
                else
                {
                    _dbContext.TblVotingLimits.Add(new TblVotingLimit
                    {
                        UserEvent = userEvent,
                        ProjectTypeId = projectTypeId,
                        VoteLimit = 1,
                        VoteUsed = 0,
                        CreatedAt = currentTime,
                        CreatedBy = request.AssignedBy,
                        DeleteFlag = false
                    });
                }
            }

            await _dbContext.SaveChangesAsync();

            var resModel = new UserEventResponseModel
            {
                Id = userEvent.Id,
                UserId = userEvent.UserId,
                EventId = userEvent.EventId,
                AssignedAt = userEvent.AssignedAt,
                AssignedBy = userEvent.AssignedBy,
                PasswordGeneratedAt = userEvent.PasswordGeneratedAt,
                PasswordExpiresAt = userEvent.PasswordExpiresAt,
                AccessStatus = userEvent.AccessStatus,
                EmailSent = userEvent.EmailSent,
                EmailSentAt = userEvent.EmailSentAt
            };
            return Result<UserEventResponseModel>
                .Success(resModel, "User assigned to event successfully.");
        }
        catch (Exception ex)
        {
            return Result<UserEventResponseModel>.SystemError(ex.Message);
        }
    }
    #endregion

    #region Send Event Access Email
    public async Task<Result<UserEventResponseModel>> SendEventAccessEmailAsync(
        SendEventAccessEmailRequestModel request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (!request.UserId.IsPositive())
            {
                return Result<UserEventResponseModel>
                    .ValidationError("User ID must be greater than zero.");
            }

            if (!request.EventId.IsPositive())
            {
                return Result<UserEventResponseModel>
                    .ValidationError("Event ID must be greater than zero.");
            }

            var userEvent = await _dbContext.TblUserEvents
                .Include(x => x.User)
                .Include(x => x.Event)
                .FirstOrDefaultAsync(
                    x => x.UserId == request.UserId &&
                        x.EventId == request.EventId &&
                        x.IsActive &&
                        !x.DeleteFlag,
                    cancellationToken);
            if (userEvent == null)
            {
                return Result<UserEventResponseModel>
                    .NotFound("User event assignment not found.");
            }

            if (userEvent.EmailSent)
            {
                return Result<UserEventResponseModel>
                    .ValidationError("Access email has already been sent to this participant.");
            }

            if (!userEvent.User.IsActive ||
                userEvent.User.DeleteFlag)
            {
                return Result<UserEventResponseModel>.ValidationError("User is inactive.");
            }

            if (!userEvent.Event.IsActive ||
                userEvent.Event.DeleteFlag)
            {
                return Result<UserEventResponseModel>.ValidationError("Event is inactive.");
            }

            if (userEvent.Event.EventEndAt <= DateTime.Now)
            {
                return Result<UserEventResponseModel>
                    .ValidationError("Cannot send access email for an event that has already ended.");
            }

            var plainAccessToken = GenerateAccessCredential();
            var emailRequest = new EmailSendRequestModel
            {
                ToEmail = userEvent.User.Email,
                ToName = userEvent.User.Name,
                Subject = $"Event Access Credentials - {userEvent.Event.Name} ({userEvent.Event.Code})",
                Body = BuildAccessEmailBody(userEvent.User, userEvent.Event, plainAccessToken),
                IsHtml = true
            };

            var emailResult = await _emailService.SendEmailAsync(emailRequest, cancellationToken);
            if (!emailResult.IsSuccess)
            {
                if (emailResult.IsValidationError())
                {
                    return Result<UserEventResponseModel>.ValidationError(emailResult.Message);
                }

                return Result<UserEventResponseModel>.SystemError(emailResult.Message);
            }

            var sentAt = DateTime.UtcNow;
            userEvent.EventPasswordHash = _passwordHasher.HashPassword(userEvent.User, plainAccessToken);
            userEvent.PasswordGeneratedAt = sentAt;
            userEvent.PasswordExpiresAt = userEvent.Event.EventEndAt;
            userEvent.AccessStatus = "valid";
            userEvent.EmailSent = true;
            userEvent.EmailSentAt = sentAt;
            await _dbContext.SaveChangesAsync(cancellationToken);

            var resModel = new UserEventResponseModel
            {
                Id = userEvent.Id,
                UserId = userEvent.UserId,
                EventId = userEvent.EventId,
                AssignedAt = userEvent.AssignedAt,
                AssignedBy = userEvent.AssignedBy,
                PasswordGeneratedAt = userEvent.PasswordGeneratedAt,
                PasswordExpiresAt = userEvent.PasswordExpiresAt,
                AccessStatus = userEvent.AccessStatus,
                EmailSent = userEvent.EmailSent,
                EmailSentAt = userEvent.EmailSentAt
            };
            return Result<UserEventResponseModel>
                .Success(resModel, $"Access email sent to {userEvent.User.Email} successfully.");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return Result<UserEventResponseModel>.SystemError(ex.Message);
        }
    }
    #endregion

    #region Remove User From Event
    public async Task<Result<UserEventResponseModel>> RemoveUserFromEventAsync(RemoveUserFromEventRequestModel request)
    {
        try
        {
            if (!request.UserId.IsPositive())
            {
                return Result<UserEventResponseModel>
                    .ValidationError("User ID must be greater than zero.");
            }

            if (!request.EventId.IsPositive())
            {
                return Result<UserEventResponseModel>
                    .ValidationError("Event ID must be greater than zero.");
            }

            var removedByExists = await _dbContext.TblUsers
                .AnyAsync(x =>
                    x.Id == request.RemovedBy &&
                    x.IsActive &&
                    !x.DeleteFlag);
            if (request.RemovedBy.HasValue &&
                !removedByExists)
            {
                return Result<UserEventResponseModel>
                    .ValidationError("Removed by user not found.");
            }

            var userEvent = await _dbContext.TblUserEvents
                .FirstOrDefaultAsync(x =>
                    x.UserId == request.UserId &&
                    x.EventId == request.EventId &&
                    !x.DeleteFlag);
            if (userEvent == null)
            {
                return Result<UserEventResponseModel>
                    .NotFound("User event assignment not found.");
            }

            userEvent.AccessStatus = "expired";
            userEvent.RemovedAt = DateTime.UtcNow;
            userEvent.RemovedBy = request.RemovedBy;
            userEvent.IsActive = false;
            userEvent.DeleteFlag = true;
            await _dbContext.SaveChangesAsync();

            return Result<UserEventResponseModel>
                .DeleteSuccess("User removed from event successfully.");
        }
        catch (Exception ex)
        {
            return Result<UserEventResponseModel>.SystemError(ex.Message);
        }
    }
    #endregion

    #region Assign Admin To Event
    public async Task<Result<AdminEventResponseModel>> AssignAdminToEventAsync(AssignAdminToEventRequestModel request)
    {
        try
        {
            if (!request.AdminUserId.IsPositive())
            {
                return Result<AdminEventResponseModel>
                    .ValidationError("Admin user ID must be greater than zero.");
            }

            if (!request.EventId.IsPositive())
            {
                return Result<AdminEventResponseModel>
                    .ValidationError("Event ID must be greater than zero.");
            }

            var adminUser = await _dbContext.TblUsers
                .Include(x => x.Role)
                .FirstOrDefaultAsync(x =>
                    x.Id == request.AdminUserId &&
                    x.IsActive &&
                    !x.DeleteFlag);
            if (adminUser == null)
            {
                return Result<AdminEventResponseModel>
                    .ValidationError("Admin user not found.");
            }

            var isAdmin = adminUser.Role.Name == "Admin" ||
                adminUser.Role.Name == "SuperAdmin";
            if (!isAdmin)
            {
                return Result<AdminEventResponseModel>
                    .ValidationError("Only users with an Admin or SuperAdmin role can be assigned as event admins.");
            }

            var eventExists = await _dbContext.TblEvents
                .AnyAsync(x =>
                    x.Id == request.EventId &&
                    x.IsActive &&
                    !x.DeleteFlag);
            if (!eventExists)
            {
                return Result<AdminEventResponseModel>.ValidationError("Event not found.");
            }

            var assignedByExists = await _dbContext.TblUsers
                .AnyAsync(x =>
                    x.Id == request.AssignedBy &&
                    x.IsActive &&
                    !x.DeleteFlag);
            if (request.AssignedBy.HasValue &&
                !assignedByExists)
            {
                return Result<AdminEventResponseModel>
                    .ValidationError("Assigned by user not found.");
            }

            var adminEvent = await _dbContext.TblAdminEvents
                .FirstOrDefaultAsync(x =>
                    x.AdminUserId == request.AdminUserId &&
                    x.EventId == request.EventId);
            if (adminEvent != null &&
                !adminEvent.DeleteFlag)
            {
                return Result<AdminEventResponseModel>
                    .ValidationError("Admin is already assigned to this event.");
            }

            if (adminEvent == null)
            {
                adminEvent = new TblAdminEvent
                {
                    AdminUserId = request.AdminUserId,
                    EventId = request.EventId
                };
                _dbContext.TblAdminEvents.Add(adminEvent);
            }

            adminEvent.AssignedAt = DateTime.UtcNow;
            adminEvent.AssignedBy = request.AssignedBy;
            adminEvent.IsActive = true;
            adminEvent.DeleteFlag = false;
            await _dbContext.SaveChangesAsync();

            var resModel = new AdminEventResponseModel
            {
                Id = adminEvent.Id,
                AdminUserId = adminEvent.AdminUserId,
                EventId = adminEvent.EventId,
                AssignedAt = adminEvent.AssignedAt,
                AssignedBy = adminEvent.AssignedBy
            };
            return Result<AdminEventResponseModel>
                .Success(resModel, "Admin assigned to event successfully.");
        }
        catch (Exception ex)
        {
            return Result<AdminEventResponseModel>.SystemError(ex.Message);
        }
    }
    #endregion

    #region Remove Admin From Event
    public async Task<Result<AdminEventResponseModel>> RemoveAdminFromEventAsync(RemoveAdminFromEventRequestModel request)
    {
        try
        {
            if (!request.AdminUserId.IsPositive())
            {
                return Result<AdminEventResponseModel>
                    .ValidationError("Admin user ID must be greater than zero.");
            }

            if (!request.EventId.IsPositive())
            {
                return Result<AdminEventResponseModel>
                    .ValidationError("Event ID must be greater than zero.");
            }

            var adminEvent = await _dbContext.TblAdminEvents
                .FirstOrDefaultAsync(x =>
                    x.AdminUserId == request.AdminUserId &&
                    x.EventId == request.EventId &&
                    !x.DeleteFlag);
            if (adminEvent == null)
            {
                return Result<AdminEventResponseModel>
                    .NotFound("Admin event assignment not found.");
            }

            adminEvent.IsActive = false;
            adminEvent.DeleteFlag = true;
            await _dbContext.SaveChangesAsync();

            return Result<AdminEventResponseModel>
                .DeleteSuccess("Admin removed from event successfully.");
        }
        catch (Exception ex)
        {
            return Result<AdminEventResponseModel>.SystemError(ex.Message);
        }
    }
    #endregion

    private static string GenerateAccessCredential(int length = 12)
    {
        return RandomNumberGenerator.GetString(AccessTokenAlphabet, length);
    }

    private static string BuildAccessEmailBody(
        TblUser user,
        TblEvent ev,
        string plainAccessToken)
    {
        var name = WebUtility.HtmlEncode(user.Name);
        var eventName = WebUtility.HtmlEncode(ev.Name);
        var eventCode = WebUtility.HtmlEncode(ev.Code);
        var token = WebUtility.HtmlEncode(plainAccessToken);
        var expiresAt = ev.EventEndAt.ToString("dd MMM yyyy, hh:mm tt");

        return $"<p>Hello {name},</p>" +
            $"<p>You have been assigned as a participant for <strong>{eventName}</strong> (<code>{eventCode}</code>).</p>" +
            $"<p><strong>Your Event Access Token:</strong> <code>{token}</code></p>" +
            $"<p><strong>Valid Until:</strong> {expiresAt}</p>" +
            "<p>Please keep this credential confidential and use it before the event ends.</p>";
    }
}
