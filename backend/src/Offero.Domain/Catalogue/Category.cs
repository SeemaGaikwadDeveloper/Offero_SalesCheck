using Offero.Domain.Common;

namespace Offero.Domain.Catalogue;

/// <summary>Fashion category (women, men, shoes, …). Reference data, seeded by migration.</summary>
public sealed class Category : Entity
{
    public Guid? ParentId { get; set; }

    public string Slug { get; set; } = string.Empty;

    public string NameDe { get; set; } = string.Empty;

    public string NameEn { get; set; } = string.Empty;

    public int SortOrder { get; set; }

    public string NameFor(string locale) =>
        string.Equals(locale, Locales.English, StringComparison.OrdinalIgnoreCase) ? NameEn : NameDe;
}
