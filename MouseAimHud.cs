using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CnoCustomMfd
{
    // Mouse Aim Flight swaps the physical cockpit HUD for the legacy HUD in F5.
    // Its ShowWeaponPanel call is also gated by its own HUD visibility checks.
    internal static class MouseAimHud
    {
        internal const string PluginId = "mouseaim.flight.instructor";
        private static Harmony patches;
        private static ConfigEntry<bool> centered;
        private static ManualLogSource log;
        private static Aircraft owner;
        private static RectTransform root;
        private static WeaponIndicator weapon;
        private static Image weaponIcon;
        private static readonly WeaponIconMask iconMask = new WeaponIconMask();
        private static CountermeasureIndicator counter;
        private static Text counterAmmo;
        private static Graphic[] graphics;
        private static int lastDraw = -1;
        private static bool failed;

        internal static void Install(Assembly mouse, ConfigEntry<bool> option, ManualLogSource logger)
        {
            try
            {
                centered = option;
                log = logger;
                var controller = mouse.GetType("MouseAimFlight.MouseAimController", true);
                var show = AccessTools.Method(controller, "ShowWeaponPanel", Type.EmptyTypes);
                if (show == null || AccessTools.Field(controller, "weaponPanelShown")?.FieldType != typeof(GameObject))
                    throw new MissingMemberException("Unsupported Mouse Aim Flight HUD");
                patches = new Harmony(Plugin.Id + ".mouseaim");
                // CNO also checks hudWeapons in its chaff/decoy postfix.
                var chaff = typeof(CnoEvil.Patches.TacScreenPatches).Assembly
                    .GetType("CnoEvil.Patches.CountermeasureIndicator_Refresh_Patch");
                if (chaff != null)
                {
                    var postfix = AccessTools.Method(chaff, "Postfix",
                        new[] { typeof(Aircraft), typeof(Image), typeof(Text), typeof(Text) });
                    if (postfix != null && postfix.IsStatic)
                        patches.Patch(postfix, transpiler: new HarmonyMethod(typeof(MouseAimHud), nameof(IndicatorMode)));
                }
                foreach (var type in new[] { typeof(WeaponIndicator), typeof(CountermeasureIndicator) })
                    patches.Patch(AccessTools.Method(type, "Refresh", Type.EmptyTypes),
                        transpiler: new HarmonyMethod(typeof(MouseAimHud), nameof(IndicatorMode)));
                patches.Patch(show, prefix: new HarmonyMethod(typeof(MouseAimHud), nameof(BeforeCornerPanel)));
                logger?.LogInfo("Mouse Aim Flight HUD compatibility active.");
            }
            catch (Exception ex)
            {
                Dispose();
                logger?.LogWarning("Mouse Aim Flight HUD compatibility unavailable: " + ex);
            }
        }

        // Only our two components need the legacy refresh path. Never write the
        // player's HUD preference, even temporarily, or alter other HUD apps.
        private static int ModeFor(int original, object app) =>
            app != null && (ReferenceEquals(app, weapon) || ReferenceEquals(app, counter) ||
                ReferenceEquals(app, counterAmmo)) ? 1 : original;

        private static IEnumerable<CodeInstruction> IndicatorMode(
            IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
        {
            var mode = AccessTools.Field(typeof(PlayerSettings), "hudWeapons");
            bool found = false;
            foreach (var instruction in instructions)
            {
                yield return instruction;
                if (!instruction.LoadsField(mode)) continue;
                yield return new CodeInstruction(__originalMethod.IsStatic ? OpCodes.Ldarg_3 : OpCodes.Ldarg_0);
                yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(MouseAimHud), nameof(ModeFor)));
                found = true;
            }
            if (!found) throw new InvalidOperationException("Legacy HUD weapon setting not found");
        }

        private static bool BeforeCornerPanel(ref GameObject ___weaponPanelShown)
        {
            if (failed || !centered.Value || PlayerSettings.hudWeapons != 0) return true;
            try
            {
                var camera = CameraStateManager.i;
                var hud = FlightHud.i;
                if (!camera || camera.currentState != camera.chaseState || !hud || !hud.LegacyHUDVisible ||
                    !GameManager.GetLocalAircraft(out var aircraft) || !aircraft || aircraft.disabled ||
                    camera.followingUnit != aircraft || CockpitPatches.ViewAircraft != aircraft) return true;
                var parent = hud.GetLegacyHUDCenter();
                if (!parent || !parent.gameObject.activeInHierarchy || aircraft.weaponManager == null ||
                    aircraft.countermeasureManager == null) return true;
                if (!root || root.parent != parent || owner != aircraft)
                    Create(parent, aircraft);
                if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
                // The fixed HUD in the reference layout spans 2560 x 1600.
                float scale = Mathf.Min(Screen.width / 2560f, Screen.height / 1600f);
                root.localScale = Vector3.one * (scale / Mathf.Max(0.001f, Mathf.Abs(parent.lossyScale.x)));
                weapon.Refresh();
                iconMask.Update(weaponIcon, log);
                counter.Refresh();
                foreach (var graphic in graphics)
                    if (graphic.color == Color.green) graphic.color = Color.white;
                lastDraw = Time.frameCount;
                if (___weaponPanelShown)
                {
                    ___weaponPanelShown.SetActive(false);
                    ___weaponPanelShown = null;
                }
                return false;
            }
            catch (Exception ex)
            {
                failed = true;
                Clear();
                log?.LogWarning("Falling back to Mouse Aim Flight's weapon panel: " + ex);
                return true;
            }
        }

        private static void Create(Transform parent, Aircraft aircraft)
        {
            Clear();
            owner = aircraft;
            root = Rect(parent, "CNO Mouse Aim HUD", 0, 0, 0, 0);
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (!font) throw new InvalidOperationException("HUD font unavailable");
            weapon = CreateIndicator<WeaponIndicator>("weapon", 340, font, TextAnchor.MiddleLeft);
            counter = CreateIndicator<CountermeasureIndicator>("counter", -340, font, TextAnchor.MiddleRight);
            graphics = root.GetComponentsInChildren<Graphic>(true);
            weapon.Initialize(aircraft);
            counter.Initialize(aircraft);
        }

        private static T CreateIndicator<T>(string prefix, float x, Font font, TextAnchor align) where T : HUDApp
        {
            var block = Rect(root, prefix, x, -290, 1, 1);
            var app = block.gameObject.AddComponent<T>();
            var icon = Rect(block, "Icon", 0, 67, 128, 72).gameObject.AddComponent<Image>();
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            icon.enabled = false;
            if (typeof(T) == typeof(WeaponIndicator)) weaponIcon = icon;
            AccessTools.Field(typeof(T), prefix + "Image").SetValue(app, icon);
            foreach (var label in new[] { "Name", "Ammo" })
            {
                var text = Rect(block, label, x > 0 ? 98 : -98, label == "Name" ? 0 : -34, 240, 34)
                    .gameObject.AddComponent<Text>();
                text.font = font;
                text.fontSize = 27;
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = 14;
                text.resizeTextMaxSize = 27;
                text.alignment = align;
                text.raycastTarget = false;
                if (typeof(T) == typeof(CountermeasureIndicator) && label == "Ammo") counterAmmo = text;
                AccessTools.Field(typeof(T), prefix + label).SetValue(app, text);
            }
            return app;
        }

        private static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(w, h);
            rect.anchoredPosition = new Vector2(x, y);
            return rect;
        }

        internal static void EndFrame()
        {
            if (root && lastDraw != Time.frameCount && root.gameObject.activeSelf)
                root.gameObject.SetActive(false);
        }

        private static void Clear()
        {
            if (!ReferenceEquals(root, null) && root)
            {
                root.gameObject.SetActive(false);
                Object.Destroy(root.gameObject);
            }
            root = null;
            iconMask.Clear();
            weaponIcon = null;
            weapon = null;
            counter = null;
            counterAmmo = null;
            graphics = null;
            owner = null;
        }

        internal static void Dispose()
        {
            Clear();
            patches?.UnpatchSelf();
            patches = null;
            failed = false;
        }
    }
}
