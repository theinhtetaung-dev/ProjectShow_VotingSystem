using Microsoft.EntityFrameworkCore;
using VotingSystem.DataAccess.AppDbContextModels;
using VotingSystem.Shared;

namespace VotingSystem.Domain.Features.RolePermission;

public class RolePermissionService : IRolePermissionService
{
    private readonly AppDbContext _dbContext;

    public RolePermissionService(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    #region Get Role Permission List
    public async Task<Result<List<RolePermissionResponseModel>>> GetRolePermissionlist()
    {
        try
        {
            var resModel = await _dbContext.TblRolePermissions
                .AsNoTracking()
                .Where(x => !x.DeleteFlag)
                .Select(rolePermission => new RolePermissionResponseModel
                {
                    Id = rolePermission.Id,
                    RoleId = rolePermission.RoleId,
                    RoleName = rolePermission.Role.Name,
                    PermissionId = rolePermission.PermissionId,
                    PermissionName = rolePermission.Permission.Name,
                    PermissionCode = rolePermission.Permission.Code,
                    AssignedAt = rolePermission.AssignedAt,
                    AssignedBy = rolePermission.AssignedBy
                })
                .ToListAsync();

            string message = resModel.Count == 0
                ? "No role permissions found."
                : "Success";
            return Result<List<RolePermissionResponseModel>>.Success(resModel, message);
        }
        catch (Exception ex)
        {
            return Result<List<RolePermissionResponseModel>>.SystemError(ex.Message);
        }
    }
    #endregion

    #region Get Role Permission By ID
    public async Task<Result<RolePermissionResponseModel>> GetRolePermissionByID(long id)
    {
        try
        {
            var resModel = await _dbContext.TblRolePermissions
                .AsNoTracking()
                .Where(x => x.Id == id && !x.DeleteFlag)
                .Select(rolePermission => new RolePermissionResponseModel
                {
                    Id = rolePermission.Id,
                    RoleId = rolePermission.RoleId,
                    RoleName = rolePermission.Role.Name,
                    PermissionId = rolePermission.PermissionId,
                    PermissionName = rolePermission.Permission.Name,
                    PermissionCode = rolePermission.Permission.Code,
                    AssignedAt = rolePermission.AssignedAt,
                    AssignedBy = rolePermission.AssignedBy
                })
                .FirstOrDefaultAsync();
            if (resModel == null)
            {
                return Result<RolePermissionResponseModel>.NotFound("Item Not Found!");
            }

            return Result<RolePermissionResponseModel>.Success(resModel, "Success");
        }
        catch (Exception ex)
        {
            return Result<RolePermissionResponseModel>.SystemError(ex.Message);
        }
    }
    #endregion

    #region Get Permissions By Role ID
    public async Task<Result<List<RolePermissionResponseModel>>> GetRolePermissions(int roleId)
    {
        try
        {
            if (!roleId.IsPositive())
            {
                return Result<List<RolePermissionResponseModel>>
                    .ValidationError("Role ID must be greater than zero.");
            }

            var roleExists = await _dbContext.TblRoles
                .AnyAsync(x => x.Id == roleId && !x.DeleteFlag);
            if (!roleExists)
            {
                return Result<List<RolePermissionResponseModel>>
                    .NotFound("Role not found.");
            }

            var resModel = await _dbContext.TblRolePermissions
                .AsNoTracking()
                .Where(x => x.RoleId == roleId && !x.DeleteFlag)
                .Select(rolePermission => new RolePermissionResponseModel
                {
                    Id = rolePermission.Id,
                    RoleId = rolePermission.RoleId,
                    RoleName = rolePermission.Role.Name,
                    PermissionId = rolePermission.PermissionId,
                    PermissionName = rolePermission.Permission.Name,
                    PermissionCode = rolePermission.Permission.Code,
                    AssignedAt = rolePermission.AssignedAt,
                    AssignedBy = rolePermission.AssignedBy
                })
                .ToListAsync();

            string message = resModel.Count == 0
                ? "No permissions assigned to this role."
                : "Success";
            return Result<List<RolePermissionResponseModel>>.Success(resModel, message);
        }
        catch (Exception ex)
        {
            return Result<List<RolePermissionResponseModel>>.SystemError(ex.Message);
        }
    }
    #endregion

    #region Assign Permission To Role
    public async Task<Result<RolePermissionResponseModel>> AssignPermissionToRoleAsync(AssignPermissionToRoleRequestModel request)
    {
        try
        {
            if (!request.RoleId.IsPositive())
            {
                return Result<RolePermissionResponseModel>
                    .ValidationError("Role ID must be greater than zero.");
            }

            if (!request.PermissionId.IsPositive())
            {
                return Result<RolePermissionResponseModel>
                    .ValidationError("Permission ID must be greater than zero.");
            }

            if (request.AssignedBy.HasValue &&
                !request.AssignedBy.Value.IsPositive())
            {
                return Result<RolePermissionResponseModel>
                    .ValidationError("Assigned by user ID must be greater than zero.");
            }

            var role = await _dbContext.TblRoles
                .FirstOrDefaultAsync(x =>
                    x.Id == request.RoleId &&
                    x.IsActive &&
                    !x.DeleteFlag);
            if (role == null)
            {
                return Result<RolePermissionResponseModel>.ValidationError("Role not found.");
            }

            var permission = await _dbContext.TblPermissions
                .FirstOrDefaultAsync(x =>
                    x.Id == request.PermissionId &&
                    x.IsActive &&
                    !x.DeleteFlag);
            if (permission == null)
            {
                return Result<RolePermissionResponseModel>.ValidationError("Permission not found.");
            }

            var assignedByExists = await _dbContext.TblUsers
                .AnyAsync(x =>
                    x.Id == request.AssignedBy &&
                    x.IsActive &&
                    !x.DeleteFlag);
            if (request.AssignedBy.HasValue &&
                !assignedByExists)
            {
                return Result<RolePermissionResponseModel>.ValidationError("Assigned by user not found.");
            }

            var rolePermission = await _dbContext.TblRolePermissions
                .FirstOrDefaultAsync(x =>
                    x.RoleId == request.RoleId &&
                    x.PermissionId == request.PermissionId);
            if (rolePermission != null &&
                !rolePermission.DeleteFlag)
            {
                return Result<RolePermissionResponseModel>
                    .ValidationError("Permission is already assigned to this role.");
            }

            if (rolePermission == null)
            {
                rolePermission = new TblRolePermission
                {
                    RoleId = request.RoleId,
                    PermissionId = request.PermissionId
                };
                _dbContext.TblRolePermissions.Add(rolePermission);
            }

            rolePermission.AssignedAt = DateTime.UtcNow;
            rolePermission.AssignedBy = request.AssignedBy;
            rolePermission.DeleteFlag = false;
            await _dbContext.SaveChangesAsync();

            var resModel = new RolePermissionResponseModel
            {
                Id = rolePermission.Id,
                RoleId = rolePermission.RoleId,
                RoleName = role.Name,
                PermissionId = rolePermission.PermissionId,
                PermissionName = permission.Name,
                PermissionCode = permission.Code,
                AssignedAt = rolePermission.AssignedAt,
                AssignedBy = rolePermission.AssignedBy
            };
            return Result<RolePermissionResponseModel>
                .Success(resModel, "Permission assigned to role successfully.");
        }
        catch (Exception ex)
        {
            return Result<RolePermissionResponseModel>.SystemError(ex.Message);
        }
    }
    #endregion

    #region Remove Permission From Role
    public async Task<Result<RolePermissionResponseModel>> RemovePermissionFromRoleAsync(RemovePermissionFromRoleRequestModel request)
    {
        try
        {
            if (!request.RoleId.IsPositive())
            {
                return Result<RolePermissionResponseModel>
                    .ValidationError("Role ID must be greater than zero.");
            }

            if (!request.PermissionId.IsPositive())
            {
                return Result<RolePermissionResponseModel>
                    .ValidationError("Permission ID must be greater than zero.");
            }

            var rolePermission = await _dbContext.TblRolePermissions
                .FirstOrDefaultAsync(x =>
                    x.RoleId == request.RoleId &&
                    x.PermissionId == request.PermissionId &&
                    !x.DeleteFlag);
            if (rolePermission == null)
            {
                return Result<RolePermissionResponseModel>
                    .NotFound("Role permission assignment not found.");
            }

            rolePermission.DeleteFlag = true;
            await _dbContext.SaveChangesAsync();
            return Result<RolePermissionResponseModel>
                .DeleteSuccess("Permission removed from role successfully.");
        }
        catch (Exception ex)
        {
            return Result<RolePermissionResponseModel>.SystemError(ex.Message);
        }
    }
    #endregion

    #region Sync Role Permissions
    public async Task<Result<List<RolePermissionResponseModel>>> SyncRolePermissionsAsync(
        SyncRolePermissionsRequestModel request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (!request.RoleId.IsPositive())
            {
                return Result<List<RolePermissionResponseModel>>
                    .ValidationError("Role ID must be greater than zero.");
            }

            if (request.AssignedBy.HasValue &&
                !request.AssignedBy.Value.IsPositive())
            {
                return Result<List<RolePermissionResponseModel>>
                    .ValidationError("Assigned by user ID must be greater than zero.");
            }

            var role = await _dbContext.TblRoles
                .FirstOrDefaultAsync(
                    x => x.Id == request.RoleId &&
                        x.IsActive &&
                        !x.DeleteFlag,
                    cancellationToken);
            if (role == null)
            {
                return Result<List<RolePermissionResponseModel>>
                    .ValidationError("Role not found.");
            }

            var desiredIds = new HashSet<int>();
            if (request.PermissionIds != null)
            {
                foreach (var permissionId in request.PermissionIds)
                {
                    if (permissionId > 0)
                    {
                        desiredIds.Add(permissionId);
                    }
                }
            }

            if (desiredIds.Count > 0)
            {
                var validCount = await _dbContext.TblPermissions
                    .AsNoTracking()
                    .CountAsync(
                        x => desiredIds.Contains(x.Id) &&
                            x.IsActive &&
                            !x.DeleteFlag,
                        cancellationToken);
                if (validCount != desiredIds.Count)
                {
                    return Result<List<RolePermissionResponseModel>>
                        .ValidationError("One or more selected permissions are invalid or inactive.");
                }
            }

            var existingMappings = await _dbContext.TblRolePermissions
                .Where(x => x.RoleId == request.RoleId)
                .ToListAsync(cancellationToken);

            var now = DateTime.UtcNow;
            var existingByPermission = new Dictionary<int, TblRolePermission>();
            foreach (var existingMapping in existingMappings)
            {
                existingByPermission[existingMapping.PermissionId] = existingMapping;
            }

            foreach (var mapping in existingMappings)
            {
                if (desiredIds.Contains(mapping.PermissionId))
                {
                    if (mapping.DeleteFlag)
                    {
                        mapping.DeleteFlag = false;
                        mapping.AssignedAt = now;
                        mapping.AssignedBy = request.AssignedBy;
                    }
                }
                else
                {
                    mapping.DeleteFlag = true;
                }
            }

            foreach (var permissionId in desiredIds)
            {
                if (existingByPermission.ContainsKey(permissionId))
                {
                    continue;
                }

                _dbContext.TblRolePermissions.Add(new TblRolePermission
                {
                    RoleId = request.RoleId,
                    PermissionId = permissionId,
                    AssignedAt = now,
                    AssignedBy = request.AssignedBy,
                    DeleteFlag = false
                });
            }

            await _dbContext.SaveChangesAsync(cancellationToken);
            return await GetRolePermissions(request.RoleId);
        }
        catch (Exception ex)
        {
            return Result<List<RolePermissionResponseModel>>.SystemError(ex.Message);
        }
    }
    #endregion
}
