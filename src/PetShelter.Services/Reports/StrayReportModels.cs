using System.ComponentModel.DataAnnotations;
using PetShelter.Data.Enums;
using static PetShelter.Data.Common.DataConstants.StrayReport;

namespace PetShelter.Services.Reports;

/// <summary>Данните от формата „Подай сигнал“. Снимката идва отделно като файл.</summary>
public class StrayReportFormModel
{
    [Display(Name = "Вид")]
    public int? SpeciesId { get; set; }

    [Display(Name = "Какво видяхте?")]
    [StringLength(DescriptionMaxLength, ErrorMessage = "Описанието може да е до {1} знака.")]
    public string? Description { get; set; }

    [Display(Name = "Адрес или ориентир")]
    [StringLength(AddressMaxLength, ErrorMessage = "Адресът може да е до {1} знака.")]
    public string? Address { get; set; }

    [Display(Name = "Географска ширина")]
    [Required(ErrorMessage = "Посочете мястото — натиснете „Използвай моето местоположение“ или въведете координати.")]
    public double? Latitude { get; set; }

    [Display(Name = "Географска дължина")]
    [Required(ErrorMessage = "Посочете мястото — натиснете „Използвай моето местоположение“ или въведете координати.")]
    public double? Longitude { get; set; }

    [Display(Name = "Описание")]
    public List<int> TraitIds { get; set; } = new();

    [Display(Name = "Друго")]
    [StringLength(PetShelter.Data.Common.DataConstants.PersonalityTrait.NewTraitsMaxLength, ErrorMessage = "Полето може да е до {1} знака.")]
    public string? NewTraits { get; set; }
}

/// <summary>Резултат от подаването: към кой приют отиде сигналът и колко е далеч.</summary>
public record StrayReportCreated(int Id, string? ShelterName, double? DistanceKm);

/// <summary>Ред в списък със сигнали.</summary>
public record StrayReportListItem(
    int Id,
    string ImageUrl,
    string? Species,
    string? Address,
    StrayReportStatus Status,
    DateTime CreatedOn,
    string? ShelterName,
    string ReporterName);

/// <summary>Сигналите на приюта и броят им по статус.</summary>
public record ShelterReportsModel(
    int NewCount,
    int InProgressCount,
    int ClosedCount,
    IReadOnlyList<StrayReportListItem> Reports);

/// <summary>Всичко за един сигнал.</summary>
public record StrayReportDetails(
    int Id,
    string ImageUrl,
    string? Species,
    string? Description,
    string? Address,
    double Latitude,
    double Longitude,
    StrayReportStatus Status,
    DateTime CreatedOn,
    DateTime? ResolvedOn,
    int? ShelterId,
    string? ShelterName,
    string ReporterId,
    string ReporterName,
    IReadOnlyList<string> Traits);
