using CommunityToolkit.Mvvm.ComponentModel;
using HappyPhoton.Models;
using HappyPhoton.Services;

namespace HappyPhoton.ViewModels;

public partial class MainWindowViewModel
{
    [ObservableProperty]
    private bool _lensDistortion = true;

    [ObservableProperty]
    private bool _lensChromaticAberration = true;

    [ObservableProperty]
    private bool _lensVignetting;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LensSourceText))]
    private LensPrescriptionSummary? _lensPrescription;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedLensName))]
    private string? _lensProfileOverride;

    public IReadOnlyList<string> LensChoices { get; private set; } = ["Automatic"];
    public bool HasLensChoices => LensPrescription?.Camera != null;
    // A saved pick of a renamed lens shows the renamed menu entry; the saved name stays
    // until the user chooses another lens.
    public string SelectedLensName
    {
        get => LensProfileOverride == null
            ? "Automatic"
            : LensPrescription is { IsManual: true, ManualChoice: { } choice } summary &&
                summary.LensName == LensProfileOverride
                ? choice
                : LensProfileOverride;
        set
        {
            if (value == null || value == SelectedLensName) return;

            LensProfileOverride = value == "Automatic" ? null : value;
        }
    }

    partial void OnLensProfileOverrideChanged(string? value) => OnEditValueChanged();

    public bool IsOpticsEnabled => IsHighlightHandlingEnabled;
    public bool HasLensDistortion => LensPrescription?.HasDistortion == true;
    public bool HasLensChromaticAberration =>
        LensPrescription?.HasChromaticAberration == true;
    public bool HasLensVignetting => LensPrescription?.HasVignetting == true;

    public string LensSourceText => LensPrescription?.HasAny == true
        ? $"{LensPrescription.LensName ?? "Embedded lens"} · {LensPrescription.Source}" +
            (LensPrescription.IsManual ? " · Manual" : string.Empty)
        : LensPrescription?.IsManual == true
            ? $"{LensPrescription.LensName} · No correction data · Manual"
            : "No correction data for this lens";

    partial void OnLensDistortionChanged(bool value) => OnEditValueChanged();
    partial void OnLensChromaticAberrationChanged(bool value) => OnEditValueChanged();
    partial void OnLensVignettingChanged(bool value) => OnEditValueChanged();

    partial void OnLensPrescriptionChanged(LensPrescriptionSummary? value)
    {
        if (!ReferenceEquals(value?.CompatibleLenses, _lensChoicesSource))
        {
            _lensChoicesSource = value?.CompatibleLenses;
            LensChoices = ["Automatic", .. value?.CompatibleLenses ?? []];
            OnPropertyChanged(nameof(LensChoices));
        }

        OnPropertyChanged(nameof(SelectedLensName));
        OnPropertyChanged(nameof(HasLensChoices));
        OnPropertyChanged(nameof(HasLensDistortion));
        OnPropertyChanged(nameof(HasLensChromaticAberration));
        OnPropertyChanged(nameof(HasLensVignetting));
    }

    private IReadOnlyList<string>? _lensChoicesSource;

    private void SaveLensTo(EditSettings target)
    {
        target.Lens.ProfileOverride = LensProfileOverride;
        target.Lens.Distortion = LensDistortion;
        target.Lens.ChromaticAberration = LensChromaticAberration;
        target.Lens.Vignetting = LensVignetting;
    }

    private void LoadLensFrom(EditSettings source)
    {
        LensProfileOverride = source.Lens.ProfileOverride;
        LensDistortion = source.Lens.Distortion;
        LensChromaticAberration = source.Lens.ChromaticAberration;
        LensVignetting = source.Lens.Vignetting;
    }

    internal void ApplyLensPrescription(
        bool isRawSource,
        LensPrescriptionSummary? prescription)
    {
        LensPrescription = isRawSource ? prescription : null;
        OnPropertyChanged(nameof(IsOpticsEnabled));
    }
}
