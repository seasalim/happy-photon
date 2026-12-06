namespace HappyPhoton.Tests;

// Render hashes and warning source are frozen at base; reader outcomes follow current policy.
// Render table: baseline/state | interactive | clipping | resting | before/after capture | hover.
internal static class ConstructionBaselineGoldens
{
    // Base v23 re-key only; construction settings and assertions are unchanged.
    internal const string render = """
        Standard/fresh|61d9cb2867b38011ff54ae5c780f7af5df4f54b22f317c74eff145ea47b353ce|61d9cb2867b38011ff54ae5c780f7af5df4f54b22f317c74eff145ea47b353ce|61d9cb2867b38011ff54ae5c780f7af5df4f54b22f317c74eff145ea47b353ce|61d9cb2867b38011ff54ae5c780f7af5df4f54b22f317c74eff145ea47b353ce|d28d1f838b3916c67119fd4a1db0f9132f6cfe3db7cdcda6793e56c7c9f152bf
        Standard/dirty|a57c6d95c0649633007bdac4bf244aff86bbbce2acd0c49edee1d95115a7251a|a57c6d95c0649633007bdac4bf244aff86bbbce2acd0c49edee1d95115a7251a|a57c6d95c0649633007bdac4bf244aff86bbbce2acd0c49edee1d95115a7251a|a57c6d95c0649633007bdac4bf244aff86bbbce2acd0c49edee1d95115a7251a|d28d1f838b3916c67119fd4a1db0f9132f6cfe3db7cdcda6793e56c7c9f152bf
        Standard/committed-crop|78c1459bab032dcb09acd586b7d543b85ee4cd64c4d8e14258a8b161109ccb40|78c1459bab032dcb09acd586b7d543b85ee4cd64c4d8e14258a8b161109ccb40|78c1459bab032dcb09acd586b7d543b85ee4cd64c4d8e14258a8b161109ccb40|78c1459bab032dcb09acd586b7d543b85ee4cd64c4d8e14258a8b161109ccb40|4e0a73f877b076c9445e6475c65144175327b35d51472d5b51d39c848196c2e5
        Standard/draft-crop|0ef66e105a9ea9b0e7722cfeaf53d8efa89efd91cf616efceabcda821a3ea650|0ef66e105a9ea9b0e7722cfeaf53d8efa89efd91cf616efceabcda821a3ea650|864e45e7e674eb6b121972e7545549c54a4206ec6321e3a591022323597ba994|864e45e7e674eb6b121972e7545549c54a4206ec6321e3a591022323597ba994|ac2dbefa684381fcbaa3bdf66f7392db67491f50137c585587098f985314cd56
        Standard/raw-profile|8d59f9e949ab0f180459596e6b14f101f3e3c65bfc8dd8877660327062c19e98|8d59f9e949ab0f180459596e6b14f101f3e3c65bfc8dd8877660327062c19e98|8d59f9e949ab0f180459596e6b14f101f3e3c65bfc8dd8877660327062c19e98|8d59f9e949ab0f180459596e6b14f101f3e3c65bfc8dd8877660327062c19e98|194ec12675df8bb92352dec3b31219d3ff5592ab4665af3b859de06b835fa131
        Standard/stored-geometry|049de344c88bfc3b288cb0e6f80075b6756cd5db9480c23a6367be7926583c0a|049de344c88bfc3b288cb0e6f80075b6756cd5db9480c23a6367be7926583c0a|049de344c88bfc3b288cb0e6f80075b6756cd5db9480c23a6367be7926583c0a|049de344c88bfc3b288cb0e6f80075b6756cd5db9480c23a6367be7926583c0a|4d3c4a0618ff913beae68b8acf69140cbee6eb0c98206b301ec901a019cb7269
        Standard/live-geometry|5d1b77d5251f0bf09bd090be57dc513b5861ef2dcb35ae49ae32d47783f376ec|5d1b77d5251f0bf09bd090be57dc513b5861ef2dcb35ae49ae32d47783f376ec|5d1b77d5251f0bf09bd090be57dc513b5861ef2dcb35ae49ae32d47783f376ec|5d1b77d5251f0bf09bd090be57dc513b5861ef2dcb35ae49ae32d47783f376ec|4d3c4a0618ff913beae68b8acf69140cbee6eb0c98206b301ec901a019cb7269
        Standard/live-crop-horizon|94ab64c60b5e272945278c84c056b2bbb35ec44ebb44b657cc007db223cbbd9e|94ab64c60b5e272945278c84c056b2bbb35ec44ebb44b657cc007db223cbbd9e|e4c83575f0757cafedd30b80f10f8bf8eb51519b0b963cb55226a22b28b32336|e4c83575f0757cafedd30b80f10f8bf8eb51519b0b963cb55226a22b28b32336|f050478ff897997aebbf58995e94e4e53dbe74c663a1a367b9869ee541512d5a
        Standard/active-preset|4437b026efc4bb954365993f1a17853f28ec8f27bd644eabd52bda5cfab20e05|4437b026efc4bb954365993f1a17853f28ec8f27bd644eabd52bda5cfab20e05|4437b026efc4bb954365993f1a17853f28ec8f27bd644eabd52bda5cfab20e05|4437b026efc4bb954365993f1a17853f28ec8f27bd644eabd52bda5cfab20e05|d28d1f838b3916c67119fd4a1db0f9132f6cfe3db7cdcda6793e56c7c9f152bf
        Standard/before-after-split|f0aa800b5bafa6e42add24384895ba1029dee8f5f2afcb8a62d95d3bc953ace7|f0aa800b5bafa6e42add24384895ba1029dee8f5f2afcb8a62d95d3bc953ace7|f0aa800b5bafa6e42add24384895ba1029dee8f5f2afcb8a62d95d3bc953ace7|f0aa800b5bafa6e42add24384895ba1029dee8f5f2afcb8a62d95d3bc953ace7|d28d1f838b3916c67119fd4a1db0f9132f6cfe3db7cdcda6793e56c7c9f152bf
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
