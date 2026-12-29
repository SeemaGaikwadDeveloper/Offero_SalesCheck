namespace Offero.Application.Security;

public static class Roles
{
    /// <summary>Full control: approve/reject/publish/remove sales, delete catalogue data, read the audit log.</summary>
    public const string Admin = "Admin";

    /// <summary>Enters and edits retailers, stores, brands and sales; submits sales for review.</summary>
    public const string Editor = "Editor";

    public static IReadOnlyList<string> All { get; } = [Admin, Editor];
}

public static class Policies
{
    public const string Staff = "staff";
    public const string Admin = "admin";
}

/// <summary>The authenticated user of the current request, if any (null in background jobs).</summary>
public interface ICurrentUser
{
    Guid? UserId { get; }

    string? Email { get; }

    bool IsInRole(string role);
}
