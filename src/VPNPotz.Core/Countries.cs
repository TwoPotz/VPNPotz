using System;
using System.Collections.Generic;
using System.Linq;

namespace VPNPotz.Core;

/// <summary>Finds the country in a Windscribe region such as "US East" or "Canada West".</summary>
public static class Countries
{
    // In the order of the cells in flags.png.
    static readonly string[] Table =
    [
        "ae:United Arab Emirates|UAE",
        "al:Albania",
        "am:Armenia",
        "ar:Argentina",
        "at:Austria",
        "au:Australia",
        "az:Azerbaijan",
        "ba:Bosnia",
        "bd:Bangladesh",
        "be:Belgium",
        "bg:Bulgaria",
        "bo:Bolivia",
        "br:Brazil",
        "by:Belarus",
        "ca:Canada",
        "ch:Switzerland",
        "cl:Chile",
        "cn:China",
        "co:Colombia",
        "cr:Costa Rica",
        "cy:Cyprus",
        "cz:Czech Republic|Czechia",
        "de:Germany",
        "dk:Denmark",
        "do:Dominican Republic",
        "dz:Algeria",
        "ec:Ecuador",
        "ee:Estonia",
        "eg:Egypt",
        "es:Spain",
        "fi:Finland",
        "fr:France",
        "gb:United Kingdom|UK|Great Britain",
        "ge:Georgia",
        "gh:Ghana",
        "gr:Greece",
        "gt:Guatemala",
        "hk:Hong Kong",
        "hr:Croatia",
        "hu:Hungary",
        "id:Indonesia",
        "ie:Ireland",
        "il:Israel",
        "in:India",
        "is:Iceland",
        "it:Italy",
        "jp:Japan",
        "ke:Kenya",
        "kh:Cambodia",
        "kr:South Korea|Korea",
        "kz:Kazakhstan",
        "lk:Sri Lanka",
        "lt:Lithuania",
        "lu:Luxembourg",
        "lv:Latvia",
        "ma:Morocco",
        "md:Moldova",
        "me:Montenegro",
        "mk:North Macedonia|Macedonia",
        "mm:Myanmar",
        "mn:Mongolia",
        "mt:Malta",
        "mx:Mexico",
        "my:Malaysia",
        "ng:Nigeria",
        "nl:Netherlands|Holland",
        "no:Norway",
        "np:Nepal",
        "nz:New Zealand",
        "pa:Panama",
        "pe:Peru",
        "ph:Philippines",
        "pk:Pakistan",
        "pl:Poland",
        "pt:Portugal",
        "py:Paraguay",
        "qa:Qatar",
        "ro:Romania",
        "rs:Serbia",
        "ru:Russia",
        "sa:Saudi Arabia",
        "se:Sweden",
        "sg:Singapore",
        "si:Slovenia",
        "sk:Slovakia",
        "th:Thailand",
        "tn:Tunisia",
        "tr:Turkey|Türkiye",
        "tw:Taiwan",
        "ua:Ukraine",
        "us:United States|US|USA",
        "uy:Uruguay",
        "uz:Uzbekistan",
        "ve:Venezuela",
        "vn:Vietnam",
        "za:South Africa",
    ];

    static readonly List<(string Name, int Index)> Names = Table
        .SelectMany((row, i) => row.Substring(3).Split('|').Select(name => (name, i)))
        .OrderByDescending(n => n.name.Length).ToList();

    public static int Count => Table.Length;

    /// <summary>Cell of the flag in flags.png, or -1 if the country is not known.</summary>
    public static int FlagIndex(string region)
    {
        foreach (var (name, index) in Names)
            if (region.StartsWith(name, StringComparison.OrdinalIgnoreCase) &&
                (region.Length == name.Length || !char.IsLetter(region[name.Length])))
                return index;
        return -1;
    }

    /// <summary>Country name for a two-letter code, or the code itself.</summary>
    public static string Name(string code) =>
        Table.FirstOrDefault(r => r.StartsWith(code + ":", StringComparison.OrdinalIgnoreCase))?.Substring(3).Split('|')[0] ?? code;

    public static string? Code(string region) => FlagIndex(region) is >= 0 and var i ? Table[i].Substring(0, 2) : null;
}
