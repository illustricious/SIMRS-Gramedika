using Avalonia.Styling;
using SimrsGramedika.Config;

namespace SimrsGramedika.UI;

public static class Appearance
{
    public static ThemeVariant Green { get; } = new("Hijau", ThemeVariant.Light);

    public static ThemeVariant Pink { get; } = new("Pink", ThemeVariant.Light);

    private static string FilePath =>
        Path.Combine(Path.GetDirectoryName(Path.GetFullPath(DatabaseSettingsStore.FilePath))!, "appearance.theme");

    internal static ThemeVariant Variant(string? name) => name switch
    {
        "Gramedika" or "Biru" => ThemeVariant.Light,
        "Hijau" => Green,
        "Pink" => Pink,
        "Gelap" => ThemeVariant.Dark,
        _ => ThemeVariant.Light
    };

    internal static string Name(ThemeVariant? variant) =>
        variant == Green ? "Hijau" : variant == Pink ? "Pink" : variant == ThemeVariant.Dark ? "Gelap" : "Gramedika";

    internal static ThemeVariant Load()
    {
        try
        {
            return Variant(File.ReadAllText(FilePath).Trim());
        }
        catch (IOException) { return ThemeVariant.Light; }
        catch (UnauthorizedAccessException) { return ThemeVariant.Light; }
    }

    internal static void Save(string name)
    {
        try
        {
            var path = FilePath;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, name);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
