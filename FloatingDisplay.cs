using System;
using BepInEx.Logging;
using CnoEvil.Components;
using CnoEvil.Config;
using CnoEvil.Core;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CnoCustomMfd
{
    internal sealed class FloatingDisplay
    {
        private static readonly AccessTools.FieldRef<TacScreenPortalMFD, Canvas> HostCanvas =
            AccessTools.FieldRefAccess<TacScreenPortalMFD, Canvas>("_canvas");
        private static readonly AccessTools.FieldRef<TacScreenPortalMFD, TMP_FontAsset> HostFont =
            AccessTools.FieldRefAccess<TacScreenPortalMFD, TMP_FontAsset>("_font");
        private readonly Transform owner;
        private readonly PageSettings[] settings;
        private readonly LayoutEditor editor;
        private readonly DisplayRanges ranges;
        private readonly ManualLogSource log;
        private readonly PageWindow[] windows;
        private Aircraft aircraft;
        private Canvas canvas;
        private CanvasGroup group;
        private TacScreenPortalMFD host;

        internal FloatingDisplay(Transform owner, PageSettings[] settings, LayoutEditor editor, DisplayRanges ranges, ManualLogSource log)
        {
            this.owner = owner;
            this.settings = settings;
            this.editor = editor;
            this.ranges = ranges;
            this.log = log;
            windows = new PageWindow[settings.Length];
        }

        internal void Update(Aircraft current, bool visible, float opacity)
        {
            if (aircraft != current || (!current && canvas))
            {
                Dispose();
                aircraft = current;
            }

            if (!visible)
            {
                if (canvas) canvas.enabled = false;
                return;
            }
            if (!canvas)
            {
                if (!Array.Exists(settings, slot => slot.Page.Value != FloatingPage.Off))
                    return;
                CreateCanvas();
            }
            canvas.enabled = true;
            group.alpha = opacity;

            for (int i = 0; i < windows.Length; i++)
            {
                var type = settings[i].Page.Value;
                if (type == FloatingPage.Off)
                {
                    windows[i]?.Dispose();
                    windows[i] = null;
                    continue;
                }

                if (windows[i] == null)
                    windows[i] = new PageWindow(host, i, log);
                windows[i].Update(type, editor.Bounds(i), editor.Dragging, ranges);
            }
        }

        private void CreateCanvas()
        {
            // ScreenSpaceOverlay canvases are roots. Keep the lightweight page host on a child.
            var root = new GameObject("CNO Custom MFD", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            Object.DontDestroyOnLoad(root);
            root.layer = 5;
            canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            group = root.GetComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;

            var context = new GameObject("CNO page context");
            context.transform.SetParent(owner, false);
            context.SetActive(false);
            // Do not initialize this component as a physical TacScreen. It only supplies
            // aircraft data, font, and UI layer for CNO's existing page implementations.
            host = context.AddComponent<TacScreenPortalMFD>();
            host.enabled = false;
            CockpitPatches.PortalAircraft(host) = aircraft;
            HostCanvas(host) = canvas;
            HostFont(host) = HudFont.Get();
            context.SetActive(true);
        }

        internal void Dispose()
        {
            for (int i = 0; i < windows.Length; i++)
            {
                windows[i]?.Dispose();
                windows[i] = null;
            }
            if (canvas)
            {
                canvas.enabled = false;
                Object.Destroy(canvas.gameObject);
            }
            if (host)
                Object.Destroy(host.gameObject);
            canvas = null;
            host = null;
            aircraft = null;
        }

        private sealed class PageWindow
        {
            private const float LogicalHeight = 296;
            private readonly TacScreenPortalMFD host;
            private readonly ManualLogSource log;
            private readonly RectTransform rect;
            private RectTransform content;
            private PortalPage page;
            private InstrumentPage instrument;
            private CameraFeed feed;
            private FloatingPage shown;
            private float logicalWidth;
            private float nextTick;
            private float autoRadarKm;
            private bool failed;

            internal PageWindow(TacScreenPortalMFD host, int index, ManualLogSource log)
            {
                this.host = host;
                this.log = log;
                rect = NewRect("CNO floating window " + (index + 1), HostCanvas(host).transform);
            }

            internal void Update(FloatingPage type, Rect bounds, bool dragging, DisplayRanges ranges)
            {
                float width = Mathf.Max(1, bounds.width * Screen.width);
                float height = Mathf.Max(1, bounds.height * Screen.height);
                float requestedWidth = Mathf.Clamp(LogicalHeight * width / height, 260, 1000);
                rect.anchorMin = new Vector2(bounds.xMin, 1 - bounds.yMax);
                rect.anchorMax = new Vector2(bounds.xMax, 1 - bounds.yMin);
                rect.offsetMin = rect.offsetMax = Vector2.zero;

                if (shown != type)
                    failed = false;
                if (failed)
                    return;

                try
                {
                    if (shown != type || (!dragging && Mathf.Abs(logicalWidth - requestedWidth) >= 2))
                        Build(type, requestedWidth);
                    float scale = Mathf.Min(width / logicalWidth, height / LogicalHeight);
                    content.localScale = new Vector3(scale, scale, 1);
                    bool refresh = ranges.Apply(type, page, autoRadarKm);

                    float now = Time.time;
                    if (refresh || now >= nextTick)
                    {
                        nextTick = now + 0.1f;
                        page?.Tick(now);
                        instrument?.Refresh(host.Aircraft);
                    }
                    page?.FrameTick();
                    feed?.Update(host.Aircraft);
                }
                catch (Exception ex)
                {
                    failed = true;
                    shown = type;
                    ClearPage();
                    log.LogWarning("Floating page " + type + " on " + host.Aircraft.name + ": " + ex);
                }
            }

            private void Build(FloatingPage type, float width)
            {
                var previous = shown == type ? page : null;
                var previousContent = content;
                var previousPage = page;
                page = null;
                instrument = null;
                feed = null;
                logicalWidth = width;
                shown = type;
                nextTick = float.NegativeInfinity;
                content = NewRect("Content", rect);
                content.sizeDelta = new Vector2(width, LogicalHeight);
                try
                {
                    if (type == FloatingPage.EOTS)
                    {
                        feed = new CameraFeed(content, host.Font);
                        return;
                    }

                    // CNO 1.1.7.1 retired SMS and HSI. Keep the saved window names and
                    // render those instruments locally without taking over a cockpit slot.
                    if (type == FloatingPage.SMS)
                    {
                        instrument = new StoresPage(content, host.Font);
                        return;
                    }
                    if (type == FloatingPage.HSI)
                    {
                        instrument = new NavigationPage(content, host.Font);
                        return;
                    }

                    if (!Enum.TryParse(type.ToString(), out CnoEvilConfig.PortalMFDPage id))
                        throw new NotSupportedException("CNO-EVIL does not provide " + type);
                    page = host.CreateHmdPage(id, content, width, LogicalHeight);
                    if (page == null)
                        throw new InvalidOperationException("CNO did not supply this page.");
                    page.SetVisible(true);
                    // Range pages use our settings. OnShow determines the radar
                    // default for this aircraft before any manual override.
                    if (previous != null && !(page is PortalPageRadar) && !(page is PortalPagePlan))
                        page.TakeState(previous);
                    page.OnShow();
                    if (type == FloatingPage.RADAR)
                        autoRadarKm = page.RangeState;
                }
                finally
                {
                    previousPage?.Dispose();
                    if (previousContent)
                    {
                        previousContent.gameObject.SetActive(false);
                        Object.Destroy(previousContent.gameObject);
                    }
                }
            }

            private void ClearPage()
            {
                page?.Dispose();
                page = null;
                instrument = null;
                feed = null;
                if (content)
                {
                    content.gameObject.SetActive(false);
                    Object.Destroy(content.gameObject);
                }
                content = null;
            }

            internal void Dispose()
            {
                ClearPage();
                if (rect)
                    Object.Destroy(rect.gameObject);
            }
        }

        private sealed class CameraFeed
        {
            private static readonly AccessTools.FieldRef<TargetCam, Camera> TargetCamera =
                AccessTools.FieldRefAccess<TargetCam, Camera>("cam");
            private readonly RawImage image;
            private readonly AspectRatioFitter aspect;
            private readonly TMP_Text status;

            internal CameraFeed(RectTransform content, TMP_FontAsset font)
            {
                content.gameObject.AddComponent<Image>().color = new Color(0.03f, 0.04f, 0.05f);

                var video = NewRect("Camera image", content);
                video.anchorMin = new Vector2(0.02f, 0.02f);
                video.anchorMax = new Vector2(0.98f, 0.89f);
                video.offsetMin = video.offsetMax = Vector2.zero;
                var picture = NewRect("Video", video);
                image = picture.gameObject.AddComponent<RawImage>();
                image.raycastTarget = false;
                aspect = picture.gameObject.AddComponent<AspectRatioFitter>();
                aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;

                status = AddLabel(video, font, "CAM OFF", 19);
                var title = AddLabel(content, font, "EOTS", 15).rectTransform;
                title.anchorMin = new Vector2(0, 0.89f);
                title.anchorMax = Vector2.one;
            }

            internal void Update(Aircraft aircraft)
            {
                var targeting = aircraft.targetCam;
                var camera = targeting ? TargetCamera(targeting) : null;
                var texture = camera && camera.isActiveAndEnabled ? camera.targetTexture : null;
                image.enabled = texture;
                if (image.texture != texture)
                {
                    image.texture = texture;
                    if (texture)
                        aspect.aspectRatio = (float)texture.width / texture.height;
                }
                status.enabled = !texture;
                status.text = !targeting ? "NO CAMERA" : camera && camera.isActiveAndEnabled ? "NO VIDEO" : "CAM OFF";
            }

            private static TMP_Text AddLabel(RectTransform parent, TMP_FontAsset font, string text, float size)
            {
                var rect = NewRect(text, parent);
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
                if (font) label.font = font;
                label.fontSize = size;
                label.alignment = TextAlignmentOptions.Center;
                label.raycastTarget = false;
                label.text = text;
                return label;
            }
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var element = new GameObject(name, typeof(RectTransform));
            element.layer = parent.gameObject.layer;
            var rect = (RectTransform)element.transform;
            rect.SetParent(parent, false);
            return rect;
        }
    }
}
