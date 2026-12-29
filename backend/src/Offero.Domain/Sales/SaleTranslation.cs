namespace Offero.Domain.Sales;

/// <summary>Title/description of a sale in another interface language.</summary>
public sealed class SaleTranslation
{
    public Guid SaleId { get; set; }

    public string Locale { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }
}
