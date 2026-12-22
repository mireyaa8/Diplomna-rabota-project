namespace PetShelter.Services.Images;

/// <summary>
/// Съхранение на снимки. Сега файловете се пазят на диска на сървъра,
/// но интерфейсът позволява по-късно да се сменят с облачно хранилище.
/// </summary>
public interface IImageStorage
{
    /// <summary>Записва снимката и връща адреса, на който се вижда.</summary>
    Task<string> SaveAsync(Stream content, string extension, string folder, CancellationToken cancellationToken = default);

    /// <summary>
    /// Прави копие на вече качена снимка в друга папка и връща новия адрес или null, ако файлът липсва.
    /// Използва се, когато животно от сигнал влиза в каталога: така сигналът и животното
    /// имат отделни файлове и изтриването на единия не разваля другия.
    /// </summary>
    Task<string?> CopyAsync(string url, string folder, CancellationToken cancellationToken = default);

    /// <summary>Изтрива снимката по адреса ѝ. Липсващ файл не е грешка.</summary>
    void Delete(string url);
}
