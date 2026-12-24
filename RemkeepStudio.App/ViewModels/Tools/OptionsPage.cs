namespace RemkeepStudio.App.ViewModels.Tools;

/// <summary>
/// A page in the Options tree: "Environment ⏵ General" and so on. <paramref name="Keywords"/> are the page's
/// setting names, so the search box finds a page by what is on it too.
/// </summary>
public sealed record OptionsPage(string Group, string Name, string Key, string Keywords = "")
{
    public bool Matches(string text) =>
        Name.Contains(text, StringComparison.OrdinalIgnoreCase) || Keywords.Contains(text, StringComparison.OrdinalIgnoreCase);

    // ⏵ comes from Windows' Segoe UI Symbol; the bundled Inter (the UI font elsewhere) has no ⏵, but has ›.
    private static readonly string Separator = OperatingSystem.IsWindows() ? "⏵" : "›";

    public string Path => $"{Group} {Separator} {Name}";
}
