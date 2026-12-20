using System;
using System.Collections.Generic;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CnoCustomMfd
{
    // Only the F5 Image uses this override. WeaponInfo and the stock HUD keep
    // their original sprites. A null cache entry means "use the original".
    internal sealed class WeaponIconMask
    {
        private readonly Dictionary<Sprite, Sprite> cache = new Dictionary<Sprite, Sprite>();
        private Sprite current;

        internal void Update(Image icon, ManualLogSource log)
        {
            if (!icon || !icon.isActiveAndEnabled) return;
            var source = icon.sprite;
            if (ReferenceEquals(source, current)) return;
            current = source;
            icon.overrideSprite = null;
            if (!source) return;
            if (!cache.TryGetValue(source, out var mask))
            {
                try { mask = Create(source); }
                catch (Exception ex)
                {
                    log?.LogWarning("Keeping original F5 weapon icon " + source.name + ": " + ex.Message);
                }
                cache[source] = mask;
            }
            if (mask) icon.overrideSprite = mask;
        }

        private static Sprite Create(Sprite source)
        {
            // Imported textures can be GPU-only. Read just the sprite's region
            // once, bounded to twice the HUD icon's displayed width.
            var texture = source.texture;
            if (!texture || (source.packed && source.packingRotation != SpritePackingRotation.None))
                return null;
            var area = source.textureRect;
            if (area.width < 2 || area.height < 2) return null;
            float scale = Mathf.Min(1f, 256f / Mathf.Max(area.width, area.height));
            int w = Mathf.Max(2, Mathf.RoundToInt(area.width * scale));
            int h = Mathf.Max(2, Mathf.RoundToInt(area.height * scale));
            var previous = RenderTexture.active;
            var target = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Texture2D copy = null;
            try
            {
                Graphics.Blit(texture, target,
                    new Vector2(area.width / texture.width, area.height / texture.height),
                    new Vector2(area.x / texture.width, area.y / texture.height));
                RenderTexture.active = target;
                copy = new Texture2D(w, h, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                var pixels = copy.GetPixels32();
                if (!RemoveBlackBackground(pixels, w, h)) return null;
                copy.SetPixels32(pixels);
                copy.wrapMode = TextureWrapMode.Clamp;
                copy.Apply(false, true);
                var sprite = Sprite.Create(copy, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f),
                    source.pixelsPerUnit, 0, SpriteMeshType.FullRect);
                if (sprite) copy = null; // Released with the cached sprite.
                return sprite;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                if (copy) Object.Destroy(copy);
            }
        }

        internal static bool RemoveBlackBackground(Color32[] pixels, int width, int height)
        {
            int darkBorder = 0;
            bool hasInk = false;
            for (int i = 0; i < pixels.Length; i++)
            {
                var p = pixels[i];
                int level = Math.Max(p.r, Math.Max(p.g, p.b));
                if (p.a > 32 && level > 48) hasInk = true;
                if (p.a >= 240 && level <= 20 && (i < width || i >= pixels.Length - width ||
                    i % width == 0 || i % width == width - 1)) darkBorder++;
            }
            if (!hasInk || darkBorder * 3 < (width + height - 2) * 4) return false;

            // Use line brightness as coverage, preserving antialiasing and tint.
            for (int i = 0; i < pixels.Length; i++)
            {
                var p = pixels[i];
                int level = Math.Max(p.r, Math.Max(p.g, p.b));
                pixels[i] = level <= 8 ? new Color32(255, 255, 255, 0) :
                    new Color32((byte)(p.r * 255 / level), (byte)(p.g * 255 / level),
                        (byte)(p.b * 255 / level), (byte)((p.a * level + 127) / 255));
            }
            return true;
        }

        internal void Clear()
        {
            current = null;
            foreach (var mask in cache.Values)
            {
                if (!mask) continue;
                Object.Destroy(mask.texture);
                Object.Destroy(mask);
            }
            cache.Clear();
        }
    }
}
