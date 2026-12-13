using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using HappyPhoton.Services;
using HappyPhoton.ViewModels;

namespace HappyPhoton.Views;

public partial class HelpAboutDialog : Window
{
    private AppBuildIdentity BuildIdentity { get; } = AppBuildInfo.Identity;
    private readonly Func<Uri, Task<bool>>? _launchUriAsync;

    public HelpAboutDialog() : this(null)
    {
    }

    internal HelpAboutDialog(
        MainWindowViewModel? viewModel,
        Func<Uri, Task<bool>>? launchUriAsync = null,
        bool showKeyboardShortcuts = false,
        TimeProvider? timeProvider = null)
    {
        InitializeComponent();
        ViewModel = viewModel;
        _launchUriAsync = launchUriAsync;
        _clock = timeProvider ?? TimeProvider.System;
        IsSeasonalHintVisible = SeasonalHint.IsHintDay(_clock);
        DataContext = this;
        WatchSnowGesture();

        ShowShortcuts(null);
        ShortcutSearchBox.TextChanged += (_, _) => ShowShortcuts(ShortcutSearchBox.Text);

        // Opened on Keyboard shortcuts, typing searches at once; opened on About, focus is left alone.
        Opened += (_, _) =>
        {
            if (ShortcutsTab.IsSelected) ShortcutSearchBox.Focus();
        };

        if (!showKeyboardShortcuts && viewModel?.IsUpdateAvailable == true)
        {
            HelpAboutTabs.SelectedIndex = 1;
        }
    }

    public MainWindowViewModel? ViewModel { get; }

    public string VersionDisplayText => $"Version · {BuildIdentity.FriendlyVersion}";

    /// <summary>Read once, when the dialog is built: the small snowflake after the version.</summary>
    public bool IsSeasonalHintVisible { get; }

    public string SourceRevisionDisplayText => BuildIdentity.ShortSourceRevision is { } revision
        ? $"Source revision · {revision}"
        : BuildIdentity.Provenance == BuildIdentityProvenance.UnstampedLocalFallback
            ? "Source revision · unstamped local build"
            : "Source revision · unavailable (incomplete stamp)";

    public string BuildDateDisplayText => BuildIdentity.DateDisplayText;

    public string CopyrightText => BuildIdentity.Copyright;

    public bool HasProjectUrl => BuildIdentity.ProjectUrl != null;

    public bool HasLicenseUrl => BuildIdentity.LicenseUrl != null;

    public bool HasThirdPartyNoticesUrl => BuildIdentity.ThirdPartyNoticesUrl != null;

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            // Escape in the search field clears its text first; anywhere else it closes Help.
            if (ShortcutSearchBox.IsFocused && !string.IsNullOrEmpty(ShortcutSearchBox.Text))
            {
                ShortcutSearchBox.Clear();
            }
            else
            {
                Close();
            }

            e.Handled = true;
            return;
        }

        base.OnKeyDown(e);
    }

    // The rows the query matches, or the miss line; every change of query starts at the top.
    private void ShowShortcuts(string? query)
    {
        var groups = ShortcutSearch.Filter(ShortcutCatalog.Groups, query);
        ShortcutList.ItemsSource = groups;
        NoShortcutsText.IsVisible = groups.Count == 0;
        ShortcutScroll.Offset = default;
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();

    private void OnShowTipsClick(object? sender, RoutedEventArgs e)
    {
        ViewModel?.ShowAllTipsCommand.Execute(null);
        Close();
    }

    private async void OnCopyVersionInfoClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            if (TopLevel.GetTopLevel(this)?.Clipboard is not { } clipboard)
            {
                CopyFeedbackText.Text = "Clipboard is not available.";
                return;
            }

            await clipboard.SetTextAsync(
                ViewModel?.RawRuntimeSupportText ?? BuildIdentity.SupportText);
            CopyFeedbackText.Text = "Version info copied.";
        }
        catch (Exception)
        {
            CopyFeedbackText.Text = "Could not copy version info.";
        }
    }

    private async void OnProjectClick(object? sender, RoutedEventArgs e) =>
        await OpenUrlAsync(BuildIdentity.ProjectUrl, "project");

    private async void OnLicenseClick(object? sender, RoutedEventArgs e) =>
        await OpenUrlAsync(BuildIdentity.LicenseUrl, "license");

    private async void OnThirdPartyNoticesClick(object? sender, RoutedEventArgs e) =>
        await OpenUrlAsync(BuildIdentity.ThirdPartyNoticesUrl, "third-party notices");

    private async void OnUpgradeClick(object? sender, RoutedEventArgs e)
    {
        var uri = ViewModel?.UpgradeUri;
        try
        {
            if (uri == null || !await LaunchUriAsync(uri))
            {
                UpdateActionFeedbackText.Text = "Could not open the update destination.";
                return;
            }

            UpdateActionFeedbackText.Text = string.Empty;
        }
        catch (Exception)
        {
            UpdateActionFeedbackText.Text = "Could not open the update destination.";
        }
    }

    private async Task OpenUrlAsync(string? url, string description)
    {
        try
        {
            if (url == null || !await LaunchUriAsync(new Uri(url)))
            {
                CopyFeedbackText.Text = $"Could not open {description}.";
                return;
            }

            CopyFeedbackText.Text = string.Empty;
        }
        catch (Exception)
        {
            CopyFeedbackText.Text = $"Could not open {description}.";
        }
    }

    private Task<bool> LaunchUriAsync(Uri uri)
    {
        if (_launchUriAsync != null)
        {
            return _launchUriAsync(uri);
        }

        var launcher = TopLevel.GetTopLevel(this)?.Launcher;
        return launcher?.LaunchUriAsync(uri) ?? Task.FromResult(false);
    }
}
