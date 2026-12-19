using System.Text.Json;
using System.Text.Json.Serialization;

// GreekReFlow for macOS
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Mac
{
    public enum Mode { KeyboardFix, Greeklish }

    /// <summary>The colors of the windows and the on/off pill.</summary>
    public enum Appearance { Light, Dark, LikeMacOS }

    /// <summary>The user's choices, kept in ~/Library/Application Support/GreekReFlow/settings.json. Defaults as on Windows.</summary>
    internal sealed class MacSettings
    {
        public static readonly string Folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Application Support", "GreekReFlow");
        private static readonly string FilePath = Path.Combine(Folder, "settings.json");

        public Mode Mode { get; set; } = Mode.KeyboardFix;
        public bool SwitchKeyboard { get; set; } = true;
        public bool UndoWithBackspace { get; set; }
        public bool DoubleShift { get; set; }
        public bool GreekQuestionMark { get; set; }
        /// <summary>The on/off shortcut's key code (see <see cref="Hotkey"/>); -1 for none.</summary>
        public int HotkeyKeyCode { get; set; } = MacKeys.Space;
        /// <summary>Its modifiers, as <see cref="HotkeyModifiers"/>.</summary>
        public int HotkeyModifiers { get; set; } = (int)Mac.HotkeyModifiers.Shift;
        public bool Sounds { get; set; } = true;
        public bool CheckForUpdates { get; set; } = true;
        public DateTime LastUpdateCheck { get; set; }
        public string SkippedVersion { get; set; } = "";
        public Appearance Appearance { get; set; } = Appearance.LikeMacOS;
        public bool FirstRunDone { get; set; }
        /// <summary>Where the welcome guide was, so it carries on there after the restart that follows the permissions.</summary>
        public int WelcomeStep { get; set; }
        /// <summary>"Greek" or "English"; empty: follow macOS.</summary>
        public string Language { get; set; } = "";

        [JsonIgnore]
        public bool English => Language == "English"
            || (Language == "" && System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "el");

        public static MacSettings Load()
        {
            try
            {
                if (File.Exists(FilePath))
                    return JsonSerializer.Deserialize(File.ReadAllText(FilePath), SettingsJson.Default.MacSettings) ?? new MacSettings();
            }
            catch { /* a damaged file: start from the defaults */ }
            return new MacSettings();
        }

        private bool _discarded;

        /// <summary>Uninstalled: never write the file again.</summary>
        public void Discard() => _discarded = true;

        public void Save()
        {
            if (_discarded) return;
            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText(FilePath, JsonSerializer.Serialize(this, SettingsJson.Default.MacSettings));
            }
            catch { /* read-only folder: the choices last until GreekReFlow quits */ }
        }
    }

    [JsonSourceGenerationOptions(WriteIndented = true, UseStringEnumConverter = true)]
    [JsonSerializable(typeof(MacSettings))]
    internal partial class SettingsJson : JsonSerializerContext { }
}
