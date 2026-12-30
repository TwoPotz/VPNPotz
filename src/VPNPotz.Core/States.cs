using System;
using System.Collections.Generic;
using System.Linq;

namespace VPNPotz.Core;

/// <summary>State of the US cities where VPN providers have servers.</summary>
static class States
{
    static readonly Dictionary<string, string> ByCity = new[]
    {
        "Alabama:Birmingham|Montgomery|Huntsville", "Alaska:Anchorage|Juneau", "Arizona:Phoenix|Tucson|Mesa|Scottsdale",
        "Arkansas:Little Rock|Bentonville", "California:Los Angeles|San Francisco|San Jose|Santa Clara|San Diego|Sacramento|Fremont|Oakland|Palo Alto|Fresno|Silicon Valley",
        "Colorado:Denver|Colorado Springs|Aurora", "Connecticut:Hartford|Bridgeport|New Haven|Stamford", "Delaware:Wilmington|Dover",
        "D.C.:Washington|Washington DC|Washington D.C.", "Florida:Miami|Orlando|Tampa|Jacksonville|Tallahassee|Fort Lauderdale", "Georgia:Atlanta|Savannah",
        "Hawaii:Honolulu", "Idaho:Boise", "Illinois:Chicago", "Indiana:Indianapolis|South Bend", "Iowa:Des Moines|Council Bluffs", "Kansas:Wichita|Topeka",
        "Kentucky:Louisville|Lexington", "Louisiana:New Orleans|Baton Rouge", "Maine:Bangor|Augusta", "Maryland:Baltimore|Annapolis",
        "Massachusetts:Boston|Cambridge|Worcester", "Michigan:Detroit|Lansing|Grand Rapids", "Minnesota:Minneapolis|Saint Paul|St. Paul", "Mississippi:Jackson|Biloxi",
        "Missouri:Kansas City|St. Louis|Saint Louis|St Louis", "Montana:Billings|Helena|Missoula", "Nebraska:Omaha|Lincoln|Bellevue", "Nevada:Las Vegas|Reno",
        "New Hampshire:Manchester|Concord|Nashua", "New Jersey:Newark|Secaucus|Trenton|Edison|Piscataway", "New Mexico:Albuquerque|Santa Fe",
        "New York:New York|New York City|Buffalo|Albany|Rochester|Brooklyn", "North Carolina:Charlotte|Raleigh|Durham", "North Dakota:Fargo|Bismarck",
        "Ohio:Cleveland|Columbus|Cincinnati", "Oklahoma:Oklahoma City|Tulsa", "Oregon:Portland|Bend|Salem|Hillsboro", "Pennsylvania:Philadelphia|Pittsburgh",
        "Rhode Island:Providence", "South Carolina:Charleston|Columbia", "South Dakota:Sioux Falls|Rapid City", "Tennessee:Nashville|Memphis|Knoxville",
        "Texas:Dallas|Houston|Austin|San Antonio|McAllen|El Paso|Fort Worth", "Utah:Salt Lake City", "Vermont:Burlington", "Virginia:Ashburn|Richmond|Virginia Beach|Reston",
        "Washington:Seattle|Spokane|Tacoma", "West Virginia:Charleston WV|Huntington", "Wisconsin:Milwaukee|Madison", "Wyoming:Cheyenne",
    }
    .SelectMany(row => row.Split(':')[1].Split('|').Select(city => (city, state: row.Split(':')[0])))
    .ToDictionary(p => p.city, p => p.state, StringComparer.OrdinalIgnoreCase);

    public static string Of(string city) => ByCity.TryGetValue(city, out var state) ? state : "";
}
