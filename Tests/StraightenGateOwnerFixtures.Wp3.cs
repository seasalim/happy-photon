using System.Globalization;
using System.Text.RegularExpressions;
using Xunit;

namespace HappyPhoton.Tests;

internal static partial class StraightenGateOwnerFixtures
{
    internal static readonly string[] LandscapeNames = ["DSCF0423.JPG", "DSCF2263.RAF", "DSCF6915.JPG",
        "DSCF7257.RAF", "DSCF7806.JPG", "DSCF7825.JPG", "DSCF8355.JPG", "DSCF8477.JPG", "DSCF8495.JPG"];

    internal static readonly IReadOnlyDictionary<string, double> LandscapeLabels = new Dictionary<string, double>
    {
        ["DSCF0423.JPG"] = 1.8,
        ["DSCF2263.RAF"] = 1.8,
        ["DSCF6915.JPG"] = 4.2,
        ["DSCF7257.RAF"] = 1.8,
        ["DSCF7806.JPG"] = 2.1,
        ["DSCF7825.JPG"] = -.9,
        ["DSCF8355.JPG"] = -1.5,
        ["DSCF8477.JPG"] = -1,
        ["DSCF8495.JPG"] = -1.6
    };

    internal static void VerifyLandscapeLabels(IReadOnlyDictionary<string, double> labels)
    {
        Assert.Equal(LandscapeLabels.Count, labels.Count);

        foreach (var (name, expected) in LandscapeLabels)
        {
            Assert.True(labels.TryGetValue(name, out var actual), $"Missing owner level: {name}");
            Assert.True(actual == expected, $"Owner level changed: {name}, expected {expected}, actual {actual}");
        }
    }

    internal static IReadOnlyDictionary<string, double> ParseLandscapeLabels(IEnumerable<string> lines)
    {
        var labels = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);

        foreach (var line in lines.Where(line => !string.IsNullOrWhiteSpace(line)))
        {
            var match = Regex.Match(line.Trim(), @"^(.*?)\s+([+-]?\d+(?:\.\d+)?)$");
            Assert.True(match.Success, "Invalid owner levels.txt row; expected name and angle");
            var name = Path.GetFileName(match.Groups[1].Value.Trim().Trim('"').Replace('\\', '/'));
            Assert.True(labels.TryAdd(name, double.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture)),
                $"Duplicate owner level: {name}");
        }

        return labels;
    }
}
