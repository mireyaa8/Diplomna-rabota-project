using Microsoft.EntityFrameworkCore;
using PetShelter.Data;
using PetShelter.Data.Enums;
using PetShelter.Data.Seeding;
using PetShelter.Services.Animals;
using PetShelter.Tests.Infrastructure;

namespace PetShelter.Tests.Animals;

public class AnimalManagementServiceTests
{
    private static AnimalManagementService CreateService(ApplicationDbContext context)
        => new(context, new FixedTimeProvider(TestData.Now));

    private static AnimalFormModel ValidForm() => new()
    {
        Name = "  Рекс ",
        SpeciesId = SeedData.DogSpeciesId,
        BreedId = 2,
        ShelterId = 1,
        Gender = Gender.Male,
        Size = AnimalSize.Large,
        BirthDate = TestData.Today.AddYears(-3),
        PrimaryColor = AnimalColor.White,
        SecondaryColor = AnimalColor.Brown,
        Description = "Голямо и добро куче, което пази двора и обича деца.",
        Habits = "   ",
        TraitIds = [1, 4],
    };

    [Fact]
    public async Task Validate_MissingPrimaryColor_ReturnsError()
    {
        await using var context = TestData.CreateContext();
        var form = ValidForm();
        form.PrimaryColor = null;

        var errors = await CreateService(context).ValidateAsync(form);

        Assert.True(errors.ContainsKey(nameof(AnimalFormModel.PrimaryColor)));
    }

    [Fact]
    public async Task Validate_SameSecondaryAndPrimaryColor_ReturnsError()
    {
        await using var context = TestData.CreateContext();
        var form = ValidForm();
        form.SecondaryColor = form.PrimaryColor;

        var errors = await CreateService(context).ValidateAsync(form);

        Assert.True(errors.ContainsKey(nameof(AnimalFormModel.SecondaryColor)));
    }

    [Fact]
    public async Task Create_SavesPrimaryAndSecondaryColor()
    {
        await using var context = TestData.CreateContext();
        var service = CreateService(context);

        int id = await service.CreateAsync(ValidForm());
        var form = await service.GetForEditAsync(id);

        Assert.Equal(AnimalColor.White, form!.PrimaryColor);
        Assert.Equal(AnimalColor.Brown, form.SecondaryColor);
    }

    [Fact]
    public async Task Validate_ValidForm_ReturnsNoErrors()
    {
        await using var context = TestData.CreateContext();

        var errors = await CreateService(context).ValidateAsync(ValidForm());

        Assert.Empty(errors);
    }

    [Fact]
    public async Task Validate_BreedFromAnotherSpecies_ReturnsBreedError()
    {
        await using var context = TestData.CreateContext();
        var form = ValidForm();
        form.BreedId = 10; // котешка порода

        var errors = await CreateService(context).ValidateAsync(form);

        Assert.True(errors.ContainsKey(nameof(AnimalFormModel.BreedId)));
    }

    [Fact]
    public async Task Validate_UnknownSpeciesShelterAndTrait_ReturnsErrors()
    {
        await using var context = TestData.CreateContext();
        var form = ValidForm();
        form.SpeciesId = 999;
        form.ShelterId = 999;
        form.TraitIds = [1, 999];

        var errors = await CreateService(context).ValidateAsync(form);

        Assert.True(errors.ContainsKey(nameof(AnimalFormModel.SpeciesId)));
        Assert.True(errors.ContainsKey(nameof(AnimalFormModel.ShelterId)));
        Assert.True(errors.ContainsKey(nameof(AnimalFormModel.TraitIds)));
    }

    [Fact]
    public async Task Validate_BirthDateInFuture_ReturnsError()
    {
        await using var context = TestData.CreateContext();
        var form = ValidForm();
        form.BirthDate = TestData.Today.AddDays(1);

        var errors = await CreateService(context).ValidateAsync(form);

        Assert.True(errors.ContainsKey(nameof(AnimalFormModel.BirthDate)));
    }

    [Fact]
    public async Task Create_SavesTrimmedValuesAndTraits()
    {
        await using var context = TestData.CreateContext();

        int id = await CreateService(context).CreateAsync(ValidForm());

        var animal = await context.Animals.Include(a => a.Traits).SingleAsync(a => a.Id == id);
        Assert.Equal("Рекс", animal.Name);
        Assert.Null(animal.Habits);
        Assert.Equal(TestData.Now.UtcDateTime, animal.CreatedOn);
        Assert.Equal([1, 4], animal.Traits.Select(t => t.PersonalityTraitId).Order());
    }

    [Fact]
    public async Task Update_ChangesFieldsAndReplacesTraits()
    {
        await using var context = TestData.CreateContext();
        var service = CreateService(context);
        int id = await service.CreateAsync(ValidForm());

        var form = (await service.GetForEditAsync(id))!;
        form.Name = "Рекси";
        form.Status = AnimalStatus.Reserved;
        form.TraitIds = [4, 7];

        Assert.True(await service.UpdateAsync(id, form));

        context.ChangeTracker.Clear();
        var animal = await context.Animals.Include(a => a.Traits).SingleAsync(a => a.Id == id);
        Assert.Equal("Рекси", animal.Name);
        Assert.Equal(AnimalStatus.Reserved, animal.Status);
        Assert.Equal([4, 7], animal.Traits.Select(t => t.PersonalityTraitId).Order());
    }

    [Fact]
    public async Task Update_MissingAnimal_ReturnsFalse()
    {
        await using var context = TestData.CreateContext();

        Assert.False(await CreateService(context).UpdateAsync(404, ValidForm()));
    }

    [Fact]
    public async Task Delete_IsSoftDelete()
    {
        await using var context = TestData.CreateContext();
        var service = CreateService(context);
        int id = await service.CreateAsync(ValidForm());

        Assert.True(await service.DeleteAsync(id));

        Assert.False(await context.Animals.AnyAsync(a => a.Id == id));
        Assert.True(await context.Animals.IgnoreQueryFilters().AnyAsync(a => a.Id == id && a.IsDeleted));
    }

    [Fact]
    public async Task GetShelterId_ReturnsShelterOrNull()
    {
        await using var context = TestData.CreateContext();
        var service = CreateService(context);
        int id = await service.CreateAsync(ValidForm());

        Assert.Equal(1, await service.GetShelterIdAsync(id));
        Assert.Null(await service.GetShelterIdAsync(404));
    }
}
