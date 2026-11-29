using BepInEx.Configuration;
using UnityEngine;

namespace CnoCustomMfd
{
    internal sealed class PageSettings
    {
        internal readonly ConfigEntry<FloatingPage> Page;
        private readonly ConfigEntry<float> x;
        private readonly ConfigEntry<float> y;
        private readonly ConfigEntry<float> width;
        private readonly ConfigEntry<float> height;
        private readonly MenuText menu;
        internal const float MinSize = 0.05f;

        internal PageSettings(ConfigFile config, MenuText menu, int index)
        {
            this.menu = menu;
            string section = "03 窗口 " + (index + 1);
            var category = (section, "03 Window " + (index + 1));
            Page = config.Bind(section, "Page", FloatingPage.Off,
                menu.Describe(category, 50, ("显示页面", "Page"),
                    ("选择此窗口显示的页面。", "Choose the page to show in this window."),
                    draw: DrawPage));
            x = Percent(config, category, "X", ("左边位置 (%)", "Left (%)"), 3 + index % 4 * 24, 0, 40);
            y = Percent(config, category, "Y", ("上边位置 (%)", "Top (%)"), index < 4 ? 72 : 4, 0, 30);
            width = Percent(config, category, "Width", ("宽度 (%)", "Width (%)"), 20, 5, 20);
            height = Percent(config, category, "Height", ("高度 (%)", "Height (%)"), 24, 5, 10);
        }

        private ConfigEntry<float> Percent(ConfigFile config, (string Section, string English) category,
            string key, (string, string) name, float initial, float min, int order) =>
            config.Bind(category.Section, key, initial, menu.Describe(category, order, name,
                ("以屏幕尺寸的百分比计。", "Percentage of the screen dimension."),
                new AcceptableValueRange<float>(min, 100)));

        private void DrawPage(ConfigEntryBase _)
        {
            string[] pages = { menu.Pick("关闭", "Off"), "TSD", "RADAR", "RWR", "EOTS", "SMS", "NAV", "HSI" };
            var selected = (FloatingPage)GUILayout.SelectionGrid((int)Page.Value, pages, 4);
            if (selected != Page.Value)
                Page.Value = selected;
        }

        internal Rect Bounds => Fit(new Rect(x.Value / 100, y.Value / 100, width.Value / 100, height.Value / 100));

        internal static Rect Fit(Rect bounds)
        {
            bounds.width = Mathf.Clamp(bounds.width, MinSize, 1);
            bounds.height = Mathf.Clamp(bounds.height, MinSize, 1);
            bounds.x = Mathf.Clamp(bounds.x, 0, 1 - bounds.width);
            bounds.y = Mathf.Clamp(bounds.y, 0, 1 - bounds.height);
            return bounds;
        }

        internal void Store(Rect bounds)
        {
            x.Value = Percent(bounds.x);
            y.Value = Percent(bounds.y);
            width.Value = Percent(bounds.width);
            height.Value = Percent(bounds.height);
        }

        private static float Percent(float value) => Mathf.Round(value * 1000) / 10;
    }

    internal sealed class LayoutEditor
    {
        private readonly ConfigFile config;
        private readonly MenuText menu;
        private readonly PageSettings[] slots;
        private int selected = -1;
        private bool resizing;
        private Vector2 startMouse;
        private Rect start;
        private Rect preview;
        private int lastDrawFrame;

        internal LayoutEditor(ConfigFile config, MenuText menu, PageSettings[] slots)
        {
            this.config = config;
            this.menu = menu;
            this.slots = slots;
        }

        internal bool Dragging => selected >= 0 && Time.frameCount - lastDrawFrame <= 2;
        internal Rect Bounds(int index) => Dragging && index == selected ? preview : slots[index].Bounds;

        internal void Draw(ConfigEntryBase _)
        {
            GUILayout.Label(menu.Pick("请先在「窗口」中选择页面。拖动窗口来移动，拖右下角来调整大小。",
                "Choose a page under Window first. Drag a window to move it or drag its bottom-right corner to resize."));
            var area = GUILayoutUtility.GetRect(160, 180, GUILayout.ExpandWidth(true));
            var e = Event.current;
            int control = GUIUtility.GetControlID(FocusType.Passive);
            if (selected >= 0 && !Dragging)
            {
                selected = -1;
                if (GUIUtility.hotControl == control)
                    GUIUtility.hotControl = 0;
            }
            lastDrawFrame = Time.frameCount;
            if (e.type == EventType.Layout)
                return;

            float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
            float w = Mathf.Min(area.width, area.height * aspect);
            var screen = new Rect(area.center.x - w / 2, area.y, w, w / aspect);
            if (screen.width < 1 || screen.height < 1)
                return;
            if (Dragging && GUIUtility.hotControl != control)
                selected = -1;

            if (e.type == EventType.MouseDown && e.button == 0 && screen.Contains(e.mousePosition))
            {
                for (int i = slots.Length - 1; i >= 0; i--)
                {
                    if (slots[i].Page.Value == FloatingPage.Off)
                        continue;
                    Rect bounds = Pixels(screen, slots[i].Bounds);
                    if (!bounds.Contains(e.mousePosition))
                        continue;
                    selected = i;
                    resizing = Handle(bounds).Contains(e.mousePosition);
                    startMouse = e.mousePosition;
                    start = preview = slots[i].Bounds;
                    GUIUtility.hotControl = control;
                    e.Use();
                    break;
                }
            }
            else if (Dragging && e.type == EventType.MouseDrag)
            {
                Vector2 offset = e.mousePosition - startMouse;
                offset = new Vector2(offset.x / screen.width, offset.y / screen.height);
                if (resizing)
                {
                    preview.width = Mathf.Clamp(start.width + offset.x, PageSettings.MinSize, 1 - start.x);
                    preview.height = Mathf.Clamp(start.height + offset.y, PageSettings.MinSize, 1 - start.y);
                }
                else
                {
                    preview.position = start.position + offset;
                    preview = PageSettings.Fit(preview);
                }
                e.Use();
            }
            else if (Dragging && e.type == EventType.MouseUp)
            {
                bool autosave = config.SaveOnConfigSet;
                try
                {
                    config.SaveOnConfigSet = false;
                    slots[selected].Store(preview);
                    config.Save();
                }
                finally
                {
                    config.SaveOnConfigSet = autosave;
                    selected = -1;
                    GUIUtility.hotControl = 0;
                }
                e.Use();
            }

            if (e.type != EventType.Repaint)
                return;
            Fill(screen, new Color(0.06f, 0.08f, 0.10f));
            for (int i = 0; i < slots.Length; i++)
            {
                var page = slots[i].Page.Value;
                if (page == FloatingPage.Off)
                    continue;
                Rect bounds = Pixels(screen, Bounds(i));
                Fill(bounds, i == selected ? new Color(0.13f, 0.44f, 0.57f) : new Color(0.14f, 0.27f, 0.35f));
                GUI.Label(bounds, (i + 1) + " " + page);
                Fill(Handle(bounds), new Color(0.54f, 0.85f, 0.91f));
            }
        }

        private static Rect Pixels(Rect screen, Rect bounds) => new Rect(
            screen.x + bounds.x * screen.width, screen.y + bounds.y * screen.height,
            bounds.width * screen.width, bounds.height * screen.height);

        private static Rect Handle(Rect bounds) => new Rect(bounds.xMax - 7, bounds.yMax - 7, 7, 7);

        private static void Fill(Rect rect, Color color)
        {
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }
    }
}
