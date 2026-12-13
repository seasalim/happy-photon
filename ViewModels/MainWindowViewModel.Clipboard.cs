using CommunityToolkit.Mvvm.ComponentModel;

namespace HappyPhoton.ViewModels;

public partial class MainWindowViewModel
{
    private CancellationTokenSource? _clipboardFailureCts;

    // Tops the status order for three seconds: an ordinary transient status
    // would stay hidden under a persistent one such as an online-only photo.
    [ObservableProperty]
    private string? _clipboardFailureStatus;

    private async Task CopyTextToClipboardAsync(string text, string failureStatus)
    {
        try
        {
            if (CopyToClipboardAsync is { } copy)
            {
                await copy(text);
                return;
            }
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine(
                $"Clipboard copy failed: {exception.Message}");
        }

        ShowClipboardFailure(failureStatus);
    }

    private void ShowClipboardFailure(string text)
    {
        ClipboardFailureStatus = text;
        var debounce = ReplaceDebounce(ref _clipboardFailureCts);
        _ = DebouncedAction.RunAsync(
            "clipboard failure status",
            TimeSpan.FromSeconds(3),
            debounce.Token,
            () =>
            {
                // An expiry already queued when a newer failure replaced it leaves that one.
                if (ReferenceEquals(_clipboardFailureCts, debounce))
                {
                    ClipboardFailureStatus = null;
                }

                return Task.CompletedTask;
            },
            timeProvider: _timeProvider);
    }

    partial void OnClipboardFailureStatusChanged(string? value) =>
        OnPropertyChanged(nameof(StatusMessage));
}
