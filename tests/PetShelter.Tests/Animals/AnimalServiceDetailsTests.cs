using PetShelter.Data;
using PetShelter.Data.Entities;
using PetShelter.Data.Enums;
using PetShelter.Services.Animals;
using PetShelter.Tests.Infrastructure;

namespace PetShelter.Tests.Animals;

public class AnimalServiceDetailsTests
{
    private static AnimalService CreateService(ApplicationDbContext context)
        => new(context, new FixedTimeProvider(TestData.Now));

    [Fact]
    public async Task GetDetails_ExistingAnimal_ReturnsFullProfile()
    {
        await using var context = TestData.CreateContext();
        var animal = TestData.Animal("Рекс", breedId: 2, birthDate: TestData.Today.AddYears(-4), traitIds: [4, 1]);
        animal.Habits = "Обича дълги разходки сутрин.";
        animal.IsVaccinated = true;
        animal.Images.Add(new AnimalImage { Url = "/uploads/a.jpg" });
        animal.Images.Add(new AnimalImage { Url = "/uploads/main.jpg", IsMain = true });
        context.Animals.Add(animal);
        await context.SaveChangesAsync();

        var details = await CreateService(context).GetDetailsAsync(animal.Id);

        Assert.NotNull(details);
        Assert.Equal("Рекс", details.Name);
        Assert.Equal("Каракачанско куче", details.BreedName);
        Assert.Equal(4, details.AgeInYears);
        Assert.True(details.IsVaccinated);
        Assert.Equal("Обича дълги разходки сутрин.", details.Habits);
        Assert.Equal(["/uploads/main.jpg", "/uploads/a.jpg"], details.ImageUrls);
        Assert.Equal(["Разбира се с деца", "Спокоен"], details.Traits);
        Assert.Equal("Демо приют – София", details.Shelter.Name);
    }

    [Fact]
    public async Task GetDetails_AdoptedAnimal_IsStillShown()
    {
        await using var context = TestData.CreateContext();
        var animal = TestData.Animal("Лъки", status: AnimalStatus.Adopted);
        context.Animals.Add(animal);
        await context.SaveChangesAsync();

        var details = await CreateService(context).GetDetailsAsync(animal.Id);

        Assert.Equal(AnimalStatus.Adopted, details?.Status);
    }

    [Fact]
    public async Task GetDetails_MissingAnimal_ReturnsNull()
    {
        await using var context = TestData.CreateContext();

        Assert.Null(await CreateService(context).GetDetailsAsync(12345));
    }

    [Fact]
    public async Task GetDetails_SoftDeletedAnimal_ReturnsNull()
    {
        await using var context = TestData.CreateContext();
        var animal = TestData.Animal("Изтрит");
        animal.IsDeleted = true;
        context.Animals.Add(animal);
        await context.SaveChangesAsync();

        Assert.Null(await CreateService(context).GetDetailsAsync(animal.Id));
    }
}
