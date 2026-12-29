namespace Offero.Infrastructure.Persistence;

public sealed class DatabaseOptions
{
    public const string SectionName = "Database";
    public const string ConnectionStringName = "Postgres";

    /// <summary>Apply pending SQL migrations when the API starts (on in Development and Docker).</summary>
    public bool MigrateOnStartup { get; set; }
}
