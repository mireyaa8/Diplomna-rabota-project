using PetShelter.Data.Enums;
using PetShelter.Services.Animals;

namespace PetShelter.Web.Infrastructure;

/// <summary>
/// Български надписи за изброимите типове. В базата се пазят числа,
/// а потребителят вижда тези текстове.
/// </summary>
public static class DisplayNames
{
    public static string ToDisplay(this Gender gender) => gender switch
    {
        Gender.Male => "Мъжки",
        Gender.Female => "Женски",
        _ => "Неизвестен",
    };

    public static string ToDisplay(this AnimalSize size) => size switch
    {
        AnimalSize.Small => "Малък",
        AnimalSize.Medium => "Среден",
        AnimalSize.Large => "Голям",
        AnimalSize.ExtraLarge => "Много голям",
        _ => size.ToString(),
    };

    public static string ToDisplay(this AnimalColor color) => color switch
    {
        AnimalColor.Black => "Черен",
        AnimalColor.White => "Бял",
        AnimalColor.Grey => "Сив",
        AnimalColor.Brown => "Кафяв",
        AnimalColor.Ginger => "Рижав",
        AnimalColor.Golden => "Златист",
        AnimalColor.Cream => "Кремав",
        AnimalColor.Brindle => "Тигров",
        AnimalColor.Tricolor => "Трицветен",
        AnimalColor.Spotted => "Пъстър",
        _ => "Неуточнен",
    };

    /// <summary>„Бял“ или „Бял с кафяво“ — основен и допълнителен цвят заедно.</summary>
    public static string ColorText(AnimalColor primary, AnimalColor? secondary)
        => secondary is null
            ? primary.ToDisplay()
            : $"{primary.ToDisplay()} с {SecondaryColorText(secondary.Value)}";

    /// <summary>Допълнителният цвят е в среден род: „с черно“, „с бяло“.</summary>
    private static string SecondaryColorText(AnimalColor color) => color switch
    {
        AnimalColor.Black => "черно",
        AnimalColor.White => "бяло",
        AnimalColor.Grey => "сиво",
        AnimalColor.Brown => "кафяво",
        AnimalColor.Ginger => "рижаво",
        AnimalColor.Golden => "златисто",
        AnimalColor.Cream => "кремаво",
        AnimalColor.Brindle => "тигрово",
        AnimalColor.Tricolor => "трицветно",
        AnimalColor.Spotted => "пъстро",
        _ => "неуточнен цвят",
    };

    /// <summary>Всички цветове без „Неуточнен“ — за падащите менюта.</summary>
    public static IEnumerable<AnimalColor> SelectableColors
        => Enum.GetValues<AnimalColor>().Where(c => c != AnimalColor.Unknown);

    public static string ToDisplay(this AnimalStatus status) => status switch
    {
        AnimalStatus.Available => "Търси дом",
        AnimalStatus.Reserved => "Резервиран",
        AnimalStatus.Adopted => "Осиновен",
        _ => status.ToString(),
    };

    public static string ToDisplay(this AgeGroup age) => age switch
    {
        AgeGroup.Young => "До 1 година",
        AgeGroup.Adult => "От 1 до 7 години",
        AgeGroup.Senior => "Над 7 години",
        _ => age.ToString(),
    };

    public static string ToDisplay(this AnimalSorting sorting) => sorting switch
    {
        AnimalSorting.Oldest => "Най-стари обяви",
        AnimalSorting.Name => "По име",
        _ => "Най-нови обяви",
    };

    /// <summary>„1 година“, „3 години“, „под 1 година“ или „неизвестна“.</summary>
    public static string AgeText(int? years) => years switch
    {
        null => "Възраст: неизвестна",
        0 => "Под 1 година",
        1 => "1 година",
        _ => $"{years} години",
    };
}
