using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.TextCore;
using UnityEngine.TextCore.LowLevel;
using TMPro;

/// <summary>
/// Paints one line of text into a straight-alpha texture the picture stack can sample.
/// Missing glyphs come from the system face so a Latin display font can still hold Cyrillic.
/// </summary>
public static class TextRaster
{
    public const int StageSize = 168;
    const int MaxWidth = 2048;

    public static bool Bake(Font font, Font fallback, string text, Color ink, out Texture2D texture, out Color32[] pixels, out float aspect)
    {
        texture = null;
        pixels = null;
        aspect = 1f;
        if (font == null || string.IsNullOrWhiteSpace(text))
            return false;

        int size = StageSize;
        if (!Measure(font, fallback, text, size, out float minX, out float maxX, out float minY, out float maxY))
            return false;
        float width = maxX - minX;
        if (width > MaxWidth - 80f)
        {
            size = Mathf.Max(28, Mathf.FloorToInt(StageSize * (MaxWidth - 80f) / Mathf.Max(1f, width)));
            if (!Measure(font, fallback, text, size, out minX, out maxX, out minY, out maxY))
                return false;
            width = maxX - minX;
        }

        float height = Mathf.Max(1f, maxY - minY);
        int pad = Mathf.Clamp(Mathf.RoundToInt(Mathf.Max(18f, size * 0.22f)), 12, 96);
        int texW = Mathf.Clamp(Mathf.CeilToInt(width) + pad * 2, 8, 4096);
        int texH = Mathf.Clamp(Mathf.CeilToInt(height) + pad * 2, 8, 2048);

        var plate = new Color32[texW * texH];
        if (!Stamp(font, fallback, text, size, ink, plate, texW, texH, pad, minX, minY))
            return false;

        texture = new Texture2D(texW, texH, TextureFormat.RGBA32, false)
        {
            name = "TextPlate",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        texture.SetPixels32(plate);
        texture.Apply(false, false);
        pixels = plate;
        aspect = texH > 0 ? (float)texW / texH : 1f;
        return true;
    }

    static bool Measure(Font font, Font fallback, string text, int size, out float minX, out float maxX, out float minY, out float maxY)
    {
        minX = 0f;
        maxX = 0f;
        minY = 0f;
        maxY = 0f;
        font.RequestCharactersInTexture(text, size, FontStyle.Normal);
        if (fallback != null && fallback != font)
            fallback.RequestCharactersInTexture(text, size, FontStyle.Normal);

        float pen = 0f;
        bool any = false;
        for (int i = 0; i < text.Length; i++)
        {
            if (!Glyph(font, fallback, text[i], size, out CharacterInfo info))
            {
                pen += size * 0.34f;
                continue;
            }
            float x0 = pen + info.minX;
            float x1 = pen + info.maxX;
            if (!any)
            {
                minX = x0;
                maxX = x1;
                minY = info.minY;
                maxY = info.maxY;
                any = true;
            }
            else
            {
                minX = Mathf.Min(minX, x0);
                maxX = Mathf.Max(maxX, x1);
                minY = Mathf.Min(minY, info.minY);
                maxY = Mathf.Max(maxY, info.maxY);
            }
            pen += info.advance;
        }
        if (!any)
            return false;
        if (maxX < minX + 1f)
            maxX = minX + size * 0.5f;
        if (maxY < minY + 1f)
            maxY = minY + size;
        return true;
    }

    static bool Stamp(Font font, Font fallback, string text, int size, Color ink, Color32[] plate, int texW, int texH, int pad, float minX, float minY)
    {
        Color32[] primaryPx = null;
        int paw = 0, pah = 0;
        Color32[] fallbackPx = null;
        int faw = 0, fah = 0;
        if (font != null && font.material != null && font.material.mainTexture != null)
            CopyAtlas(font.material.mainTexture, out primaryPx, out paw, out pah);
        if (fallback != null && fallback != font && fallback.material != null && fallback.material.mainTexture != null)
            CopyAtlas(fallback.material.mainTexture, out fallbackPx, out faw, out fah);
        if (primaryPx == null && fallbackPx == null)
            return false;

        byte ir = (byte)Mathf.RoundToInt(Mathf.Clamp01(ink.r) * 255f);
        byte ig = (byte)Mathf.RoundToInt(Mathf.Clamp01(ink.g) * 255f);
        byte ib = (byte)Mathf.RoundToInt(Mathf.Clamp01(ink.b) * 255f);
        float pen = 0f;
        bool any = false;
        for (int i = 0; i < text.Length; i++)
        {
            char ch = text[i];
            CharacterInfo info = default;
            bool fromPrimary = font != null && font.GetCharacterInfo(ch, out info, size, FontStyle.Normal);
            bool fromFallback = !fromPrimary && fallback != null && fallback.GetCharacterInfo(ch, out info, size, FontStyle.Normal);
            if (!fromPrimary && !fromFallback)
            {
                pen += size * 0.34f;
                continue;
            }
            Color32[] atlas = fromPrimary ? primaryPx : fallbackPx;
            int aw = fromPrimary ? paw : faw;
            int ah = fromPrimary ? pah : fah;
            if (atlas != null && BlitGlyph(atlas, aw, ah, info, plate, texW, texH, pad + pen - minX, pad - minY, ir, ig, ib))
                any = true;
            pen += info.advance;
        }
        return any;
    }

    static bool BlitGlyph(Color32[] atlas, int aw, int ah, CharacterInfo info, Color32[] plate, int texW, int texH, float destX, float destY, byte ir, byte ig, byte ib)
    {
        float u0 = info.uvBottomLeft.x;
        float v0 = info.uvBottomLeft.y;
        float u1 = info.uvTopRight.x;
        float v1 = info.uvTopRight.y;
        if (Mathf.Abs(u1 - u0) < 0.00001f || Mathf.Abs(v1 - v0) < 0.00001f)
            return false;

        int x0 = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(u0, u1) * aw), 0, aw - 1);
        int x1 = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(u0, u1) * aw), x0 + 1, aw);
        int y0 = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(v0, v1) * ah), 0, ah - 1);
        int y1 = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(v0, v1) * ah), y0 + 1, ah);
        int gw = x1 - x0;
        int gh = y1 - y0;
        int dx = Mathf.RoundToInt(destX + info.minX);
        int dy = Mathf.RoundToInt(destY + info.minY);
        bool flipV = info.uvBottomLeft.y > info.uvTopRight.y;

        for (int row = 0; row < gh; row++)
        {
            int py = dy + row;
            if (py < 0 || py >= texH)
                continue;
            int sy = flipV ? y1 - 1 - row : y0 + row;
            for (int col = 0; col < gw; col++)
            {
                int px = dx + col;
                if (px < 0 || px >= texW)
                    continue;
                Color32 sample = atlas[x0 + col + sy * aw];
                byte cover = sample.a;
                if (cover < 4 && sample.r > cover)
                    cover = sample.r;
                if (cover < 4)
                    continue;
                int index = px + py * texW;
                Color32 have = plate[index];
                if (cover <= have.a)
                    continue;
                plate[index] = new Color32(ir, ig, ib, cover);
            }
        }
        return true;
    }

    static bool Glyph(Font font, Font fallback, char ch, int size, out CharacterInfo info)
    {
        if (font != null && font.GetCharacterInfo(ch, out info, size, FontStyle.Normal))
            return true;
        if (fallback != null && fallback != font && fallback.GetCharacterInfo(ch, out info, size, FontStyle.Normal))
            return true;
        info = default;
        return false;
    }

    static bool CopyAtlas(Texture atlas, out Color32[] pixels, out int width, out int height)
    {
        pixels = null;
        width = atlas.width;
        height = atlas.height;
        if (width < 2 || height < 2)
            return false;
        var rt = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        Graphics.Blit(atlas, rt);
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var copy = new Texture2D(width, height, TextureFormat.RGBA32, false);
        copy.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        copy.Apply(false, false);
        pixels = copy.GetPixels32();
        UnityEngine.Object.Destroy(copy);
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);
        return pixels != null && pixels.Length == width * height;
    }

    /// <summary>
    /// Family and style from a font file. Null when the file is not a face we can read.
    /// </summary>
    public static string FamilyName(string path)
    {
        if (string.IsNullOrEmpty(path))
            return null;
        bool loaded = false;
        try
        {
            if (FontEngine.InitializeFontEngine() != FontEngineError.Success)
                return null;
            if (FontEngine.LoadFontFace(path, 48) != FontEngineError.Success)
                return null;
            loaded = true;
            FaceInfo info = FontEngine.GetFaceInfo();
            FontEngine.UnloadFontFace();
            loaded = false;
            return NiceName(info.familyName, info.styleName);
        }
        catch (Exception)
        {
            if (loaded)
            {
                try { FontEngine.UnloadFontFace(); }
                catch (Exception) { }
            }
            return null;
        }
    }

    /// <summary>
    /// One line from a font file. padPixels below 0 uses the same margin as a bundled face.
    /// Missing letters come from fallback.
    /// </summary>
    public static bool BakeFile(string path, Font fallback, string text, Color ink, int bodySize, int padPixels, out Texture2D texture, out Color32[] pixels, out float aspect)
    {
        texture = null;
        pixels = null;
        aspect = 1f;
        if (string.IsNullOrEmpty(path) || string.IsNullOrWhiteSpace(text))
            return false;
        int size = Mathf.Clamp(bodySize, 8, StageSize);
        if (!BakeFileAt(path, fallback, text, ink, size, padPixels, out texture, out pixels, out aspect, out float width))
            return false;
        if (width > MaxWidth - 80f && size > 28)
        {
            if (texture != null)
                UnityEngine.Object.Destroy(texture);
            int smaller = Mathf.Max(28, Mathf.FloorToInt(size * (MaxWidth - 80f) / Mathf.Max(1f, width)));
            return BakeFileAt(path, fallback, text, ink, smaller, padPixels, out texture, out pixels, out aspect, out _);
        }
        return true;
    }

    struct FileRun
    {
        public bool fallback;
        public int atlas;
        public int sx, sy, sw, sh;
        public float pen, left, bottom;
        public CharacterInfo info;
    }

    struct AtlasCover
    {
        public byte[] pixels;
        public int width;
        public int height;
    }

    static bool BakeFileAt(string path, Font fallback, string text, Color ink, int size, int padPixels, out Texture2D texture, out Color32[] pixels, out float aspect, out float inkWidth)
    {
        texture = null;
        pixels = null;
        aspect = 1f;
        inkWidth = 0f;
        TMP_FontAsset asset = null;
        try
        {
            EnsureBitmapShader();
            int atlasSize = size <= 80 ? 1024 : 2048;
            asset = TMP_FontAsset.CreateFontAsset(path, 0, size, 4, GlyphRenderMode.SMOOTH, atlasSize, atlasSize);
            if (asset == null)
                return false;
            asset.hideFlags = HideFlags.HideAndDontSave;
            if (asset.material != null)
                asset.material.hideFlags = HideFlags.HideAndDontSave;
            if (asset.atlasTextures != null)
            {
                for (int a = 0; a < asset.atlasTextures.Length; a++)
                    if (asset.atlasTextures[a] != null)
                        asset.atlasTextures[a].hideFlags = HideFlags.HideAndDontSave;
            }
            asset.TryAddCharacters(text, out string _, false);
            Dictionary<uint, TMP_Character> lookup = asset.characterLookupTable;
            if (fallback != null)
                fallback.RequestCharactersInTexture(text, size, FontStyle.Normal);

            var runs = new List<FileRun>();
            float pen = 0f;
            float minX = 0f, maxX = 0f, minY = 0f, maxY = 0f;
            bool any = false;
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (char.IsControl(ch) || char.IsSurrogate(ch))
                {
                    pen += size * 0.34f;
                    continue;
                }
                TMP_Character character = null;
                bool fromFile = lookup != null && lookup.TryGetValue((uint)ch, out character) && character != null && character.glyph != null && character.glyph.index != 0;
                if (fromFile)
                {
                    Glyph glyph = character.glyph;
                    GlyphMetrics metrics = glyph.metrics;
                    GlyphRect rect = glyph.glyphRect;
                    float fit = GlyphFit(glyph);
                    float adv = metrics.horizontalAdvance * fit;
                    if (adv < 0.01f || adv > size * 4f)
                        adv = size * (char.IsWhiteSpace(ch) ? 0.33f : 0.5f);
                    int sw = Mathf.Max(0, rect.width);
                    int sh = Mathf.Max(0, rect.height);
                    float left = pen + metrics.horizontalBearingX * fit;
                    float bottom = metrics.horizontalBearingY * fit - sh;
                    if (sw > 0 && sh > 0)
                    {
                        float right = left + sw;
                        float top = bottom + sh;
                        if (!any)
                        {
                            minX = left;
                            maxX = right;
                            minY = bottom;
                            maxY = top;
                            any = true;
                        }
                        else
                        {
                            minX = Mathf.Min(minX, left);
                            maxX = Mathf.Max(maxX, right);
                            minY = Mathf.Min(minY, bottom);
                            maxY = Mathf.Max(maxY, top);
                        }
                    }
                    runs.Add(new FileRun { atlas = glyph.atlasIndex, sx = rect.x, sy = rect.y, sw = sw, sh = sh, left = left, bottom = bottom });
                    pen += adv;
                    continue;
                }
                if (fallback != null && fallback.GetCharacterInfo(ch, out CharacterInfo info, size, FontStyle.Normal))
                {
                    float x0 = pen + info.minX;
                    float x1 = pen + info.maxX;
                    if (!any)
                    {
                        minX = x0;
                        maxX = x1;
                        minY = info.minY;
                        maxY = info.maxY;
                        any = true;
                    }
                    else
                    {
                        minX = Mathf.Min(minX, x0);
                        maxX = Mathf.Max(maxX, x1);
                        minY = Mathf.Min(minY, info.minY);
                        maxY = Mathf.Max(maxY, info.maxY);
                    }
                    runs.Add(new FileRun { fallback = true, pen = pen, info = info });
                    pen += info.advance;
                    continue;
                }
                pen += size * 0.34f;
            }
            if (!any)
                return false;
            inkWidth = maxX - minX;
            float inkHeight = maxY - minY;
            if (float.IsNaN(inkWidth) || float.IsInfinity(inkWidth) || inkWidth < 1f || inkWidth > 100000f)
                return false;
            if (float.IsNaN(inkHeight) || float.IsInfinity(inkHeight) || inkHeight > 8000f)
                return false;

            int pad = padPixels >= 0 ? padPixels : Mathf.Clamp(Mathf.RoundToInt(Mathf.Max(18f, size * 0.22f)), 12, 96);
            float width = maxX - minX;
            float height = Mathf.Max(1f, maxY - minY);
            int texW = Mathf.Clamp(Mathf.CeilToInt(width) + pad * 2, 8, 4096);
            int texH = Mathf.Clamp(Mathf.CeilToInt(height) + pad * 2, 8, 2048);
            var plate = new Color32[texW * texH];
            byte ir = (byte)Mathf.RoundToInt(Mathf.Clamp01(ink.r) * 255f);
            byte ig = (byte)Mathf.RoundToInt(Mathf.Clamp01(ink.g) * 255f);
            byte ib = (byte)Mathf.RoundToInt(Mathf.Clamp01(ink.b) * 255f);

            var covers = new List<AtlasCover>();
            Texture2D[] pages = asset.atlasTextures;
            if (pages != null)
            {
                for (int a = 0; a < pages.Length; a++)
                {
                    Texture2D page = pages[a];
                    covers.Add(new AtlasCover
                    {
                        pixels = CoverageOf(page),
                        width = page != null ? page.width : 0,
                        height = page != null ? page.height : 0
                    });
                }
            }
            Color32[] fallbackPx = null;
            int faw = 0, fah = 0;
            if (fallback != null && fallback.material != null && fallback.material.mainTexture != null)
                CopyAtlas(fallback.material.mainTexture, out fallbackPx, out faw, out fah);

            bool painted = false;
            for (int i = 0; i < runs.Count; i++)
            {
                FileRun run = runs[i];
                if (run.fallback)
                {
                    if (fallbackPx != null && BlitGlyph(fallbackPx, faw, fah, run.info, plate, texW, texH, pad + run.pen - minX, pad - minY, ir, ig, ib))
                        painted = true;
                    continue;
                }
                if (run.sw < 1 || run.sh < 1 || run.atlas < 0 || run.atlas >= covers.Count)
                    continue;
                AtlasCover page = covers[run.atlas];
                if (BlitCoverage(page.pixels, page.width, page.height, run.sx, run.sy, run.sw, run.sh, plate, texW, texH, pad + run.left - minX, pad + run.bottom - minY, ir, ig, ib))
                    painted = true;
            }
            if (!painted)
                return false;

            texture = new Texture2D(texW, texH, TextureFormat.RGBA32, false)
            {
                name = "TextPlate",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            texture.SetPixels32(plate);
            texture.Apply(false, false);
            pixels = plate;
            aspect = texH > 0 ? (float)texW / texH : 1f;
            return true;
        }
        catch (Exception e)
        {
            WarnOnce(path, "DropGlitch: шрифт не собрался. " + e.Message);
            if (texture != null)
            {
                UnityEngine.Object.Destroy(texture);
                texture = null;
            }
            pixels = null;
            return false;
        }
        finally
        {
            DestroyFontAsset(asset);
        }
    }

    static void EnsureBitmapShader()
    {
        if (Shader.Find("TextMeshPro/Mobile/Bitmap") != null)
            return;
        Resources.Load<Shader>("TextMeshProBitmap");
    }

    static void DestroyFontAsset(TMP_FontAsset asset)
    {
        if (asset == null)
            return;
        Texture2D[] pages = asset.atlasTextures;
        Material material = asset.material;
        if (pages != null)
        {
            for (int i = 0; i < pages.Length; i++)
                if (pages[i] != null)
                    UnityEngine.Object.Destroy(pages[i]);
        }
        if (material != null)
            UnityEngine.Object.Destroy(material);
        UnityEngine.Object.Destroy(asset);
    }

    static string _bakeWarned;

    static void WarnOnce(string path, string message)
    {
        if (_bakeWarned == path)
            return;
        _bakeWarned = path;
        Debug.LogWarning(message);
    }

    static string NiceName(string family, string style)
    {
        if (string.IsNullOrWhiteSpace(family))
            return "";
        family = family.Trim();
        if (string.IsNullOrWhiteSpace(style))
            return family;
        style = style.Trim();
        if (style.Equals("Regular", StringComparison.OrdinalIgnoreCase)
            || style.Equals("Normal", StringComparison.OrdinalIgnoreCase)
            || style.Equals("Roman", StringComparison.OrdinalIgnoreCase)
            || style.Equals("Book", StringComparison.OrdinalIgnoreCase))
            return family;
        return family + " " + style;
    }

    static float GlyphFit(Glyph glyph)
    {
        if (glyph == null)
            return 1f;
        GlyphRect rect = glyph.glyphRect;
        float width = glyph.metrics.width;
        if (width > 0.5f && rect.width > 0)
        {
            float fit = rect.width / width;
            if (fit > 0.001f && fit < 20f)
                return fit;
        }
        if (glyph.scale > 0.05f && glyph.scale < 8f)
            return glyph.scale;
        return 1f;
    }

    static byte[] CoverageOf(Texture2D tex)
    {
        if (tex == null)
            return null;
        byte[] raw = TryRaw(tex);
        if (raw != null)
            return raw;
        byte[] blit = TryBlit(tex);
        if (blit != null)
            return blit;
        tex.Apply(false, false);
        return TryRaw(tex);
    }

    static byte[] TryRaw(Texture2D tex)
    {
        if (tex.format != TextureFormat.Alpha8)
            return null;
        byte[] raw = tex.GetRawTextureData();
        int n = tex.width * tex.height;
        if (raw == null || raw.Length < n)
            return null;
        int peak = 0;
        for (int i = 0; i < n; i++)
            if (raw[i] > peak)
                peak = raw[i];
        if (peak < 4)
            return null;
        var copy = new byte[n];
        Array.Copy(raw, copy, n);
        return copy;
    }

    static byte[] TryBlit(Texture2D tex)
    {
        if (!CopyAtlas(tex, out Color32[] px, out int w, out int h) || px == null)
            return null;
        int aMin = 255, aMax = 0, rMin = 255, rMax = 0;
        for (int i = 0; i < px.Length; i++)
        {
            byte a = px[i].a;
            byte r = px[i].r;
            if (a < aMin) aMin = a;
            if (a > aMax) aMax = a;
            if (r < rMin) rMin = r;
            if (r > rMax) rMax = r;
        }
        if ((aMax - aMin) < 8 && (rMax - rMin) < 8)
            return null;
        bool useR = (aMax - aMin) < 8;
        var cover = new byte[w * h];
        for (int i = 0; i < px.Length; i++)
            cover[i] = useR ? px[i].r : px[i].a;
        return cover;
    }

    static bool BlitCoverage(byte[] cover, int aw, int ah, int sx, int sy, int sw, int sh, Color32[] plate, int texW, int texH, float destX, float destY, byte ir, byte ig, byte ib)
    {
        if (cover == null || sw < 1 || sh < 1 || cover.Length < aw * ah)
            return false;
        int dx0 = Mathf.RoundToInt(destX);
        int dy0 = Mathf.RoundToInt(destY);
        bool any = false;
        for (int row = 0; row < sh; row++)
        {
            int py = dy0 + row;
            if (py < 0 || py >= texH)
                continue;
            int syy = sy + row;
            if (syy < 0 || syy >= ah)
                continue;
            for (int col = 0; col < sw; col++)
            {
                int px = dx0 + col;
                if (px < 0 || px >= texW)
                    continue;
                int sxx = sx + col;
                if (sxx < 0 || sxx >= aw)
                    continue;
                byte c = cover[sxx + syy * aw];
                if (c < 4)
                    continue;
                int index = px + py * texW;
                if (c <= plate[index].a)
                    continue;
                plate[index] = new Color32(ir, ig, ib, c);
                any = true;
            }
        }
        return any;
    }
}
