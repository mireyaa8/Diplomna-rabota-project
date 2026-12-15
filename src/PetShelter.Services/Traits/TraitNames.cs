using System.Text.RegularExpressions;
using static PetShelter.Data.Common.DataConstants.PersonalityTrait;

namespace PetShelter.Services.Traits;

/// <summary>
/// Обработка на новите черти, които потребителят пише в полето „Друго“.
/// Пример: „  обича   водата, ОБИЧА водата ; пази къщата“ → „Обича водата“, „Пази къщата“.
/// </summary>
public static partial class TraitNames
{
    public const int MinLength = 2;

    /// <summary>Най-много нови черти наведнъж — пази от спам с много черти.</summary>
    public const int MaxNewPerSubmit = 5;

    /// <summary>Разделители между чертите: запетая, точка и запетая или нов ред.</summary>
    private static readonly char[] Separators = [',', ';', '\n', '\r'];

    /// <summary>Махаме излишните интервали и правим първата буква главна.</summary>
    public static string Normalize(string raw)
    {
        string text = MultipleSpaces().Replace(raw.Trim(), " ");
        return text.Length == 0 ? text : char.ToUpper(text[0]) + text[1..];
    }

    /// <summary>Разделя въведения текст на отделни черти без повторения (без значение главни/малки букви).</summary>
    public static IReadOnlyList<string> Parse(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return [];
        }

        return input
            .Split(Separators, StringSplitOptions.RemoveEmptyEntries)
            .Select(Normalize)
            .Where(name => name.Length > 0)
            .DistinctBy(name => name.ToUpperInvariant())
            .ToList();
    }

    /// <summary>Грешка за потребителя или null, ако въведеното е наред.</summary>
    public static string? Validate(IReadOnlyList<string> names)
    {
        if (names.Count > MaxNewPerSubmit)
        {
            return $"Може да добавите най-много {MaxNewPerSubmit} нови черти наведнъж.";
        }

        if (names.Any(n => n.Length < MinLength || n.Length > NameMaxLength))
        {
            return $"Всяка черта трябва да е между {MinLength} и {NameMaxLength} знака.";
        }

        if (names.Any(n => !n.Any(char.IsLetter)))
        {
            return "Чертата трябва да съдържа поне една буква.";
        }

        return null;
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex MultipleSpaces();
}
