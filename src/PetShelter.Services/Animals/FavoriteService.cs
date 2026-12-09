using Microsoft.EntityFrameworkCore;
using PetShelter.Data;
using PetShelter.Data.Entities;

namespace PetShelter.Services.Animals;

public interface IFavoriteService
{
    /// <summary>
    /// Добавя животното в любимите, ако го няма, или го маха, ако го има.
    /// Връща true, ако след операцията животното е в любимите; null, ако няма такова животно.
    /// </summary>
    Task<bool?> ToggleAsync(string userId, int animalId, CancellationToken cancellationToken = default);

    Task<bool> IsFavoriteAsync(string userId, int animalId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AnimalCardModel>> GetFavoritesAsync(string userId, CancellationToken cancellationToken = default);
}

/// <summary>Любимите животни на потребителя.</summary>
public class FavoriteService : IFavoriteService
{
    private readonly ApplicationDbContext dbContext;
    private readonly TimeProvider timeProvider;

    public FavoriteService(ApplicationDbContext dbContext, TimeProvider timeProvider)
    {
        this.dbContext = dbContext;
        this.timeProvider = timeProvider;
    }

    public async Task<bool?> ToggleAsync(string userId, int animalId, CancellationToken cancellationToken = default)
    {
        if (!await dbContext.Animals.AnyAsync(a => a.Id == animalId, cancellationToken))
        {
            return null;
        }

        var favorite = await dbContext.FavoriteAnimals
            .FirstOrDefaultAsync(f => f.UserId == userId && f.AnimalId == animalId, cancellationToken);

        if (favorite is not null)
        {
            dbContext.FavoriteAnimals.Remove(favorite);
            await dbContext.SaveChangesAsync(cancellationToken);
            return false;
        }

        dbContext.FavoriteAnimals.Add(new FavoriteAnimal
        {
            UserId = userId,
            AnimalId = animalId,
            AddedOn = timeProvider.GetUtcNow().UtcDateTime,
        });

        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public Task<bool> IsFavoriteAsync(string userId, int animalId, CancellationToken cancellationToken = default)
        => dbContext.FavoriteAnimals.AnyAsync(f => f.UserId == userId && f.AnimalId == animalId, cancellationToken);

    public async Task<IReadOnlyList<AnimalCardModel>> GetFavoritesAsync(string userId, CancellationToken cancellationToken = default)
    {
        // Най-скоро добавените първи. Изтритите животни не се показват.
        var animals = dbContext.FavoriteAnimals
            .AsNoTracking()
            .Where(f => f.UserId == userId && !f.Animal.IsDeleted)
            .OrderByDescending(f => f.AddedOn)
            .Select(f => f.Animal);

        DateOnly today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
        return await AnimalService.ToCardsAsync(animals, today, cancellationToken);
    }
}
