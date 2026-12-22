using System.ComponentModel.DataAnnotations;
using PetShelter.Data.Enums;
using static PetShelter.Data.Common.DataConstants.Animal;

namespace PetShelter.Services.Animals;

/// <summary>Как служителят въвежда възрастта.</summary>
public enum AgeInputMode
{
    /// <summary>Предполагаема възраст по преглед от ветеринар (най-честият случай в приют).</summary>
    Estimated = 0,

    /// <summary>Точна дата на раждане (напр. родено в приюта).</summary>
    ExactDate = 1,

    /// <summary>Възрастта не е известна.</summary>
    Unknown = 2,
}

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

    /// <summary>Задължително поле. Null означава, че още не е избран пол.</summary>
    [Required(ErrorMessage = "Изберете пол.")]
    [Display(Name = "Пол")]
    public Gender? Gender { get; set; }

    /// <summary>Задължително поле. Null означава, че още не е избран размер.</summary>
    [Required(ErrorMessage = "Изберете размер.")]
    [Display(Name = "Размер")]
    public AnimalSize? Size { get; set; }

    /// <summary>Как е известна възрастта: по оценка на ветеринар, точна дата или изобщо не.</summary>
    [Display(Name = "Възраст")]
    public AgeInputMode AgeMode { get; set; } = AgeInputMode.Estimated;

    [Range(0, 30, ErrorMessage = "Годините трябва да са между {1} и {2}.")]
    [Display(Name = "Години")]
    public int? EstimatedYears { get; set; }

    [Range(0, 11, ErrorMessage = "Месеците трябва да са между {1} и {2}.")]
    [Display(Name = "Месеци")]
    public int? EstimatedMonths { get; set; }

    /// <summary>Използва се само когато датата на раждане е точно известна.</summary>
    [DataType(DataType.Date)]
    [Display(Name = "Дата на раждане")]
    public DateOnly? BirthDate { get; set; }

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

    /// <summary>Нови черти, разделени със запетая. Създават се при запис, ако още ги няма.</summary>
    [Display(Name = "Друго")]
    [StringLength(PetShelter.Data.Common.DataConstants.PersonalityTrait.NewTraitsMaxLength, ErrorMessage = "Полето може да е до {1} знака.")]
    public string? NewTraits { get; set; }
}
