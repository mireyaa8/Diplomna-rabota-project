using PetShelter.Services.Animals;

namespace PetShelter.Tests.Animals;

public class AgeCalculatorTests
{
    private static readonly DateOnly Today = new(2026, 12, 1);

    [Fact]
    public void GetAgeInYears_BirthdayAlreadyPassed_ReturnsFullYears()
        => Assert.Equal(3, AgeCalculator.GetAgeInYears(new DateOnly(2023, 6, 15), Today));

    [Fact]
    public void GetAgeInYears_BirthdayNotYetThisYear_SubtractsOne()
        => Assert.Equal(2, AgeCalculator.GetAgeInYears(new DateOnly(2023, 12, 20), Today));

    [Fact]
    public void GetAgeInYears_YoungerThanOneYear_ReturnsZero()
        => Assert.Equal(0, AgeCalculator.GetAgeInYears(new DateOnly(2026, 8, 1), Today));

    [Fact]
    public void GetAgeInYears_NoBirthDate_ReturnsNull()
        => Assert.Null(AgeCalculator.GetAgeInYears(null, Today));

    [Fact]
    public void GetAgeInYears_BirthDateInFuture_ReturnsNull()
        => Assert.Null(AgeCalculator.GetAgeInYears(new DateOnly(2027, 1, 1), Today));

    [Theory]
    [InlineData(2023, 9, 1, 3, 3)]   // точно 3 години и 3 месеца
    [InlineData(2023, 9, 2, 3, 2)]   // един ден по-малко → месецът още не е пълен
    [InlineData(2026, 7, 15, 0, 4)]  // кутре на 4 месеца
    [InlineData(2026, 12, 1, 0, 0)]  // родено днес
    public void GetAgeParts_ReturnsYearsAndMonths(int year, int month, int day, int expectedYears, int expectedMonths)
        => Assert.Equal((expectedYears, expectedMonths), AgeCalculator.GetAgeParts(new DateOnly(year, month, day), Today));

    [Fact]
    public void BirthDateFromAge_IsTheReverseOfGetAgeParts()
    {
        var birthDate = AgeCalculator.BirthDateFromAge(3, 2, Today);

        Assert.Equal(new DateOnly(2023, 10, 1), birthDate);
        Assert.Equal((3, 2), AgeCalculator.GetAgeParts(birthDate, Today));
    }
}
