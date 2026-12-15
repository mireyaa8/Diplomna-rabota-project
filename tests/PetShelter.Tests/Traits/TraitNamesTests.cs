using PetShelter.Services.Traits;

namespace PetShelter.Tests.Traits;

public class TraitNamesTests
{
    [Fact]
    public void Parse_SplitsTrimsCapitalizesAndRemovesDuplicates()
    {
        var names = TraitNames.Parse("  обича   водата, ОБИЧА водата ; пази къщата\nОбича водата");

        Assert.Equal(["Обича водата", "Пази къщата"], names);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" , ; ")]
    public void Parse_EmptyInput_ReturnsNothing(string? input)
    {
        Assert.Empty(TraitNames.Parse(input));
    }

    [Fact]
    public void Validate_TooManyNewTraits_ReturnsError()
    {
        var names = TraitNames.Parse("Едно, Две, Три, Четири, Пет, Шест");

        Assert.NotNull(TraitNames.Validate(names));
    }

    [Theory]
    [InlineData("А")]
    [InlineData("123")]
    public void Validate_TooShortOrWithoutLetters_ReturnsError(string input)
    {
        Assert.NotNull(TraitNames.Validate(TraitNames.Parse(input)));
    }

    [Fact]
    public void Validate_TooLong_ReturnsError()
    {
        Assert.NotNull(TraitNames.Validate([new string('а', 51)]));
    }

    [Fact]
    public void Validate_NormalInput_ReturnsNull()
    {
        Assert.Null(TraitNames.Validate(TraitNames.Parse("Обича водата, Пази къщата")));
    }
}
