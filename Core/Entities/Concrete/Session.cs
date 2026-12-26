using System;

namespace Core.Entities.Concrete;

/// <summary>One signed-in device. Access tokens carry its id and stop working as soon as it is revoked.</summary>
public class Session : IEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid AccountId { get; set; }
    public Account Account { get; set; }

    /// <summary>SHA-256 of the current refresh token. The token itself is never stored.</summary>
    public string TokenHash { get; set; }

    /// <summary>The token before the last refresh. Seeing it again means it was copied.</summary>
    public string PreviousTokenHash { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }
}
