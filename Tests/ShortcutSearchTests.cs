using System.Globalization;
using HappyPhoton.Views;
using Xunit;

namespace HappyPhoton.Tests;

public sealed class ShortcutSearchTests
{
    [Fact]
    public void OneWord_KeepsMatchingRowsUnderTheirHeadingsInCatalogOrder()
    {
        AssertShown("crop",
            ("Navigation and views", ["Enter", "Escape"]),
            ("Organize", ["X"]),
            ("Develop and edit", ["R"]));
    }

    [Theory]
    [InlineData("ctrl+shift+c")]
    [InlineData("CTRL+SHIFT+C")]
    [InlineData("Ctrl+Shift+C")]
    public void KeyLabel_MatchesInAnyCase(string query)
    {
        AssertShown(query, ("Develop and edit", ["Ctrl+Shift+C"]));
    }

    [Fact]
    public void KeyLabelWords_MatchInAnyCase()
    {
        AssertShown("PAGE DOWN", ("Navigation and views", ["Page Up  /  Page Down"]));
    }

    [Fact]
    public void KeyLabelPrefix_FindsEveryRowWithThatChord()
    {
        AssertShown("ctrl+shift",
            ("Develop and edit", ["Ctrl+Shift+C", "Ctrl+Shift+V", "Ctrl+Shift+S", "Ctrl+Y  /  Ctrl+Shift+Z"]),
            ("Export", ["Ctrl+Shift+E"]));
    }

    [Theory]
    [InlineData("copy settings")]
    [InlineData("settings copy")]
    public void TwoWords_MatchInAnyOrder(string query)
    {
        AssertShown(query, ("Develop and edit", ["Ctrl+Shift+C"]));
    }

    [Fact]
    public void WordsMayComeFromTheKeyLabelAndTheActionTogether()
    {
        AssertShown("shift+r jpeg", ("Develop and edit", ["Shift+R"]));
    }

    [Fact]
    public void SurroundingAndRepeatedSpaces_AreIgnored()
    {
        Assert.Equal(Keys(ShortcutSearch.Filter(ShortcutCatalog.Groups, "crop")),
            Keys(ShortcutSearch.Filter(ShortcutCatalog.Groups, "   crop  ")));
        Assert.Equal(Keys(ShortcutSearch.Filter(ShortcutCatalog.Groups, "copy settings")),
            Keys(ShortcutSearch.Filter(ShortcutCatalog.Groups, "  copy    settings ")));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("     ")]
    public void EmptyOrAllSpaceQuery_IsTheFullCatalog(string? query)
    {
        Assert.Same(ShortcutCatalog.Groups, ShortcutSearch.Filter(ShortcutCatalog.Groups, query));
    }

    [Fact]
    public void SymbolKeys_Match()
    {
        AssertShown("\\", ("Develop and edit", ["\\"]));
        AssertShown("[", ("Develop and edit", ["[  /  ]", "Shift+[  /  Shift+]"]));
    }

    [Theory]
    [InlineData("organize")]
    [InlineData("Organize")]
    public void WordOnlyInAHeading_FindsNoRows(string query)
    {
        Assert.Empty(ShortcutSearch.Filter(ShortcutCatalog.Groups, query));
    }

    [Fact]
    public void Miss_IsEmpty()
    {
        Assert.Empty(ShortcutSearch.Filter(ShortcutCatalog.Groups, "zzz"));
        Assert.Empty(ShortcutSearch.Filter(ShortcutCatalog.Groups, "crop zzz"));
    }

    [Fact]
    public void Matching_IsCultureInvariant()
    {
        var previous = CultureInfo.CurrentCulture;

        try
        {
            // In Turkish, culture-aware case folding maps "I" to dotless "ı", so "IMAGE" would miss "image".
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
            var shown = ShortcutSearch.Filter(ShortcutCatalog.Groups, "IMAGE");

            Assert.Contains(shown.SelectMany(group => group.Entries), entry => entry.Keys == "Ctrl+Shift+C");
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Filter_KeepsTheCatalogsOwnRowsAndLeavesTheCatalogUnchanged()
    {
        var counts = ShortcutCatalog.Groups.Select(group => group.Entries.Count).ToArray();

        var shown = ShortcutSearch.Filter(ShortcutCatalog.Groups, "crop");

        Assert.All(shown.SelectMany(group => group.Entries),
            entry => Assert.Contains(ShortcutCatalog.Groups.SelectMany(group => group.Entries),
                original => ReferenceEquals(original, entry)));
        Assert.Equal(counts, ShortcutCatalog.Groups.Select(group => group.Entries.Count));
    }

    private static void AssertShown(string query, params (string Title, string[] Keys)[] expected)
    {
        var shown = ShortcutSearch.Filter(ShortcutCatalog.Groups, query);

        Assert.Equal(expected.Select(group => group.Title), shown.Select(group => group.Title));
        Assert.Equal(expected.Select(group => string.Join("|", group.Keys)),
            shown.Select(group => string.Join("|", group.Entries.Select(entry => entry.Keys))));
    }

    private static string[] Keys(IReadOnlyList<ShortcutGroup> groups) =>
        groups.SelectMany(group => group.Entries.Select(entry => $"{group.Title}:{entry.Keys}")).ToArray();
}
