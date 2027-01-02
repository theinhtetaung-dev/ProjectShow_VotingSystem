using Microsoft.EntityFrameworkCore;
using VotingSystem.DataAccess.AppDbContextModels;
using VotingSystem.Shared;

namespace VotingSystem.Domain.Features.Auth;

public static class RbacPermissionSeeder
{
    public static async Task EnsureSeededAsync(
        AppDbContext dbContext,
        CancellationToken cancellationToken = default)
    {
        var existingPermissions = await dbContext.TblPermissions
            .Where(x => !x.DeleteFlag)
            .ToDictionaryAsync(
                x => x.Name,
                StringComparer.OrdinalIgnoreCase,
                cancellationToken);

        var existingCodes = await dbContext.TblPermissions
            .Select(x => x.Code)
            .ToListAsync(cancellationToken);

        var maxCodeNumber = 0;
        foreach (var existingCode in existingCodes)
        {
            var isPermissionCode = existingCode.StartsWith("Per-", StringComparison.OrdinalIgnoreCase);
            if (!isPermissionCode)
            {
                continue;
            }

            var isParsed = int.TryParse(existingCode[4..], out var number);
            if (isParsed &&
                number > maxCodeNumber)
            {
                maxCodeNumber = number;
            }
        }

        var nextCodeNumber = maxCodeNumber + 1;

        var usedCodes = new HashSet<string>(existingCodes, StringComparer.OrdinalIgnoreCase);
        var newlyCreated = new List<(TblPermission Entity, string[] DefaultRoles)>();
        var now = DateTime.UtcNow;

        foreach (var item in Permissions.Catalog)
        {
            if (existingPermissions.ContainsKey(item.Name))
            {
                continue;
            }

            string code;
            do
            {
                code = $"Per-{nextCodeNumber:D4}";
                nextCodeNumber++;
            }
            while (!usedCodes.Add(code));

            var entity = new TblPermission
            {
                Name = item.Name,
                Code = code,
                Description = item.Description,
                IsActive = true,
                DeleteFlag = false,
                CreatedAt = now
            };

            dbContext.TblPermissions.Add(entity);
            newlyCreated.Add((entity, item.DefaultRoles));
        }

        if (newlyCreated.Count == 0)
        {
            return;
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        var roles = await dbContext.TblRoles
            .AsNoTracking()
            .Where(x => x.IsActive && !x.DeleteFlag)
            .ToDictionaryAsync(x => x.Name, x => x.Id, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var addedMappings = false;
        foreach (var (permission, defaultRoles) in newlyCreated)
        {
            foreach (var roleName in defaultRoles)
            {
                if (!roles.TryGetValue(roleName, out var roleId))
                {
                    continue;
                }

                dbContext.TblRolePermissions.Add(new TblRolePermission
                {
                    RoleId = roleId,
                    PermissionId = permission.Id,
                    AssignedAt = now,
                    DeleteFlag = false
                });
                addedMappings = true;
            }
        }

        if (addedMappings)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }
}
