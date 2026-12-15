using Microsoft.EntityFrameworkCore;
using PetShelter.Data;
using PetShelter.Data.Enums;

namespace PetShelter.Services.Map;

/// <summary>Приют като точка на картата.</summary>
public record MapShelter(int Id, string Name, string City, string Address, double Latitude, double Longitude, int AvailableAnimals);

/// <summary>
/// Сигнал като точка на картата. Името на подателя и описанието не се показват —
/// картата е публична. CanOpen казва дали текущият потребител може да отвори подробностите.
/// </summary>
public record MapReport(
    int Id,
    double Latitude,
    double Longitude,
    StrayReportStatus Status,
    string? Species,
    string? Address,
    string ImageUrl,
    DateTime CreatedOn,
    bool CanOpen);

public record MapData(IReadOnlyList<MapShelter> Shelters, IReadOnlyList<MapReport> Reports);

/// <summary>Кой разглежда картата — от това зависи кои сигнали може да отвори.</summary>
public record MapViewer(string? UserId, bool IsAdministrator, int? ShelterId)
{
    public static MapViewer Anonymous { get; } = new(null, false, null);
}

public interface IMapService
{
    /// <summary>Всички приюти и отворените сигнали (нови и в процес).</summary>
    Task<MapData> GetDataAsync(MapViewer viewer, CancellationToken cancellationToken = default);
}

public class MapService : IMapService
{
    private readonly ApplicationDbContext dbContext;

    public MapService(ApplicationDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public async Task<MapData> GetDataAsync(MapViewer viewer, CancellationToken cancellationToken = default)
    {
        var shelters = await dbContext.Shelters
            .AsNoTracking()
            .OrderBy(s => s.Name)
            .Select(s => new MapShelter(
                s.Id,
                s.Name,
                s.City,
                s.Address,
                s.Latitude,
                s.Longitude,
                s.Animals.Count(a => a.Status == AnimalStatus.Available)))
            .ToListAsync(cancellationToken);

        // Приключените и отхвърлените сигнали не са нужни на картата.
        var reports = await dbContext.StrayReports
            .AsNoTracking()
            .Where(r => r.Status == StrayReportStatus.New || r.Status == StrayReportStatus.InProgress)
            .OrderByDescending(r => r.CreatedOn)
            .Select(r => new MapReport(
                r.Id,
                r.Latitude,
                r.Longitude,
                r.Status,
                r.Species != null ? r.Species.Name : null,
                r.Address,
                r.ImageUrl,
                r.CreatedOn,
                viewer.IsAdministrator
                    || (viewer.UserId != null && r.ReporterId == viewer.UserId)
                    || (viewer.ShelterId != null && r.AssignedShelterId == viewer.ShelterId)))
            .ToListAsync(cancellationToken);

        return new MapData(shelters, reports);
    }
}
