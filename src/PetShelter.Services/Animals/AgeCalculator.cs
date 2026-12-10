namespace PetShelter.Services.Animals;

/// <summary>
/// Пресмятания с възрастта. В базата се пази дата на раждане (а не възраст),
/// за да не „остарява“ записът — възрастта винаги се смята спрямо днешния ден.
/// </summary>
public static class AgeCalculator
{
    public static int? GetAgeInYears(DateOnly? birthDate, DateOnly today)
        => GetAgeParts(birthDate, today)?.Years;

    /// <summary>Възрастта в цели години и месеци, напр. (2, 5) = 2 години и 5 месеца.</summary>
    public static (int Years, int Months)? GetAgeParts(DateOnly? birthDate, DateOnly today)
    {
        if (birthDate is null || birthDate > today)
        {
            return null;
        }

        int totalMonths = ((today.Year - birthDate.Value.Year) * 12) + today.Month - birthDate.Value.Month;

        // Ако денят от месеца още не е настъпил, месецът не е пълен.
        if (today.Day < birthDate.Value.Day)
        {
            totalMonths--;
        }

        return (totalMonths / 12, totalMonths % 12);
    }

    /// <summary>
    /// Превръща предполагаема възраст („около 3 години и 2 месеца“, по оценка на ветеринар)
    /// в приблизителна дата на раждане.
    /// </summary>
    public static DateOnly BirthDateFromAge(int years, int months, DateOnly today)
        => today.AddYears(-years).AddMonths(-months);
}
