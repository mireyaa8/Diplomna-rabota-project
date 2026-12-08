using System.Text;
using PetShelter.Services.Images;

namespace PetShelter.Tests.Images;

public class ImageFileValidatorTests
{
    private static readonly byte[] JpegHeader = [0xFF, 0xD8, 0xFF, 0xE0, 0, 0, 0, 0, 0, 0, 0, 0];
    private static readonly byte[] PngHeader = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0];
    private static readonly byte[] WebpHeader = [.. "RIFF"u8, 0x10, 0, 0, 0, .. "WEBP"u8];

    private static Task<ImageValidationResult> Validate(string fileName, byte[] content, long? length = null)
        => ImageFileValidator.ValidateAsync(fileName, length ?? content.Length, new MemoryStream(content));

    [Theory]
    [InlineData("rex.jpg", ".jpg")]
    [InlineData("REX.JPEG", ".jpg")]
    public async Task Jpeg_IsValid(string fileName, string expectedExtension)
    {
        var result = await Validate(fileName, JpegHeader);

        Assert.True(result.IsValid);
        Assert.Equal(expectedExtension, result.Extension);
    }

    [Fact]
    public async Task Png_IsValid()
        => Assert.Equal(".png", (await Validate("cat.png", PngHeader)).Extension);

    [Fact]
    public async Task Webp_IsValid()
        => Assert.Equal(".webp", (await Validate("dog.webp", WebpHeader)).Extension);

    [Fact]
    public async Task WrongExtension_IsRejected()
    {
        var result = await Validate("virus.exe", JpegHeader);

        Assert.False(result.IsValid);
        Assert.Contains("не е снимка", result.Error);
    }

    [Fact]
    public async Task ScriptRenamedToJpg_IsRejected()
    {
        var result = await Validate("photo.jpg", Encoding.UTF8.GetBytes("<script>alert(1)</script>"));

        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task TooLargeFile_IsRejected()
    {
        var result = await Validate("big.jpg", JpegHeader, length: ImageFileValidator.MaxFileSizeBytes + 1);

        Assert.False(result.IsValid);
        Assert.Contains("5 MB", result.Error);
    }

    [Fact]
    public async Task EmptyFile_IsRejected()
        => Assert.False((await Validate("empty.jpg", [])).IsValid);

    [Fact]
    public void DetectExtension_ShortHeader_ReturnsNull()
        => Assert.Null(ImageFileValidator.DetectExtension([0xFF]));
}
