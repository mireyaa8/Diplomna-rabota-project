using Microsoft.EntityFrameworkCore;
using PetShelter.Data;
using PetShelter.Data.Entities;
using PetShelter.Data.Enums;
using PetShelter.Data.Seeding;

namespace PetShelter.Tests.Data;

public class DemoDataSeederTests
{
    private static readonly DateTime Now = new(2026, 11, 13, 12, 0, 0, DateTimeKind.Utc);

    private static ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        var context = new ApplicationDbContext(options);
        context.Database.EnsureCreated();
        return context;
    }

    [Fact]
    public async Task Seed_EmptyDatabase_AddsDemoAnimalsWithTraits()
    {
        await using var context = CreateContext();

        int added = await DemoDataSeeder.SeedAsync(context, Now);

        Assert.True(added >= 6);
        Assert.Equal(added, await context.Animals.CountAsync());
        Assert.True(await context.AnimalTraits.AnyAsync());
        Assert.True(await context.Animals.AnyAsync(a => a.SpeciesId == SeedData.CatSpeciesId));
        Assert.True(await context.Animals.AnyAsync(a => a.Status == AnimalStatus.Reserved));
    }

    [Fact]
    public async Task Seed_UsesOnlyExistingBreedsAndTraits()
    {
        await using var context = CreateContext();
        await DemoDataSeeder.SeedAsync(context, Now);

        var animals = await context.Animals.Include(a => a.Breed).Include(a => a.Traits).ToListAsync();

        // Породата трябва да е от същия вид като животното.
        Assert.All(animals.Where(a => a.Breed is not null), a => Assert.Equal(a.SpeciesId, a.Breed!.SpeciesId));
        var traitIds = SeedData.PersonalityTraits.Select(t => t.Id).ToHashSet();
        Assert.All(animals.SelectMany(a => a.Traits), t => Assert.Contains(t.PersonalityTraitId, traitIds));
    }

    [Fact]
    public async Task Seed_RunTwice_DoesNotDuplicate()
    {
        await using var context = CreateContext();

        int first = await DemoDataSeeder.SeedAsync(context, Now);
        int second = await DemoDataSeeder.SeedAsync(context, Now);

        Assert.Equal(0, second);
        Assert.Equal(first, await context.Animals.CountAsync());
    }

    [Fact]
    public async Task Seed_AddsDemoSheltersInSeveralCities()
    {
        await using var context = CreateContext();
        await DemoDataSeeder.SeedAsync(context, Now);

        var cities = await context.Shelters.Select(s => s.City).Distinct().ToListAsync();

        Assert.True(cities.Count >= 3);
        Assert.True(await context.Animals.Select(a => a.ShelterId).Distinct().CountAsync() >= 3);
    }

    [Fact]
    public async Task Seed_EveryDemoAnimalHasMainImage()
    {
        await using var context = CreateContext();
        await DemoDataSeeder.SeedAsync(context, Now);

        var animals = await context.Animals.Include(a => a.Images).ToListAsync();

        Assert.All(animals, a =>
        {
            var image = Assert.Single(a.Images);
            Assert.True(image.IsMain);
            Assert.StartsWith(DemoDataSeeder.ImagesFolder, image.Url);
        });
    }

    [Fact]
    public async Task Seed_OlderDemoDatabase_AddsOnlyMissingAnimalsAndImages()
    {
        await using var context = CreateContext();

        // Животно от по-старата версия на демо данните: същото име в същия приют, но без снимка.
        context.Animals.Add(new Animal
        {
            Name = "Рекс",
            SpeciesId = SeedData.DogSpeciesId,
            ShelterId = SeedData.Shelters[0].Id,
            Description = "Добавено от по-стара версия на демо данните.",
        });
        await context.SaveChangesAsync();

        int added = await DemoDataSeeder.SeedAsync(context, Now);

        var rex = await context.Animals.Include(a => a.Images).SingleAsync(a => a.Name == "Рекс");
        Assert.Single(rex.Images);
        Assert.Equal(added + 1, await context.Animals.CountAsync());
    }

    [Fact]
    public async Task Seed_MissingImageFile_AddsAnimalWithoutImageAndAttachesItLater()
    {
        await using var context = CreateContext();

        // Първо стартиране: файлът на снимката на Рекс още липсва.
        await DemoDataSeeder.SeedAsync(context, Now, file => file != "rex.jpg");
        Assert.Empty((await context.Animals.Include(a => a.Images).SingleAsync(a => a.Name == "Рекс")).Images);

        // Следващо стартиране: снимката вече е добавена в wwwroot.
        await DemoDataSeeder.SeedAsync(context, Now, _ => true);
        Assert.Single((await context.Animals.Include(a => a.Images).SingleAsync(a => a.Name == "Рекс")).Images);
    }

    [Fact]
    public async Task Seed_DeletedDemoAnimal_IsNotAddedAgain()
    {
        await using var context = CreateContext();
        await DemoDataSeeder.SeedAsync(context, Now);

        var bela = await context.Animals.SingleAsync(a => a.Name == "Бела");
        bela.IsDeleted = true;
        await context.SaveChangesAsync();

        Assert.Equal(0, await DemoDataSeeder.SeedAsync(context, Now));
        Assert.False(await context.Animals.AnyAsync(a => a.Name == "Бела"));
    }
}
