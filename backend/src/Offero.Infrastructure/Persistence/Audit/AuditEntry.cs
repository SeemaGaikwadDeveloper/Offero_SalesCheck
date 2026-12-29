namespace Offero.Infrastructure.Persistence.Audit;

public sealed class AuditEntry
{
    public long Id { get; set; }

    public DateTimeOffset At { get; set; }

    public Guid? ActorUserId { get; set; }

    public string? ActorEmail { get; set; }

    /// <summary>create, update or delete.</summary>
    public string Action { get; set; } = string.Empty;

    /// <summary>Table name, e.g. "sales" or "sale_brands".</summary>
    public string EntityType { get; set; } = string.Empty;

    public string EntityId { get; set; } = string.Empty;

    /// <summary>JSON: created/deleted values, or { property: { old, new } } for updates.</summary>
    public string? Changes { get; set; }
}
