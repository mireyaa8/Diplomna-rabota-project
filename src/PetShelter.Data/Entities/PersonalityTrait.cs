using System.ComponentModel.DataAnnotations;
using static PetShelter.Data.Common.DataConstants.PersonalityTrait;

namespace PetShelter.Data.Entities;

/// <summary>
/// Черта на характера, например „Разбира се с деца“ или „Енергичен“.
/// Освен началните, потребителите могат да добавят нови черти от формите.
/// </summary>
public class PersonalityTrait
{
    public int Id { get; set; }

    [Required]
    [MaxLength(NameMaxLength)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(DescriptionMaxLength)]
    public string? Description { get; set; }

    /// <summary>
    /// Главните черти се показват като отметки във формите и във филтъра на каталога.
    /// Чертите, добавени от потребителите, не са главни, докато администраторът не ги направи такива.
    /// </summary>
    public bool IsMain { get; set; }

    public ICollection<AnimalTrait> Animals { get; set; } = new List<AnimalTrait>();

    public ICollection<StrayReportTrait> StrayReports { get; set; } = new List<StrayReportTrait>();
}
