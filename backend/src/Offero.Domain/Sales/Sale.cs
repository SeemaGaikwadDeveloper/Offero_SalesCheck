using Offero.Domain.Catalogue;
using Offero.Domain.Common;

namespace Offero.Domain.Sales;

/// <summary>
/// A sale campaign of a retailer ("Mid-season sale, up to 50 % on knitwear").
/// Every sale points to its source and records when it was last checked.
/// </summary>
public sealed class Sale : Entity
{
    public Guid RetailerId { get; set; }

    public Retailer Retailer { get; set; } = null!;

    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }

    /// <summary>Language of the original title/description (de or en).</summary>
    public string Language { get; set; } = Locales.German;

    public SaleType SaleType { get; set; }

    public SaleChannel Channel { get; set; }

    public int? DiscountMinPct { get; private set; }

    public int? DiscountMaxPct { get; private set; }

    /// <summary>Free text for offers that are not a plain percentage, e.g. "2nd item −30 %".</summary>
    public string? DiscountText { get; private set; }

    public DateTimeOffset StartsAt { get; set; }

    /// <summary>Null means "while stocks last" / no announced end.</summary>
    public DateTimeOffset? EndsAt { get; set; }

    /// <summary>True: valid in all stores of the retailer. False: only in <see cref="Stores"/>.</summary>
    public bool AppliesToAllStores { get; set; } = true;

    public string SourceUrl { get; set; } = string.Empty;

    public Guid? DataSourceId { get; set; }

    public string? ExternalRef { get; set; }

    public string Fingerprint { get; set; } = string.Empty;

    public SaleStatus Status { get; private set; } = SaleStatus.Draft;

    public DateTimeOffset LastCheckedAt { get; set; }

    public DateTimeOffset? PublishedAt { get; private set; }

    public Guid? PublishedBy { get; private set; }

    public Guid? CreatedBy { get; set; }

    /// <summary>Reviewer's reason when the sale was rejected; cleared when it is published.</summary>
    public string? ReviewNote { get; private set; }

    public bool IsSample { get; set; }

    /// <summary>When alert matching handled this sale as "new". Null: not yet.</summary>
    public DateTimeOffset? AlertsProcessedAt { get; set; }

    public ICollection<SaleTranslation> Translations { get; set; } = [];

    public ICollection<Store> Stores { get; set; } = [];

    public ICollection<Brand> Brands { get; set; } = [];

    public ICollection<Category> Categories { get; set; } = [];

    public void SetDiscount(int? minPct, int? maxPct, string? text)
    {
        Discount.EnsureValid(minPct, maxPct);
        DiscountMinPct = minPct;
        DiscountMaxPct = maxPct;
        DiscountText = string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }

    public void ChangeStatus(SaleStatus to, DateTimeOffset now, Guid? actorId = null, string? note = null)
    {
        if (!SaleStatusTransitions.CanTransition(Status, to))
        {
            throw new InvalidOperationException($"A sale cannot move from {Status} to {to}.");
        }

        Status = to;
        switch (to)
        {
            case SaleStatus.Published:
                PublishedAt = now;
                PublishedBy = actorId;
                ReviewNote = null;
                break;
            case SaleStatus.Rejected:
                ReviewNote = note;
                break;
        }
    }

    public bool IsVisibleAt(DateTimeOffset now) =>
        Status == SaleStatus.Published && StartsAt <= now && (EndsAt is null || EndsAt > now);
}
