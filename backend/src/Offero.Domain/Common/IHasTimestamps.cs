namespace Offero.Domain.Common;

/// <summary>Set automatically by the persistence layer on insert/update.</summary>
public interface IHasTimestamps
{
    DateTimeOffset CreatedAt { get; set; }

    DateTimeOffset UpdatedAt { get; set; }
}
