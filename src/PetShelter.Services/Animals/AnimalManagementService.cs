using Microsoft.EntityFrameworkCore;
using PetShelter.Data;
using PetShelter.Data.Entities;
using PetShelter.Data.Enums;
using PetShelter.Services.Traits;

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

    Task<IReadOnlyList<AnimalImageModel>> GetImagesAsync(int animalId, CancellationToken cancellationToken = default);

    /// <summary>Добавя снимка. Първата снимка на животното става основна.</summary>
    Task AddImageAsync(int animalId, string url, CancellationToken cancellationToken = default);

    Task<bool> SetMainImageAsync(int animalId, int imageId, CancellationToken cancellationToken = default);

    /// <summary>Изтрива снимката и връща адреса ѝ (за изтриване на файла) или null, ако няма такава.</summary>
    Task<string?> DeleteImageAsync(int animalId, int imageId, CancellationToken cancellationToken = default);
}

/// <summary>Снимка в списъка на страницата за редакция.</summary>
public record AnimalImageModel(int Id, string Url, bool IsMain);

/// <summary>Добавяне, редактиране и изтриване на животни от служителите на приютите.</summary>
public class AnimalManagementService : IAnimalManagementService
{
    public const int MaxImagesPerAnimal = 10;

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

        if (TraitNames.Validate(TraitNames.Parse(model.NewTraits)) is { } newTraitsError)
        {
            errors[nameof(AnimalFormModel.NewTraits)] = newTraitsError;
        }

        // Полът и размерът са задължителни: „неизвестен“ пол или непознат размер не се приемат.
        if (model.Gender is null or Gender.Unknown || !Enum.IsDefined(model.Gender.Value))
        {
            errors[nameof(AnimalFormModel.Gender)] = "Изберете пол.";
        }

        if (model.Size is null || !Enum.IsDefined(model.Size.Value))
        {
            errors[nameof(AnimalFormModel.Size)] = "Изберете размер.";
        }

        if (model.PrimaryColor is null or AnimalColor.Unknown)
        {
            errors[nameof(AnimalFormModel.PrimaryColor)] = "Изберете основен цвят.";
        }
        else if (model.SecondaryColor == model.PrimaryColor)
        {
            errors[nameof(AnimalFormModel.SecondaryColor)] = "Допълнителният цвят трябва да е различен от основния.";
        }

        ValidateAge(model, errors);

        return errors;
    }

    private void ValidateAge(AnimalFormModel model, Dictionary<string, string> errors)
    {
        switch (model.AgeMode)
        {
            case AgeInputMode.Estimated:
                if (model.EstimatedYears is null && model.EstimatedMonths is null)
                {
                    errors[nameof(AnimalFormModel.EstimatedYears)] = "Въведете предполагаемата възраст (години и/или месеци).";
                }
                else if ((model.EstimatedYears ?? 0) == 0 && (model.EstimatedMonths ?? 0) == 0)
                {
                    errors[nameof(AnimalFormModel.EstimatedYears)] = "Възрастта трябва да е поне 1 месец.";
                }

                break;

            case AgeInputMode.ExactDate:
                if (model.BirthDate is null)
                {
                    errors[nameof(AnimalFormModel.BirthDate)] = "Въведете датата на раждане.";
                }
                else if (model.BirthDate > Today)
                {
                    errors[nameof(AnimalFormModel.BirthDate)] = "Датата на раждане не може да е в бъдещето.";
                }
                else if (model.BirthDate < Today.AddYears(-40))
                {
                    errors[nameof(AnimalFormModel.BirthDate)] = "Проверете датата на раждане.";
                }

                break;
        }
    }

    private DateOnly Today => DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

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
    {
        var form = await dbContext.Animals
            .AsNoTracking()
            .Where(a => a.Id == id)
            .Select(a => new AnimalFormModel
            {
                Name = a.Name,
                SpeciesId = a.SpeciesId,
                BreedId = a.BreedId,
                ShelterId = a.ShelterId,
                // Животно с „неизвестен“ пол трябва да се допълни при следващата редакция.
                Gender = a.Gender == Gender.Unknown ? null : a.Gender,
                Size = a.Size,
                BirthDate = a.BirthDate,
                AgeMode = a.BirthDate == null
                    ? AgeInputMode.Unknown
                    : a.IsBirthDateApproximate ? AgeInputMode.Estimated : AgeInputMode.ExactDate,
                PrimaryColor = a.PrimaryColor == AnimalColor.Unknown ? null : a.PrimaryColor,
                SecondaryColor = a.SecondaryColor,
                Description = a.Description,
                Habits = a.Habits,
                HealthInfo = a.HealthInfo,
                IsVaccinated = a.IsVaccinated,
                IsNeutered = a.IsNeutered,
                Status = a.Status,
                TraitIds = a.Traits.Select(t => t.PersonalityTraitId).ToList(),
            })
            .FirstOrDefaultAsync(cancellationToken);

        // Предполагаемата възраст се показва във формата като години и месеци към днес.
        if (form?.AgeMode == AgeInputMode.Estimated
            && AgeCalculator.GetAgeParts(form.BirthDate, Today) is { } age)
        {
            form.EstimatedYears = age.Years;
            form.EstimatedMonths = age.Months;
        }

        return form;
    }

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

    public async Task<IReadOnlyList<AnimalImageModel>> GetImagesAsync(int animalId, CancellationToken cancellationToken = default)
        => await dbContext.AnimalImages
            .AsNoTracking()
            .Where(i => i.AnimalId == animalId)
            .OrderByDescending(i => i.IsMain)
            .ThenBy(i => i.Id)
            .Select(i => new AnimalImageModel(i.Id, i.Url, i.IsMain))
            .ToListAsync(cancellationToken);

    public async Task AddImageAsync(int animalId, string url, CancellationToken cancellationToken = default)
    {
        bool hasImages = await dbContext.AnimalImages.AnyAsync(i => i.AnimalId == animalId, cancellationToken);

        dbContext.AnimalImages.Add(new AnimalImage
        {
            AnimalId = animalId,
            Url = url,
            IsMain = !hasImages,
        });

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> SetMainImageAsync(int animalId, int imageId, CancellationToken cancellationToken = default)
    {
        var images = await dbContext.AnimalImages
            .Where(i => i.AnimalId == animalId)
            .ToListAsync(cancellationToken);

        if (images.All(i => i.Id != imageId))
        {
            return false;
        }

        // Точно една основна снимка.
        foreach (var image in images)
        {
            image.IsMain = image.Id == imageId;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<string?> DeleteImageAsync(int animalId, int imageId, CancellationToken cancellationToken = default)
    {
        var image = await dbContext.AnimalImages
            .FirstOrDefaultAsync(i => i.Id == imageId && i.AnimalId == animalId, cancellationToken);

        if (image is null)
        {
            return null;
        }

        dbContext.AnimalImages.Remove(image);

        // Ако махаме основната снимка, следващата става основна.
        if (image.IsMain)
        {
            var next = await dbContext.AnimalImages
                .Where(i => i.AnimalId == animalId && i.Id != imageId)
                .OrderBy(i => i.Id)
                .FirstOrDefaultAsync(cancellationToken);

            if (next is not null)
            {
                next.IsMain = true;
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return image.Url;
    }

    /// <summary>Превръща избора във формата в дата на раждане + „приблизителна ли е“.</summary>
    private void ApplyAge(AnimalFormModel model, Animal animal)
    {
        switch (model.AgeMode)
        {
            case AgeInputMode.ExactDate:
                animal.BirthDate = model.BirthDate;
                animal.IsBirthDateApproximate = false;
                break;

            case AgeInputMode.Estimated:
                int years = model.EstimatedYears ?? 0;
                int months = model.EstimatedMonths ?? 0;

                // Ако при редакция възрастта не е променена, пазим старата дата —
                // иначе всяко запазване би я „местило“ с няколко дни.
                bool unchanged = animal.IsBirthDateApproximate
                    && AgeCalculator.GetAgeParts(animal.BirthDate, Today) == (years, months);

                if (!unchanged)
                {
                    animal.BirthDate = AgeCalculator.BirthDateFromAge(years, months, Today);
                }

                animal.IsBirthDateApproximate = true;
                break;

            default:
                animal.BirthDate = null;
                animal.IsBirthDateApproximate = true;
                break;
        }
    }

    /// <summary>Копира стойностите от формата в обекта от базата.</summary>
    private void Apply(AnimalFormModel model, Animal animal)
    {
        animal.Name = model.Name.Trim();
        animal.SpeciesId = model.SpeciesId!.Value;
        animal.BreedId = model.BreedId;
        animal.Gender = model.Gender!.Value;
        animal.Size = model.Size!.Value;
        ApplyAge(model, animal);
        animal.PrimaryColor = model.PrimaryColor ?? AnimalColor.Unknown;
        animal.SecondaryColor = model.SecondaryColor is null or AnimalColor.Unknown ? null : model.SecondaryColor;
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
