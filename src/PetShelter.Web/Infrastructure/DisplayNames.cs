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

    public static string ToDisplay(this StrayReportStatus status) => status switch
    {
        StrayReportStatus.New => "Нов",
        StrayReportStatus.InProgress => "В процес",
        StrayReportStatus.Resolved => "Приключен",
        StrayReportStatus.Rejected => "Отхвърлен",
        _ => status.ToString(),
    };

    /// <summary>Цветът на етикета със статуса на сигнал.</summary>
    public static string BadgeClass(this StrayReportStatus status) => status switch
    {
        StrayReportStatus.New => "text-bg-warning",
        StrayReportStatus.InProgress => "text-bg-info",
        StrayReportStatus.Resolved => "text-bg-success",
        _ => "text-bg-secondary",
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

    /// <summary>Кратко, за картите: „3 години“, „~3 години“, „5 месеца“, „Възраст: неизвестна“.</summary>
    public static string AgeText(int? years, int? months = null, bool approximate = false)
    {
        if (years is null)
        {
            return "Възраст: неизвестна";
        }

        string text = years == 0 ? MonthsText(months ?? 0) : YearsText(years.Value);
        return approximate ? $"~{text}" : text;
    }

    /// <summary>Подробно, за профила: „около 3 години и 2 месеца“ или „2 години и 1 месец“.</summary>
    public static string AgeLongText(int? years, int? months, bool approximate)
    {
        if (years is null)
        {
            return "неизвестна";
        }

        string text = (years.Value, months ?? 0) switch
        {
            (0, var m) => MonthsText(m),
            (var y, 0) => YearsText(y),
            (var y, var m) => $"{YearsText(y)} и {MonthsText(m)}",
        };

        return approximate ? $"около {text}" : text;
    }

    private static string YearsText(int years) => years == 1 ? "1 година" : $"{years} години";

    private static string MonthsText(int months) => months switch
    {
        0 => "под 1 месец",
        1 => "1 месец",
        _ => $"{months} месеца",
    };
}
