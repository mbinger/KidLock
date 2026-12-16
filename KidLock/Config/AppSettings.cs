using System.Text.Json;
using KidLock.Localization;

namespace KidLock.Config;

public sealed class AppSettings
{
    public string Language { get; set; } = "en";
    public string UnlockHotkey { get; set; } = "Ctrl+Alt+Shift+U";
    public int[] TimerPresetsMinutes { get; set; } = [15, 30, 45, 60, 90];

    public static string FilePath => Path.Combine(AppContext.BaseDirectory, "config.json");

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// Читает config.json. Если файла нет - создает его со значениями по умолчанию.
    /// Если файл испорчен - бросает исключение с понятным текстом.
    public static AppSettings Load()
    {
        if (!File.Exists(FilePath))
        {
            var defaults = new AppSettings();
            defaults.Save();
            return defaults;
        }

        var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), Options)
            ?? throw new FormatException(L.T("The settings file is empty.", "Файл настроек пуст."));

        if (settings.TimerPresetsMinutes is not { Length: > 0 }
            || settings.TimerPresetsMinutes.Any(m => m <= 0))
            throw new FormatException(L.T(
                "TimerPresetsMinutes must contain positive numbers.",
                "TimerPresetsMinutes должен содержать положительные числа."));

        return settings;
    }

    public void Save() => File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Options));
}
