using VPNPotz.Core;
namespace VPNPotz.Core.Tests;

public class CountriesTests
{
    [Theory, InlineData("US East", "us"), InlineData("US Central", "us"), InlineData("Canada West", "ca"), InlineData("United Kingdom", "gb"),
     InlineData("South Korea", "kr"), InlineData("South Africa", "za"), InlineData("Hong Kong", "hk"), InlineData("Austria", "at"),
     InlineData("Australia", "au"), InlineData("Turkey", "tr"), InlineData("Czech Republic", "cz"), InlineData("Romania", "ro")]
    public void Finds_the_country_of_a_region(string region, string code) => Assert.Equal(code, Countries.Code(region));

    [Theory, InlineData(""), InlineData("Atlantis"), InlineData("Usher"), InlineData("Antarctica")]
    public void Unknown_regions_have_no_flag(string region) => Assert.Null(Countries.Code(region));
}
