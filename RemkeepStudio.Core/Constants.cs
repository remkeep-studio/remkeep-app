using System.Reflection;

namespace RemkeepStudio.Core;

public static class Constants
{
    public const int AllDatabases = -2;

    /// <summary>The source repository; its GitHub releases are the update feed (Velopack).</summary>
    public const string RepositoryURL = "https://github.com/remkeep-studio/remkeep-app";

    /// <summary>Help > View Help: the user guide on the website.</summary>
    public const string HelpURL = "https://remkeep-studio.github.io/docs/";

    public const char CsvSeparator = ',';

    /// <summary>
    /// Most collection members loaded into a key document at once. A set or hash can hold far more
    /// than a grid can usefully show, and pulling all of it freezes the app.
    /// </summary>
    public const int LoadValuesLimit = 50000;

    /// <summary>Where connections and settings are kept: %AppData%\Remkeep Studio (Linux: ~/.config/Remkeep Studio).</summary>
    public static readonly string CacheLocation =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Remkeep Studio");

    public static readonly string ClientName = $"{Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyTitleAttribute>()?.Title}({Environment.MachineName})";
}