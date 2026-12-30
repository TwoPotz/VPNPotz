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

public class StateTests
{
    [Theory, InlineData("US Central - Dallas - Ranch", "Texas", "Dallas, Texas"), InlineData("US West - Los Angeles - Pac", "California", "Los Angeles, California"),
     InlineData("US East - Boston - MIT", "Massachusetts", "Boston, Massachusetts"), InlineData("US East - New York - Empire", "New York", "New York"),
     InlineData("US West - Atlantis - X", "", "Atlantis"), InlineData("Canada East - Portland - X", "", "Portland")]
    public void Us_cities_have_a_state(string line, string state, string title)
    {
        var l = LocationParser.Parse(line)[0];
        Assert.Equal((state, title), (l.State, l.Title));
    }
}
