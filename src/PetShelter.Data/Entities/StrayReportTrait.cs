namespace PetShelter.Data.Entities;

/// <summary>
/// Свързваща таблица „много към много“ между сигнали и черти (описанията, отметнати от подателя).
/// Използват се същите черти като при животните, за да може сигналът да се сравни с тях.
/// </summary>
public class StrayReportTrait
{
    public int StrayReportId { get; set; }
    public StrayReport StrayReport { get; set; } = null!;

    public int PersonalityTraitId { get; set; }
    public PersonalityTrait PersonalityTrait { get; set; } = null!;
}
