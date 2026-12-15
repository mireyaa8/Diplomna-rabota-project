using Microsoft.EntityFrameworkCore;
using PetShelter.Data;
using PetShelter.Data.Enums;

namespace PetShelter.Services.Shelters;

/// <summary>Ред в таблицата с животните на приюта.</summary>
public record ShelterPanelAnimal(
    int Id,
    string Name,
    string Species,
    string? Breed,
    AnimalStatus Status,
    string? MainImageUrl,
    DateTime CreatedOn);

/// <summary>Колега от същия приют.</summary>
public record ShelterPanelColleague(string FullName, string Email);

/// <summary>Всичко, което служителят вижда на страницата „Моят приют“.</summary>
public record ShelterPanelModel(
    int ShelterId,
    string Name,
    string City,
    string Address,
    int TotalAnimals,
    int AvailableAnimals,
    int ReservedAnimals,
    int AdoptedAnimals,
    IReadOnlyList<ShelterPanelAnimal> Animals,
    IReadOnlyList<ShelterPanelColleague> Colleagues);

public interface IShelterPanelService
{
    /// <summary>
    /// Данните за панела на приюта или null, ако приютът не съществува.
    /// Броячите са за всички животни; списъкът се филтрира по статус и име.
    /// </summary>
    Task<ShelterPanelModel?> GetAsync(
        int shelterId,
        AnimalStatus? status = null,
        string? searchTerm = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Сменя статуса на животно от приюта. Връща false, ако животното не е от този приют —
    /// така служител не може да промени чуждо животно дори с подправена заявка.
    /// </summary>
    Task<bool> ChangeStatusAsync(
        int shelterId,
        int animalId,
        AnimalStatus status,
        CancellationToken cancellationToken = default);
}

/// <summary>Работното място на служителя: животните и колегите от неговия приют.</summary>
public class ShelterPanelService : IShelterPanelService
{
    private readonly ApplicationDbContext dbContext;

    public ShelterPanelService(ApplicationDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public async Task<ShelterPanelModel?> GetAsync(
        int shelterId,
        AnimalStatus? status = null,
        string? searchTerm = null,
        CancellationToken cancellationToken = default)
    {
        var shelter = await dbContext.Shelters
            .AsNoTracking()
            .Where(s => s.Id == shelterId)
            .Select(s => new { s.Id, s.Name, s.City, s.Address })
            .FirstOrDefaultAsync(cancellationToken);

        if (shelter is null)
        {
            return null;
        }

        // Броим по статус с една заявка вместо с три.
        var counts = await dbContext.Animals
            .Where(a => a.ShelterId == shelterId)
            .GroupBy(a => a.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        int Count(AnimalStatus s) => counts.FirstOrDefault(c => c.Status == s)?.Count ?? 0;

        var animals = dbContext.Animals
            .AsNoTracking()
            .Where(a => a.ShelterId == shelterId);

        if (status.HasValue)
        {
            animals = animals.Where(a => a.Status == status.Value);
        }

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            string term = searchTerm.Trim();
            animals = animals.Where(a => a.Name.Contains(term));
        }

        var list = await animals
            .OrderByDescending(a => a.CreatedOn)
            .Select(a => new ShelterPanelAnimal(
                a.Id,
                a.Name,
                a.Species.Name,
                a.Breed != null ? a.Breed.Name : null,
                a.Status,
                a.Images.Where(i => i.IsMain).Select(i => i.Url).FirstOrDefault(),
                a.CreatedOn))
            .ToListAsync(cancellationToken);

        var colleagues = await dbContext.Users
            .AsNoTracking()
            .Where(u => u.ShelterId == shelterId)
            .OrderBy(u => u.FirstName)
            .ThenBy(u => u.LastName)
            .Select(u => new ShelterPanelColleague(u.FirstName + " " + u.LastName, u.Email ?? string.Empty))
            .ToListAsync(cancellationToken);

        return new ShelterPanelModel(
            shelter.Id,
            shelter.Name,
            shelter.City,
            shelter.Address,
            counts.Sum(c => c.Count),
            Count(AnimalStatus.Available),
            Count(AnimalStatus.Reserved),
            Count(AnimalStatus.Adopted),
            list,
            colleagues);
    }

    public async Task<bool> ChangeStatusAsync(
        int shelterId,
        int animalId,
        AnimalStatus status,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(status))
        {
            return false;
        }

        var animal = await dbContext.Animals
            .FirstOrDefaultAsync(a => a.Id == animalId && a.ShelterId == shelterId, cancellationToken);

        if (animal is null)
        {
            return false;
        }

        animal.Status = status;
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }
}
