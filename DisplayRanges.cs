using System;
using BepInEx.Configuration;
using CnoEvil.Components;
using CnoEvil.Config;
using HarmonyLib;
using UnityEngine;

namespace CnoCustomMfd
{
    // Zero follows CNO. Only the page instances owned by FloatingDisplay are changed.
    internal sealed class DisplayRanges
    {
        private static readonly int[] RadarSteps = { 0, 10, 20, 40, 80 };
        private const int MinKm = 10, MaxKm = 200;
        private readonly ConfigEntry<int> tsd, radar, nav;

        internal DisplayRanges(ConfigFile config, MenuText menu, (string Chinese, string English) category)
        {
            tsd = BindMap(FloatingPage.TSD, 9);
            radar = config.Bind(category.Chinese, "RadarRangeKm", 0,
                menu.Describe(category, 8, ("RADAR 显示量程 (km)", "RADAR display range (km)"),
                    ("自动时由 CNO 按机型选择量程。只影响 RADAR 浮窗，不改变雷达探测能力。",
                     "Auto uses CNO's range for this aircraft. Only affects RADAR windows. Detection is unchanged."),
                    new AcceptableValueList<int>(RadarSteps), draw: DrawRadar));
            nav = BindMap(FloatingPage.NAV, 7);

            ConfigEntry<int> BindMap(FloatingPage type, int order) =>
                config.Bind(category.Chinese, type + "RangeKm", 0,
                    menu.Describe(category, order, (type + " 显示量程 (km)", type + " display range (km)"),
                        ("勾选 CNO 跟随原设置。拖动滑块或点击加减号可调整此类浮窗的外圈距离（10–200 km），座舱不受影响。",
                         "Check CNO to follow its settings (0). Use the slider or +/- for a 10–200 km outer ring on these windows only."),
                        new AcceptableValueRange<int>(0, MaxKm), draw: _ => DrawMap(type)));

            void DrawRadar(ConfigEntryBase entry)
            {
                var setting = (ConfigEntry<int>)entry;
                var labels = new[] { menu.Pick("自动", "Auto"), "10", "20", "40", "80" };
                int current = Array.IndexOf(RadarSteps, setting.Value);
                int next = GUILayout.SelectionGrid(current, labels, labels.Length);
                if (next != current && next >= 0) setting.Value = RadarSteps[next];
            }
        }

        private void DrawMap(FloatingPage type)
        {
            var setting = type == FloatingPage.TSD ? tsd : nav;
            bool follow = setting.Value == 0;
            int km = Mathf.RoundToInt(MapRange(type));
            GUILayout.BeginHorizontal();
            bool useCno = GUILayout.Toggle(follow, "CNO", GUILayout.Width(55));
            bool minus = GUILayout.Button("-", GUILayout.Width(25));
            int next = Mathf.RoundToInt(GUILayout.HorizontalSlider(km, MinKm, MaxKm));
            bool plus = GUILayout.Button("+", GUILayout.Width(25));
            GUILayout.Label(km.ToString(), GUILayout.Width(30));
            GUILayout.EndHorizontal();
            if (useCno != follow) setting.Value = useCno ? 0 : km;
            else if (minus || plus || next != km)
                setting.Value = Mathf.Clamp(next + (plus ? 1 : minus ? -1 : 0), MinKm, MaxKm);
        }

        private float MapRange(FloatingPage type)
        {
            bool tactical = type == FloatingPage.TSD;
            int km = tactical ? tsd.Value : nav.Value;
            if (km != 0) return Mathf.Clamp(km, MinKm, MaxKm);
            float original = tactical ? CnoEvilConfig.PortalMFDTsdRange_km.Value : CnoEvilConfig.PortalMFDNavRange_km.Value;
            return Mathf.Clamp(original, MinKm, MaxKm);
        }

        // CNO's SetRangeKm clamps to 80. Update only this window's scale
        // and labels, then let the normal page tick rescale terrain and symbols.
        private static class MapScale
        {
            internal static readonly AccessTools.FieldRef<PortalPagePlan, float> Range =
                AccessTools.FieldRefAccess<PortalPagePlan, float>("RangeKm");
            internal static readonly Action<PortalPagePlan> Refresh =
                (Action<PortalPagePlan>)Delegate.CreateDelegate(typeof(Action<PortalPagePlan>),
                    AccessTools.Method(typeof(PortalPagePlan), "UpdateRangeTexts", Type.EmptyTypes));
        }

        internal bool Apply(FloatingPage type, PortalPage page, float autoRadarKm)
        {
            if (page is PortalPagePlan map)
            {
                float km = MapRange(type);
                if (map.RangeState == km) return false;
                MapScale.Range(map) = km;
                MapScale.Refresh(map);
                return true;
            }
            else if (page is PortalPageRadar scope)
            {
                float km = radar.Value == 0 ? autoRadarKm : radar.Value;
                // CNO exposes cycling publicly. Four native steps need at most three transitions.
                for (int i = 0; i < 3 && scope.RangeState != km; i++)
                    scope.CycleRange();
            }
            return false;
        }
    }
}
