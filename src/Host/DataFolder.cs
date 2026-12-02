// SPDX-License-Identifier: LGPL-3.0-or-later
namespace Osme.Host;

/// <summary>
/// The data folder of an installation is of one server at a time: a second one starting on it
/// would clear, as left over, what the first is still receiving (change 0-3-3, decision 29).
/// </summary>
public static class DataFolder
{
    public const string LockName = "osme.lock";

    /// <summary>
    /// Takes the folder for this process until what it returns is disposed. Throws, without
    /// touching anything in it, when another server already has it.
    /// </summary>
    public static IDisposable Hold(string dataPath)
    {
        Directory.CreateDirectory(dataPath);
        try
        {
            return new FileStream(Path.Combine(dataPath, LockName), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException taken)
        {
            throw new InvalidOperationException(
                $"Another server is already running on the data folder '{dataPath}'. Stop it, or give this one its own folder.", taken);
        }
    }
}
