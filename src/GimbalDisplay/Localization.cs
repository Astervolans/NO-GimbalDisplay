using System;
using System.Collections.Generic;
using UnityEngine;

namespace GimbalDisplay
{
    /// <summary>
    /// Tiny string table. Chinese labels need a font with CJK glyphs, so a dynamic OS
    /// font is created on demand; if none is available the mod falls back to English.
    /// </summary>
    internal static class Localization
    {
        public static bool Chinese { get; private set; }
        public static Font UiFont { get; private set; }

        public static bool Initialized { get; private set; }

        /// <summary>
        /// Decides the UI language. In "Auto" mode both Unity's system language and the .NET UI
        /// culture are consulted: <see cref="Application.systemLanguage"/> has been observed to
        /// report English on a Chinese system once the engine finishes initialising, while
        /// <see cref="System.Globalization.CultureInfo.CurrentUICulture"/> stays reliable.
        /// </summary>
        public static void Initialize(string mode)
        {
            if (Initialized) return;

            SystemLanguage language = SystemLanguage.Unknown;
            try
            {
                language = Application.systemLanguage;
            }
            catch (Exception)
            {
                // keep Unknown
            }

            string culture = CurrentCultureName();
            bool chineseCulture = culture != null
                                  && culture.StartsWith("zh", StringComparison.OrdinalIgnoreCase);

            bool useChinese;
            if (string.Equals(mode, "Chinese", StringComparison.OrdinalIgnoreCase))
            {
                useChinese = true;
            }
            else if (string.Equals(mode, "English", StringComparison.OrdinalIgnoreCase))
            {
                useChinese = false;
            }
            else
            {
                useChinese = chineseCulture
                             || language == SystemLanguage.Chinese
                             || language == SystemLanguage.ChineseSimplified
                             || language == SystemLanguage.ChineseTraditional;
            }

            if (useChinese)
            {
                LoadChinese();
            }

            Initialized = true;
            Plugin.Log.LogInfo("UI language: " + (Chinese ? "Chinese" : "English")
                               + " (mode=" + mode + ", systemLanguage=" + language
                               + ", culture=" + (culture ?? "?") + ")");
        }

        private static string CurrentCultureName()
        {
            try
            {
                return System.Globalization.CultureInfo.CurrentUICulture.Name;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static void LoadChinese()
        {
            UiFont = FindCjkFont();
            if (UiFont == null)
            {
                Chinese = false;
                Plugin.Log.LogWarning("No CJK font found on this system; HUD text falls back to English.");
                return;
            }

            Chinese = true;
        }

        private static Font FindCjkFont()
        {
            string[] preferred =
            {
                "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "SimSun",
                "Noto Sans CJK SC", "Source Han Sans SC", "WenQuanYi Micro Hei",
                "PingFang SC", "Hiragino Sans GB", "Arial Unicode MS",
            };

            string[] installed = null;
            try
            {
                installed = Font.GetOSInstalledFontNames();
            }
            catch (Exception)
            {
                // Not supported on every platform; the CreateDynamicFontFromOSFont call below
                // still works if the requested family exists.
            }

            for (int i = 0; i < preferred.Length; i++)
            {
                if (installed != null && installed.Length > 0 && !ContainsFont(installed, preferred[i])) continue;
                try
                {
                    Font font = Font.CreateDynamicFontFromOSFont(preferred[i], 18);
                    if (font != null) return font;
                }
                catch (Exception)
                {
                    // try the next candidate
                }
            }

            if (installed == null) return null;

            for (int i = 0; i < installed.Length; i++)
            {
                string name = installed[i];
                if (name == null) continue;
                if (name.IndexOf("CJK", StringComparison.OrdinalIgnoreCase) < 0
                    && name.IndexOf("YaHei", StringComparison.OrdinalIgnoreCase) < 0
                    && name.IndexOf("Hei", StringComparison.OrdinalIgnoreCase) < 0
                    && name.IndexOf("Han", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                try
                {
                    Font font = Font.CreateDynamicFontFromOSFont(name, 18);
                    if (font != null) return font;
                }
                catch (Exception)
                {
                    // keep looking
                }
            }

            return null;
        }

        private static bool ContainsFont(IEnumerable<string> installed, string name)
        {
            foreach (string candidate in installed)
            {
                if (string.Equals(candidate, name, StringComparison.OrdinalIgnoreCase)) return true;
            }

            return false;
        }

        public static string T(string english, string chinese)
        {
            return Chinese ? chinese : english;
        }
    }
}
