using PetShelter.Data;
using PetShelter.Services.Animals;
using PetShelter.Tests.Infrastructure;

namespace PetShelter.Tests.Animals;

public class AnimalImageTests
{
    private static async Task<(ApplicationDbContext Context, AnimalManagementService Service, int AnimalId)> SetupAsync()
    {
        var context = TestData.CreateContext();
        var animal = TestData.Animal("Рекс");
        context.Animals.Add(animal);
        await context.SaveChangesAsync();

        return (context, new AnimalManagementService(context, new FixedTimeProvider(TestData.Now)), animal.Id);
    }

    [Fact]
    public async Task AddImage_FirstImageBecomesMain()
    {
        var (context, service, id) = await SetupAsync();
        await using var _ = context;

        await service.AddImageAsync(id, "/uploads/animals/1.jpg");
        await service.AddImageAsync(id, "/uploads/animals/2.jpg");

        var images = await service.GetImagesAsync(id);
        Assert.Equal(2, images.Count);
        Assert.Equal("/uploads/animals/1.jpg", Assert.Single(images, i => i.IsMain).Url);
    }

    [Fact]
    public async Task SetMainImage_LeavesExactlyOneMain()
    {
        var (context, service, id) = await SetupAsync();
        await using var _ = context;
        await service.AddImageAsync(id, "/uploads/animals/1.jpg");
        await service.AddImageAsync(id, "/uploads/animals/2.jpg");
        int secondId = (await service.GetImagesAsync(id)).Single(i => !i.IsMain).Id;

        Assert.True(await service.SetMainImageAsync(id, secondId));

        var images = await service.GetImagesAsync(id);
        Assert.Equal(secondId, Assert.Single(images, i => i.IsMain).Id);
    }

    [Fact]
    public async Task SetMainImage_ImageOfAnotherAnimal_ReturnsFalse()
    {
        var (context, service, id) = await SetupAsync();
        await using var _ = context;
        await service.AddImageAsync(id, "/uploads/animals/1.jpg");
        int imageId = (await service.GetImagesAsync(id)).Single().Id;

        Assert.False(await service.SetMainImageAsync(id + 1, imageId));
    }

    [Fact]
    public async Task DeleteImage_Main_PromotesNextImage()
    {
        var (context, service, id) = await SetupAsync();
        await using var _ = context;
        await service.AddImageAsync(id, "/uploads/animals/1.jpg");
        await service.AddImageAsync(id, "/uploads/animals/2.jpg");
        int mainId = (await service.GetImagesAsync(id)).Single(i => i.IsMain).Id;

        string? deletedUrl = await service.DeleteImageAsync(id, mainId);

        Assert.Equal("/uploads/animals/1.jpg", deletedUrl);
        var remaining = Assert.Single(await service.GetImagesAsync(id));
        Assert.True(remaining.IsMain);
    }

    [Fact]
    public async Task DeleteImage_Missing_ReturnsNull()
    {
        var (context, service, id) = await SetupAsync();
        await using var _ = context;

        Assert.Null(await service.DeleteImageAsync(id, 999));
    }
}
