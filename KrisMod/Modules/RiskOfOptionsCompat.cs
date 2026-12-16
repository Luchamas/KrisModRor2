using System.Runtime.CompilerServices;

namespace KrisMod.Modules
{
    /// <summary>
    /// Puts <see cref="KrisSettings"/> into the game's settings menu (Settings, Mod Options) when
    /// Risk Of Options is installed. It is optional: without it the settings are still in the
    /// .cfg file and r2modman's config editor.
    ///
    /// Everything that names a Risk Of Options type stays inside <see cref="Register"/>, which is
    /// only called once the mod is known to be loaded. The runtime resolves a method's types when
    /// it first compiles that method, so keeping them out of every other method (and out of
    /// inlining) is what lets Kris load without the DLL.
    ///
    /// Compiled only when libs/ holds RiskOfOptions.dll (KrisMod.csproj defines RISKOFOPTIONS);
    /// Build/package.sh refuses to package a release without it.
    /// </summary>
    internal static class RiskOfOptionsCompat
    {
        internal const string Guid = "com.rune580.riskofoptions";

        internal static bool Installed => BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(Guid);

        internal static void TryRegister()
        {
#if RISKOFOPTIONS
            if (!Installed) return;
            try
            {
                Register();
            }
            catch (System.Exception e)
            {
                Log.Warning("Risk Of Options is installed but Kris's settings could not be added to its menu: " + e);
            }
#endif
        }

#if RISKOFOPTIONS
        [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.NoOptimization)]
        private static void Register()
        {
            const string guid = KrisPlugin.Guid;
            const string name = "Kris";

            global::RiskOfOptions.ModSettingsManager.SetModDescription(
                "Kris's own settings: how loud Kris is, and where the TP bar and the ACT menu sit on your " +
                "screen. These only change your game, never how Kris plays.", guid, name);
            if (KrisAssets.IconKris != null) global::RiskOfOptions.ModSettingsManager.SetModIcon(KrisAssets.IconKris, guid, name);

            global::RiskOfOptions.ModSettingsManager.AddOption(new global::RiskOfOptions.Options.SliderOption(KrisSettings.SoundVolumeEntry,
                new global::RiskOfOptions.OptionConfigs.SliderConfig
                {
                    min = 0f,
                    max = KrisSettings.SoundVolumeMax,
                    FormatString = "{0:0}%",
                }), guid, name);

            global::RiskOfOptions.ModSettingsManager.AddOption(new global::RiskOfOptions.Options.StepSliderOption(KrisSettings.TpBarLeftMarginEntry,
                new global::RiskOfOptions.OptionConfigs.StepSliderConfig
                {
                    min = 0f,
                    max = KrisSettings.TpBarLeftMarginMax,
                    increment = 5f,
                    FormatString = "{0:0}",
                }), guid, name);

            global::RiskOfOptions.ModSettingsManager.AddOption(new global::RiskOfOptions.Options.StepSliderOption(KrisSettings.TpBarVerticalOffsetEntry,
                new global::RiskOfOptions.OptionConfigs.StepSliderConfig
                {
                    min = -KrisSettings.TpBarVerticalOffsetLimit,
                    max = KrisSettings.TpBarVerticalOffsetLimit,
                    increment = 5f,
                    FormatString = "{0:0}",
                }), guid, name);

            global::RiskOfOptions.ModSettingsManager.AddOption(new global::RiskOfOptions.Options.StepSliderOption(KrisSettings.TpBarHeightEntry,
                new global::RiskOfOptions.OptionConfigs.StepSliderConfig
                {
                    min = KrisSettings.TpBarHeightMin,
                    max = KrisSettings.TpBarHeightMax,
                    increment = 2f,
                    FormatString = "{0:0}",
                }), guid, name);

            global::RiskOfOptions.ModSettingsManager.AddOption(new global::RiskOfOptions.Options.CheckBoxOption(KrisSettings.ShowActHintEntry),
                guid, name);

            Log.Info("Kris's settings are in the Risk Of Options menu.");
        }
#endif
    }
}
