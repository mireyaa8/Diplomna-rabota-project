namespace PetShelter.Services.Images;

/// <summary>
/// Съхранение на снимки. Сега файловете се пазят на диска на сървъра,
/// но интерфейсът позволява по-късно да се сменят с облачно хранилище.
/// </summary>
public interface IImageStorage
{
    /// <summary>Записва снимката и връща адреса, на който се вижда.</summary>
    Task<string> SaveAsync(Stream content, string extension, string folder, CancellationToken cancellationToken = default);

    /// <summary>Изтрива снимката по адреса ѝ. Липсващ файл не е грешка.</summary>
    void Delete(string url);
}
