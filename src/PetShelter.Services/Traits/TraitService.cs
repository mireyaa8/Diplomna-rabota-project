using Microsoft.EntityFrameworkCore;
using PetShelter.Data;
using PetShelter.Data.Entities;

namespace PetShelter.Services.Traits;

/// <summary>Ред в списъка с черти в админ панела.</summary>
public record TraitListItem(int Id, string Name, bool IsMain, int AnimalsCount);

public interface ITraitService
{
    /// <summary>
    /// Връща Id-тата на чертите с тези имена. Ако черта вече съществува (без значение главни/малки букви),
    /// се използва тя; иначе се създава нова, която не е главна.
    /// </summary>
    Task<IReadOnlyList<int>> GetOrCreateAsync(IEnumerable<string> names, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TraitListItem>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<bool> SetMainAsync(int id, bool isMain, CancellationToken cancellationToken = default);

    /// <summary>Изтрива черта, само ако не е закачена към животно или сигнал. Връща грешка или null при успех.</summary>
    Task<string?> DeleteAsync(int id, CancellationToken cancellationToken = default);
}

public class TraitService : ITraitService
{
    private readonly ApplicationDbContext dbContext;

    public TraitService(ApplicationDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public async Task<IReadOnlyList<int>> GetOrCreateAsync(IEnumerable<string> names, CancellationToken cancellationToken = default)
    {
        var wanted = names.Select(TraitNames.Normalize).Where(n => n.Length > 0).ToList();
        if (wanted.Count == 0)
        {
            return [];
        }

        // Чертите са малко (десетки), затова сравняваме в паметта — така сравнението
        // без значение главни/малки букви е еднакво и в SQL Server, и в тестовата база.
        var existing = await dbContext.PersonalityTraits.ToListAsync(cancellationToken);

        foreach (string name in wanted)
        {
            var trait = existing.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.CurrentCultureIgnoreCase));
            if (trait is null)
            {
                trait = new PersonalityTrait { Name = name, IsMain = false };
                dbContext.PersonalityTraits.Add(trait);
                existing.Add(trait);
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        // След записа новите черти вече имат Id.
        return wanted
            .Select(name => existing.First(t => string.Equals(t.Name, name, StringComparison.CurrentCultureIgnoreCase)).Id)
            .Distinct()
            .ToList();
    }

    public async Task<IReadOnlyList<TraitListItem>> GetAllAsync(CancellationToken cancellationToken = default)
        => await dbContext.PersonalityTraits
            .AsNoTracking()
            .OrderByDescending(t => t.IsMain)
            .ThenBy(t => t.Name)
            .Select(t => new TraitListItem(t.Id, t.Name, t.IsMain, t.Animals.Count))
            .ToListAsync(cancellationToken);

    public async Task<bool> SetMainAsync(int id, bool isMain, CancellationToken cancellationToken = default)
    {
        var trait = await dbContext.PersonalityTraits.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
        if (trait is null)
        {
            return false;
        }

        trait.IsMain = isMain;
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<string?> DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var trait = await dbContext.PersonalityTraits.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
        if (trait is null)
        {
            return "Чертата не е намерена.";
        }

        // IgnoreQueryFilters: броим и връзките към меко изтрити животни, за да не се счупи историята.
        if (await dbContext.AnimalTraits.IgnoreQueryFilters().AnyAsync(at => at.PersonalityTraitId == id, cancellationToken))
        {
            return $"Чертата „{trait.Name}“ е избрана при животни и не може да се изтрие.";
        }

        if (await dbContext.StrayReportTraits.AnyAsync(rt => rt.PersonalityTraitId == id, cancellationToken))
        {
            return $"Чертата „{trait.Name}“ е отметната в сигнали и не може да се изтрие.";
        }

        dbContext.PersonalityTraits.Remove(trait);
        await dbContext.SaveChangesAsync(cancellationToken);
        return null;
    }
}
