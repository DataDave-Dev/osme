// SPDX-License-Identifier: LGPL-3.0-or-later
namespace Osme.Host;

/// <summary>
/// The settings of an installation in a file of their own, away from the program: where the
/// installer of Windows leaves the port, the folders and the connection to the database, which
/// only who runs the server may read (change 0-5-1, decisions 10 and 16).
/// </summary>
public static class SettingsFile
{
    public const string Argument = "--settings-file";

    /// <summary>
    /// Takes the argument and its path out of the arguments of this start. Anything that begins
    /// like it and is not exactly it stops the start: a server that ignored it would run with
    /// the settings of another place.
    /// </summary>
    /// <exception cref="ArgumentException">It is written in another way, has no path or goes twice.</exception>
    public static (string? Path, string[] Others) TakeFrom(string[] arguments)
    {
        var asked = arguments.Where(a => a.StartsWith(Argument, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (asked.Length == 0) return (null, arguments);

        var at = Array.IndexOf(arguments, Argument);
        var path = at >= 0 && at + 1 < arguments.Length ? arguments[at + 1] : null;
        if (asked.Length > 1 || string.IsNullOrWhiteSpace(path) || path.StartsWith("--", StringComparison.Ordinal))
            throw new ArgumentException($"The settings file is given once, as {Argument} <path>.");
        return (path, [.. arguments[..at], .. arguments[(at + 2)..]]);
    }
}
