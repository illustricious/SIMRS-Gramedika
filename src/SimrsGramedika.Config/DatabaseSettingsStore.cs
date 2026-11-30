using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace SimrsGramedika.Config;

/// <summary>
/// Saved connection profiles + which one is active. Stored under the user's profile
/// (%APPDATA%\SimrsGramedika on Windows, ~/.config/SimrsGramedika on Linux), never in the
/// install folder or the repo. Windows protects the file with user-scoped DPAPI.
/// Files written by older builds (a single settings object) are read as one profile named "Default".
/// </summary>
public static class DatabaseSettingsStore
{
    private static readonly string? ConfigDirectoryOverride = Environment.GetEnvironmentVariable("SIMRS_CONFIG_DIR") is { Length: > 0 } dir
        ? dir
        : null;
    private static readonly string DefaultFilePath = Path.Combine(
        ConfigDirectoryOverride ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SimrsGramedika"),
        "database.settings.json");
    private const string WindowsEnvelope = "SIMRS-DPAPI-1:";

    /// <summary>Settings file; SIMRS_CONFIG_DIR overrides the folder (portable installs, testing).</summary>
    public static string FilePath { get; set; } = DefaultFilePath;

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public sealed class Profiles
    {
        public string? Active { get; set; }
        public List<DatabaseSettings> Items { get; set; } = [];
    }

    /// <summary>True once at least one profile has been saved on this computer.</summary>
    public static bool HasSaved => LoadAll().Items.Count > 0;

    public static Profiles LoadAll()
    {
        try
        {
            if (!File.Exists(FilePath)) return new Profiles();
            var contents = File.ReadAllText(FilePath);
            var encrypted = contents.StartsWith(WindowsEnvelope, StringComparison.Ordinal);
            if (encrypted && !OperatingSystem.IsWindows()) return new Profiles();
            var node = JsonNode.Parse(encrypted && OperatingSystem.IsWindows() ? Unprotect(contents) : contents);
            Profiles profiles;
            if (node is JsonObject obj && obj.ContainsKey("Host"))
            {
                var single = node.Deserialize<DatabaseSettings>();
                profiles = single is null ? new Profiles() : new Profiles { Active = single.Name, Items = [single] };
            }
            else profiles = node.Deserialize<Profiles>() ?? new Profiles();
            profiles.Items = profiles.Items.Where(i => !string.IsNullOrWhiteSpace(i.Name)).ToList();
            if (OperatingSystem.IsWindows() && !encrypted && profiles.Items.Count > 0)
            {
                try { SaveAll(profiles); }
                catch (IOException) { /* Read-only profile can still be used. */ }
                catch (UnauthorizedAccessException) { /* Preserve original on failure. */ }
                catch (CryptographicException) { /* Preserve original on failure. */ }
            }
            return profiles;
        }
        catch
        {
            return new Profiles(); // corrupt/unreadable file — caller falls back to environment variables
        }
    }

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static string Unprotect(string contents)
    {
        var plain = ProtectedData.Unprotect(Convert.FromBase64String(contents[WindowsEnvelope.Length..]), null, DataProtectionScope.CurrentUser);
        try { return Encoding.UTF8.GetString(plain); }
        finally { CryptographicOperations.ZeroMemory(plain); }
    }

    /// <summary>The active profile (or the first one), null when nothing is saved.</summary>
    public static DatabaseSettings? TryLoad()
    {
        var all = LoadAll();
        return all.Items.FirstOrDefault(i => i.Name == all.Active) ?? all.Items.FirstOrDefault();
    }

    public static void SaveAll(Profiles profiles)
    {
        var dir = Path.GetDirectoryName(FilePath)!;
        Directory.CreateDirectory(dir);
        var temporary = Path.Combine(dir, $".settings-{Guid.NewGuid():N}.tmp");
        try
        {
            if (OperatingSystem.IsWindows())
            {
                var plain = JsonSerializer.SerializeToUtf8Bytes(profiles, Json);
                try
                {
                    var cipher = ProtectedData.Protect(plain, null, DataProtectionScope.CurrentUser);
                    File.WriteAllText(temporary, WindowsEnvelope + Convert.ToBase64String(cipher));
                }
                finally { CryptographicOperations.ZeroMemory(plain); }
            }
            else
            {
                using var stream = new FileStream(temporary, new FileStreamOptions
                {
                    Mode = FileMode.CreateNew, Access = FileAccess.Write,
                    UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite,
                });
                JsonSerializer.Serialize(stream, profiles, Json);
            }
            File.Move(temporary, FilePath, overwrite: true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    /// <summary>Adds or replaces the profile with the same name and makes it active.</summary>
    public static void Save(DatabaseSettings settings)
    {
        var all = LoadAll();
        var i = all.Items.FindIndex(p => p.Name == settings.Name);
        if (i >= 0) all.Items[i] = settings;
        else all.Items.Add(settings);
        all.Active = settings.Name;
        SaveAll(all);
    }

    public static void SetActive(string name)
    {
        var all = LoadAll();
        if (all.Items.All(p => p.Name != name) || all.Active == name) return;
        all.Active = name;
        SaveAll(all);
    }
}
