using PetShelter.Data;
using PetShelter.Data.Entities;
using PetShelter.Services.Animals;
using PetShelter.Tests.Infrastructure;

namespace PetShelter.Tests.Animals;

public class FavoriteServiceTests
{
    private const string UserId = "user-1";

    private static async Task<ApplicationDbContext> CreateContextWithUserAsync()
    {
        var context = TestData.CreateContext();
        context.Users.Add(new ApplicationUser { Id = UserId, UserName = "user@test.bg", FirstName = "Иван", LastName = "Иванов" });
        await context.SaveChangesAsync();
        return context;
    }

    private static FavoriteService CreateService(ApplicationDbContext context)
        => new(context, new FixedTimeProvider(TestData.Now));

    [Fact]
    public async Task Toggle_AddsThenRemoves()
    {
        await using var context = await CreateContextWithUserAsync();
        var animal = TestData.Animal("Рекс");
        context.Animals.Add(animal);
        await context.SaveChangesAsync();
        var service = CreateService(context);

        Assert.True(await service.ToggleAsync(UserId, animal.Id));
        Assert.True(await service.IsFavoriteAsync(UserId, animal.Id));

        Assert.False(await service.ToggleAsync(UserId, animal.Id));
        Assert.False(await service.IsFavoriteAsync(UserId, animal.Id));
    }

    [Fact]
    public async Task Toggle_MissingAnimal_ReturnsNull()
    {
        await using var context = await CreateContextWithUserAsync();

        Assert.Null(await CreateService(context).ToggleAsync(UserId, 404));
    }

    [Fact]
    public async Task GetFavorites_ReturnsNewestFirstAndHidesDeleted()
    {
        await using var context = await CreateContextWithUserAsync();
        var first = TestData.Animal("Първо");
        var second = TestData.Animal("Второ");
        var deleted = TestData.Animal("Изтрито");
        context.Animals.AddRange(first, second, deleted);
        await context.SaveChangesAsync();

        context.FavoriteAnimals.AddRange(
            new FavoriteAnimal { UserId = UserId, AnimalId = first.Id, AddedOn = new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc) },
            new FavoriteAnimal { UserId = UserId, AnimalId = second.Id, AddedOn = new DateTime(2026, 11, 5, 0, 0, 0, DateTimeKind.Utc) },
            new FavoriteAnimal { UserId = UserId, AnimalId = deleted.Id, AddedOn = new DateTime(2026, 11, 9, 0, 0, 0, DateTimeKind.Utc) });
        deleted.IsDeleted = true;
        await context.SaveChangesAsync();

        var favorites = await CreateService(context).GetFavoritesAsync(UserId);

        Assert.Equal(["Второ", "Първо"], favorites.Select(f => f.Name));
    }
}
