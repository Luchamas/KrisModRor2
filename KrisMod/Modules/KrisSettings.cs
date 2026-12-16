using BepInEx.Configuration;

namespace KrisMod.Modules
{
    /// <summary>
    /// The player's own preferences, in BepInEx/config/[plugin GUID].cfg, and in the game's
    /// settings menu when Risk Of Options is installed (see <see cref="RiskOfOptionsCompat"/>).
    ///
    /// Only presentation lives here: how loud Kris is and where the HUD sits on this player's
    /// screen. Nothing here changes what Kris does, so two players with different settings still
    /// play the same Kris online. Balance stays fixed in <see cref="KrisTuning"/>.
    ///
    /// Every value is read where it is used, every time, so a change made in-game applies at once.
    /// </summary>
    internal static class KrisSettings
    {
        internal const string AudioSection = "Audio";
        internal const string TpBarSection = "TP Bar";
        internal const string ActMenuSection = "ACT Menu";

        internal const float SoundVolumeMax = 100f;
        internal const float TpBarLeftMarginMax = 500f;
        internal const float TpBarVerticalOffsetLimit = 400f;
        internal const float TpBarHeightMin = 150f;
        internal const float TpBarHeightMax = 700f;

        internal static ConfigEntry<float> SoundVolumeEntry;
        internal static ConfigEntry<float> TpBarLeftMarginEntry;
        internal static ConfigEntry<float> TpBarVerticalOffsetEntry;
        internal static ConfigEntry<float> TpBarHeightEntry;
        internal static ConfigEntry<bool> ShowActHintEntry;

        /// <summary>Kris's own sound clips, 0 to 1, on top of the game's master and SFX sliders.</summary>
        internal static float SoundVolume =>
            UnityEngine.Mathf.Clamp01((SoundVolumeEntry != null ? SoundVolumeEntry.Value : 50f) / SoundVolumeMax);

        /// <summary>Distance from the left edge of the screen to the TP bar, in HUD units.</summary>
        internal static float TpBarLeftMargin =>
            UnityEngine.Mathf.Clamp(TpBarLeftMarginEntry != null ? TpBarLeftMarginEntry.Value : 60f, 0f, TpBarLeftMarginMax);

        /// <summary>How far the TP bar sits above (positive) or below the middle of the screen, in HUD units.</summary>
        internal static float TpBarVerticalOffset =>
            UnityEngine.Mathf.Clamp(TpBarVerticalOffsetEntry != null ? TpBarVerticalOffsetEntry.Value : 0f,
                                    -TpBarVerticalOffsetLimit, TpBarVerticalOffsetLimit);

        /// <summary>On-screen height of the TP bar in HUD units; the width follows the artwork.</summary>
        internal static float TpBarHeight =>
            UnityEngine.Mathf.Clamp(TpBarHeightEntry != null ? TpBarHeightEntry.Value : 338f, TpBarHeightMin, TpBarHeightMax);

        /// <summary>Whether the ACT menu shows the "choose / pick / cancel" line with the player's bindings.</summary>
        internal static bool ShowActHint => ShowActHintEntry == null || ShowActHintEntry.Value;

        internal static void Init(ConfigFile config)
        {
            SoundVolumeEntry = config.Bind(AudioSection, "Sound Volume", 50f,
                new ConfigDescription("Volume of Kris's voice and sound clips, in percent. The game's master and SFX " +
                                      "volume sliders still apply on top of this.",
                                      new AcceptableValueRange<float>(0f, SoundVolumeMax)));

            TpBarLeftMarginEntry = config.Bind(TpBarSection, "Left Margin", 60f,
                new ConfigDescription("Distance from the left edge of the screen to the TP bar, in HUD units.",
                                      new AcceptableValueRange<float>(0f, TpBarLeftMarginMax)));

            TpBarVerticalOffsetEntry = config.Bind(TpBarSection, "Vertical Offset", 0f,
                new ConfigDescription("Moves the TP bar up (positive) or down (negative) from the middle of the " +
                                      "screen, in HUD units. Useful if it overlaps the chat or the pickup log.",
                                      new AcceptableValueRange<float>(-TpBarVerticalOffsetLimit, TpBarVerticalOffsetLimit)));

            TpBarHeightEntry = config.Bind(TpBarSection, "Height", 338f,
                new ConfigDescription("Height of the TP bar in HUD units. The width follows the artwork.",
                                      new AcceptableValueRange<float>(TpBarHeightMin, TpBarHeightMax)));

            ShowActHintEntry = config.Bind(ActMenuSection, "Show Controls Hint", true,
                "Show the line in the ACT menu that lists your keys (or controller buttons) for choosing, " +
                "picking and cancelling.");
        }
    }
}
