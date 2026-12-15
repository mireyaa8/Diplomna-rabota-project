using Microsoft.EntityFrameworkCore;
using PetShelter.Data;
using PetShelter.Data.Entities;
using PetShelter.Data.Enums;

namespace PetShelter.Services.Animals;

public interface IAnimalService
{
    Task<PagedResult<AnimalCardModel>> SearchAsync(AnimalQueryModel query, CancellationToken cancellationToken = default);

    Task<AnimalFilterOptions> GetFilterOptionsAsync(CancellationToken cancellationToken = default);

    /// <summary>Връща профила на животното или null, ако няма такова.</summary>
    Task<AnimalDetailsModel?> GetDetailsAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>Последно добавените животни, които още търсят дом — за началната страница.</summary>
    Task<IReadOnlyList<AnimalCardModel>> GetLatestAsync(int count, CancellationToken cancellationToken = default);
}

/// <summary>
/// Бизнес логика за животните. Контролерите не работят директно с базата,
/// а извикват тази услуга.
/// </summary>
public class AnimalService : IAnimalService
{
    private readonly ApplicationDbContext dbContext;
    private readonly TimeProvider timeProvider;

    public AnimalService(ApplicationDbContext dbContext, TimeProvider timeProvider)
    {
        this.dbContext = dbContext;
        this.timeProvider = timeProvider;
    }

    private DateOnly Today => DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

    public async Task<PagedResult<AnimalCardModel>> SearchAsync(
        AnimalQueryModel query,
        CancellationToken cancellationToken = default)
    {
        // В каталога не се показват осиновените животни.
        IQueryable<Animal> animals = dbContext.Animals
            .AsNoTracking()
            .Where(a => a.Status != AnimalStatus.Adopted);

        animals = ApplyFilters(animals, query);
        animals = ApplySorting(animals, query.Sorting);

        int totalCount = await animals.CountAsync(cancellationToken);
        int page = Math.Max(1, query.Page);

        var items = await ToCardsAsync(
            animals.Skip((page - 1) * AnimalQueryModel.PageSize).Take(AnimalQueryModel.PageSize),
            Today,
            cancellationToken);

        return new PagedResult<AnimalCardModel>(items, totalCount, page, AnimalQueryModel.PageSize);
    }

    public async Task<IReadOnlyList<AnimalCardModel>> GetLatestAsync(int count, CancellationToken cancellationToken = default)
    {
        var animals = dbContext.Animals
            .AsNoTracking()
            .Where(a => a.Status == AnimalStatus.Available)
            .OrderByDescending(a => a.CreatedOn)
            .ThenByDescending(a => a.Id)
            .Take(count);

        return await ToCardsAsync(animals, Today, cancellationToken);
    }

    /// <summary>
    /// Превръща заявка за животни в карти за каталога. Използва се и от други услуги
    /// (например любимите животни), за да изглеждат картите навсякъде еднакво.
    /// </summary>
    internal static async Task<List<AnimalCardModel>> ToCardsAsync(
        IQueryable<Animal> animals,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        var rows = await animals
            .Select(a => new
            {
                a.Id,
                a.Name,
                SpeciesName = a.Species.Name,
                BreedName = a.Breed != null ? a.Breed.Name : null,
                a.Gender,
                a.Size,
                a.BirthDate,
                a.IsBirthDateApproximate,
                MainImageUrl = a.Images
                    .OrderByDescending(i => i.IsMain)
                    .ThenBy(i => i.Id)
                    .Select(i => i.Url)
                    .FirstOrDefault(),
                ShelterName = a.Shelter.Name,
                a.Shelter.City,
                a.Status,
            })
            .ToListAsync(cancellationToken);

        // Възрастта се пресмята след заявката, защото зависи от днешната дата.
        return rows
            .Select(r =>
            {
                var age = AgeCalculator.GetAgeParts(r.BirthDate, today);
                return new AnimalCardModel(
                    r.Id,
                    r.Name,
                    r.SpeciesName,
                    r.BreedName,
                    r.Gender,
                    r.Size,
                    age?.Years,
                    r.MainImageUrl,
                    r.ShelterName,
                    r.City,
                    r.Status,
                    age?.Months,
                    r.IsBirthDateApproximate);
            })
            .ToList();
    }

    public async Task<AnimalFilterOptions> GetFilterOptionsAsync(CancellationToken cancellationToken = default)
    {
        var species = await dbContext.Species
            .AsNoTracking()
            .OrderBy(s => s.Name)
            .Select(s => new SelectOption(s.Id, s.Name, null))
            .ToListAsync(cancellationToken);

        var breeds = await dbContext.Breeds
            .AsNoTracking()
            .OrderBy(b => b.Name)
            .Select(b => new SelectOption(b.Id, b.Name, b.SpeciesId))
            .ToListAsync(cancellationToken);

        var shelters = await dbContext.Shelters
            .AsNoTracking()
            .OrderBy(s => s.Name)
            .Select(s => new SelectOption(s.Id, s.Name, null))
            .ToListAsync(cancellationToken);

        // Главните черти са в началния ред; добавените от потребителите — след тях по азбучен ред.
        var traits = await dbContext.PersonalityTraits
            .AsNoTracking()
            .OrderByDescending(t => t.IsMain)
            .ThenBy(t => t.IsMain ? t.Id : 0)
            .ThenBy(t => t.Name)
            .Select(t => new TraitOption(t.Id, t.Name, t.IsMain))
            .ToListAsync(cancellationToken);

        return new AnimalFilterOptions(species, breeds, shelters, traits);
    }

    public async Task<AnimalDetailsModel?> GetDetailsAsync(int id, CancellationToken cancellationToken = default)
    {
        var animal = await dbContext.Animals
            .AsNoTracking()
            .Where(a => a.Id == id)
            .Select(a => new
            {
                a.Id,
                a.Name,
                a.SpeciesId,
                SpeciesName = a.Species.Name,
                BreedName = a.Breed != null ? a.Breed.Name : null,
                a.Gender,
                a.Size,
                a.BirthDate,
                a.IsBirthDateApproximate,
                a.PrimaryColor,
                a.SecondaryColor,
                a.Description,
                a.Habits,
                a.HealthInfo,
                a.IsVaccinated,
                a.IsNeutered,
                a.Status,
                a.CreatedOn,
                ImageUrls = a.Images
                    .OrderByDescending(i => i.IsMain)
                    .ThenBy(i => i.Id)
                    .Select(i => i.Url)
                    .ToList(),
                Traits = a.Traits
                    .OrderBy(t => t.PersonalityTraitId)
                    .Select(t => t.PersonalityTrait.Name)
                    .ToList(),
                Shelter = new ShelterContactModel(
                    a.Shelter.Id,
                    a.Shelter.Name,
                    a.Shelter.Address,
                    a.Shelter.City,
                    a.Shelter.Phone,
                    a.Shelter.Email),
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (animal is null)
        {
            return null;
        }

        return new AnimalDetailsModel(
            animal.Id,
            animal.Name,
            animal.SpeciesId,
            animal.SpeciesName,
            animal.BreedName,
            animal.Gender,
            animal.Size,
            AgeCalculator.GetAgeParts(animal.BirthDate, Today)?.Years,
            AgeCalculator.GetAgeParts(animal.BirthDate, Today)?.Months,
            animal.IsBirthDateApproximate,
            animal.PrimaryColor,
            animal.SecondaryColor,
            animal.Description,
            animal.Habits,
            animal.HealthInfo,
            animal.IsVaccinated,
            animal.IsNeutered,
            animal.Status,
            animal.CreatedOn,
            animal.ImageUrls,
            animal.Traits,
            animal.Shelter);
    }

    private IQueryable<Animal> ApplyFilters(IQueryable<Animal> animals, AnimalQueryModel query)
    {
        if (!string.IsNullOrWhiteSpace(query.SearchTerm))
        {
            string term = query.SearchTerm.Trim();
            animals = animals.Where(a => a.Name.Contains(term) || a.Description.Contains(term));
        }

        if (query.SpeciesId.HasValue)
        {
            animals = animals.Where(a => a.SpeciesId == query.SpeciesId);
        }

        if (query.BreedId.HasValue)
        {
            animals = animals.Where(a => a.BreedId == query.BreedId);
        }

        if (query.ShelterId.HasValue)
        {
            animals = animals.Where(a => a.ShelterId == query.ShelterId);
        }

        if (query.Gender.HasValue)
        {
            animals = animals.Where(a => a.Gender == query.Gender);
        }

        if (query.Size.HasValue)
        {
            animals = animals.Where(a => a.Size == query.Size);
        }

        if (query.Color.HasValue)
        {
            // Шарено куче „бяло с черни петна“ се намира и при търсене на бяло, и на черно.
            animals = animals.Where(a => a.PrimaryColor == query.Color || a.SecondaryColor == query.Color);
        }

        if (query.Age.HasValue)
        {
            // Възрастта се превръща в интервал от дати на раждане, за да може
            // филтърът да се изпълни от базата данни.
            DateOnly oneYearAgo = Today.AddYears(-1);
            DateOnly sevenYearsAgo = Today.AddYears(-7);

            animals = query.Age switch
            {
                AgeGroup.Young => animals.Where(a => a.BirthDate > oneYearAgo),
                AgeGroup.Adult => animals.Where(a => a.BirthDate <= oneYearAgo && a.BirthDate > sevenYearsAgo),
                AgeGroup.Senior => animals.Where(a => a.BirthDate <= sevenYearsAgo),
                _ => animals,
            };
        }

        // Животното трябва да има ВСИЧКИ избрани черти.
        foreach (int traitId in query.TraitIds.Distinct())
        {
            animals = animals.Where(a => a.Traits.Any(t => t.PersonalityTraitId == traitId));
        }

        return animals;
    }

    private static IQueryable<Animal> ApplySorting(IQueryable<Animal> animals, AnimalSorting sorting)
        => sorting switch
        {
            AnimalSorting.Oldest => animals.OrderBy(a => a.CreatedOn).ThenBy(a => a.Id),
            AnimalSorting.Name => animals.OrderBy(a => a.Name).ThenBy(a => a.Id),
            _ => animals.OrderByDescending(a => a.CreatedOn).ThenByDescending(a => a.Id),
        };
}
