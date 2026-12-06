namespace HappyPhoton.Tests;

// Render hashes and warning source are frozen at base; reader outcomes follow current policy.
// Render table: baseline/state | interactive | clipping | resting | before/after capture | hover.
internal static class ConstructionBaselineGoldens
{
    // Base v24 re-key only; construction settings and assertions are unchanged.
    internal const string render = """
        Standard/fresh|2abef1f0ce4ee87435d98c66f1c2b745d27547446189fdd8099925f569e58244|2abef1f0ce4ee87435d98c66f1c2b745d27547446189fdd8099925f569e58244|2abef1f0ce4ee87435d98c66f1c2b745d27547446189fdd8099925f569e58244|2abef1f0ce4ee87435d98c66f1c2b745d27547446189fdd8099925f569e58244|3845bcedd19261e2c68ffb5bc52da7582f18b8b59568b9e6cd674f83eeca3bc6
        Standard/dirty|bdaff8ce79fba55ad9527a9bcffb954e309d3afaa8f3cb8fd639280928c108fb|bdaff8ce79fba55ad9527a9bcffb954e309d3afaa8f3cb8fd639280928c108fb|bdaff8ce79fba55ad9527a9bcffb954e309d3afaa8f3cb8fd639280928c108fb|bdaff8ce79fba55ad9527a9bcffb954e309d3afaa8f3cb8fd639280928c108fb|3845bcedd19261e2c68ffb5bc52da7582f18b8b59568b9e6cd674f83eeca3bc6
        Standard/committed-crop|bfaeec0eb179315547af8927f13c65161cb3a4eb7f61772633d90e6bd7ddd78c|bfaeec0eb179315547af8927f13c65161cb3a4eb7f61772633d90e6bd7ddd78c|bfaeec0eb179315547af8927f13c65161cb3a4eb7f61772633d90e6bd7ddd78c|bfaeec0eb179315547af8927f13c65161cb3a4eb7f61772633d90e6bd7ddd78c|f7e1a4a31246d92b1f149678a8c32af048f7dfd19349f01f60fe4439cc80a718
        Standard/draft-crop|b187f44a66a15b61be1b834248643ae288ce13ee17a38433dad5529cd17f7cd6|b187f44a66a15b61be1b834248643ae288ce13ee17a38433dad5529cd17f7cd6|7e760ab33f4f3fc8b164471ebff508092d2ecd49d099f2c7578371e021bb9fae|7e760ab33f4f3fc8b164471ebff508092d2ecd49d099f2c7578371e021bb9fae|07a83364622f6fa084058579d377ccb626535f7247a8c39d435fb0efb2d9471d
        Standard/raw-profile|9b8de91f212e9305491007415857062ee6f55b29c3ff2c5aaec9fd3166234bfb|9b8de91f212e9305491007415857062ee6f55b29c3ff2c5aaec9fd3166234bfb|9b8de91f212e9305491007415857062ee6f55b29c3ff2c5aaec9fd3166234bfb|9b8de91f212e9305491007415857062ee6f55b29c3ff2c5aaec9fd3166234bfb|fd88ea459af18f06215caa70f12a95d7af6bc9b509bcad925b18a9892f4e5e87
        Standard/stored-geometry|179580754dc572fed37719ccfbeed2c273ec4b00ed2ad5f3b5ca3c104a8d91a0|179580754dc572fed37719ccfbeed2c273ec4b00ed2ad5f3b5ca3c104a8d91a0|179580754dc572fed37719ccfbeed2c273ec4b00ed2ad5f3b5ca3c104a8d91a0|179580754dc572fed37719ccfbeed2c273ec4b00ed2ad5f3b5ca3c104a8d91a0|09ba912fb78fda72931d26fe56edf418bd42d22f9e375aee92bd4261b658d66c
        Standard/live-geometry|a4d48ae98537f0eab48f1f6265389ce053aad3c00612beafdc8187a7bf171ce6|a4d48ae98537f0eab48f1f6265389ce053aad3c00612beafdc8187a7bf171ce6|a4d48ae98537f0eab48f1f6265389ce053aad3c00612beafdc8187a7bf171ce6|a4d48ae98537f0eab48f1f6265389ce053aad3c00612beafdc8187a7bf171ce6|09ba912fb78fda72931d26fe56edf418bd42d22f9e375aee92bd4261b658d66c
        Standard/live-crop-horizon|bed1b166bcf17bce2c7f6da55785d9da7ad7e33cd888039c3b871e78757c6856|bed1b166bcf17bce2c7f6da55785d9da7ad7e33cd888039c3b871e78757c6856|148a7035c464371c4dd4195de69a43526e273c6a22f66df8a21e95f4e366aab9|148a7035c464371c4dd4195de69a43526e273c6a22f66df8a21e95f4e366aab9|b6e68804debfb7d78210a5b34309d84193979c10d7e99f02bb6325546be5b555
        Standard/active-preset|2a5248bb24fb35627fa3f714ac7bc0c5c434995602e3e7cd7c0b3eaf0d4bf3c9|2a5248bb24fb35627fa3f714ac7bc0c5c434995602e3e7cd7c0b3eaf0d4bf3c9|2a5248bb24fb35627fa3f714ac7bc0c5c434995602e3e7cd7c0b3eaf0d4bf3c9|2a5248bb24fb35627fa3f714ac7bc0c5c434995602e3e7cd7c0b3eaf0d4bf3c9|3845bcedd19261e2c68ffb5bc52da7582f18b8b59568b9e6cd674f83eeca3bc6
        Standard/before-after-split|37820d853ed82898cf375205811b224dcb4b680a6ca5000c90e794c7128cd5fb|37820d853ed82898cf375205811b224dcb4b680a6ca5000c90e794c7128cd5fb|37820d853ed82898cf375205811b224dcb4b680a6ca5000c90e794c7128cd5fb|37820d853ed82898cf375205811b224dcb4b680a6ca5000c90e794c7128cd5fb|3845bcedd19261e2c68ffb5bc52da7582f18b8b59568b9e6cd674f83eeca3bc6
        """;
    internal const string migration = """
        v2-lens|{"version":4,"exposure":0,"wb":{"mode":"asShot","kelvin":null,"tint":null,"gains":null,"preset":null},"highlights":0,"shadows":0,"brightness":0,"contrast":0,"saturation":0,"vibrance":0,"baseLook":null,"hlReconstruction":"clip","detail":{"captureSharpen":null,"luminanceNr":0,"chromaNr":0},"lens":{"distortion":true,"chromaticAberration":true,"vignetting":false},"rotation":0,"horizon_rotation":0,"crop":null,"curve":{"points":[{"x":0,"y":0},{"x":1,"y":1}]},"applied_preset_id":null}
        v2-no-lens|{"version":4,"exposure":0,"wb":{"mode":"asShot","kelvin":null,"tint":null,"gains":null,"preset":null},"highlights":0,"shadows":0,"brightness":0,"contrast":0,"saturation":0,"vibrance":0,"baseLook":null,"hlReconstruction":"clip","detail":{"captureSharpen":null,"luminanceNr":0,"chromaNr":0},"lens":{"distortion":true,"chromaticAberration":true,"vignetting":false},"rotation":0,"horizon_rotation":0,"crop":null,"curve":{"points":[{"x":0,"y":0},{"x":1,"y":1}]},"applied_preset_id":null}
        v3|{"version":4,"exposure":0.75,"wb":{"mode":"asShot","kelvin":null,"tint":null,"gains":null,"preset":null},"highlights":0,"shadows":0,"brightness":0,"contrast":0,"saturation":0,"vibrance":0,"baseLook":null,"hlReconstruction":"clip","detail":{"captureSharpen":null,"luminanceNr":0,"chromaNr":0},"lens":{"distortion":true,"chromaticAberration":false,"vignetting":true},"rotation":0,"horizon_rotation":0,"crop":null,"curve":{"points":[{"x":0,"y":0},{"x":1,"y":1}]},"applied_preset_id":null}
        v3-missing-baseline|{"version":4,"exposure":0.75,"wb":{"mode":"asShot","kelvin":null,"tint":null,"gains":null,"preset":null},"highlights":0,"shadows":0,"brightness":0,"contrast":0,"saturation":0,"vibrance":0,"baseLook":null,"hlReconstruction":"clip","detail":{"captureSharpen":null,"luminanceNr":0,"chromaNr":0},"lens":{"distortion":true,"chromaticAberration":false,"vignetting":true},"rotation":0,"horizon_rotation":0,"crop":null,"curve":{"points":[{"x":0,"y":0},{"x":1,"y":1}]},"applied_preset_id":null}
        row-0|{"version":4,"exposure":0,"wb":{"mode":"asShot","kelvin":null,"tint":null,"gains":null,"preset":null},"highlights":0,"shadows":0,"brightness":0,"contrast":0,"saturation":0,"vibrance":0,"baseLook":null,"hlReconstruction":"clip","detail":{"captureSharpen":null,"luminanceNr":0,"chromaNr":0},"lens":{"distortion":true,"chromaticAberration":true,"vignetting":false},"rotation":0,"horizon_rotation":0,"crop":null,"curve":{"points":[{"x":0,"y":0},{"x":1,"y":1}]},"applied_preset_id":null}
        row-1|{"version":4,"exposure":0,"wb":{"mode":"asShot","kelvin":null,"tint":null,"gains":null,"preset":null},"highlights":0,"shadows":0,"brightness":0,"contrast":0,"saturation":0,"vibrance":0,"baseLook":null,"hlReconstruction":"clip","detail":{"captureSharpen":null,"luminanceNr":0,"chromaNr":0},"lens":{"distortion":true,"chromaticAberration":true,"vignetting":false},"rotation":0,"horizon_rotation":0,"crop":null,"curve":{"points":[{"x":0,"y":0},{"x":1,"y":1}]},"applied_preset_id":null}
        row-4|{"version":4,"exposure":0,"wb":{"mode":"asShot","kelvin":null,"tint":null,"gains":null,"preset":null},"highlights":0,"shadows":0,"brightness":0,"contrast":0,"saturation":0,"vibrance":0,"baseLook":null,"hlReconstruction":"clip","detail":{"captureSharpen":null,"luminanceNr":0,"chromaNr":0},"lens":{"distortion":true,"chromaticAberration":true,"vignetting":false},"rotation":0,"horizon_rotation":0,"crop":null,"curve":{"points":[{"x":0,"y":0},{"x":1,"y":1}]},"applied_preset_id":null}
        marker-mismatch|{"version":4,"exposure":0,"wb":{"mode":"asShot","kelvin":null,"tint":null,"gains":null,"preset":null},"highlights":0,"shadows":0,"brightness":0,"contrast":0,"saturation":0,"vibrance":0,"baseLook":null,"hlReconstruction":"clip","detail":{"captureSharpen":null,"luminanceNr":0,"chromaNr":0},"lens":{"distortion":true,"chromaticAberration":true,"vignetting":false},"rotation":0,"horizon_rotation":0,"crop":null,"curve":{"points":[{"x":0,"y":0},{"x":1,"y":1}]},"applied_preset_id":null}
        missing|{"version":4,"exposure":0,"wb":{"mode":"asShot","kelvin":null,"tint":null,"gains":null,"preset":null},"highlights":0,"shadows":0,"brightness":0,"contrast":0,"saturation":0,"vibrance":0,"baseLook":null,"hlReconstruction":"clip","detail":{"captureSharpen":null,"luminanceNr":0,"chromaNr":0},"lens":{"distortion":true,"chromaticAberration":true,"vignetting":false},"rotation":0,"horizon_rotation":0,"crop":null,"curve":{"points":[{"x":0,"y":0},{"x":1,"y":1}]},"applied_preset_id":null}
        malformed|{"version":4,"exposure":0,"wb":{"mode":"asShot","kelvin":null,"tint":null,"gains":null,"preset":null},"highlights":0,"shadows":0,"brightness":0,"contrast":0,"saturation":0,"vibrance":0,"baseLook":null,"hlReconstruction":"clip","detail":{"captureSharpen":null,"luminanceNr":0,"chromaNr":0},"lens":{"distortion":true,"chromaticAberration":true,"vignetting":false},"rotation":0,"horizon_rotation":0,"crop":null,"curve":{"points":[{"x":0,"y":0},{"x":1,"y":1}]},"applied_preset_id":null}
        """;
    internal const string warnings = """
        private readonly HashSet<long> _editSettingsWarnings = new();
            private EditSettings ReadEditSettings(
                SqliteDataReader reader,
                int offset,
                long catalogId,
                string filePath)
            {
                var editVersion = reader.IsDBNull(offset + 1)
                    ? 0
                    : reader.GetInt32(offset + 1);
                VERSION_POLICY
                {
                    LogEditSettingsWarningOnce(
                        catalogId,
                        $"Unsupported edit settings version {editVersion} for '{filePath}'.");
                    return new EditSettings();
                }
        
                if (reader.IsDBNull(offset))
                {
                    LogEditSettingsWarningOnce(
                        catalogId,
                        $"Missing edit settings for '{filePath}'.");
                    return new EditSettings();
                }
        
                try
                {
                    var json = reader.GetString(offset);
                    using var document = JsonDocument.Parse(json);
                    if (!document.RootElement.TryGetProperty("version", out var versionElement) ||
                        !versionElement.TryGetInt32(out var documentVersion) ||
                        documentVersion != editVersion)
                    {
                        throw new JsonException(
                            "The edit settings document and row version markers do not match.");
                    }
                    var settings = EditSettingsJson.Deserialize(
                        document.RootElement,
                        out var wasClamped);
                    if (wasClamped)
                    {
                        LogEditSettingsWarningOnce(
                            catalogId,
                            $"Clamped out-of-range edit settings for '{filePath}'.");
                    }
                    return settings;
                }
                catch (JsonException exception)
                {
                    LogEditSettingsWarningOnce(
                        catalogId,
                        $"Invalid edit settings for '{filePath}': {exception.Message}");
                    return new EditSettings();
                }
            }
        
            private void LogEditSettingsWarningOnce(long catalogId, string message)
            {
                if (_editSettingsWarnings.Add(catalogId))
                {
                    Debug.WriteLine($"[HappyPhoton] {message}");
                }
            }
        
        
        """;
}
