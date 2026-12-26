using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Core.Entities;
using Core.Entities.Concrete;
using Core.Enums;
using Core.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace DataAccess;

/// <summary>
/// The unit of work handlers use directly. One SaveChangesAsync call is one transaction, audit rows included.
/// ExecuteUpdate/ExecuteDelete bypass the bookkeeping below: use them only for counters and sessions.
/// </summary>
public class AppDbContext(DbContextOptions<AppDbContext> options, CurrentUser currentUser) : DbContext(options)
{
    private static readonly JsonSerializerOptions AuditJson = new() { Converters = { new JsonStringEnumConverter() } };

    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<Session> Sessions => Set<Session>();
    public DbSet<Language> Languages => Set<Language>();
    public DbSet<Translate> Translates => Set<Translate>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<Enum>().HaveConversion<string>().HaveMaxLength(50);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasPostgresExtension("citext");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ApplyBookkeeping();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        ApplyBookkeeping();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void ApplyBookkeeping()
    {
        foreach (var entry in ChangeTracker.Entries<BaseEntity>().ToList())
        {
            var action = entry.State switch
            {
                EntityState.Added => "Created",
                EntityState.Modified => "Updated",
                EntityState.Deleted => "Deleted",
                _ => null
            };
            if (action == null) continue;

            if (entry.State == EntityState.Deleted)
            {
                entry.State = EntityState.Unchanged; // then only the two columns below are written
                entry.Property(x => x.Status).CurrentValue = EntityStatus.Deleted;
                entry.Property(x => x.DeletedAt).CurrentValue = DateTime.UtcNow;
            }

            var changes = Changes(entry);
            if (action == "Updated") entry.Property(x => x.UpdatedAt).CurrentValue = DateTime.UtcNow;

            AuditLogs.Add(new AuditLog
            {
                ActorId = currentUser.IdOrNull,
                Action = action,
                EntityName = entry.Metadata.ClrType.Name,
                EntityId = entry.Entity.Id,
                Changes = JsonSerializer.Serialize(changes, AuditJson),
                CorrelationId = currentUser.CorrelationId
            });
        }
    }

    private static Dictionary<string, object> Changes(EntityEntry entry)
    {
        var added = entry.State == EntityState.Added;
        return entry.Properties
            .Where(p => p.Metadata.PropertyInfo != null && (added ? p.CurrentValue != null : p.IsModified))
            .ToDictionary(p => p.Metadata.Name, object (p) =>
            {
                var secret = p.Metadata.PropertyInfo!.IsDefined(typeof(NotAuditedAttribute));
                return new
                {
                    old = added ? null : secret ? "[redacted]" : p.OriginalValue,
                    @new = secret ? "[redacted]" : p.CurrentValue
                };
            });
    }
}
