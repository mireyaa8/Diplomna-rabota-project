using Microsoft.EntityFrameworkCore;
using PetShelter.Data;
using PetShelter.Data.Entities;
using PetShelter.Data.Enums;
using PetShelter.Services.Animals;
using PetShelter.Services.Helpers;
using PetShelter.Services.Traits;

namespace PetShelter.Services.Reports;

public interface IStrayReportService
{
    /// <summary>Проверките, които зависят от базата. Връща грешките по име на поле.</summary>
    Task<IReadOnlyDictionary<string, string>> ValidateAsync(StrayReportFormModel model, CancellationToken cancellationToken = default);

    /// <summary>Записва сигнала и го насочва към най-близкия приют.</summary>
    Task<StrayReportCreated> CreateAsync(
        StrayReportFormModel model,
        string reporterId,
        string imageUrl,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<StrayReportListItem>> GetForReporterAsync(string reporterId, CancellationToken cancellationToken = default);

    Task<ShelterReportsModel> GetForShelterAsync(int shelterId, StrayReportStatus? status = null, CancellationToken cancellationToken = default);

    Task<StrayReportDetails?> GetDetailsAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>Сменя статуса на сигнал на приюта. False, ако сигналът не е на този приют.</summary>
    Task<bool> ChangeStatusAsync(int shelterId, int reportId, StrayReportStatus status, CancellationToken cancellationToken = default);

    /// <summary>
    /// Изтрива сигнала и връща адреса на снимката му (за да се изтрие и файлът)
    /// или null, ако няма такъв сигнал. Кой има право да трие, се проверява в контролера.
    /// </summary>
    Task<string?> DeleteAsync(int reportId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Попълва формата за ново животно с данните от сигнала (вид, описание, черти), когато
    /// приютът приема животното. Null, ако сигналът не е на приюта или вече е приключен.
    /// </summary>
    Task<AnimalFormModel?> CreateAnimalDraftAsync(int shelterId, int reportId, CancellationToken cancellationToken = default);
}

/// <summary>Сигнали за бездомни животни: подаване, насочване към приют и обработка от служителите.</summary>
public class StrayReportService : IStrayReportService
{
    private readonly ApplicationDbContext dbContext;
    private readonly TimeProvider timeProvider;

    public StrayReportService(ApplicationDbContext dbContext, TimeProvider timeProvider)
    {
        this.dbContext = dbContext;
        this.timeProvider = timeProvider;
    }

    public async Task<IReadOnlyDictionary<string, string>> ValidateAsync(
        StrayReportFormModel model,
        CancellationToken cancellationToken = default)
    {
        var errors = new Dictionary<string, string>();

        if (model.SpeciesId.HasValue && !await dbContext.Species.AnyAsync(s => s.Id == model.SpeciesId, cancellationToken))
        {
            errors[nameof(StrayReportFormModel.SpeciesId)] = "Изберете вид от списъка.";
        }

        if (model.Latitude is { } lat && !GeoHelper.IsValidLatitude(lat))
        {
            errors[nameof(StrayReportFormModel.Latitude)] = "Географската ширина трябва да е между -90 и 90.";
        }

        if (model.Longitude is { } lon && !GeoHelper.IsValidLongitude(lon))
        {
            errors[nameof(StrayReportFormModel.Longitude)] = "Географската дължина трябва да е между -180 и 180.";
        }

        var traitIds = model.TraitIds.Distinct().ToList();
        if (traitIds.Count > 0
            && await dbContext.PersonalityTraits.CountAsync(t => traitIds.Contains(t.Id), cancellationToken) != traitIds.Count)
        {
            errors[nameof(StrayReportFormModel.TraitIds)] = "Изберете описания от списъка.";
        }

        if (TraitNames.Validate(TraitNames.Parse(model.NewTraits)) is { } newTraitsError)
        {
            errors[nameof(StrayReportFormModel.NewTraits)] = newTraitsError;
        }

        return errors;
    }

    public async Task<StrayReportCreated> CreateAsync(
        StrayReportFormModel model,
        string reporterId,
        string imageUrl,
        CancellationToken cancellationToken = default)
    {
        double latitude = model.Latitude!.Value;
        double longitude = model.Longitude!.Value;

        // Най-близкият приют. Приютите са малко, затова разстоянието се смята в паметта.
        var shelters = await dbContext.Shelters
            .AsNoTracking()
            .Select(s => new { s.Id, s.Name, s.Latitude, s.Longitude })
            .ToListAsync(cancellationToken);

        var nearest = shelters
            .Select(s => new { s.Id, s.Name, Distance = GeoHelper.DistanceInMeters(latitude, longitude, s.Latitude, s.Longitude) })
            .OrderBy(s => s.Distance)
            .FirstOrDefault();

        var report = new StrayReport
        {
            ReporterId = reporterId,
            SpeciesId = model.SpeciesId,
            Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim(),
            Address = string.IsNullOrWhiteSpace(model.Address) ? null : model.Address.Trim(),
            Latitude = latitude,
            Longitude = longitude,
            ImageUrl = imageUrl,
            Status = StrayReportStatus.New,
            AssignedShelterId = nearest?.Id,
            CreatedOn = timeProvider.GetUtcNow().UtcDateTime,
        };

        foreach (int traitId in model.TraitIds.Distinct())
        {
            report.Traits.Add(new StrayReportTrait { PersonalityTraitId = traitId });
        }

        dbContext.StrayReports.Add(report);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new StrayReportCreated(report.Id, nearest?.Name, nearest is null ? null : Math.Round(nearest.Distance / 1000, 1));
    }

    public async Task<IReadOnlyList<StrayReportListItem>> GetForReporterAsync(
        string reporterId,
        CancellationToken cancellationToken = default)
        => await ToListItems(dbContext.StrayReports.Where(r => r.ReporterId == reporterId))
            .ToListAsync(cancellationToken);

    public async Task<ShelterReportsModel> GetForShelterAsync(
        int shelterId,
        StrayReportStatus? status = null,
        CancellationToken cancellationToken = default)
    {
        var shelterReports = dbContext.StrayReports.Where(r => r.AssignedShelterId == shelterId);

        var counts = await shelterReports
            .GroupBy(r => r.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        int Count(StrayReportStatus s) => counts.FirstOrDefault(c => c.Status == s)?.Count ?? 0;

        var filtered = status.HasValue ? shelterReports.Where(r => r.Status == status.Value) : shelterReports;
        var reports = await ToListItems(filtered).ToListAsync(cancellationToken);

        return new ShelterReportsModel(
            Count(StrayReportStatus.New),
            Count(StrayReportStatus.InProgress),
            Count(StrayReportStatus.Resolved) + Count(StrayReportStatus.Rejected),
            reports);
    }

    public async Task<StrayReportDetails?> GetDetailsAsync(int id, CancellationToken cancellationToken = default)
        => await dbContext.StrayReports
            .AsNoTracking()
            .Where(r => r.Id == id)
            .Select(r => new StrayReportDetails(
                r.Id,
                r.ImageUrl,
                r.Species != null ? r.Species.Name : null,
                r.Description,
                r.Address,
                r.Latitude,
                r.Longitude,
                r.Status,
                r.CreatedOn,
                r.ResolvedOn,
                r.AssignedShelterId,
                r.AssignedShelter != null ? r.AssignedShelter.Name : null,
                r.ReporterId,
                r.Reporter.FirstName + " " + r.Reporter.LastName,
                r.Traits.OrderBy(t => t.PersonalityTraitId).Select(t => t.PersonalityTrait.Name).ToList()))
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<bool> ChangeStatusAsync(
        int shelterId,
        int reportId,
        StrayReportStatus status,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(status))
        {
            return false;
        }

        var report = await dbContext.StrayReports
            .FirstOrDefaultAsync(r => r.Id == reportId && r.AssignedShelterId == shelterId, cancellationToken);

        if (report is null)
        {
            return false;
        }

        report.Status = status;
        report.ResolvedOn = status is StrayReportStatus.Resolved or StrayReportStatus.Rejected
            ? timeProvider.GetUtcNow().UtcDateTime
            : null;

        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<string?> DeleteAsync(int reportId, CancellationToken cancellationToken = default)
    {
        var report = await dbContext.StrayReports.FirstOrDefaultAsync(r => r.Id == reportId, cancellationToken);

        if (report is null)
        {
            return null;
        }

        // Други сигнали може да сочат към този като „възможен повторен“. Връзката се маха,
        // иначе базата не позволява изтриването (DeleteBehavior.Restrict).
        var duplicates = await dbContext.StrayReports
            .Where(r => r.PossibleDuplicateOfId == reportId)
            .ToListAsync(cancellationToken);

        foreach (var duplicate in duplicates)
        {
            duplicate.PossibleDuplicateOfId = null;
        }

        // Чертите на сигнала (StrayReportTrait) се изтриват каскадно от базата.
        dbContext.StrayReports.Remove(report);
        await dbContext.SaveChangesAsync(cancellationToken);

        return report.ImageUrl;
    }

    public async Task<AnimalFormModel?> CreateAnimalDraftAsync(
        int shelterId,
        int reportId,
        CancellationToken cancellationToken = default)
    {
        var report = await dbContext.StrayReports
            .AsNoTracking()
            .Where(r => r.Id == reportId
                && r.AssignedShelterId == shelterId
                && (r.Status == StrayReportStatus.New || r.Status == StrayReportStatus.InProgress))
            .Select(r => new
            {
                r.SpeciesId,
                r.Description,
                TraitIds = r.Traits.Select(t => t.PersonalityTraitId).ToList(),
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (report is null)
        {
            return null;
        }

        // Името, полът, размерът, цветът и възрастта не са в сигнала — служителят ги попълва.
        return new AnimalFormModel
        {
            ShelterId = shelterId,
            SpeciesId = report.SpeciesId,
            Description = report.Description ?? string.Empty,
            TraitIds = report.TraitIds,
            Status = AnimalStatus.Available,
        };
    }

    /// <summary>Общата проекция за списъците: най-новите сигнали първи.</summary>
    private static IQueryable<StrayReportListItem> ToListItems(IQueryable<StrayReport> reports)
        => reports
            .AsNoTracking()
            .OrderByDescending(r => r.CreatedOn)
            .Select(r => new StrayReportListItem(
                r.Id,
                r.ImageUrl,
                r.Species != null ? r.Species.Name : null,
                r.Address,
                r.Status,
                r.CreatedOn,
                r.AssignedShelter != null ? r.AssignedShelter.Name : null,
                r.Reporter.FirstName + " " + r.Reporter.LastName));
}
