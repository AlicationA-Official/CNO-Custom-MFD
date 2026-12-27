using HarmonyLib;
using UnityEngine;

namespace CnoCustomMfd
{
    internal static class ThirdPersonHud
    {
        private static readonly AccessTools.FieldRef<FlightHud, Canvas> FlightCanvas =
            AccessTools.FieldRefAccess<FlightHud, Canvas>("canvas");
        private static CanvasGroup flight, combat, report, minimap;
        internal static bool Hidden { get; private set; }

        internal static void Sync(bool hide)
        {
            if (!hide && !Hidden) return;
            Hidden = hide;
            var canvas = Hidden && FlightHud.i ? FlightCanvas(FlightHud.i) : null;
            Mask(ref flight, canvas);
            Mask(ref combat, Hidden ? CombatHUD.i : null);
            Mask(ref report, Hidden ? AircraftActionsReport.i : null);
            // The full map is reparented to a separate anchor when maximized.
            Mask(ref minimap, Hidden && DynamicMap.i ? DynamicMap.i.hudMapAnchor : null);
        }

        // Mouse Aim Flight can reactivate the HUD every frame. Hide only the
        // presentation, without changing existing groups or saved settings.
        private static void Mask(ref CanvasGroup mask, Component target)
        {
            if (mask)
            {
                if (target && mask.gameObject == target.gameObject) return;
                mask.alpha = 1f;
                mask.blocksRaycasts = true;
                Object.Destroy(mask);
                mask = null;
            }
            if (!target) return;
            mask = target.gameObject.AddComponent<CanvasGroup>();
            mask.alpha = 0f;
            mask.blocksRaycasts = false;
        }
    }
}
