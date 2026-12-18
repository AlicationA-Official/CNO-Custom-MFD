using System.Collections.Generic;
using CnoEvil.Core;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Graphics = CnoEvil.Core.PortalMFDGraphics;

namespace CnoCustomMfd
{
    internal abstract class InstrumentPage
    {
        protected static readonly Vector2 Center = new Vector2(0.5f, 0.5f);
        protected static readonly Color Cyan = new Color(0.33f, 0.91f, 1f);
        protected static readonly Color Dim = new Color(0.61f, 0.72f, 0.77f);
        protected readonly RectTransform Root;
        protected readonly float Width;
        private readonly TMP_FontAsset font;

        protected InstrumentPage(RectTransform root, TMP_FontAsset font)
        {
            Root = root;
            Width = root.sizeDelta.x;
            this.font = font;
            root.gameObject.AddComponent<RectMask2D>();
            Graphics.Box("Background", root, Center, Vector2.zero, root.sizeDelta, new Color(0.02f, 0.04f, 0.06f));
        }

        protected TMP_Text Label(string name, float x, float y, float width, float height, float size,
            Color color, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var text = Graphics.Text(name, Root, Center, new Vector2(x, y), new Vector2(width, height),
                "", size, color, align, font);
            text.richText = false;
            text.enableAutoSizing = true;
            text.fontSizeMax = size;
            text.fontSizeMin = Mathf.Min(9, size);
            text.overflowMode = TextOverflowModes.Ellipsis;
            return text;
        }

        internal abstract void Refresh(Aircraft aircraft);
    }

    internal sealed class StoresPage : InstrumentPage
    {
        private static readonly AccessTools.FieldRef<Weapon, Hardpoint> GetHardpoint =
            AccessTools.FieldRefAccess<Weapon, Hardpoint>("hardpoint");
        private readonly TMP_Text selection;
        private readonly List<TMP_Text> rows = new List<TMP_Text>();
        private readonly SortedDictionary<int, int> ammoByPylon = new SortedDictionary<int, int>();
        private readonly int columns;

        internal StoresPage(RectTransform root, TMP_FontAsset font) : base(root, font)
        {
            columns = Mathf.Max(1, Mathf.FloorToInt(Width / 225));
            Label("Title", 0, 131, Width - 16, 24, 17, Cyan).text = "SMS  /  STORES";
            selection = Label("Selection", 0, 104, Width - 16, 24, 17, Color.white);
            Graphics.Box("Rule", Root, Center, new Vector2(0, 87), new Vector2(Width - 20, 1), Dim);
        }

        internal override void Refresh(Aircraft aircraft)
        {
            var selected = aircraft.weaponManager ? aircraft.weaponManager.currentWeaponStation : null;
            selection.text = selected?.WeaponInfo
                ? NameOf(selected.WeaponInfo) + "   " + Status(selected, aircraft)
                : "NO WEAPON SELECTED";

            int count = 0;
            if (aircraft.weaponStations != null)
            {
                foreach (var station in aircraft.weaponStations)
                {
                    if (station == null || !station.WeaponInfo || station.WeaponInfo.hideInDisplay)
                        continue;
                    string name = NameOf(station.WeaponInfo);
                    string status = Status(station, aircraft);
                    ammoByPylon.Clear();
                    if (station.Weapons != null)
                    {
                        foreach (var weapon in station.Weapons)
                        {
                            if (!weapon)
                                continue;
                            int pylon = GetHardpoint(weapon)?.HardpointIndex ?? -1;
                            ammoByPylon.TryGetValue(pylon, out int ammo);
                            ammoByPylon[pylon] = ammo + weapon.GetAmmoTotal();
                        }
                    }
                    if (ammoByPylon.Count == 0)
                        ammoByPylon[-1] = station.Ammo;
                    foreach (var pair in ammoByPylon)
                    {
                        string label = pair.Key < 0 ? "--" : (pair.Key + 1).ToString("00");
                        string state = pair.Value == 0 && !station.Reloading ? "EMPTY" : status;
                        SetRow(count++, station == selected, label, name, pair.Value, state);
                    }
                }
            }

            int perColumn = Mathf.Max(1, Mathf.CeilToInt((float)count / columns));
            float spacing = Mathf.Min(28, 224f / perColumn);
            float columnWidth = Width / columns;
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                row.gameObject.SetActive(i < count);
                if (i >= count)
                    continue;
                row.rectTransform.sizeDelta = new Vector2(columnWidth - 16, spacing);
                row.rectTransform.anchoredPosition = new Vector2(
                    -Width / 2 + (i / perColumn + 0.5f) * columnWidth, 83 - (i % perColumn + 0.5f) * spacing);
            }
        }

        private void SetRow(int index, bool active, string pylon, string name, int ammo, string status)
        {
            if (index == rows.Count)
                rows.Add(Label("Store", 0, 0, Width, 22, 16, Dim, TextAlignmentOptions.Left));
            var row = rows[index];
            row.color = active ? Cyan : Dim;
            row.text = (active ? "> " : "  ") + pylon + "   " + name + "   x" + ammo + "   " + status;
        }

        private static string NameOf(WeaponInfo info) =>
            string.IsNullOrEmpty(info.shortName) ? info.weaponName : info.shortName;

        private static string Status(WeaponStation station, Aircraft aircraft)
        {
            if (station.Reloading) return "RLD";
            return station.SafetyIsOn(aircraft) ? "SAFE" : "ARMED";
        }
    }

    internal sealed class NavigationPage : InstrumentPage
    {
        private readonly TMP_Text heading;
        private readonly TMP_Text destination;
        private readonly TMP_Text course;
        private readonly TMP_Text left;
        private readonly TMP_Text right;
        private readonly RectTransform rose;
        private readonly RectTransform pointer;
        private readonly RectTransform track;

        internal NavigationPage(RectTransform root, TMP_FontAsset font) : base(root, font)
        {
            heading = Label("Heading", 0, 133, Width - 12, 24, 18, Color.white);
            var center = new Vector2(0, 38);
            rose = Graphics.At("Compass", root, Center, center, new Vector2(152, 152));
            Graphics.Shape("Ring", rose, Center, Vector2.zero, 152, PortalShape.RingFine, Dim);
            string[] marks = { "N", "3", "6", "E", "12", "15", "S", "21", "24", "W", "30", "33" };
            for (int i = 0; i < 36; i++)
            {
                float angle = i * 10f;
                var direction = new Vector2(Mathf.Sin(angle * Mathf.Deg2Rad), Mathf.Cos(angle * Mathf.Deg2Rad));
                Graphics.Line("Tick", rose, direction * 75, direction * (i % 3 == 0 ? 67 : 71), 1.4f, Dim);
                if (i % 3 == 0)
                    Graphics.Text("Bearing", rose, Center, direction * 56, new Vector2(23, 17),
                        marks[i / 3], 13, Color.white, TextAlignmentOptions.Center, font);
            }
            pointer = Graphics.At("Base bearing", root, Center, center, Vector2.zero);
            Graphics.Line("Needle", pointer, new Vector2(0, -35), new Vector2(0, 43), 2, Cyan);
            Graphics.Line("Tip L", pointer, new Vector2(-6, 33), new Vector2(0, 43), 2, Cyan);
            Graphics.Line("Tip R", pointer, new Vector2(6, 33), new Vector2(0, 43), 2, Cyan);
            track = Graphics.At("Track", root, Center, center, Vector2.zero);
            Graphics.Shape("Bug", track, Center, new Vector2(0, 75), 10, PortalShape.Diamond, Color.green);
            Graphics.Shape("Aircraft", root, Center, center, 23, PortalShape.PlayerArrow, Color.white);
            destination = Label("Airbase", 0, -54, Width - 16, 20, 15, Cyan);
            course = Label("Course", 0, -75, Width - 16, 20, 15, Cyan);
            left = Label("Speed", -Width / 4, -113, Width / 2 - 8, 60, 14, Color.white);
            right = Label("Altitude", Width / 4, -113, Width / 2 - 8, 60, 14, Color.white);
        }

        internal override void Refresh(Aircraft aircraft)
        {
            var position = aircraft.transform.position;
            var velocity = aircraft.rb ? aircraft.rb.linearVelocity : Vector3.zero;
            float hdg = Bearing(aircraft.transform.forward);
            float trk = Bearing(velocity);
            bool moving = velocity.x * velocity.x + velocity.z * velocity.z > 1;
            rose.localRotation = Quaternion.Euler(0, 0, hdg);
            track.gameObject.SetActive(moving);
            track.localRotation = Quaternion.Euler(0, 0, hdg - trk);
            heading.text = "HSI    HDG " + Degrees(hdg) + "    TRK " + (moving ? Degrees(trk) : "---");

            var hq = aircraft.NetworkHQ;
            string nearest = null;
            float distanceSquared = float.PositiveInfinity;
            float bearing = 0;
            if (hq)
            {
                foreach (var pair in FactionRegistry.airbaseLookup)
                {
                    var airbase = pair.Value;
                    if (!airbase || !airbase.center || airbase.disabled || airbase.CurrentHQ != hq ||
                        airbase.runways == null || airbase.runways.Length == 0)
                        continue;
                    var delta = airbase.center.position - position;
                    delta.y = 0;
                    if (delta.sqrMagnitude >= distanceSquared)
                        continue;
                    distanceSquared = delta.sqrMagnitude;
                    bearing = Bearing(delta);
                    nearest = airbase.SavedAirbase?.DisplayName;
                    if (string.IsNullOrEmpty(nearest))
                        nearest = pair.Key;
                }
            }
            pointer.gameObject.SetActive(nearest != null);
            pointer.localRotation = Quaternion.Euler(0, 0, hdg - bearing);
            destination.text = nearest ?? "NO AIRBASE";
            course.text = nearest == null ? "" :
                "BRG " + Degrees(bearing) + "    DIST " + UnitConverter.DistanceReading(Mathf.Sqrt(distanceSquared));
            left.text = "SPD " + UnitConverter.SpeedReading(aircraft.speed) +
                "\nVS " + UnitConverter.ClimbRateReading(velocity.y) +
                "\nFUEL " + Mathf.RoundToInt(aircraft.GetFuelLevel() * 100) + "%";
            right.text = "ALT " + UnitConverter.AltitudeReading(position.y - Datum.LocalSeaY) +
                "\nRALT " + UnitConverter.AltitudeReading(aircraft.radarAlt);
        }

        private static float Bearing(Vector3 vector) =>
            Mathf.Repeat(Mathf.Atan2(vector.x, vector.z) * Mathf.Rad2Deg, 360);

        private static string Degrees(float value) => (Mathf.RoundToInt(value) % 360).ToString("000");
    }
}
