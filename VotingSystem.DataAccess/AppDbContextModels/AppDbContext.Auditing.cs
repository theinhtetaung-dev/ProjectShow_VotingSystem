using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage;
using VotingSystem.DataAccess.Auditing;

namespace VotingSystem.DataAccess.AppDbContextModels;

public partial class AppDbContext
{
    private IAuditActorProvider? AuditActorProvider { get; set; }

    public AppDbContext(
        DbContextOptions<AppDbContext> options,
        IAuditActorProvider? auditActorProvider = null)
        : this(options)
    {
        AuditActorProvider = auditActorProvider;
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        var auditEntries = CaptureAuditEntries();
        IDbContextTransaction? transaction = null;

        try
        {
            if (Database.CurrentTransaction == null)
            {
                transaction = Database.BeginTransaction();
            }

            var result = base.SaveChanges(true);
            AddAuditLogs(auditEntries);
            if (auditEntries.Count > 0)
            {
                base.SaveChanges(true);
            }

            transaction?.Commit();
            return result;
        }
        catch
        {
            transaction?.Rollback();
            throw;
        }
        finally
        {
            transaction?.Dispose();
        }
    }

    public override async Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        var auditEntries = CaptureAuditEntries();
        IDbContextTransaction? transaction = null;

        try
        {
            if (Database.CurrentTransaction == null)
            {
                transaction = await Database.BeginTransactionAsync(cancellationToken);
            }

            var result = await base.SaveChangesAsync(true, cancellationToken);
            AddAuditLogs(auditEntries);
            if (auditEntries.Count > 0)
            {
                await base.SaveChangesAsync(true, cancellationToken);
            }

            if (transaction != null)
            {
                await transaction.CommitAsync(cancellationToken);
            }

            return result;
        }
        catch
        {
            if (transaction != null)
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            throw;
        }
        finally
        {
            if (transaction != null)
            {
                await transaction.DisposeAsync();
            }
        }
    }

    private List<PendingAuditEntry> CaptureAuditEntries()
    {
        ChangeTracker.DetectChanges();

        var entries = new List<PendingAuditEntry>();
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.Entity is TblAuditLog)
            {
                continue;
            }

            var isAuditableState = entry.State == EntityState.Added ||
                entry.State == EntityState.Modified ||
                entry.State == EntityState.Deleted;
            if (!isAuditableState)
            {
                continue;
            }

            entries.Add(new PendingAuditEntry
            {
                Entry = entry,
                State = entry.State,
                Action = GetAction(entry),
                EntityType = GetEntityType(entry),
                OldValues = GetValues(entry, useOriginalValues: true)
            });
        }

        return entries;
    }

    private void AddAuditLogs(IEnumerable<PendingAuditEntry> auditEntries)
    {
        var performedAt = DateTime.UtcNow;
        var performedBy = AuditActorProvider?.UserId;

        foreach (var pending in auditEntries)
        {
            var newValues = pending.State == EntityState.Deleted
                ? null
                : GetValues(pending.Entry, useOriginalValues: false);

            TblAuditLogs.Add(new TblAuditLog
            {
                Action = pending.Action,
                EntityType = pending.EntityType,
                EntityId = GetEntityId(pending.Entry),
                PerformedBy = performedBy,
                PerformedAt = performedAt,
                OldValue = SerializeValues(pending.OldValues),
                NewValue = SerializeValues(newValues),
                Description = $"{pending.Action} {pending.EntityType}."
            });
        }
    }

    private static Dictionary<string, object?>? GetValues(
        EntityEntry entry,
        bool useOriginalValues)
    {
        if (entry.State == EntityState.Added &&
            useOriginalValues)
        {
            return null;
        }

        var values = new Dictionary<string, object?>();
        foreach (var property in entry.Properties)
        {
            if (entry.State == EntityState.Modified &&
                !property.IsModified)
            {
                continue;
            }

            var propertyName = property.Metadata.Name;
            if (IsSensitive(propertyName))
            {
                values[propertyName] = "[REDACTED]";
                continue;
            }

            values[propertyName] = useOriginalValues
                ? property.OriginalValue
                : property.CurrentValue;
        }

        return values;
    }

    private static string GetAction(EntityEntry entry)
    {
        if (entry.State == EntityState.Added)
        {
            var isAssignment = entry.Entity is TblUserEvent ||
                entry.Entity is TblAdminEvent ||
                entry.Entity is TblRolePermission;
            if (isAssignment)
            {
                return "Assign";
            }

            if (entry.Entity is TblVote)
            {
                return "Vote";
            }

            if (entry.Entity is TblVotingLimit)
            {
                return "UpdateVotingLimit";
            }

            return "Create";
        }

        if (entry.State == EntityState.Deleted)
        {
            return "Delete";
        }

        PropertyEntry? deleteFlag = null;
        foreach (var property in entry.Properties)
        {
            if (property.Metadata.Name == "DeleteFlag")
            {
                deleteFlag = property;
                break;
            }
        }

        if (deleteFlag != null &&
            deleteFlag.IsModified)
        {
            var wasDeleted = deleteFlag.OriginalValue is true;
            var isDeleted = deleteFlag.CurrentValue is true;
            var isAssignment = entry.Entity is TblUserEvent ||
                entry.Entity is TblAdminEvent ||
                entry.Entity is TblRolePermission;

            if (!wasDeleted &&
                isDeleted)
            {
                return isAssignment ? "Remove" : "Delete";
            }

            if (wasDeleted &&
                !isDeleted &&
                isAssignment)
            {
                return "Assign";
            }
        }

        return entry.Entity is TblVotingLimit
            ? "UpdateVotingLimit"
            : "Update";
    }

    private static string GetEntityType(EntityEntry entry)
    {
        var name = entry.Metadata.ClrType.Name;
        if (name.StartsWith("Tbl", StringComparison.Ordinal))
        {
            return name[3..];
        }

        return name;
    }

    private static long? GetEntityId(EntityEntry entry)
    {
        var key = entry.Metadata.FindPrimaryKey();
        if (key?.Properties.Count != 1)
        {
            return null;
        }

        var value = entry.Property(key.Properties[0].Name).CurrentValue;
        return value == null ? null : Convert.ToInt64(value);
    }

    private static bool IsSensitive(string propertyName)
    {
        var hasPassword = propertyName.Contains("Password", StringComparison.OrdinalIgnoreCase);
        var hasToken = propertyName.Contains("Token", StringComparison.OrdinalIgnoreCase);
        var hasSecret = propertyName.Contains("Secret", StringComparison.OrdinalIgnoreCase);
        var hasCredential = propertyName.Contains("Credential", StringComparison.OrdinalIgnoreCase);

        return hasPassword ||
            hasToken ||
            hasSecret ||
            hasCredential;
    }

    private static string? SerializeValues(Dictionary<string, object?>? values)
    {
        return values == null ? null : JsonSerializer.Serialize(values);
    }

    private sealed class PendingAuditEntry
    {
        public EntityEntry Entry { get; set; } = null!;
        public EntityState State { get; set; }
        public string Action { get; set; } = string.Empty;
        public string EntityType { get; set; } = string.Empty;
        public Dictionary<string, object?>? OldValues { get; set; }
    }
}
