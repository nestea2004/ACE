using System.Text.Json;
using System.Text.Json.Serialization;

namespace Classes;

public sealed class Mod : IHarmonyMod
{
    private const string Id = "nestea2004.classes";

    private static readonly JsonSerializerOptions json = new()
    {
        WriteIndented = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        Converters = { new JsonStringEnumConverter() },
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static Settings Settings { get; private set; } = new();

    private readonly Harmony patches = new(Id);

    private static string SettingsPath => Path.Combine(Path.GetDirectoryName(typeof(Mod).Assembly.Location) ?? ".", "Settings.json");

    public void Initialize()
    {
        Load();
        patches.PatchAll(typeof(Mod).Assembly);
        Npcs.Inject();
    }

    public void Dispose()
    {
        patches.UnpatchAll(Id);
        Npcs.Remove();
    }

    private static void Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                Settings = JsonSerializer.Deserialize<Settings>(File.ReadAllText(SettingsPath), json) ?? new();
                Settings.Trainers.Renew();
            }
            else
            {
                Settings.Trainers.Renew();
                Save();
            }
        }
        catch (Exception ex)
        {
            // Leave the file for its owner to mend.
            Settings = new();
            Settings.Trainers.Renew();
            ModManager.Log($"Classes: Settings.json can't be used, so the built-in settings are: {ex.Message}", ModManager.LogLevel.Error);
        }
    }

    public static void Save() => File.WriteAllText(SettingsPath, JsonSerializer.Serialize(Settings, json));

    private static DateTime nextReport;

    /// <summary>Runs what a patch adds. A fault in it is logged, at most once a minute, and the server's own work goes on.</summary>
    public static void Safely(string what, Action action)
    {
        try { action(); }
        catch (Exception ex)
        {
            if (DateTime.UtcNow < nextReport) return;
            nextReport = DateTime.UtcNow.AddMinutes(1);
            ModManager.Log($"Classes: {what}: {ex}", ModManager.LogLevel.Error);
        }
    }
}
