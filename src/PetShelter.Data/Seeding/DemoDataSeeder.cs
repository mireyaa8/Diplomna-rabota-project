using Microsoft.EntityFrameworkCore;
using PetShelter.Data.Entities;
using PetShelter.Data.Enums;

namespace PetShelter.Data.Seeding;

/// <summary>
/// Демо приюти и животни за разработка и представяне на проекта.
/// За разлика от SeedData, те НЕ са в миграцията: добавят се само когато
/// настройката SeedDemoData е включена (в appsettings.Development.json),
/// за да не попаднат в истинска база.
/// </summary>
public static class DemoDataSeeder
{
    /// <summary>Папката в wwwroot, в която са снимките на демо животните.</summary>
    public const string ImagesFolder = "/images/demo/";

    public const string PlovdivShelterName = "Демо приют – Пловдив";
    public const string VarnaShelterName = "Демо приют – Варна";

    /// <summary>
    /// Добавя липсващите демо приюти и животни. Животно се смята за добавено, ако в същия приют
    /// вече има животно със същото име (включително меко изтрито). На демо животните без снимка
    /// се добавя снимка. Така по-стара база получава новите демо данни, без нищо да се дублира.
    /// Връща броя на новите животни.
    /// </summary>
    /// <param name="imageExists">
    /// Проверява дали файлът на снимката е в wwwroot. Снимка се закача само ако файлът съществува,
    /// иначе в каталога би се показала счупена снимка. Null означава „всички съществуват“ (за тестовете).
    /// </param>
    public static async Task<int> SeedAsync(
        ApplicationDbContext dbContext,
        DateTime utcNow,
        Func<string, bool>? imageExists = null,
        CancellationToken cancellationToken = default)
    {
        imageExists ??= _ => true;

        var shelters = await EnsureSheltersAsync(dbContext, utcNow, cancellationToken);
        var shelterIds = shelters.Values.Select(s => s.Id).ToList();

        // IgnoreQueryFilters: виждаме и меко изтритите, за да не ги добавяме отново.
        var existing = await dbContext.Animals
            .IgnoreQueryFilters()
            .Include(a => a.Images)
            .Where(a => shelterIds.Contains(a.ShelterId))
            .ToListAsync(cancellationToken);

        int added = 0;
        foreach (var demo in CreateAnimals(utcNow))
        {
            var shelter = shelters[demo.ShelterKey];
            if (shelter.IsDeleted)
            {
                continue;
            }

            var match = existing.FirstOrDefault(a => a.ShelterId == shelter.Id && a.Name == demo.Animal.Name);
            if (match is null)
            {
                demo.Animal.ShelterId = shelter.Id;
                if (imageExists(demo.ImageFile))
                {
                    demo.Animal.Images.Add(CreateImage(demo.ImageFile));
                }

                dbContext.Animals.Add(demo.Animal);
                added++;
            }
            else if (match.Images.Count == 0 && imageExists(demo.ImageFile))
            {
                match.Images.Add(CreateImage(demo.ImageFile));
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return added;
    }

    private static AnimalImage CreateImage(string fileName) => new()
    {
        Url = ImagesFolder + fileName,
        IsMain = true,
    };

    /// <summary>Връща демо приютите по ключ. Софийският е от миграцията, другите се добавят тук.</summary>
    private static async Task<Dictionary<ShelterKey, Shelter>> EnsureSheltersAsync(
        ApplicationDbContext dbContext, DateTime utcNow, CancellationToken cancellationToken)
    {
        var wanted = new (ShelterKey Key, Shelter Shelter)[]
        {
            (ShelterKey.Sofia, SeedData.Shelters[0]),
            (ShelterKey.Plovdiv, new Shelter
            {
                Name = PlovdivShelterName,
                Address = "Тестов адрес 2",
                City = "Пловдив",
                Latitude = 42.1354,
                Longitude = 24.7453,
                Description = "Тестов приют за демонстрация на приложението.",
                CreatedOn = utcNow,
            }),
            (ShelterKey.Varna, new Shelter
            {
                Name = VarnaShelterName,
                Address = "Тестов адрес 3",
                City = "Варна",
                Latitude = 43.2141,
                Longitude = 27.9147,
                Description = "Тестов приют за демонстрация на приложението.",
                CreatedOn = utcNow,
            }),
        };

        var result = new Dictionary<ShelterKey, Shelter>();
        foreach (var (key, shelter) in wanted)
        {
            var existing = await dbContext.Shelters
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(s => s.Name == shelter.Name && s.City == shelter.City, cancellationToken);

            if (existing is null)
            {
                dbContext.Shelters.Add(shelter);
                existing = shelter;
            }

            result[key] = existing;
        }

        // Записваме, за да получат новите приюти Id, преди да добавим животните им.
        await dbContext.SaveChangesAsync(cancellationToken);
        return result;
    }

    private enum ShelterKey
    {
        Sofia,
        Plovdiv,
        Varna,
    }

    private sealed record DemoAnimal(ShelterKey ShelterKey, string ImageFile, Animal Animal);

    private static List<DemoAnimal> CreateAnimals(DateTime utcNow)
    {
        var today = DateOnly.FromDateTime(utcNow);

        // Всяко следващо животно е „добавено“ един ден по-рано — така подредбата по дата е видима.
        int order = 0;
        DemoAnimal Create(
            ShelterKey shelter,
            string imageFile,
            string name,
            int speciesId,
            int? breedId,
            Gender gender,
            AnimalSize size,
            DateOnly? birthDate,
            (AnimalColor Primary, AnimalColor? Secondary) color,
            string description,
            string? habits,
            bool vaccinated,
            bool neutered,
            AnimalStatus status,
            params int[] traitIds)
        {
            var animal = new Animal
            {
                Name = name,
                SpeciesId = speciesId,
                BreedId = breedId,
                Gender = gender,
                Size = size,
                BirthDate = birthDate,
                IsBirthDateApproximate = true,
                PrimaryColor = color.Primary,
                SecondaryColor = color.Secondary,
                Description = description,
                Habits = habits,
                IsVaccinated = vaccinated,
                IsNeutered = neutered,
                Status = status,
                CreatedOn = utcNow.AddDays(-order++),
            };

            foreach (int traitId in traitIds)
            {
                animal.Traits.Add(new AnimalTrait { PersonalityTraitId = traitId });
            }

            return new DemoAnimal(shelter, imageFile, animal);
        }

        const int dog = SeedData.DogSpeciesId;
        const int cat = SeedData.CatSpeciesId;
        const int rabbit = SeedData.RabbitSpeciesId;
        const int bird = SeedData.BirdSpeciesId;

        return
        [
            // --- София ---
            Create(ShelterKey.Sofia, "rex.jpg", "Рекс", dog, 2, Gender.Male, AnimalSize.Large, today.AddYears(-4),
                (AnimalColor.White, AnimalColor.Black),
                "Спокоен и предан пазач, намерен край Витоша. Свиква бързо с новите хора.",
                "Обича сутрешните разходки и да лежи на двора.",
                vaccinated: true, neutered: true, AnimalStatus.Available, 1, 4, 7, 8),

            Create(ShelterKey.Sofia, "bela.jpg", "Бела", dog, 1, Gender.Female, AnimalSize.Medium, today.AddYears(-2),
                (AnimalColor.Black, null),
                "Весела и игрива кучка, която обожава топки и деца.",
                "Яде два пъти на ден, приучена е на тоалетна навън.",
                vaccinated: true, neutered: true, AnimalStatus.Available, 1, 2, 5, 11),

            Create(ShelterKey.Sofia, "lucky.jpg", "Лъки", dog, 4, Gender.Male, AnimalSize.Large, today.AddMonths(-8),
                (AnimalColor.Golden, null),
                "Енергично подрастващо куче, което тепърва учи командите.",
                null,
                vaccinated: true, neutered: false, AnimalStatus.Available, 5, 6, 7),

            Create(ShelterKey.Sofia, "sharo.jpg", "Шаро", dog, 1, Gender.Male, AnimalSize.Small, today.AddYears(-9),
                (AnimalColor.Grey, null),
                "Възрастно и много гальовно куче, търси спокоен дом за старините си.",
                "Предпочита кратки разходки и топло легло.",
                vaccinated: true, neutered: true, AnimalStatus.Reserved, 4, 9, 12, 14),

            Create(ShelterKey.Sofia, "murka.jpg", "Мърка", cat, 9, Gender.Female, AnimalSize.Small, today.AddYears(-3),
                (AnimalColor.Brindle, null),
                "Нежна котка, която обича да спи на слънце и да мърка в скута.",
                "Приучена на котешка тоалетна.",
                vaccinated: true, neutered: true, AnimalStatus.Available, 4, 9, 11, 12),

            Create(ShelterKey.Sofia, "snezhko.jpg", "Снежко", cat, 19, Gender.Male, AnimalSize.Medium, today.AddMonths(-5),
                (AnimalColor.White, null),
                "Любопитно коте, което изследва всеки ъгъл.",
                null,
                vaccinated: false, neutered: false, AnimalStatus.Available, 3, 5),

            Create(ShelterKey.Sofia, "puhcho.jpg", "Пухчо", rabbit, 23, Gender.Unknown, AnimalSize.Small, null,
                (AnimalColor.Grey, null),
                "Малко и плахо зайче, нужно му е време да свикне с ръцете.",
                "Яде сено, моркови и листа от глухарче.",
                vaccinated: false, neutered: false, AnimalStatus.Available, 9, 13),

            Create(ShelterKey.Sofia, "kiki.jpg", "Кики", bird, 25, Gender.Female, AnimalSize.Small, today.AddYears(-1),
                (AnimalColor.Spotted, null),
                "Вълнисто папагалче, което обича да чурулика сутрин.",
                null,
                vaccinated: false, neutered: false, AnimalStatus.Available, 5, 14),

            // --- Пловдив ---
            Create(ShelterKey.Plovdiv, "max.jpg", "Макс", dog, 3, Gender.Male, AnimalSize.Large, today.AddYears(-5),
                (AnimalColor.Black, AnimalColor.Brown),
                "Умно и послушно куче, доскоро е пазело склад. Знае основните команди.",
                "Нужни са му поне две дълги разходки на ден.",
                vaccinated: true, neutered: true, AnimalStatus.Available, 2, 7, 8, 10),

            Create(ShelterKey.Plovdiv, "lisa.jpg", "Лиса", dog, 1, Gender.Female, AnimalSize.Medium, today.AddYears(-3),
                (AnimalColor.Ginger, null),
                "Намерена край Марица. В началото е плаха, но бързо се привързва.",
                null,
                vaccinated: true, neutered: true, AnimalStatus.Available, 3, 12, 13),

            Create(ShelterKey.Plovdiv, "tofi.jpg", "Тофи", dog, 7, Gender.Male, AnimalSize.Medium, today.AddYears(-2),
                (AnimalColor.Tricolor, null),
                "Любопитен бигъл с отличен нюх. Разбира се с деца и с други кучета.",
                "Обича да души всичко по време на разходка.",
                vaccinated: true, neutered: false, AnimalStatus.Available, 1, 2, 5, 6),

            Create(ShelterKey.Plovdiv, "luna.jpg", "Луна", cat, 18, Gender.Female, AnimalSize.Small, today.AddYears(-4),
                (AnimalColor.Cream, AnimalColor.Brown),
                "Разговорлива котка, която „отговаря“, когато ѝ говорите.",
                "Приучена на котешка тоалетна.",
                vaccinated: true, neutered: true, AnimalStatus.Available, 9, 11, 12, 14),

            Create(ShelterKey.Plovdiv, "tigar.jpg", "Тигър", cat, 9, Gender.Male, AnimalSize.Medium, today.AddYears(-1),
                (AnimalColor.Ginger, null),
                "Рижав котарак и голям ловец на играчки.",
                null,
                vaccinated: true, neutered: false, AnimalStatus.Available, 3, 5),

            Create(ShelterKey.Plovdiv, "zayo.jpg", "Зайо", rabbit, 24, Gender.Male, AnimalSize.Small, today.AddYears(-1),
                (AnimalColor.Brown, AnimalColor.White),
                "Клепоух заек, който обича да го галят зад ушите.",
                "Нужна му е голяма клетка и време за разходка в стаята.",
                vaccinated: true, neutered: true, AnimalStatus.Reserved, 4, 9),

            // --- Варна ---
            Create(ShelterKey.Varna, "sara.jpg", "Сара", dog, 6, Gender.Female, AnimalSize.Large, today.AddYears(-3),
                (AnimalColor.Grey, AnimalColor.White),
                "Хъски с много енергия, намерена на плажа. Подходяща за активни хора.",
                "Не обича горещините, търси дом с двор.",
                vaccinated: true, neutered: true, AnimalStatus.Available, 2, 6, 7, 10),

            Create(ShelterKey.Varna, "bobi.jpg", "Боби", dog, 14, Gender.Male, AnimalSize.Small, today.AddYears(-6),
                (AnimalColor.Cream, null),
                "Малко куче с голямо сърце. Чудесно е за апартамент.",
                null,
                vaccinated: true, neutered: true, AnimalStatus.Available, 4, 9, 12),

            Create(ShelterKey.Varna, "archi.jpg", "Арчи", dog, 15, Gender.Male, AnimalSize.Medium, today.AddYears(-2),
                (AnimalColor.Black, AnimalColor.White),
                "Много умно куче, учи нови трикове за минути.",
                "Има нужда от игри и задачи всеки ден.",
                vaccinated: true, neutered: false, AnimalStatus.Available, 1, 5, 6, 7),

            Create(ShelterKey.Varna, "sivi.jpg", "Сиви", cat, 21, Gender.Female, AnimalSize.Small, today.AddYears(-5),
                (AnimalColor.Grey, null),
                "Тиха и спокойна котка, която се нуждае от време да свикне с нов дом.",
                null,
                vaccinated: true, neutered: true, AnimalStatus.Available, 4, 13, 14),

            Create(ShelterKey.Varna, "mecho.jpg", "Мечо", cat, 10, Gender.Male, AnimalSize.Medium, today.AddYears(-6),
                (AnimalColor.Grey, null),
                "Едър и мързелив котарак, най-щастлив е на дивана.",
                "Приучен на котешка тоалетна.",
                vaccinated: true, neutered: true, AnimalStatus.Reserved, 4, 9, 11, 14),

            Create(ShelterKey.Varna, "pero.jpg", "Перо", bird, 26, Gender.Male, AnimalSize.Small, today.AddYears(-2),
                (AnimalColor.Grey, AnimalColor.White),
                "Корела, която подсвирква мелодии и обича компания.",
                null,
                vaccinated: false, neutered: false, AnimalStatus.Available, 5, 12),
        ];
    }
}
