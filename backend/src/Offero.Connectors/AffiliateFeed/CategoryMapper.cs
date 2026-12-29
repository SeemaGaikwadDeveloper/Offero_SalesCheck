namespace Offero.Connectors.AffiliateFeed;

/// <summary>Maps feed category paths and product names onto Offero's category slugs by keyword.</summary>
public static class CategoryMapper
{
    // Substrings work for German compounds ("Damenschuhe"); whole words avoid "women" ⊃ "men".
    private static readonly (string Slug, string[] Substrings, string[] Words)[] Rules =
    [
        ("women", ["damen", "frauen"], ["women", "womens", "woman", "ladies"]),
        ("men", ["herren", "männer"], ["men", "mens", "man"]),
        ("kids", ["kinder", "mädchen", "jungen", "baby"], ["kids", "kid", "girls", "boys", "junior"]),
        ("shoes", ["schuh", "sneaker", "stiefel", "sandal", "shoe", "loafer", "pumps"], ["boots"]),
        ("bags", ["tasche", "rucksack", "backpack", "handbag"], ["bag", "bags"]),
        ("accessories", ["accessoire", "accessor", "gürtel", "mütze", "schal", "handschuh", "sonnenbrille", "sunglasses"], ["belt", "scarf", "cap", "hat", "gloves"]),
        ("sportswear", ["sport", "running", "training", "fitness", "yoga"], ["lauf"]),
        ("outdoor", ["outdoor", "wander", "hiking", "trekking"], []),
        ("lingerie", ["wäsche", "lingerie", "dessous", "underwear"], ["bh", "bra"]),
        ("jewellery", ["schmuck", "jewel", "armband", "halskette"], ["uhr", "uhren", "watch", "watches", "ring", "ringe"]),
    ];

    public static IEnumerable<string> Map(string? category, string? productName)
    {
        var text = $"{category} {productName}".ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(text))
        {
            yield break;
        }
        var words = text.Split(text.Where(c => !char.IsLetter(c)).Distinct().ToArray(), StringSplitOptions.RemoveEmptyEntries)
            .ToHashSet();
        foreach (var (slug, substrings, wholeWords) in Rules)
        {
            if (substrings.Any(text.Contains) || wholeWords.Any(words.Contains))
            {
                yield return slug;
            }
        }
    }
}
