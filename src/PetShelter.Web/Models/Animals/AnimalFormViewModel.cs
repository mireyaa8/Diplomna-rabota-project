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

    /// <summary>
    /// Номерът на сигнала, от който приютът приема животното („Приеми в приюта“).
    /// Идва от скрито поле във формата, затова контролерът проверява сигнала отново при запис.
    /// </summary>
    public int? FromReportId { get; set; }

    /// <summary>Снимката от сигнала — показва се във формата и става първата снимка на животното.</summary>
    [BindNever]
    [ValidateNever]
    public string? ReportImageUrl { get; set; }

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
