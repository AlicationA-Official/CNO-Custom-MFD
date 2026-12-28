using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace CnoCustomMfd
{
    internal static class ThirdPersonHud
    {
        private static readonly AccessTools.FieldRef<FlightHud, Canvas> FlightCanvas =
            AccessTools.FieldRefAccess<FlightHud, Canvas>("canvas");
        private static readonly List<Mask> masks = new List<Mask>(4);
        internal static bool Hidden { get; private set; }

        internal static void Sync(bool hide)
        {
            if (!hide && !Hidden) return;
            Hidden = hide;
            if (hide)
            {
                if (FlightHud.i) Hide(FlightCanvas(FlightHud.i));
                Hide(CombatHUD.i);
                Hide(AircraftActionsReport.i);
                // The full map is reparented to a separate anchor when maximized.
                if (DynamicMap.i) Hide(DynamicMap.i.hudMapAnchor);
            }

            for (int i = masks.Count - 1; i >= 0; --i)
            {
                var mask = masks[i];
                if (!mask.InUse)
                {
                    mask.Restore();
                    masks.RemoveAt(i);
                }
                else mask.InUse = false;
            }
        }

        // Several HUD components can share one object. Keep a single snapshot
        // until the last user goes away, even across camera or aircraft changes.
        private static void Hide(Component target)
        {
            if (!target) return;
            var owner = target.gameObject;
            foreach (var mask in masks)
            {
                if (mask.Owner != owner) continue;
                if (!mask.InUse) mask.Apply();
                return;
            }
            var added = new Mask(owner);
            masks.Add(added);
            added.Apply();
        }

        private sealed class Mask
        {
            internal readonly GameObject Owner;
            internal bool InUse;
            private CanvasGroup group;
            private bool created, failed, wasEnabled, blockedRaycasts;
            private float alpha;

            internal Mask(GameObject owner) => Owner = owner;

            internal void Apply()
            {
                InUse = true;
                if (failed || !Owner) return;
                if (!group)
                {
                    group = Owner.GetComponent<CanvasGroup>();
                    created = !group;
                    if (created)
                    {
                        // A rejected AddComponent can return null or throw. Do not
                        // retry on this object until it leaves the hidden set.
                        try { group = Owner.AddComponent<CanvasGroup>(); }
                        catch (System.Exception ex)
                        {
                            failed = true;
                            Debug.LogWarning("CNO Custom MFD could not hide " + Owner.name + ": " + ex.Message);
                            return;
                        }
                        if (!group)
                        {
                            failed = true;
                            return;
                        }
                    }
                    alpha = group.alpha;
                    blockedRaycasts = group.blocksRaycasts;
                    wasEnabled = group.enabled;
                }

                // Mouse Aim Flight may reactivate the HUD while it is hidden.
                if (group.alpha != 0f) group.alpha = 0f;
                if (group.blocksRaycasts) group.blocksRaycasts = false;
                if (!group.enabled) group.enabled = true;
            }

            internal void Restore()
            {
                if (!group) return;
                // Destroy is deferred until the end of the frame.
                group.enabled = wasEnabled;
                group.alpha = alpha;
                group.blocksRaycasts = blockedRaycasts;
                if (created) Object.Destroy(group);
            }
        }
    }
}
