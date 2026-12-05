using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using HappyPhoton.Models;
using HappyPhoton.Services;
using MetadataExtractor;
using MetadataExtractor.Formats.Exif;
using Xunit;

namespace HappyPhoton.Tests;

internal static class SyncSpotGateSupport
{
    internal static EditSettings Source() => new() { Repairs = RepairTestWorkload.S64() };

    internal static string RepairsJson(EditSettings settings)
    {
        using var document = JsonDocument.Parse(EditSettingsJson.Serialize(settings));

        return document.RootElement.GetProperty("repairs").GetRawText();
    }

    internal static int PayloadBytes(ITestOutputHelper output)
    {
        var source = Source();
        Assert.Equal(RepairModelTests.S64(), source.Repairs);
        var bytes = Encoding.UTF8.GetBytes(RepairsJson(source));
        var hash = Convert.ToHexString(SHA256.HashData(bytes));
        Assert.Equal(11693, bytes.Length);
        Assert.Equal("24B9B001DC66499D8440754A4967E583405EB494216788C80DC8654224B82D5E", hash);
        output.WriteLine($"SYNC_SPOT payloadBytes={bytes.Length} payloadSha256={hash} repairs=64");

        return bytes.Length;
    }

    internal static string Fixture()
    {
        var path = SyncPhotoGateSupport.LocalFixture(SyncPhotoGateSupport.Raw);
        AssertSerial(path);

        return path;
    }

    internal static void AssertSerial(string path)
    {
        SyncProfileGateSupport.RequireLocal(path);
        var directories = ImageMetadataReader.ReadMetadata(path);
        var exif = Assert.Single(directories.OfType<ExifSubIfdDirectory>());
        Assert.Equal("233054000882", exif.GetString(0xA431)?.Trim());
    }

    internal static EditSettings Reset(EditSettings source)
    {
        var reset = source.Clone();
        reset.Repairs = null;
        Assert.Null(reset.Repairs);
        Assert.Equal(64, source.Repairs!.Count);
        Assert.Null(source.AppliedPresetId);
        Assert.Null(reset.AppliedPresetId);
        Assert.Equal(EditSettingsJson.Serialize(new EditSettings()), EditSettingsJson.Serialize(reset));

        return reset;
    }
}


