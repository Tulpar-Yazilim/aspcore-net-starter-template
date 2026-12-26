using System;

namespace Core.Entities.Concrete;

/// <summary>Who changed what. Written by AppDbContext in the same transaction as the change.</summary>
public class AuditLog : IEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Null for anonymous requests and background jobs.</summary>
    public Guid? ActorId { get; set; }

    /// <summary>Created, Updated or Deleted.</summary>
    public string Action { get; set; }

    public string EntityName { get; set; }
    public Guid EntityId { get; set; }

    /// <summary>JSON: { "Property": { "old": ..., "new": ... } }</summary>
    public string Changes { get; set; }

    public string CorrelationId { get; set; }
}
