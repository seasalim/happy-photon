using Avalonia;
using Avalonia.Controls;
using Avalonia.Styling;
using HappyPhoton.Models;
using HappyPhoton.Services;
using HappyPhoton.ViewModels;
using HappyPhoton.Views;
using Xunit;

namespace HappyPhoton.Tests;

public sealed class DevelopEditDotBaselineTests
{
    internal static EditSettings AllGroupsEdited()
    {
        var settings = SyncTransferParityCorpus.CreateLook();
        settings.Texture = 12;
        settings.Clarity = 8;
        settings.Geometry = new GeometrySettings { Vertical = 17 };
        settings.RawProfile = new RawProfileSelection
        {
            Source = RawProfileSource.Embedded,
            ContentHash = new string('a', 64)
        };

        return settings;
    }
}
