using System.Runtime.Serialization.Json;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace VPNPotz.Core;

/// <summary>Reads top-level strings with what Windows already ships, so the app stays a single small file.</summary>
static class Json
{
    /// <exception cref="XmlException">The text is not valid JSON.</exception>
    public static XElement Parse(string text)
    {
        using var reader = JsonReaderWriterFactory.CreateJsonReader(Encoding.UTF8.GetBytes(text), XmlDictionaryReaderQuotas.Max);
        return XElement.Load(reader);
    }

    public static string? Text(this XElement root, string name) =>
        root.Element(name) is { } e && (string?)e.Attribute("type") == "string" ? e.Value : null;
}
