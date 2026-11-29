using System;
using System.Collections.Generic;
using System.Globalization;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;
using UnityEngine;

namespace CnoCustomMfd
{
    public enum MenuLanguage { Auto, Chinese, English }

    internal sealed class MenuText
    {
        private const string ConfigurationManagerId = "com.bepis.bepinex.configurationmanager";
        private readonly List<Action> translate = new List<Action>();
        private readonly ManualLogSource log;
        private readonly ConfigEntry<MenuLanguage> language;
        private readonly bool systemChinese = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "zh";
        private bool english;
        private bool updatePending;

        internal MenuText(ConfigFile config, ManualLogSource log)
        {
            this.log = log;
            language = config.Bind("00 Language", "Language", MenuLanguage.Auto, Describe(
                ("00 语言", "00 Language"), 10, ("菜单语言 / Language", "Language / 菜单语言"),
                ("自动使用系统界面语言，也可手动切换。", "Auto follows your system display language."),
                draw: DrawLanguage));
            RefreshText();
            language.SettingChanged += (_, __) => updatePending = true;
        }

        internal string Pick(string chinese, string englishText) => english ? englishText : chinese;

        internal ConfigDescription Describe((string Chinese, string English) category, int order,
            (string Chinese, string English) name, (string Chinese, string English) description,
            AcceptableValueBase range = null, Action<ConfigEntryBase> draw = null, bool hideName = false)
        {
            var tags = new ConfigurationManagerAttributes
            {
                Order = order,
                HideDefaultButton = hideName,
                HideSettingName = hideName,
                CustomDrawer = draw
            };
            void Apply()
            {
                tags.Category = Pick(category.Chinese, category.English);
                tags.DispName = Pick(name.Chinese, name.English);
                tags.Description = Pick(description.Chinese, description.English);
            }
            Apply();
            translate.Add(Apply);
            return new ConfigDescription(description.English, range, tags);
        }

        private void RefreshText()
        {
            english = language.Value == MenuLanguage.English ||
                (language.Value == MenuLanguage.Auto && !systemChinese);
            foreach (var apply in translate)
                apply();
        }

        private void DrawLanguage(ConfigEntryBase _)
        {
            string[] labels = { Pick("自动", "Auto"), "简体中文", "English" };
            var selected = (MenuLanguage)GUILayout.SelectionGrid((int)language.Value, labels, 3);
            if (selected != language.Value)
                language.Value = selected;
        }

        internal void Update()
        {
            if (!updatePending)
                return;
            updatePending = false;
            RefreshText();

            // ConfigurationManager snapshots the labels when building its menu.
            // Rebuild outside OnGUI so the current layout pass can finish.
            try
            {
                if (Chainloader.PluginInfos.TryGetValue(ConfigurationManagerId, out var plugin) && plugin.Instance)
                    plugin.Instance.GetType().GetMethod("BuildSettingList", Type.EmptyTypes)?.Invoke(plugin.Instance, null);
            }
            catch (Exception ex)
            {
                log.LogWarning("Could not refresh the F1 menu. Reopen it to see the new language. " + ex.GetBaseException().Message);
            }
        }
    }
}
