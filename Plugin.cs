using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Bootstrap;
using CnoEvil.Config;
using HarmonyLib;
using NuclearOption.PhysicalHUD;
using UnityEngine;

namespace CnoCustomMfd
{
    public enum CockpitMode { FollowCNO, KeepAircraft, PortalMFD }
    public enum AircraftMode { UseDefault, FollowCNO, KeepAircraft, PortalMFD }
    public enum FloatingPage { Off, TSD, RADAR, RWR, EOTS, SMS, NAV, HSI }

    [BepInPlugin(Id, "CNO自定义MFD / CNO Custom MFD", Version)]
    [BepInDependency("com.cnoevil.nuclearoption.overhaul", CnoVersion)]
    [BepInDependency(MouseAimHud.PluginId, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("com.bepis.bepinex.configurationmanager", BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Id = "com.cnocustommfd.nuclearoption";
        public const string Version = "1.4.1";
        private const string CnoVersion = "1.1.7.1";
        internal static Plugin Instance { get; private set; }

        private const string CockpitSection = "01 座舱";
        private const string FloatingSection = "02 浮窗";
        private static readonly (string, string) CockpitCategory = ("01 座舱", "01 Cockpit");
        private static readonly (string, string) FloatingCategory = ("02 浮窗", "02 Floating Windows");
        private readonly Dictionary<UnitDefinition, ConfigEntry<AircraftMode>> profiles =
            new Dictionary<UnitDefinition, ConfigEntry<AircraftMode>>();
        private readonly Dictionary<string, ConfigEntry<AircraftMode>> profileKeys =
            new Dictionary<string, ConfigEntry<AircraftMode>>();
        private ConfigEntry<CockpitMode> defaultMode;
        private ConfigEntry<bool> floatingEnabled;
        private ConfigEntry<bool> showInThirdPerson;
        private ConfigEntry<KeyboardShortcut> toggleKey;
        private ConfigEntry<float> opacity;
        private PageSettings[] slots;
        private MenuText menu;
        private LayoutEditor editor;
        private FloatingDisplay display;
        private Harmony harmony;
        private bool sessionVisible = true;

        private void Awake()
        {
            var version = Chainloader.PluginInfos["com.cnoevil.nuclearoption.overhaul"].Metadata.Version;
            Logger.LogInfo($"Checking HUD and cockpit compatibility with CNO-EVIL {version}.");

            try
            {
                menu = new MenuText(Config, Logger);
                defaultMode = Config.Bind(CockpitSection, "DefaultCockpitMode", CockpitMode.FollowCNO,
                    menu.Describe(CockpitCategory, 20, ("默认座舱模式", "Default cockpit mode"),
                        ("未指定座舱模式的机型会使用这项设置。", "Applies to aircraft without a cockpit override."),
                        draw: DrawDefaultMode));
                defaultMode.SettingChanged += (_, __) => CockpitPatches.RequestRefresh();
                floatingEnabled = Config.Bind(FloatingSection, "ShowWindows", true,
                    menu.Describe(FloatingCategory, 30, ("启用浮窗", "Show floating windows"),
                        ("显示已选的浮窗页面。", "Show the selected floating pages.")));
                showInThirdPerson = Config.Bind(FloatingSection, "ShowInThirdPerson", false,
                    menu.Describe(FloatingCategory, 25, ("第三人称显示浮窗", "Show windows in third person"),
                        ("在跟随本机的追尾、环绕和掠过视角中也显示浮窗。",
                            "Also show floating windows in chase, orbit, and flyby views of your own aircraft.")));
                toggleKey = Config.Bind(FloatingSection, "ToggleWindows", KeyboardShortcut.Empty,
                    menu.Describe(FloatingCategory, 20, ("浮窗快捷键", "Toggle windows shortcut"),
                        ("在飞行中临时显示或隐藏浮窗。", "Temporarily show or hide floating windows in flight.")));
                opacity = Config.Bind(FloatingSection, "Opacity", 0.92f,
                    menu.Describe(FloatingCategory, 10, ("浮窗不透明度", "Window opacity"),
                        ("调整所有浮窗的不透明度。", "Adjust the opacity of all floating windows."),
                        new AcceptableValueRange<float>(0.1f, 1f)));
                slots = new PageSettings[7];
                for (int i = 0; i < slots.Length; i++)
                    slots[i] = new PageSettings(Config, menu, i);
                editor = new LayoutEditor(Config, menu, slots);
                var ranges = new DisplayRanges(Config, menu, FloatingCategory);
                display = new FloatingDisplay(transform, slots, editor, ranges, Logger);

                Config.Bind(CockpitSection, "CurrentAircraft", false,
                    menu.Describe(CockpitCategory, 10, ("当前机型", "Current aircraft"), ("", ""),
                        draw: DrawAircraft, hideName: true));
                Config.Bind(FloatingSection, "LayoutEditor", false,
                    menu.Describe(FloatingCategory, 0, ("布局预览", "Layout preview"), ("", ""),
                        draw: editor.Draw, hideName: true));

                Instance = this;
                harmony = new Harmony(Id);
                try
                {
                    CockpitPatches.Install(harmony);
                }
                catch (Exception ex)
                {
                    // Roll back the cockpit changes as a group. Floating pages
                    // and Mouse Aim Flight do not need any of those patches.
                    harmony.UnpatchSelf();
                    harmony = null;
                    Logger.LogWarning("Cockpit overrides unavailable. Keeping HUD windows active. " + ex);
                }
                if (Chainloader.PluginInfos.TryGetValue(MouseAimHud.PluginId, out var mouse) && mouse.Instance)
                {
                    var center = Config.Bind(FloatingSection, "MouseAimCenterStores", true,
                        menu.Describe(FloatingCategory, 24, ("鼠标飞行 · 居中显示弹药和干扰物", "Mouse Aim Flight · Center ammo and countermeasures"),
                            ("在 Mouse Aim Flight 的 F5 视角中保留中央武器显示。关闭后使用该模组的右上角面板。",
                             "Keep centered weapon readouts in Mouse Aim Flight's F5 view. Turn off to use its corner panel.")));
                    MouseAimHud.Install(mouse.Instance.GetType().Assembly, center, Logger);
                }
                Logger.LogInfo("CNO Custom MFD " + Version + " loaded.");
            }
            catch (Exception ex)
            {
                harmony?.UnpatchSelf();
                Instance = null;
                Logger.LogError(ex);
            }
        }

        private void DrawDefaultMode(ConfigEntryBase _)
        {
            string[] labels =
            {
                menu.Pick("跟随 CNO", "Follow CNO"),
                menu.Pick("保留原机", "Keep Aircraft"),
                menu.Pick("覆盖座舱", "Use PortalMFD")
            };
            var choice = (CockpitMode)GUILayout.SelectionGrid((int)defaultMode.Value, labels, 2);
            if (choice != defaultMode.Value)
                defaultMode.Value = choice;
        }

        internal CockpitMode ModeFor(Aircraft aircraft)
        {
            var profile = Profile(aircraft);
            switch (profile?.Value ?? AircraftMode.UseDefault)
            {
                case AircraftMode.KeepAircraft: return CockpitMode.KeepAircraft;
                case AircraftMode.PortalMFD: return CockpitMode.PortalMFD;
                case AircraftMode.FollowCNO: return CockpitMode.FollowCNO;
                default: return defaultMode.Value;
            }
        }

        private ConfigEntry<AircraftMode> Profile(Aircraft aircraft)
        {
            if (!aircraft || !aircraft.definition)
                return null;
            var definition = aircraft.definition;
            if (profiles.TryGetValue(definition, out var entry))
                return entry;

            string identity = definition.name + "|" +
                (definition.unitPrefab ? definition.unitPrefab.name : definition.unitName);
            if (!profileKeys.TryGetValue(identity, out entry))
            {
                string key;
                using (var sha = SHA256.Create())
                    key = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(identity))).Replace("-", "");

                entry = Config.Bind("Aircraft profiles", key, AircraftMode.UseDefault,
                    new ConfigDescription(identity, null, new ConfigurationManagerAttributes { Browsable = false }));
                entry.SettingChanged += (_, __) => CockpitPatches.RequestRefresh();
                profileKeys.Add(identity, entry);
            }
            profiles.Add(definition, entry);
            return entry;
        }

        private void DrawAircraft(ConfigEntryBase _)
        {
            var aircraft = CockpitPatches.ViewAircraft;
            var profile = Profile(aircraft);
            if (profile == null)
            {
                GUILayout.Label(menu.Pick("进入座舱后可为当前机型设置覆盖方式。",
                    "Enter a cockpit to set the mode for the current aircraft."));
                return;
            }

            GUILayout.Label(menu.Pick("当前机型 · ", "Current aircraft · ") + aircraft.definition.unitName);
            string[] labels =
            {
                menu.Pick("用默认", "Use Default"),
                menu.Pick("跟随 CNO", "Follow CNO"),
                menu.Pick("保留原机", "Keep Aircraft"),
                menu.Pick("覆盖座舱", "Use PortalMFD")
            };
            int choice = GUILayout.SelectionGrid((int)profile.Value, labels, 2);
            if (choice != (int)profile.Value)
                profile.Value = (AircraftMode)choice;
        }

        private void LateUpdate()
        {
            if (Instance != this)
                return;

            menu.Update();
            CockpitPatches.Refresh();
            if (toggleKey.Value.MainKey != KeyCode.None && toggleKey.Value.IsDown() &&
                !NuclearOption.MissionEditorScripts.InputFieldChecker.InsideInputField)
                sessionVisible = !sessionVisible;

            var camera = CameraStateManager.i;
            var aircraft = CockpitPatches.ViewAircraft;
            var state = camera ? camera.currentState : null;
            bool supportedView = state != null && state == camera.cockpitState;
            bool external = false;
            if (state != null &&
                (state == camera.chaseState || state == camera.orbitState || state == camera.TVState) &&
                GameManager.GetLocalAircraft(out var localAircraft) && localAircraft && camera.followingUnit == localAircraft)
            {
                aircraft = localAircraft;
                external = true;
                supportedView = showInThirdPerson.Value;
            }

            // Both leaderboard HUD controls change enabled. A camera switch can
            // deactivate the GameObject without changing the player's choice.
            var physical = PhysicalHUDRoot.i;
            bool hudHidden = physical && !physical.enabled;
            ThirdPersonHud.Sync(external && hudHidden);
            MouseAimHud.EndFrame();
            bool show = WindowsVisible(floatingEnabled.Value, sessionVisible, supportedView, hudHidden) &&
                CnoEvilConfig.IsModActive && aircraft && !aircraft.disabled;
            display.Update(aircraft, show, opacity.Value);
        }

        internal static bool WindowsVisible(bool enabled, bool sessionVisible, bool supportedView, bool hudHidden) =>
            enabled && sessionVisible && supportedView && !hudHidden;

        private void OnDestroy()
        {
            if (Instance != this)
                return;
            ThirdPersonHud.Sync(false);
            display?.Dispose();
            MouseAimHud.Dispose();
            harmony?.UnpatchSelf();
            CockpitPatches.Restore();
            Instance = null;
        }
    }

    // ConfigurationManager discovers this metadata by type and field name.
    internal sealed class ConfigurationManagerAttributes
    {
        public bool? Browsable;
        public bool? HideDefaultButton;
        public bool? HideSettingName;
        public int? Order;
        public string Category;
        public string Description;
        public string DispName;
        public Action<ConfigEntryBase> CustomDrawer;
    }
}
