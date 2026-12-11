using Microsoft.EntityFrameworkCore;
using PetShelter.Data;
using PetShelter.Data.Entities;
using PetShelter.Data.Enums;
using PetShelter.Services.Shelters;
using PetShelter.Tests.Infrastructure;

namespace PetShelter.Tests.Shelters;

public class ShelterServiceTests
{
    private static ShelterService CreateService(ApplicationDbContext context)
        => new(context, new FixedTimeProvider(TestData.Now));

    private static ShelterFormModel ValidForm() => new()
    {
        Name = "  Приют „Надежда“ ",
        Address = "ул. Тестова 5",
        City = "Пловдив",
        Latitude = 42.1354,
        Longitude = 24.7453,
        Phone = "  ",
        Email = "nadejda@example.com",
    };

    [Fact]
    public async Task Create_SavesTrimmedValues()
    {
        await using var context = TestData.CreateContext();

        int id = await CreateService(context).CreateAsync(ValidForm());

        var shelter = await context.Shelters.SingleAsync(s => s.Id == id);
        Assert.Equal("Приют „Надежда“", shelter.Name);
        Assert.Null(shelter.Phone);
        Assert.Equal(TestData.Now.UtcDateTime, shelter.CreatedOn);
    }

    [Fact]
    public async Task Validate_SameNameInSameCity_ReturnsError()
    {
        await using var context = TestData.CreateContext();
        var service = CreateService(context);
        await service.CreateAsync(ValidForm());

        Assert.NotNull(await service.ValidateAsync(ValidForm(), currentId: null));
    }

    [Fact]
    public async Task Validate_EditingSameShelter_IsAllowed()
    {
        await using var context = TestData.CreateContext();
        var service = CreateService(context);
        int id = await service.CreateAsync(ValidForm());

        Assert.Null(await service.ValidateAsync(ValidForm(), currentId: id));
    }

    [Fact]
    public async Task GetAll_CountsAnimalsLookingForHomeAndStaff()
    {
        await using var context = TestData.CreateContext();
        context.Animals.AddRange(
            TestData.Animal("Търси дом"),
            TestData.Animal("Осиновен", status: AnimalStatus.Adopted));
        context.Users.Add(new ApplicationUser { UserName = "staff@test.bg", FirstName = "С", LastName = "Т", ShelterId = 1 });
        await context.SaveChangesAsync();

        var demo = Assert.Single(await CreateService(context).GetAllAsync());

        Assert.Equal(1, demo.AnimalsCount);
        Assert.Equal(1, demo.StaffCount);
    }

    [Fact]
    public async Task Update_ChangesValues()
    {
        await using var context = TestData.CreateContext();
        var service = CreateService(context);
        var form = (await service.GetForEditAsync(1))!;
        form.Phone = "0888 123 456";

        Assert.True(await service.UpdateAsync(1, form));
        Assert.Equal("0888 123 456", (await context.Shelters.SingleAsync(s => s.Id == 1)).Phone);
    }

    [Fact]
    public async Task Delete_EmptyShelter_IsSoftDeleted()
    {
        await using var context = TestData.CreateContext();
        var service = CreateService(context);
        int id = await service.CreateAsync(ValidForm());

        Assert.Null(await service.DeleteAsync(id));

        Assert.False(await context.Shelters.AnyAsync(s => s.Id == id));
        Assert.True(await context.Shelters.IgnoreQueryFilters().AnyAsync(s => s.Id == id && s.IsDeleted));
    }

    [Fact]
    public async Task Delete_ShelterWithAnimalsLookingForHome_IsRefused()
    {
        await using var context = TestData.CreateContext();
        context.Animals.Add(TestData.Animal("Рекс"));
        await context.SaveChangesAsync();

        Assert.NotNull(await CreateService(context).DeleteAsync(1));
        Assert.True(await context.Shelters.AnyAsync(s => s.Id == 1));
    }

    [Fact]
    public async Task Delete_ShelterWithStaff_IsRefused()
    {
        await using var context = TestData.CreateContext();
        var service = CreateService(context);
        int id = await service.CreateAsync(ValidForm());
        context.Users.Add(new ApplicationUser { UserName = "staff@test.bg", FirstName = "С", LastName = "Т", ShelterId = id });
        await context.SaveChangesAsync();

        Assert.NotNull(await service.DeleteAsync(id));
    }
}
