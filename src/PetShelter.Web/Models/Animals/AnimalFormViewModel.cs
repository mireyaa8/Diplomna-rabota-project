using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using PetShelter.Services.Animals;

namespace PetShelter.Web.Models.Animals;

/// <summary>Формата за животно + стойностите за падащите менюта.</summary>
public class AnimalFormViewModel
{
    public AnimalFormModel Form { get; set; } = new();

    /// <summary>Null при добавяне, номерът на животното при редакция.</summary>
    [BindNever]
    public int? AnimalId { get; set; }

    /// <summary>Само администраторът избира приюта; служителят работи в своя.</summary>
    [BindNever]
    public bool CanChooseShelter { get; set; }

    /// <summary>Снимките на животното (само при редакция).</summary>
    [BindNever]
    [ValidateNever]
    public IReadOnlyList<AnimalImageModel> Images { get; set; } = [];

    /// <summary>Попълва се от сървъра, не от формата.</summary>
    [BindNever]
    [ValidateNever]
    public AnimalFilterOptions Options { get; set; } = null!;
}
