using System.ComponentModel.DataAnnotations;
using PetShelter.Data.Enums;
using static PetShelter.Data.Common.DataConstants.Animal;

namespace PetShelter.Services.Animals;

/// <summary>
/// Данните от формата за добавяне и редактиране на животно.
/// Съобщенията за грешки са на български и се показват до полетата.
/// </summary>
public class AnimalFormModel
{
    [Required(ErrorMessage = "Въведете име.")]
    [StringLength(NameMaxLength, MinimumLength = NameMinLength, ErrorMessage = "Името трябва да е между {2} и {1} знака.")]
    [Display(Name = "Име")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Изберете вид.")]
    [Display(Name = "Вид")]
    public int? SpeciesId { get; set; }

    [Display(Name = "Порода")]
    public int? BreedId { get; set; }

    /// <summary>Приютът. Попълва се от администратора; при служителите е приютът им.</summary>
    [Display(Name = "Приют")]
    public int? ShelterId { get; set; }

    [Display(Name = "Пол")]
    public Gender Gender { get; set; } = Gender.Unknown;

    [Display(Name = "Размер")]
    public AnimalSize Size { get; set; } = AnimalSize.Medium;

    [DataType(DataType.Date)]
    [Display(Name = "Дата на раждане")]
    public DateOnly? BirthDate { get; set; }

    [Display(Name = "Датата е приблизителна")]
    public bool IsBirthDateApproximate { get; set; } = true;

    [Required(ErrorMessage = "Изберете основен цвят.")]
    [Display(Name = "Основен цвят")]
    public AnimalColor? PrimaryColor { get; set; }

    [Display(Name = "Допълнителен цвят")]
    public AnimalColor? SecondaryColor { get; set; }

    [Required(ErrorMessage = "Въведете описание.")]
    [StringLength(DescriptionMaxLength, MinimumLength = DescriptionMinLength, ErrorMessage = "Описанието трябва да е между {2} и {1} знака.")]
    [Display(Name = "Описание")]
    public string Description { get; set; } = string.Empty;

    [StringLength(HabitsMaxLength, ErrorMessage = "Навиците може да са до {1} знака.")]
    [Display(Name = "Навици")]
    public string? Habits { get; set; }

    [StringLength(HealthInfoMaxLength, ErrorMessage = "Здравната информация може да е до {1} знака.")]
    [Display(Name = "Здравословно състояние")]
    public string? HealthInfo { get; set; }

    [Display(Name = "Ваксинирано")]
    public bool IsVaccinated { get; set; }

    [Display(Name = "Кастрирано")]
    public bool IsNeutered { get; set; }

    [Display(Name = "Статус")]
    public AnimalStatus Status { get; set; } = AnimalStatus.Available;

    [Display(Name = "Черти на характера")]
    public List<int> TraitIds { get; set; } = new();
}
