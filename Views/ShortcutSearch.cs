namespace HappyPhoton.Views;

/// <summary>
/// The Help search over the shortcut catalog. A row matches when every word of the query appears
/// in its key label or its action, ignoring case and culture; group titles are never searched.
/// </summary>
public static class ShortcutSearch
{
    /// <summary>
    /// The groups with a matching row, in catalog order, each keeping its title and only its
    /// matching rows. An empty or all-space query returns <paramref name="groups"/> itself.
    /// </summary>
    public static IReadOnlyList<ShortcutGroup> Filter(IReadOnlyList<ShortcutGroup> groups, string? query)
    {
        var words = query?.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries) ?? [];
        if (words.Length == 0) return groups;

        var shown = new List<ShortcutGroup>();

        foreach (var group in groups)
        {
            var entries = group.Entries.Where(entry => Matches(entry, words)).ToArray();
            if (entries.Length > 0) shown.Add(group with { Entries = entries });
        }

        return shown;
    }

    private static bool Matches(ShortcutEntry entry, string[] words) =>
        words.All(word =>
            entry.Keys.Contains(word, StringComparison.OrdinalIgnoreCase)
            || entry.Action.Contains(word, StringComparison.OrdinalIgnoreCase));
}
