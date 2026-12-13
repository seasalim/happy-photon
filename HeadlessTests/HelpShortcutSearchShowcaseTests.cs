using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;
using HappyPhoton.Views;
using Xunit;

namespace HappyPhoton.Tests;

// Help's Keyboard shortcuts tab with a query typed into the focused search field, staged as
// DialogChromeShowcaseTests.Help stages the tab (680x680, clock pinned to 15 June).
public sealed class HelpShortcutSearchShowcaseTests
{
    [AvaloniaTheory]
    [InlineData("crop", "help-search-crop", false)]
    [InlineData("crop", "help-search-crop", true)]
    [InlineData("zzz", "help-search-miss", false)]
    [InlineData("zzz", "help-search-miss", true)]
    public void Query(string query, string scene, bool middleGray)
    {
        var dialog = new HelpAboutDialog(null, timeProvider: TestTimeProvider.MidJune());

        ShowcaseTestHelper.Capture($"{scene}-{(middleGray ? "midgray" : "dark")}", dialog, new PixelSize(680, 680),
            middleGray ? HappyPhotonThemes.MidGray : ThemeVariant.Dark,
            shown =>
            {
                var field = shown.FindControl<TextBox>("ShortcutSearchBox")!;
                Assert.True(field.IsFocused);

                shown.KeyTextInput(query);

                Assert.Equal(query, field.Text);
                Assert.Equal(query == "zzz", shown.FindControl<TextBlock>("NoShortcutsText")!.IsVisible);
            });
    }
}
