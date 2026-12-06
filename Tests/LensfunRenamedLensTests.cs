using HappyPhoton.LibRaw.Interop;
using HappyPhoton.Models;
using HappyPhoton.Services;
using Xunit;

namespace HappyPhoton.Tests;

public sealed class LensfunRenamedLensTests
{
    private const string SonyKitLens = "E PZ 16-50mm f/3.5-5.6 OSS I/II";
    private const string Tamron1770 = "Tamron 17-70mm F2.8 B070 Z/RF/X/E";

    [Theory]
    [InlineData("E PZ 16-50mm f/3.5-5.6 OSS", SonyKitLens)]
    [InlineData("Sony E PZ 16-50mm f/3.5-5.6 OSS", SonyKitLens)]
    [InlineData("E 17-70mm F2.8 B070", Tamron1770)]
    [InlineData("Tamron E 17-70mm F2.8 B070", Tamron1770)]
    public void OldExifNameGetsTheRenamedEntryCorrections(string oldName, string successor)
    {
        var expected = Read(successor);
        var actual = Read(oldName);

        Assert.False(actual.Summary!.IsManual);
        AssertSameCorrections(expected, actual);
    }

    [Theory]
    [InlineData("E PZ 16-50mm f/3.5-5.6 OSS", SonyKitLens)]
    [InlineData("Sony E PZ 16-50mm f/3.5-5.6 OSS", SonyKitLens)]
    [InlineData("E 17-70mm F2.8 B070", Tamron1770)]
    [InlineData("Tamron E 17-70mm F2.8 B070", Tamron1770)]
    public void SavedManualPickOfAnOldNameGetsTheRenamedEntryCorrections(
        string oldName, string successor)
    {
        var expected = Read(successor);
        var actual = Read("Unknown lens", oldName);

        Assert.True(actual.Summary!.IsManual);
        Assert.Equal(oldName, actual.Summary.LensName);
        Assert.Equal(successor == SonyKitLens ? "Sony " + SonyKitLens : successor,
            actual.Summary.ManualChoice);
        AssertSameCorrections(expected, actual);
    }

    [Theory]
    [InlineData("Tamron E 17-70mm F2.8 B070", "Sony", "ILCE-6000", null)]
    [InlineData("Sony E PZ 16-50mm f/3.5-5.6 OSS", "Sony", "ILCE-6000", null)]
    [InlineData("Tamron E 17-70mm F2.8 B070", "Nikon", "D750", "outside the lens mount")]
    [InlineData("Sony E PZ 16-50mm f/3.5-5.6 OSS", "Nikon", "D750", "outside the lens mount")]
    public void PasteAcceptsASavedOldNameWhereItsRenamedEntryIsOffered(
        string saved, string make, string model, string? reason)
    {
        var facts = new PhotoCameraFacts(new CameraIdentity(make, model), false);

        Assert.Equal(reason, ProfileSettingsTransfer.LensReason(saved, facts));
    }

    [Fact]
    public void ManualPickWithoutAProfileOrAliasStillReadsNothing()
    {
        var result = Read(SonyKitLens, "Unknown lens");

        Assert.Equal(LensPrescriptionStatus.None, result.Status);
        Assert.True(result.Summary!.IsManual);
    }

    [Theory]
    [InlineData("Nikon", "D750", "Nikkor AF 80-400mm f/4.5-5.6D ED VR",
        "Nikon AF Zoom-Nikkor 80-400mm f/4.5-5.6D ED VR 183")]
    [InlineData("Sony", "ILCE-6000", "Tamron 70-180mm F/2.8 Di III VC VXD G2",
        "E 70-180mm F2.8 A065")]
    [InlineData("Sony", "ILCE-6000", "Tamron 70-300mm F4.5-6.3 Di III RXD",
        "E 70-300mm F4.5-6.3 A047")]
    [InlineData("Sony", "ILCE-6000", "70-180mm F/2.8 Di III VC VXD G2", "E 70-180mm F2.8 A065")]
    [InlineData("Sony", "ILCE-6000", "70-300mm F4.5-6.3 Di III RXD", "E 70-300mm F4.5-6.3 A047")]
    [InlineData("OM Digital Solutions", "OM-1", "M.Zuiko Digital ED 12-45mm f/4.0 Pro",
        "OLYMPUS OM 12-45mm F4.0")]
    public void SharedEnglishNameKeepsItsPreviousCalibration(
        string make, string model, string englishName, string entry)
    {
        Assert.Equal(entry, Read(englishName, make: make, model: model).Prescription?.LensName);
    }

    [Fact]
    public void PickerListsTheOmSystemCopiesOnceEach()
    {
        var database = new LensfunDatabase(Path.Combine(
            GoldenTestPaths.RepositoryRoot, "data", "lensfun"));

        var choices = database.ListCompatibleLenses("OM Digital Solutions", "PEN");

        Assert.NotNull(choices.Camera);
        Assert.Equal(choices.Lenses.Count,
            choices.Lenses.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Single(choices.Lenses, lens => lens == "OM 40-150mm F4.0-5.6 R");
        Assert.Single(choices.Lenses, lens => lens == "OM 75-300mm F4.8-6.7 II");
        Assert.Single(choices.Lenses, lens => lens == "OM 14-42mm F3.5-5.6 EZ");
        Assert.Contains("Olympus M.Zuiko Digital ED 40-150mm f/4.0-5.6 R", choices.Lenses);
    }

    private static void AssertSameCorrections(
        LensPrescriptionReadResult expected, LensPrescriptionReadResult actual)
    {
        Assert.Equal(LensPrescriptionStatus.Available, expected.Status);
        Assert.Equal(LensPrescriptionStatus.Available, actual.Status);
        var first = expected.Prescription!;
        var second = actual.Prescription!;
        var distortion = Assert.IsType<LensfunDistortion>(first.LensfunDistortion);
        var tca = Assert.IsType<LensfunTca>(first.LensfunTca);
        var vignette = Assert.IsType<LensfunVignette>(first.LensfunVignette);
        Assert.Equal(first.LensName, second.LensName);
        Assert.Equal(Fields(distortion), Fields(second.LensfunDistortion!));
        Assert.Equal(Fields(tca), Fields(second.LensfunTca!));
        Assert.Equal(vignette, second.LensfunVignette);
    }

    private static object[] Fields(LensfunDistortion value) =>
    [
        value.Model, string.Join(",", value.Coefficients),
        value.RadiusScale, value.CenterX, value.CenterY
    ];

    private static object[] Fields(LensfunTca value) =>
    [
        value.Model, string.Join(",", value.Red), string.Join(",", value.Blue),
        value.RadiusScale, value.CenterX, value.CenterY
    ];

    private static LensPrescriptionReadResult Read(string lens, string? profileOverride = null,
        string make = "Sony", string model = "ILCE-6000") => RawBaseLoader.ReadLensPrescription(
            new ImageFile("missing.arw"),
            new LibRawMetadata(make.ToUpperInvariant(), model, make, model, lens,
                100, 0.01f, 8, 20, null, null, 1, new LibRawGpsFacts(false, null, null, null)),
            null,
            new LibRawDimensions(0, 0, 6000, 4000, 0, 0, 1),
            profileOverride);
}
