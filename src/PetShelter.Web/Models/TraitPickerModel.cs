using PetShelter.Services.Animals;

namespace PetShelter.Web.Models;

/// <summary>
/// Данни за общия избор на черти (_TraitPicker): отметки за главните черти, сгъваем списък
/// с добавените от потребителите и поле „Друго“ за нови. Използва се във всички форми с черти.
/// </summary>
public record TraitPickerModel(
    string Legend,
    string IdsFieldName,
    string NewTraitsFieldName,
    IReadOnlyList<TraitOption> Traits,
    IReadOnlyCollection<int> SelectedIds,
    string? NewTraits);
