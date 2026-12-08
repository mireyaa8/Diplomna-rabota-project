namespace PetShelter.Services.Images;

/// <summary>Резултат от проверката на качен файл.</summary>
public record ImageValidationResult(bool IsValid, string? Extension, string? Error)
{
    public static ImageValidationResult Ok(string extension) => new(true, extension, null);

    public static ImageValidationResult Fail(string error) => new(false, null, error);
}

/// <summary>
/// Проверява качените снимки. Типът се разпознава по първите байтове на файла
/// („магическите числа“), а не по разширението — така файл с вреден код,
/// преименуван на .jpg, не минава.
/// </summary>
public static class ImageFileValidator
{
    public const long MaxFileSizeBytes = 5 * 1024 * 1024;

    private static readonly string[] AllowedExtensions = [".jpg", ".jpeg", ".png", ".webp"];

    public static async Task<ImageValidationResult> ValidateAsync(
        string fileName,
        long length,
        Stream content,
        CancellationToken cancellationToken = default)
    {
        if (length <= 0)
        {
            return ImageValidationResult.Fail($"Файлът „{fileName}“ е празен.");
        }

        if (length > MaxFileSizeBytes)
        {
            return ImageValidationResult.Fail($"Файлът „{fileName}“ е по-голям от 5 MB.");
        }

        string extension = Path.GetExtension(fileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(extension))
        {
            return ImageValidationResult.Fail($"Файлът „{fileName}“ не е снимка. Позволени са JPG, PNG и WebP.");
        }

        byte[] header = new byte[12];
        int read = await content.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, cancellationToken);

        string? detected = DetectExtension(header.AsSpan(0, read));
        if (detected is null)
        {
            return ImageValidationResult.Fail($"Съдържанието на „{fileName}“ не е на снимка.");
        }

        return ImageValidationResult.Ok(detected);
    }

    /// <summary>Разпознава JPEG, PNG и WebP по първите байтове.</summary>
    public static string? DetectExtension(ReadOnlySpan<byte> header)
    {
        if (header.Length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF)
        {
            return ".jpg";
        }

        ReadOnlySpan<byte> png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        if (header.StartsWith(png))
        {
            return ".png";
        }

        // WebP: "RIFF" + 4 байта размер + "WEBP"
        if (header.Length >= 12
            && header[..4].SequenceEqual("RIFF"u8)
            && header[8..12].SequenceEqual("WEBP"u8))
        {
            return ".webp";
        }

        return null;
    }
}
