using PetShelter.Services.Images;

namespace PetShelter.Web.Infrastructure;

/// <summary>Записва снимките в wwwroot/uploads. Името е случайно (GUID), а не това на потребителя.</summary>
public class LocalImageStorage : IImageStorage
{
    private const string UploadsFolder = "uploads";

    private readonly IWebHostEnvironment environment;

    public LocalImageStorage(IWebHostEnvironment environment)
    {
        this.environment = environment;
    }

    public async Task<string> SaveAsync(
        Stream content,
        string extension,
        string folder,
        CancellationToken cancellationToken = default)
    {
        string directory = Path.Combine(environment.WebRootPath, UploadsFolder, folder);
        Directory.CreateDirectory(directory);

        string fileName = $"{Guid.NewGuid():N}{extension}";
        string fullPath = Path.Combine(directory, fileName);

        await using (var file = File.Create(fullPath))
        {
            await content.CopyToAsync(file, cancellationToken);
        }

        return $"/{UploadsFolder}/{folder}/{fileName}";
    }

    public async Task<string?> CopyAsync(string url, string folder, CancellationToken cancellationToken = default)
    {
        string? source = ResolveUploadPath(url);

        if (source is null || !File.Exists(source))
        {
            return null;
        }

        await using var content = File.OpenRead(source);
        return await SaveAsync(content, Path.GetExtension(source), folder, cancellationToken);
    }

    public void Delete(string url)
    {
        string? fullPath = ResolveUploadPath(url);

        if (fullPath is not null && File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }
    }

    /// <summary>
    /// Пълният път до файла по адреса му или null, ако адресът сочи извън папката uploads.
    /// Така никога не четем и не трием файлове извън нея.
    /// </summary>
    private string? ResolveUploadPath(string url)
    {
        string relative = url.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
        string uploadsRoot = Path.GetFullPath(Path.Combine(environment.WebRootPath, UploadsFolder));
        string fullPath = Path.GetFullPath(Path.Combine(environment.WebRootPath, relative));

        return fullPath.StartsWith(uploadsRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            ? fullPath
            : null;
    }
}
