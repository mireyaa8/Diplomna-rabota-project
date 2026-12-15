using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using PetShelter.Services.Animals;
using PetShelter.Services.Reports;

namespace PetShelter.Web.Models.Reports;

/// <summary>Формата „Подай сигнал“ заедно със списъците за падащото меню и отметките.</summary>
public class StrayReportFormViewModel
{
    public StrayReportFormModel Form { get; set; } = new();

    /// <summary>Снимката на животното. Задължителна.</summary>
    public IFormFile? Photo { get; set; }

    /// <summary>Попълва се от сървъра, не от формата.</summary>
    [BindNever]
    [ValidateNever]
    public AnimalFilterOptions Options { get; set; } = null!;
}
