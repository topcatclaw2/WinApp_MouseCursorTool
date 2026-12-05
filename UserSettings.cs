using System.Drawing;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CursorCrosshair;

internal sealed class UserSettings
{
    private static readonly string SettingsDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "CursorCrosshair");

    private static readonly string SettingsPath = Path.Combine(SettingsDirectory, "settings.json");

    public bool IsEnabled { get; set; }

    public int CrosshairColorArgb { get; set; } = Color.Lime.ToArgb();

    [JsonIgnore]
    public Color CrosshairColor
    {
        get => Color.FromArgb(CrosshairColorArgb);
        set => CrosshairColorArgb = Color.FromArgb(255, value.R, value.G, value.B).ToArgb();
    }

    public static UserSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var settings = JsonSerializer.Deserialize<UserSettings>(File.ReadAllText(SettingsPath));
                if (settings is not null)
                {
                    settings.CrosshairColor = settings.CrosshairColor;
                    return settings;
                }
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
        catch (JsonException)
        {
        }
        catch (ArgumentException)
        {
        }

        return new UserSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(SettingsDirectory);
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(this, new JsonSerializerOptions
            {
                WriteIndented = true
            }));
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
