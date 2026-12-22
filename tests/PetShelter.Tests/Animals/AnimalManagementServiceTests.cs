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
        AgeMode = AgeInputMode.Estimated,
        EstimatedYears = 3,
        EstimatedMonths = 2,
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
    public async Task Validate_MissingGenderAndSize_ReturnsErrors()
    {
        await using var context = TestData.CreateContext();
        var form = ValidForm();
        form.Gender = null;
        form.Size = null;

        var errors = await CreateService(context).ValidateAsync(form);

        Assert.True(errors.ContainsKey(nameof(AnimalFormModel.Gender)));
        Assert.True(errors.ContainsKey(nameof(AnimalFormModel.Size)));
    }

    [Fact]
    public async Task Validate_UnknownGenderOrInvalidSize_ReturnsErrors()
    {
        await using var context = TestData.CreateContext();
        var form = ValidForm();
        form.Gender = Gender.Unknown;
        form.Size = (AnimalSize)99;

        var errors = await CreateService(context).ValidateAsync(form);

        Assert.True(errors.ContainsKey(nameof(AnimalFormModel.Gender)));
        Assert.True(errors.ContainsKey(nameof(AnimalFormModel.Size)));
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
    public async Task Validate_InvalidNewTraits_ReturnsError()
    {
        await using var context = TestData.CreateContext();
        var form = ValidForm();
        form.NewTraits = "Едно, Две, Три, Четири, Пет, Шест";

        var errors = await CreateService(context).ValidateAsync(form);

        Assert.True(errors.ContainsKey(nameof(AnimalFormModel.NewTraits)));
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
        form.AgeMode = AgeInputMode.ExactDate;
        form.BirthDate = TestData.Today.AddDays(1);

        var errors = await CreateService(context).ValidateAsync(form);

        Assert.True(errors.ContainsKey(nameof(AnimalFormModel.BirthDate)));
    }

    [Fact]
    public async Task Validate_EstimatedAgeWithoutValues_ReturnsError()
    {
        await using var context = TestData.CreateContext();
        var form = ValidForm();
        form.EstimatedYears = null;
        form.EstimatedMonths = null;

        var errors = await CreateService(context).ValidateAsync(form);

        Assert.True(errors.ContainsKey(nameof(AnimalFormModel.EstimatedYears)));
    }

    [Fact]
    public async Task Create_EstimatedAge_SavesApproximateBirthDate()
    {
        await using var context = TestData.CreateContext();

        int id = await CreateService(context).CreateAsync(ValidForm());

        var animal = await context.Animals.SingleAsync(a => a.Id == id);
        Assert.True(animal.IsBirthDateApproximate);
        Assert.Equal(TestData.Today.AddYears(-3).AddMonths(-2), animal.BirthDate);
    }

    [Fact]
    public async Task Create_ExactDate_SavesExactBirthDate()
    {
        await using var context = TestData.CreateContext();
        var form = ValidForm();
        form.AgeMode = AgeInputMode.ExactDate;
        form.BirthDate = new DateOnly(2024, 5, 10);

        int id = await CreateService(context).CreateAsync(form);

        var animal = await context.Animals.SingleAsync(a => a.Id == id);
        Assert.False(animal.IsBirthDateApproximate);
        Assert.Equal(new DateOnly(2024, 5, 10), animal.BirthDate);
    }

    [Fact]
    public async Task Create_UnknownAge_SavesNoBirthDate()
    {
        await using var context = TestData.CreateContext();
        var form = ValidForm();
        form.AgeMode = AgeInputMode.Unknown;

        int id = await CreateService(context).CreateAsync(form);

        Assert.Null((await context.Animals.SingleAsync(a => a.Id == id)).BirthDate);
    }

    [Fact]
    public async Task GetForEdit_EstimatedAge_ShowsYearsAndMonths()
    {
        await using var context = TestData.CreateContext();
        var service = CreateService(context);
        int id = await service.CreateAsync(ValidForm());

        var form = await service.GetForEditAsync(id);

        Assert.Equal(AgeInputMode.Estimated, form!.AgeMode);
        Assert.Equal(3, form.EstimatedYears);
        Assert.Equal(2, form.EstimatedMonths);
    }

    [Fact]
    public async Task Update_EstimatedAgeUnchanged_KeepsStoredBirthDate()
    {
        await using var context = TestData.CreateContext();
        var service = CreateService(context);
        int id = await service.CreateAsync(ValidForm());
        var stored = new DateOnly(2023, 8, 25); // 3 години и 3 месеца към 01.12.2026
        var animal = await context.Animals.SingleAsync(a => a.Id == id);
        animal.BirthDate = stored;
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var form = (await service.GetForEditAsync(id))!;
        await service.UpdateAsync(id, form);

        context.ChangeTracker.Clear();
        Assert.Equal(stored, (await context.Animals.SingleAsync(a => a.Id == id)).BirthDate);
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
