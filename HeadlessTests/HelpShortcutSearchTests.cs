using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HappyPhoton.Views;
using Xunit;

namespace HappyPhoton.Tests;

// The search field on Help's Keyboard shortcuts tab, with Help shown on its own as the
// showcase shows it (Dark, 680x680, clock pinned to 15 June).
public sealed class HelpShortcutSearchTests
{
    [AvaloniaFact]
    public void Field_IsOnTheShortcutsTabOnly_AndStaysInPlaceWhileTheListScrolls()
    {
        using var help = new Help();
        var field = help.Field;

        Assert.Same(help.Dialog.FindControl<TabItem>("ShortcutsTab"), field.FindLogicalAncestorOfType<TabItem>());
        Assert.Empty(help.Dialog.FindControl<TabItem>("AboutTab")!.GetLogicalDescendants().OfType<TextBox>());
        Assert.Equal("Search shortcuts", field.PlaceholderText);
        Assert.Equal("Search shortcuts", AutomationProperties.GetName(field));
        Assert.Contains("clearButton", field.Classes);
        Assert.DoesNotContain(field, help.Scroll.GetVisualDescendants());
        Assert.True(field.IsFocused);

        var fieldAt = field.TranslatePoint(default, help.Dialog);
        var headingAt = FirstHeading(help).TranslatePoint(default, help.Dialog)!.Value;
        help.Scroll.Offset = new Vector(0, 300);
        help.Settle();

        Assert.Equal(300, help.Scroll.Offset.Y);
        Assert.Equal(headingAt.Y - 300, FirstHeading(help).TranslatePoint(default, help.Dialog)!.Value.Y, 3);
        Assert.Equal(fieldAt, field.TranslatePoint(default, help.Dialog));
        Assert.True(field.IsEffectivelyVisible);

        help.Tabs.SelectedIndex = 1;
        help.Settle();
        var shownOnAbout = TopLevel.GetTopLevel(field) != null && field.IsEffectivelyVisible;

        Assert.False(shownOnAbout);
    }

    [AvaloniaFact]
    public void Query_ShowsMatchingRowsUnderTheirHeadings()
    {
        using var help = new Help();

        help.Type("crop");

        Assert.Equal(["Navigation and views", "Organize", "Develop and edit"], help.HeadingTexts());
        Assert.Equal(["Enter", "Escape", "X", "R"], help.KeyTexts());
        Assert.False(help.Miss.IsVisible);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Miss_ShowsOnlyNoShortcutsFoundInTextMuted(bool middleGray)
    {
        var theme = middleGray ? HappyPhotonThemes.MidGray : ThemeVariant.Dark;
        using var help = new Help(theme);

        help.Type("zzz");

        Assert.True(help.Miss.IsEffectivelyVisible);
        Assert.Equal("No shortcuts found", help.Miss.Text);
        Assert.Equal(ThemeResourceTests.Brush("TextMuted", theme).Color,
            Assert.IsAssignableFrom<ISolidColorBrush>(help.Miss.Foreground).Color);
        Assert.Empty(help.HeadingTexts());
        Assert.Empty(help.KeyTexts());

        var miss = help.Miss.TranslatePoint(default, help.Dialog)!.Value;
        var list = help.Scroll.TranslatePoint(default, help.Dialog)!.Value;
        Assert.Equal(list.Y + 16, miss.Y, 3);
        Assert.Equal(list.X + 20, miss.X, 3);
    }

    [AvaloniaFact]
    public void DeletingTheText_RestoresTheFullListAndKeepsHelpOpen()
    {
        using var help = new Help();
        var full = help.KeyTexts();
        help.Type("crop");

        for (var i = 0; i < 4; i++) help.Press(Key.Back);

        Assert.Equal(string.Empty, help.Field.Text);
        Assert.Same(ShortcutCatalog.Groups, help.List.ItemsSource);
        Assert.Equal(full, help.KeyTexts());
        Assert.False(help.Miss.IsVisible);
        Assert.True(help.Dialog.IsVisible);
    }

    [AvaloniaFact]
    public void ClearButton_ShowsWhileTheFieldHoldsTextAndHasFocus_AndRestoresTheFullList()
    {
        using var help = new Help();

        Assert.Null(ClearButton(help));

        help.Type("crop");
        var clear = ClearButton(help);
        Assert.NotNull(clear);
        Assert.True(clear.IsEffectivelyVisible);

        var center = clear.TranslatePoint(new Point(clear.Bounds.Width / 2, clear.Bounds.Height / 2), help.Dialog)!.Value;
        help.Dialog.MouseDown(center, MouseButton.Left);
        help.Dialog.MouseUp(center, MouseButton.Left);
        help.Settle();

        Assert.Equal(string.Empty, help.Field.Text);
        Assert.Same(ShortcutCatalog.Groups, help.List.ItemsSource);
        Assert.True(help.Dialog.IsVisible);
        Assert.Null(ClearButton(help));
    }

    [AvaloniaFact]
    public void EscapeInTheFieldWithText_ClearsIt_KeepsFocus_AndKeepsHelpOpen()
    {
        using var help = new Help();
        help.Type("crop");

        help.Press(Key.Escape);

        Assert.Equal(string.Empty, help.Field.Text);
        Assert.Same(ShortcutCatalog.Groups, help.List.ItemsSource);
        Assert.True(help.Field.IsFocused);
        Assert.True(help.Dialog.IsVisible);

        help.Press(Key.Escape);

        Assert.False(help.Dialog.IsVisible);
    }

    [AvaloniaFact]
    public void EscapeWithAnEmptyField_ClosesHelp()
    {
        using var help = new Help();
        Assert.True(help.Field.IsFocused);

        help.Press(Key.Escape);

        Assert.False(help.Dialog.IsVisible);
    }

    [AvaloniaFact]
    public void EscapeOnATabHeaderWithAQuery_ClosesHelp()
    {
        using var help = new Help();
        help.Type("crop");
        help.Dialog.FindControl<TabItem>("ShortcutsTab")!.Focus(NavigationMethod.Tab);
        help.Settle();
        Assert.False(help.Field.IsFocused);

        help.Press(Key.Escape);

        Assert.False(help.Dialog.IsVisible);
    }

    [AvaloniaFact]
    public void EscapeOnAboutWithAKeptQuery_ClosesHelp()
    {
        using var help = new Help();
        help.Type("crop");
        help.Tabs.SelectedIndex = 1;
        help.Dialog.FindControl<TabItem>("AboutTab")!.Focus(NavigationMethod.Tab);
        help.Settle();

        help.Press(Key.Escape);

        Assert.False(help.Dialog.IsVisible);
    }

    [AvaloniaFact]
    public void Enter_DoesNothing()
    {
        using var help = new Help();
        help.Type("crop");
        var keys = help.KeyTexts();

        help.Press(Key.Enter);

        Assert.True(help.Dialog.IsVisible);
        Assert.Equal("crop", help.Field.Text);
        Assert.Equal(keys, help.KeyTexts());
        Assert.True(help.Field.IsFocused);
    }

    [AvaloniaFact]
    public void ReopeningHelp_StartsWithAnEmptyFieldAndTheFullList()
    {
        // Closed with the query still in the field.
        using (var first = new Help())
        {
            first.Type("crop");
            first.Dialog.FindControl<TabItem>("ShortcutsTab")!.Focus(NavigationMethod.Tab);
            first.Press(Key.Escape);
            Assert.False(first.Dialog.IsVisible);
            Assert.Equal("crop", first.Field.Text);
        }

        using var second = new Help();

        Assert.True(string.IsNullOrEmpty(second.Field.Text));
        Assert.Same(ShortcutCatalog.Groups, second.List.ItemsSource);
        Assert.False(second.Miss.IsVisible);
    }

    [AvaloniaFact]
    public void EveryChangeOfQuery_ScrollsTheListToTheTop()
    {
        using var help = new Help();

        foreach (var change in new Action[]
                 {
                     () => help.Type("e"),
                     () => help.Type(" "),
                     () => help.Press(Key.Back),
                     () => help.Press(Key.Back)
                 })
        {
            help.Scroll.Offset = new Vector(0, 200);
            help.Settle();
            Assert.Equal(200, help.Scroll.Offset.Y);

            change();

            Assert.Equal(0, help.Scroll.Offset.Y);
        }

        // Escape in the field with text is a change of query too.
        help.Type("e");
        help.Scroll.Offset = new Vector(0, 200);
        help.Settle();
        Assert.Equal(200, help.Scroll.Offset.Y);

        help.Press(Key.Escape);

        Assert.Equal(string.Empty, help.Field.Text);
        Assert.Equal(0, help.Scroll.Offset.Y);
    }

    [AvaloniaFact]
    public void Query_IsKeptAcrossAboutAndBack()
    {
        using var help = new Help();
        help.Type("crop");
        var keys = help.KeyTexts();

        help.Tabs.SelectedIndex = 1;
        help.Settle();
        help.Tabs.SelectedIndex = 0;
        help.Settle();

        Assert.Equal("crop", help.Field.Text);
        Assert.True(help.Field.IsEffectivelyVisible);
        Assert.Equal(keys, help.KeyTexts());
    }

    private static TextBlock FirstHeading(Help help) =>
        help.Scroll.GetVisualDescendants().OfType<TextBlock>().First(text => text.Classes.Contains("section-label"));

    private static Button? ClearButton(Help help) =>
        help.Field.GetVisualDescendants().OfType<Button>().SingleOrDefault(button => button.IsEffectivelyVisible);

    /// <summary>Help shown on Keyboard shortcuts, as the showcase stages it.</summary>
    private sealed class Help : IDisposable
    {
        private readonly TestUiScope _scope;

        public Help(ThemeVariant? theme = null)
        {
            Dialog = new HelpAboutDialog(null, timeProvider: TestTimeProvider.MidJune()) { Width = 680, Height = 680 };

            // Settling inside the scope's acquisition, so a failure there still closes the dialog
            // and restores the theme.
            _scope = new TestUiScope(Dialog, theme ?? ThemeVariant.Dark, afterShow: Settle);
        }

        public HelpAboutDialog Dialog { get; }

        public TextBox Field => Dialog.FindControl<TextBox>("ShortcutSearchBox")!;

        public ScrollViewer Scroll => Dialog.FindControl<ScrollViewer>("ShortcutScroll")!;

        public ItemsControl List => Dialog.FindControl<ItemsControl>("ShortcutList")!;

        public TextBlock Miss => Dialog.FindControl<TextBlock>("NoShortcutsText")!;

        public TabControl Tabs => Dialog.FindControl<TabControl>("HelpAboutTabs")!;

        public void Type(string text)
        {
            Dialog.KeyTextInput(text);
            Settle();
        }

        public void Press(Key key)
        {
            Dialog.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
            if (Dialog.IsVisible) Dialog.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, null);

            Settle();
        }

        public void Settle()
        {
            Dispatcher.UIThread.RunJobs();
            if (Dialog.IsVisible) HeadlessSettle.Layout(Dialog);
        }

        public string[] HeadingTexts() => Visible<TextBlock>()
            .Where(text => text.Classes.Contains("section-label"))
            .Select(text => text.Text!)
            .ToArray();

        public string[] KeyTexts() => Visible<Border>()
            .Where(border => border.Classes.Contains("key"))
            .Select(border => ((TextBlock)border.Child!).Text!)
            .ToArray();

        public void Dispose() => _scope.Dispose();

        // Rows are realized for the whole list (an ItemsControl without virtualization), so
        // every row of the shown groups is in the tree even when scrolled out of view.
        private IEnumerable<T> Visible<T>() where T : Visual =>
            Scroll.GetVisualDescendants().OfType<T>().Where(control => control.IsEffectivelyVisible);
    }
}
