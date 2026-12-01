using Microsoft.EntityFrameworkCore;
using PetShelter.Data;
using PetShelter.Data.Entities;

namespace PetShelter.Services.Animals;

public interface IAnimalManagementService
{
    /// <summary>
    /// Проверява данните, които зависят от базата (вид, порода, приют, черти).
    /// Връща грешките по име на поле; празен речник означава, че всичко е наред.
    /// </summary>
    Task<IReadOnlyDictionary<string, string>> ValidateAsync(AnimalFormModel model, CancellationToken cancellationToken = default);

    Task<int> CreateAsync(AnimalFormModel model, CancellationToken cancellationToken = default);

    /// <summary>Данните на животното за формата за редактиране или null, ако няма такова.</summary>
    Task<AnimalFormModel?> GetForEditAsync(int id, CancellationToken cancellationToken = default);

    Task<bool> UpdateAsync(int id, AnimalFormModel model, CancellationToken cancellationToken = default);

    /// <summary>Меко изтриване: животното изчезва от сайта, но историята остава.</summary>
    Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>Приютът на животното — нужен за проверката дали служителят има право да го променя.</summary>
    Task<int?> GetShelterIdAsync(int animalId, CancellationToken cancellationToken = default);
}

/// <summary>Добавяне, редактиране и изтриване на животни от служителите на приютите.</summary>
public class AnimalManagementService : IAnimalManagementService
{
    private readonly ApplicationDbContext dbContext;
    private readonly TimeProvider timeProvider;

    public AnimalManagementService(ApplicationDbContext dbContext, TimeProvider timeProvider)
    {
        this.dbContext = dbContext;
        this.timeProvider = timeProvider;
    }

    public async Task<IReadOnlyDictionary<string, string>> ValidateAsync(
        AnimalFormModel model,
        CancellationToken cancellationToken = default)
    {
        var errors = new Dictionary<string, string>();

        if (model.SpeciesId is null || !await dbContext.Species.AnyAsync(s => s.Id == model.SpeciesId, cancellationToken))
        {
            errors[nameof(AnimalFormModel.SpeciesId)] = "Изберете вид от списъка.";
        }
        else if (model.BreedId.HasValue
            && !await dbContext.Breeds.AnyAsync(b => b.Id == model.BreedId && b.SpeciesId == model.SpeciesId, cancellationToken))
        {
            errors[nameof(AnimalFormModel.BreedId)] = "Породата не е от избрания вид.";
        }

        if (model.ShelterId is null || !await dbContext.Shelters.AnyAsync(s => s.Id == model.ShelterId, cancellationToken))
        {
            errors[nameof(AnimalFormModel.ShelterId)] = "Изберете приют.";
        }

        var traitIds = model.TraitIds.Distinct().ToList();
        if (traitIds.Count > 0)
        {
            int existing = await dbContext.PersonalityTraits.CountAsync(t => traitIds.Contains(t.Id), cancellationToken);
            if (existing != traitIds.Count)
            {
                errors[nameof(AnimalFormModel.TraitIds)] = "Изберете черти от списъка.";
            }
        }

        DateOnly today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
        if (model.BirthDate > today)
        {
            errors[nameof(AnimalFormModel.BirthDate)] = "Датата на раждане не може да е в бъдещето.";
        }
        else if (model.BirthDate < today.AddYears(-40))
        {
            errors[nameof(AnimalFormModel.BirthDate)] = "Проверете датата на раждане.";
        }

        return errors;
    }

    public async Task<int> CreateAsync(AnimalFormModel model, CancellationToken cancellationToken = default)
    {
        var animal = new Animal
        {
            ShelterId = model.ShelterId!.Value,
            CreatedOn = timeProvider.GetUtcNow().UtcDateTime,
        };

        Apply(model, animal);

        dbContext.Animals.Add(animal);
        await dbContext.SaveChangesAsync(cancellationToken);

        return animal.Id;
    }

    public async Task<AnimalFormModel?> GetForEditAsync(int id, CancellationToken cancellationToken = default)
        => await dbContext.Animals
            .AsNoTracking()
            .Where(a => a.Id == id)
            .Select(a => new AnimalFormModel
            {
                Name = a.Name,
                SpeciesId = a.SpeciesId,
                BreedId = a.BreedId,
                ShelterId = a.ShelterId,
                Gender = a.Gender,
                Size = a.Size,
                BirthDate = a.BirthDate,
                IsBirthDateApproximate = a.IsBirthDateApproximate,
                Color = a.Color,
                Description = a.Description,
                Habits = a.Habits,
                HealthInfo = a.HealthInfo,
                IsVaccinated = a.IsVaccinated,
                IsNeutered = a.IsNeutered,
                Status = a.Status,
                TraitIds = a.Traits.Select(t => t.PersonalityTraitId).ToList(),
            })
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<bool> UpdateAsync(int id, AnimalFormModel model, CancellationToken cancellationToken = default)
    {
        var animal = await dbContext.Animals
            .Include(a => a.Traits)
            .FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

        if (animal is null)
        {
            return false;
        }

        // Приютът не се сменя при редакция — животното остава в своя приют.
        Apply(model, animal);

        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var animal = await dbContext.Animals.FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

        if (animal is null)
        {
            return false;
        }

        animal.IsDeleted = true;
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<int?> GetShelterIdAsync(int animalId, CancellationToken cancellationToken = default)
        => await dbContext.Animals
            .Where(a => a.Id == animalId)
            .Select(a => (int?)a.ShelterId)
            .FirstOrDefaultAsync(cancellationToken);

    /// <summary>Копира стойностите от формата в обекта от базата.</summary>
    private static void Apply(AnimalFormModel model, Animal animal)
    {
        animal.Name = model.Name.Trim();
        animal.SpeciesId = model.SpeciesId!.Value;
        animal.BreedId = model.BreedId;
        animal.Gender = model.Gender;
        animal.Size = model.Size;
        animal.BirthDate = model.BirthDate;
        animal.IsBirthDateApproximate = model.BirthDate is not null && model.IsBirthDateApproximate;
        animal.Color = string.IsNullOrWhiteSpace(model.Color) ? null : model.Color.Trim();
        animal.Description = model.Description.Trim();
        animal.Habits = string.IsNullOrWhiteSpace(model.Habits) ? null : model.Habits.Trim();
        animal.HealthInfo = string.IsNullOrWhiteSpace(model.HealthInfo) ? null : model.HealthInfo.Trim();
        animal.IsVaccinated = model.IsVaccinated;
        animal.IsNeutered = model.IsNeutered;
        animal.Status = model.Status;

        // Чертите: махаме премахнатите и добавяме новите, без да пипаме останалите.
        var selected = model.TraitIds.Distinct().ToHashSet();

        foreach (var trait in animal.Traits.Where(t => !selected.Contains(t.PersonalityTraitId)).ToList())
        {
            animal.Traits.Remove(trait);
        }

        foreach (int traitId in selected.Where(id => animal.Traits.All(t => t.PersonalityTraitId != id)))
        {
            animal.Traits.Add(new AnimalTrait { PersonalityTraitId = traitId });
        }
    }
}
