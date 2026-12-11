using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using PetShelter.Data;
using PetShelter.Data.Entities;
using PetShelter.Data.Enums;
using static PetShelter.Data.Common.DataConstants.Shelter;

namespace PetShelter.Services.Shelters;

/// <summary>Ред в списъка с приюти в Admin зоната.</summary>
public record ShelterListItem(int Id, string Name, string City, int AnimalsCount, int StaffCount);

/// <summary>Формата за добавяне и редактиране на приют.</summary>
public class ShelterFormModel
{
    [Required(ErrorMessage = "Въведете име.")]
    [StringLength(NameMaxLength, MinimumLength = NameMinLength, ErrorMessage = "Името трябва да е между {2} и {1} знака.")]
    [Display(Name = "Име")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Въведете адрес.")]
    [StringLength(AddressMaxLength, ErrorMessage = "Адресът може да е до {1} знака.")]
    [Display(Name = "Адрес")]
    public string Address { get; set; } = string.Empty;

    [Required(ErrorMessage = "Въведете град.")]
    [StringLength(CityMaxLength, ErrorMessage = "Градът може да е до {1} знака.")]
    [Display(Name = "Град")]
    public string City { get; set; } = string.Empty;

    [Required(ErrorMessage = "Въведете географска ширина.")]
    [Range(-90, 90, ErrorMessage = "Географската ширина е между {1} и {2}.")]
    [Display(Name = "Географска ширина")]
    public double? Latitude { get; set; }

    [Required(ErrorMessage = "Въведете географска дължина.")]
    [Range(-180, 180, ErrorMessage = "Географската дължина е между {1} и {2}.")]
    [Display(Name = "Географска дължина")]
    public double? Longitude { get; set; }

    [Phone(ErrorMessage = "Телефонът не е валиден.")]
    [StringLength(PhoneMaxLength, ErrorMessage = "Телефонът може да е до {1} знака.")]
    [Display(Name = "Телефон")]
    public string? Phone { get; set; }

    [EmailAddress(ErrorMessage = "Имейлът не е валиден.")]
    [StringLength(EmailMaxLength, ErrorMessage = "Имейлът може да е до {1} знака.")]
    [Display(Name = "Имейл")]
    public string? Email { get; set; }

    [StringLength(DescriptionMaxLength, ErrorMessage = "Описанието може да е до {1} знака.")]
    [Display(Name = "Описание")]
    public string? Description { get; set; }
}

public interface IShelterService
{
    Task<IReadOnlyList<ShelterListItem>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<ShelterFormModel?> GetForEditAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>Грешка, ако вече има приют със същото име в същия град; иначе null.</summary>
    Task<string?> ValidateAsync(ShelterFormModel model, int? currentId, CancellationToken cancellationToken = default);

    Task<int> CreateAsync(ShelterFormModel model, CancellationToken cancellationToken = default);

    Task<bool> UpdateAsync(int id, ShelterFormModel model, CancellationToken cancellationToken = default);

    /// <summary>
    /// Меко изтриване. Връща текст на грешка, ако приютът не може да бъде изтрит
    /// (има животни, които търсят дом, или служители), или null при успех.
    /// </summary>
    Task<string?> DeleteAsync(int id, CancellationToken cancellationToken = default);
}

/// <summary>Управление на приютите от администратора.</summary>
public class ShelterService : IShelterService
{
    private readonly ApplicationDbContext dbContext;
    private readonly TimeProvider timeProvider;

    public ShelterService(ApplicationDbContext dbContext, TimeProvider timeProvider)
    {
        this.dbContext = dbContext;
        this.timeProvider = timeProvider;
    }

    public async Task<IReadOnlyList<ShelterListItem>> GetAllAsync(CancellationToken cancellationToken = default)
        => await dbContext.Shelters
            .AsNoTracking()
            .OrderBy(s => s.City)
            .ThenBy(s => s.Name)
            .Select(s => new ShelterListItem(
                s.Id,
                s.Name,
                s.City,
                s.Animals.Count(a => !a.IsDeleted && a.Status != AnimalStatus.Adopted),
                s.Staff.Count))
            .ToListAsync(cancellationToken);

    public async Task<ShelterFormModel?> GetForEditAsync(int id, CancellationToken cancellationToken = default)
        => await dbContext.Shelters
            .AsNoTracking()
            .Where(s => s.Id == id)
            .Select(s => new ShelterFormModel
            {
                Name = s.Name,
                Address = s.Address,
                City = s.City,
                Latitude = s.Latitude,
                Longitude = s.Longitude,
                Phone = s.Phone,
                Email = s.Email,
                Description = s.Description,
            })
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<string?> ValidateAsync(ShelterFormModel model, int? currentId, CancellationToken cancellationToken = default)
    {
        string name = model.Name.Trim();
        string city = model.City.Trim();

        bool duplicate = await dbContext.Shelters
            .AnyAsync(s => s.Name == name && s.City == city && s.Id != currentId, cancellationToken);

        return duplicate ? "Вече има приют с това име в този град." : null;
    }

    public async Task<int> CreateAsync(ShelterFormModel model, CancellationToken cancellationToken = default)
    {
        var shelter = new Shelter { CreatedOn = timeProvider.GetUtcNow().UtcDateTime };
        Apply(model, shelter);

        dbContext.Shelters.Add(shelter);
        await dbContext.SaveChangesAsync(cancellationToken);

        return shelter.Id;
    }

    public async Task<bool> UpdateAsync(int id, ShelterFormModel model, CancellationToken cancellationToken = default)
    {
        var shelter = await dbContext.Shelters.FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

        if (shelter is null)
        {
            return false;
        }

        Apply(model, shelter);
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<string?> DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var shelter = await dbContext.Shelters.FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

        if (shelter is null)
        {
            return "Приютът не е намерен.";
        }

        // Не трием приют, докато в него има животни, които търсят дом, или служители —
        // иначе те биха останали „без приют“.
        if (await dbContext.Animals.AnyAsync(a => a.ShelterId == id && a.Status != AnimalStatus.Adopted, cancellationToken))
        {
            return "Приютът има животни, които търсят дом. Преместете ги или ги отбележете като осиновени.";
        }

        if (await dbContext.Users.AnyAsync(u => u.ShelterId == id, cancellationToken))
        {
            return "Приютът има назначени служители. Първо ги премахнете.";
        }

        shelter.IsDeleted = true;
        await dbContext.SaveChangesAsync(cancellationToken);
        return null;
    }

    private static void Apply(ShelterFormModel model, Shelter shelter)
    {
        shelter.Name = model.Name.Trim();
        shelter.Address = model.Address.Trim();
        shelter.City = model.City.Trim();
        shelter.Latitude = model.Latitude!.Value;
        shelter.Longitude = model.Longitude!.Value;
        shelter.Phone = string.IsNullOrWhiteSpace(model.Phone) ? null : model.Phone.Trim();
        shelter.Email = string.IsNullOrWhiteSpace(model.Email) ? null : model.Email.Trim();
        shelter.Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim();
    }
}
