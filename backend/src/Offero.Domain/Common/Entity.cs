namespace Offero.Domain.Common;

/// <summary>
/// Base type for all persisted entities. Ids are UUID v7 (time-ordered),
/// which keeps B-tree indexes compact and makes ids sortable by creation time.
/// </summary>
public abstract class Entity : IHasTimestamps
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
