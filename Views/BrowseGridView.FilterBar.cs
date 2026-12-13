using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using CommunityToolkit.Mvvm.Input;
using HappyPhoton.Models;
using HappyPhoton.ViewModels;

namespace HappyPhoton.Views;

public partial class BrowseGridView
{
    private void UpdateFilterBar()
    {
        UpdateFilterButtons();
        UpdateFlagFilterButtons();
        UpdateFilterOverflowFades();
    }

    private void UpdateFilterButtons()
    {
        FilterRawButton.Classes.Set(
            "active",
            FileTypeFilter == ImageFileTypeFilter.Raw);
        FilterJpegButton.Classes.Set(
            "active",
            FileTypeFilter == ImageFileTypeFilter.Jpeg);
    }

    private void UpdateFlagFilterButtons()
    {
        FlagFilterPickedButton.Classes.Set(
            "active",
            FlagFilter == HappyPhoton.Models.FlagFilter.Picked);
        FlagFilterRejectedButton.Classes.Set(
            "active",
            FlagFilter == HappyPhoton.Models.FlagFilter.Rejected);
    }

    private void UpdateFilterOverflowFades()
    {
        const double tolerance = 0.5;
        var maximumOffset = Math.Max(
            0,
            FilterScrollViewer.Extent.Width - FilterScrollViewer.Viewport.Width);
        var overflows = maximumOffset > tolerance;
        FilterLeftFade.IsVisible =
            overflows && FilterScrollViewer.Offset.X > tolerance;
        FilterRightFade.IsVisible =
            overflows && FilterScrollViewer.Offset.X < maximumOffset - tolerance;
    }

    private void OnFilterScrollChanged(object? sender, ScrollChangedEventArgs e) =>
        UpdateFilterOverflowFades();

    private void OnFilterScrollViewerSizeChanged(object? sender, SizeChangedEventArgs e) =>
        UpdateFilterOverflowFades();

    private void OnClearFiltersClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel)
            viewModel.Browse.ClearFilters();
    }

    // A local binding runs before the window's Enter, which would open Loupe instead.
    private void ConfigureClearAllFiltersKeys() =>
        ClearAllFiltersButton.KeyBindings.Add(new KeyBinding
        {
            Gesture = new KeyGesture(Key.Enter),
            Command = new RelayCommand(ClearAllFilters)
        });

    private void OnClearAllFiltersClick(object? sender, RoutedEventArgs e) =>
        ClearAllFilters();

    // The button hides as the filters clear, so focus goes to the grid,
    // where arrow keys and the assessment keys act on photos.
    private void ClearAllFilters()
    {
        if (DataContext is not MainWindowViewModel viewModel) return;

        viewModel.Browse.ClearFilters();
        Focus();
    }

    private void OnFilterRawClick(object? sender, RoutedEventArgs e) =>
        FileTypeFilter = FileTypeFilter == ImageFileTypeFilter.Raw
            ? ImageFileTypeFilter.All
            : ImageFileTypeFilter.Raw;

    private void OnFilterJpegClick(object? sender, RoutedEventArgs e) =>
        FileTypeFilter = FileTypeFilter == ImageFileTypeFilter.Jpeg
            ? ImageFileTypeFilter.All
            : ImageFileTypeFilter.Jpeg;

    private void OnFlagFilterPickedClick(object? sender, RoutedEventArgs e) =>
        FlagFilter = FlagFilter == HappyPhoton.Models.FlagFilter.Picked
            ? HappyPhoton.Models.FlagFilter.All
            : HappyPhoton.Models.FlagFilter.Picked;

    private void OnFlagFilterRejectedClick(object? sender, RoutedEventArgs e) =>
        FlagFilter = FlagFilter == HappyPhoton.Models.FlagFilter.Rejected
            ? HappyPhoton.Models.FlagFilter.All
            : HappyPhoton.Models.FlagFilter.Rejected;

}
