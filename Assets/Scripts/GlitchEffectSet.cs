using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One toggable effect group with intensity + which frequency drives it.
/// bandFocus: 0 = Bass, 1 = LowMid, 2 = HighMid, 3 = Treble (smooth blend).
/// </summary>
[Serializable]
public class GlitchEffectSet
{
    public string id;
    public string title;
    public bool enabled = true;
    [Range(0f, 1.5f)] public float intensity = 1f;
    [Range(0f, 3f)] public float bandFocus = 0f;
    public float panX;
    public float panY;

    public GlitchEffectSet() { }

    public GlitchEffectSet(string id, string title, float intensity, float bandFocus, bool enabled = true, float panX = 0f, float panY = 0f)
    {
        this.id = id;
        this.title = title;
        this.intensity = intensity;
        this.bandFocus = bandFocus;
        this.enabled = enabled;
        this.panX = panX;
        this.panY = panY;
    }

    public float DriveFromBands(float bass, float lowMid, float highMid, float treble)
    {
        if (!enabled || intensity <= 0.001f)
            return 0f;

        float t = Mathf.Clamp(bandFocus, 0f, 3f);
        int a = Mathf.FloorToInt(t);
        int b = Mathf.Min(3, a + 1);
        float f = t - a;
        float[] bands = { bass, lowMid, highMid, treble };
        return Mathf.Lerp(bands[a], bands[b], f) * intensity;
    }
}

/// <summary>
/// One stack slot. Lower numbers are painted first; each later layer composites on top.
/// </summary>
[Serializable]
public class EffectLayer
{
    public int id;
    public string effectId;
    public bool enabled = true;
    public float intensity = 1f;
    public float panX;
    public float panY;
    // Volume only. Dark points move instead of light ones.
    public bool extrudeDark;
    // Volume only. Points sink away from the camera instead of coming forward.
    public bool extrudeIn;
    // Volume only. The lower half comes forward. The upper half goes the other way.
    public bool extrudeSplit;
    // Volume only. Depth stays at the slider; a frequency interval is not used.
    public bool extrudeStatic;
    // RGB only. One hue, instead of a gradient across the picture.
    public bool rgbSolid;
    public float rgbHue0;
    public float rgbHue1 = 0.66f;
    // RGB only. Black and white, cut by rgbThreshold. 0 is solid white, 1 is solid black.
    public bool rgbMono;
    public float rgbThreshold = 0.5f;
    // Points only. They drift outward up to the force distance. The band sets the pace,
    // a little pace remains under the gate, and the return lever is how long they take to fade.
    public bool pointsFree;
    // Snap only. Wind direction in degrees. 0 is right, 90 is up.
    public float snapAngle = 15f;
    // Snap only. How fast the grains go out and come back.
    public float snapSpeed = 0.45f;
    // Snap only. They come home along the same path. Off: they fly out and reappear.
    public bool snapReturn = true;
    // Snap only. 0 moves the whole picture. 1 keeps only the rim the wind blows toward.
    public float snapEdge;
    // Snap only. Grains below this rank stay home, same idea as points hold.
    public float snapHold;
    // Hide only. On: the object appears once its band clears the gate.
    // Off: the object disappears once its band clears the gate.
    public bool hideShow;
    // Hide only. Other hide layers this one listens to. Empty means only its own band.
    public int[] hideWatch;
    // Hide only. Parallel to hideWatch. True fires while that hide is working. False fires while it is quiet.
    public bool[] hideWhen;
    // Empty: this layer keeps the picture it receives. A path is this layer's own still.
    public string mediaPath;
    // This layer's own still. White and black each have a threshold. Auto follows the backdrop.
    public bool cutWhite;
    public bool cutBlack;
    public float whiteCut = 0.77f;
    public float blackCut = 0.23f;
    public bool cutAuto;
    // Blink only. The color the backdrop flashes toward.
    public Color blinkColor = Color.white;
    // Blink only. Seconds the flash stays lit while the band is still above the gate.
    // 0 holds the flash for the whole time. Above 0 it goes dark for the same span, then lights again.
    public float blinkSpan;
}

/// <summary>
/// One visual object on the stage. Picture, text, sphere and flow each keep their own effect stack.
/// List order is back to front.
/// </summary>
[Serializable]
public class VisualObject
{
    public int id;
    public string kind = "picture";
    public bool enabled = true;
    public float opacity = 1f;
    // Empty means this picture uses the shared frame. A path is its own image.
    public string mediaPath;
    // Text objects only. What the plate draws. Empty draws nothing.
    public string text;
    // Text objects only. A bundled face name, or "own:" plus a file in the font folder. Empty uses Unbounded.
    public string fontId;
    // Text objects only. -1 sits on the left or the bottom, 1 on the right or the top.
    public float placeX;
    public float placeY;
    // 1 matches the stage. Larger sits behind the others as a backdrop.
    public float scale = 1f;
    // Gallery preset this object was saved as. Empty until Save.
    public string presetPath;
    // Backdrop only. The stage color. Alpha 0 means it was never set.
    public Color color = Color.black;
    // This object's picture. White and black each have a threshold.
    public bool cutWhite;
    public bool cutBlack;
    public float whiteCut = 0.77f;
    public float blackCut = 0.23f;
    public bool cutAuto;
    public List<EffectLayer> layers = new List<EffectLayer>();
}

/// <summary>
/// White and black keys for one picture. Auto picks the side and the level from the backdrop.
/// </summary>
public static class ImageCut
{
    public static void Resolve(
        bool cutWhite, bool cutBlack, float whiteCut, float blackCut, bool auto, Color paper,
        out bool white, out bool black, out float whiteLevel, out float blackLevel)
    {
        white = cutWhite;
        black = cutBlack;
        whiteLevel = Mathf.Clamp(whiteCut <= 0f ? 0.77f : whiteCut, 0.5f, 0.98f);
        blackLevel = Mathf.Clamp(blackCut <= 0f ? 0.23f : blackCut, 0.02f, 0.5f);
        if (!auto)
            return;
        float luma = paper.grayscale;
        if (luma >= 0.5f)
        {
            white = true;
            whiteLevel = Mathf.Clamp(luma - 0.05f, 0.5f, 0.98f);
        }
        else
        {
            black = true;
            blackLevel = Mathf.Clamp(luma + 0.05f, 0.02f, 0.5f);
        }
    }
}

/// <summary>
/// A stage object stored in the gallery: kind, layers, their pictures, and the bands on those layers.
/// </summary>
[Serializable]
public class GalleryObjectFile
{
    public string name;
    public string kind = "picture";
    public float opacity = 1f;
    public float scale = 1f;
    public string text;
    public string fontId;
    public float placeX;
    public float placeY;
    public string mediaPath;
    public Color color;
    public bool cutWhite;
    public bool cutBlack;
    public float whiteCut = 0.77f;
    public float blackCut = 0.23f;
    public bool cutAuto;
    public EffectLayer[] layers;
    public AudioBandBinding[] bands;
}
