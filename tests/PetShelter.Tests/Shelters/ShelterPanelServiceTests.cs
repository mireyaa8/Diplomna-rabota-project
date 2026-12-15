using Microsoft.EntityFrameworkCore;
using PetShelter.Data;
using PetShelter.Data.Entities;
using PetShelter.Data.Enums;
using PetShelter.Services.Shelters;
using PetShelter.Tests.Infrastructure;

namespace PetShelter.Tests.Shelters;

public class ShelterPanelServiceTests
{
    private const int MyShelterId = 1;

    private static async Task<int> AddOtherShelterAsync(ApplicationDbContext context)
    {
        var shelter = new Shelter { Name = "Друг приют", Address = "ул. Друга 1", City = "Варна" };
        context.Shelters.Add(shelter);
        await context.SaveChangesAsync();
        return shelter.Id;
    }

    [Fact]
    public async Task Get_ShowsOnlyAnimalsOfTheShelter_WithCountsPerStatus()
    {
        await using var context = TestData.CreateContext();
        int otherShelterId = await AddOtherShelterAsync(context);
        context.Animals.AddRange(
            TestData.Animal("Рекс"),
            TestData.Animal("Бела", status: AnimalStatus.Reserved),
            TestData.Animal("Шаро", status: AnimalStatus.Adopted),
            TestData.Animal("Чуждо", shelterId: otherShelterId));
        await context.SaveChangesAsync();

        var panel = await new ShelterPanelService(context).GetAsync(MyShelterId);

        Assert.NotNull(panel);
        Assert.Equal(3, panel.TotalAnimals);
        Assert.Equal(1, panel.AvailableAnimals);
        Assert.Equal(1, panel.ReservedAnimals);
        Assert.Equal(1, panel.AdoptedAnimals);
        Assert.DoesNotContain(panel.Animals, a => a.Name == "Чуждо");
    }

    [Fact]
    public async Task Get_FilterByStatusAndName_KeepsTheCountsForAllAnimals()
    {
        await using var context = TestData.CreateContext();
        context.Animals.AddRange(
            TestData.Animal("Рекс"),
            TestData.Animal("Рики"),
            TestData.Animal("Бела", status: AnimalStatus.Reserved));
        await context.SaveChangesAsync();
        var service = new ShelterPanelService(context);

        var available = await service.GetAsync(MyShelterId, AnimalStatus.Available);
        var searched = await service.GetAsync(MyShelterId, searchTerm: " Рекс ");

        Assert.Equal(["Рекс", "Рики"], available!.Animals.Select(a => a.Name).Order());
        Assert.Equal("Рекс", Assert.Single(searched!.Animals).Name);
        Assert.Equal(3, searched.TotalAnimals);
    }

    [Fact]
    public async Task Get_NewestAnimalsFirst_WithMainImageAndColleagues()
    {
        await using var context = TestData.CreateContext();
        var older = TestData.Animal("Старо", createdOn: TestData.Now.UtcDateTime.AddDays(-5));
        var newer = TestData.Animal("Ново");
        newer.Images.Add(new AnimalImage { Url = "/uploads/animals/a.jpg", IsMain = false });
        newer.Images.Add(new AnimalImage { Url = "/uploads/animals/main.jpg", IsMain = true });
        context.Animals.AddRange(older, newer);
        context.Users.Add(new ApplicationUser { UserName = "staff@test.bg", Email = "staff@test.bg", FirstName = "Елена", LastName = "Петрова", ShelterId = MyShelterId });
        context.Users.Add(new ApplicationUser { UserName = "user@test.bg", Email = "user@test.bg", FirstName = "Мария", LastName = "Иванова" });
        await context.SaveChangesAsync();

        var panel = await new ShelterPanelService(context).GetAsync(MyShelterId);

        Assert.Equal(["Ново", "Старо"], panel!.Animals.Select(a => a.Name));
        Assert.Equal("/uploads/animals/main.jpg", panel.Animals[0].MainImageUrl);
        Assert.Null(panel.Animals[1].MainImageUrl);
        var colleague = Assert.Single(panel.Colleagues);
        Assert.Equal("Елена Петрова", colleague.FullName);
    }

    [Fact]
    public async Task Get_UnknownShelter_ReturnsNull()
    {
        await using var context = TestData.CreateContext();

        Assert.Null(await new ShelterPanelService(context).GetAsync(999));
    }

    [Fact]
    public async Task ChangeStatus_OwnAnimal_IsSaved()
    {
        await using var context = TestData.CreateContext();
        var animal = TestData.Animal("Рекс");
        context.Animals.Add(animal);
        await context.SaveChangesAsync();

        bool changed = await new ShelterPanelService(context).ChangeStatusAsync(MyShelterId, animal.Id, AnimalStatus.Adopted);

        Assert.True(changed);
        Assert.Equal(AnimalStatus.Adopted, (await context.Animals.SingleAsync()).Status);
    }

    [Fact]
    public async Task ChangeStatus_AnimalOfAnotherShelter_IsRejected()
    {
        await using var context = TestData.CreateContext();
        int otherShelterId = await AddOtherShelterAsync(context);
        var animal = TestData.Animal("Чуждо", shelterId: otherShelterId);
        context.Animals.Add(animal);
        await context.SaveChangesAsync();

        bool changed = await new ShelterPanelService(context).ChangeStatusAsync(MyShelterId, animal.Id, AnimalStatus.Adopted);

        Assert.False(changed);
        Assert.Equal(AnimalStatus.Available, (await context.Animals.SingleAsync()).Status);
    }

    [Fact]
    public async Task ChangeStatus_UndefinedStatus_IsRejected()
    {
        await using var context = TestData.CreateContext();
        var animal = TestData.Animal("Рекс");
        context.Animals.Add(animal);
        await context.SaveChangesAsync();

        Assert.False(await new ShelterPanelService(context).ChangeStatusAsync(MyShelterId, animal.Id, (AnimalStatus)99));
    }
}
