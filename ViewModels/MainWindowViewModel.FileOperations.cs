using CommunityToolkit.Mvvm.Input;
using HappyPhoton.Services;

namespace HappyPhoton.ViewModels;

public sealed record FileOperationFailure(string Path, string Reason);

public partial class MainWindowViewModel
{
    [RelayCommand]
    private async Task CopyImagePathsAsync()
    {
        var targets = ResolveActionTargets().Targets;
        if (targets.Count == 0) return;

        await CopyTextToClipboardAsync(
            string.Join(Environment.NewLine, targets.Select(image => image.FilePath)),
            "Unable to copy file paths");
    }

    [RelayCommand]
    private async Task CopyImageFileNamesAsync()
    {
        var targets = ResolveActionTargets().Targets;
        if (targets.Count == 0) return;

        // Versions share their file's name, so each file is listed once, at its first tile.
        var names = targets
            .DistinctBy(image => image.FilePath, PathComparison.Comparer)
            .Select(image => image.FileName);
        await CopyTextToClipboardAsync(
            string.Join(Environment.NewLine, names),
            "Unable to copy filenames");
    }

    [RelayCommand]
    private async Task RevealImageAsync()
    {
        if (IsFullScreenMode || SelectedImage == null) return;

        if (!await _fileOperationService.RevealFileAsync(SelectedImage.FilePath))
            ShowTransientStatus("Unable to reveal the selected file");
    }

    public async Task RevealFolderAsync(string path)
    {
        if (!await _fileOperationService.OpenFolderAsync(path))
            ShowTransientStatus("Unable to reveal the selected folder");
    }
}
