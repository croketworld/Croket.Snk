using System.Globalization;

namespace Croket.Snk;

/// <summary>Chooses the texts in Spanish or in English, as the language of the system.</summary>
public static class Local
{
    /// <summary>Gets whether the texts are in Spanish. Any other language uses English.</summary>
    public static bool IsSpanish => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "es";

    /// <summary>Gets the text in the current language.</summary>
    public static string T(string spanish, string english) => IsSpanish ? spanish : english;

    /// <summary>Uses the language that the user asked for.</summary>
    public static bool TryUse(string? language)
    {
        var name = language?.Split('-', '_')[0].ToUpperInvariant() switch
        {
            "ES" => "es-ES",
            "EN" => "en-GB",
            _ => null
        };
        if (name is null)
            return false;
        CultureInfo.CurrentUICulture = CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo(name);
        return true;
    }
}
