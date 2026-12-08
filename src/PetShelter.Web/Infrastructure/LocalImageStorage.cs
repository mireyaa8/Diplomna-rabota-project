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

    public void Delete(string url)
    {
        // Трием само файлове в папката uploads — никога извън нея.
        string relative = url.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
        string uploadsRoot = Path.GetFullPath(Path.Combine(environment.WebRootPath, UploadsFolder));
        string fullPath = Path.GetFullPath(Path.Combine(environment.WebRootPath, relative));

        if (fullPath.StartsWith(uploadsRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            && File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }
    }
}
