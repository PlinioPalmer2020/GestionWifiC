using System.Text.RegularExpressions;

namespace GestionWifiC.Helpers;

public static partial class MacAddressHelper
{
    [GeneratedRegex("[^0-9A-Fa-f]")]
    private static partial Regex NonHexRegex();

    [GeneratedRegex("^([0-9A-F]{2}:){5}[0-9A-F]{2}$")]
    private static partial Regex ValidMacRegex();

    /// <summary>
    /// Normalizes a raw MAC address (with '-', ':', spaces, or missing separators)
    /// into standard uppercase colon format AA:BB:CC:DD:EE:FF.
    /// Returns null if it does not contain exactly 12 hex characters.
    /// </summary>
    public static string? Normalize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return null;

        var hex = NonHexRegex().Replace(input, string.Empty).ToUpperInvariant();
        if (hex.Length != 12)
            return null;

        return string.Join(":", Enumerable.Range(0, 6).Select(i => hex.Substring(i * 2, 2)));
    }

    public static bool IsValid(string? mac) =>
        !string.IsNullOrWhiteSpace(mac) && ValidMacRegex().IsMatch(mac.ToUpperInvariant());
}
