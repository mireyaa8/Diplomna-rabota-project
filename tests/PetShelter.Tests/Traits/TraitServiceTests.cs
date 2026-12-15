using Microsoft.EntityFrameworkCore;
using PetShelter.Data.Entities;
using PetShelter.Services.Traits;
using PetShelter.Tests.Infrastructure;

namespace PetShelter.Tests.Traits;

public class TraitServiceTests
{
    [Fact]
    public async Task GetOrCreate_NewName_CreatesTraitThatIsNotMain()
    {
        await using var context = TestData.CreateContext();
        int before = await context.PersonalityTraits.CountAsync();

        var ids = await new TraitService(context).GetOrCreateAsync(["Обича водата"]);

        var trait = await context.PersonalityTraits.SingleAsync(t => t.Id == Assert.Single(ids));
        Assert.Equal("Обича водата", trait.Name);
        Assert.False(trait.IsMain);
        Assert.Equal(before + 1, await context.PersonalityTraits.CountAsync());
    }

    [Fact]
    public async Task GetOrCreate_ExistingNameInOtherCase_ReusesIt()
    {
        await using var context = TestData.CreateContext();
        int before = await context.PersonalityTraits.CountAsync();

        // „Игрив“ е от началните черти (Id = 5).
        var ids = await new TraitService(context).GetOrCreateAsync(["  игрив "]);

        Assert.Equal([5], ids);
        Assert.Equal(before, await context.PersonalityTraits.CountAsync());
    }

    [Fact]
    public async Task GetOrCreate_SameNewNameTwice_CreatesOnlyOne()
    {
        await using var context = TestData.CreateContext();
        var service = new TraitService(context);

        var first = await service.GetOrCreateAsync(["Пази къщата"]);
        var second = await service.GetOrCreateAsync(["пази къщата", "Пази къщата"]);

        Assert.Equal(first, second);
        Assert.Single(await context.PersonalityTraits.Where(t => t.Name == "Пази къщата").ToListAsync());
    }

    [Fact]
    public async Task GetAll_MainTraitsFirst_WithAnimalCounts()
    {
        await using var context = TestData.CreateContext();
        var service = new TraitService(context);
        int newId = (await service.GetOrCreateAsync(["Обича водата"]))[0];
        context.Animals.Add(TestData.Animal("Рекс", traitIds: [1, newId]));
        await context.SaveChangesAsync();

        var all = await service.GetAllAsync();

        Assert.True(all[0].IsMain);
        Assert.False(all[^1].IsMain);
        Assert.Equal(1, all.Single(t => t.Id == newId).AnimalsCount);
    }

    [Fact]
    public async Task SetMain_ChangesTheFlag()
    {
        await using var context = TestData.CreateContext();
        var service = new TraitService(context);
        int id = (await service.GetOrCreateAsync(["Обича водата"]))[0];

        Assert.True(await service.SetMainAsync(id, true));
        Assert.True((await context.PersonalityTraits.SingleAsync(t => t.Id == id)).IsMain);
        Assert.False(await service.SetMainAsync(999, true));
    }

    [Fact]
    public async Task Delete_UnusedTrait_IsRemoved()
    {
        await using var context = TestData.CreateContext();
        var service = new TraitService(context);
        int id = (await service.GetOrCreateAsync(["Обича водата"]))[0];

        Assert.Null(await service.DeleteAsync(id));
        Assert.False(await context.PersonalityTraits.AnyAsync(t => t.Id == id));
    }

    [Fact]
    public async Task Delete_TraitUsedInReport_IsKept()
    {
        await using var context = TestData.CreateContext();
        var user = new ApplicationUser { UserName = "u@test.bg", FirstName = "М", LastName = "И" };
        context.Users.Add(user);
        var report = new StrayReport { Reporter = user, ImageUrl = "/uploads/reports/a.jpg", Latitude = 42.7, Longitude = 23.3 };
        report.Traits.Add(new StrayReportTrait { PersonalityTraitId = 2 });
        context.StrayReports.Add(report);
        await context.SaveChangesAsync();

        Assert.NotNull(await new TraitService(context).DeleteAsync(2));
        Assert.True(await context.PersonalityTraits.AnyAsync(t => t.Id == 2));
    }

    [Fact]
    public async Task Delete_TraitOfDeletedAnimal_IsKept()
    {
        await using var context = TestData.CreateContext();
        var animal = TestData.Animal("Рекс", traitIds: [1]);
        animal.IsDeleted = true;
        context.Animals.Add(animal);
        await context.SaveChangesAsync();

        string? error = await new TraitService(context).DeleteAsync(1);

        Assert.NotNull(error);
        Assert.True(await context.PersonalityTraits.AnyAsync(t => t.Id == 1));
    }
}
