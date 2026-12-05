using HappyPhoton.Models;
using HappyPhoton.Services;
using ImageMagick;

namespace HappyPhoton.Tests;

internal static class TestBaseImages
{
    public static BaseImage Solid(
        BaseDecodeSettings decode,
        MagickColor? color = null,
        uint width = 16,
        uint height = 12,
        ColorSpace? colorSpace = null,
        BaseSourceKind kind = BaseSourceKind.Standard,
        bool isRawSource = false)
    {
        var image = new MagickImage(color ?? MagickColors.Gray, width, height);
        if (colorSpace is { } space) image.ColorSpace = space;

        return new BaseImage(image, Info(decode, (int)width, (int)height, kind, isRawSource));
    }

    public static BaseImageInfo Info(
        BaseDecodeSettings decode,
        int width,
        int height,
        BaseSourceKind kind = BaseSourceKind.Standard,
        bool isRawSource = false) =>
        new(
            kind,
            isRawSource,
            decode,
            null,
            null,
            6504,
            0,
            false,
            null,
            1,
            width,
            height);
}

// Always loads the same solid image, for preview and full decodes.
// A preview-only loader counts its previews and refuses full decodes with NotSupportedException.
internal sealed class SolidBaseLoader(
    MagickColor? color = null,
    uint width = 16,
    uint height = 12,
    ColorSpace? colorSpace = null,
    bool rawFromFile = false,
    bool previewOnly = false)
    : IBaseImageLoader
{
    private int _loadCount;

    public int LoadCount => Volatile.Read(ref _loadCount);

    public bool CanLoad(ImageFile file) => true;

    public BaseImageLoadOutcome LoadPreviewBaseWithOutcome(
        ImageFile file,
        BaseDecodeSettings decode,
        CancellationToken cancellationToken)
    {
        if (previewOnly) Interlocked.Increment(ref _loadCount);

        return BaseImageLoadOutcome.Loaded(Create(file, decode));
    }

    public BaseImage? LoadFullBase(
        ImageFile file,
        BaseDecodeSettings decode,
        CancellationToken cancellationToken)
    {
        if (previewOnly) throw new NotSupportedException();

        return Create(file, decode);
    }

    private BaseImage Create(ImageFile file, BaseDecodeSettings decode)
    {
        var raw = rawFromFile && file.IsRaw;

        return TestBaseImages.Solid(
            decode,
            color,
            width,
            height,
            colorSpace,
            raw ? BaseSourceKind.RawLibRaw : BaseSourceKind.Standard,
            raw);
    }
}
