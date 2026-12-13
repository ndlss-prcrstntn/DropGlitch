using System;
using System.Collections.Generic;

/// <summary>
/// Show or hide an object when its band clears the gate.
/// The rack already zeroes the drive at and below the gate, so any drive above
/// that means the threshold has been reached. A hide layer with no band does nothing.
/// Several hide layers multiply: one that says hidden wins.
/// A hide may also listen to other hides: it fires while one of them is working, or while one of them is quiet.
/// </summary>
public static class HideGate
{
    public static float Shown(bool reveal, bool bound, float drive)
    {
        if (!bound)
            return 1f;
        bool above = drive > 0.001f;
        if (reveal)
            return above ? 1f : 0f;
        return above ? 0f : 1f;
    }

    public static float Combine(IList<EffectLayer> layers, Func<int, bool> bound, Func<int, float> drive)
    {
        return Combine(layers, bound, drive, null);
    }

    public static float Combine(IList<EffectLayer> layers, Func<int, bool> bound, Func<int, float> drive, Func<int, EffectLayer> find)
    {
        if (layers == null)
            return 1f;

        var stack = new HashSet<int>();
        float factor = 1f;
        for (int i = 0; i < layers.Count; i++)
        {
            EffectLayer layer = layers[i];
            if (layer == null || !layer.enabled || layer.effectId != "hide")
                continue;
            bool armed = Armed(layer, bound, find);
            bool triggered = Trigger(layer, bound, drive, find, stack);
            factor *= Shown(layer.hideShow, armed, triggered ? 1f : 0f);
            if (factor <= 0f)
                return 0f;
        }
        return factor;
    }

    // True when this hide's own band is above the gate, or any linked hide matches its condition.
    public static bool Trigger(EffectLayer layer, Func<int, bool> bound, Func<int, float> drive, Func<int, EffectLayer> find, HashSet<int> stack)
    {
        if (layer == null || !layer.enabled || layer.effectId != "hide")
            return false;
        if (stack == null)
            stack = new HashSet<int>();
        if (!stack.Add(layer.id))
            return false;

        bool on = false;
        if (bound != null && bound(layer.id) && drive != null && drive(layer.id) > 0.001f)
            on = true;
        if (!on && layer.hideWatch != null && find != null)
        {
            for (int i = 0; i < layer.hideWatch.Length; i++)
            {
                int id = layer.hideWatch[i];
                if (id <= 0 || id == layer.id)
                    continue;
                EffectLayer other = find(id);
                if (other == null || other.effectId != "hide")
                    continue;
                bool works = Trigger(other, bound, drive, find, stack);
                bool wantOn = layer.hideWhen == null || i >= layer.hideWhen.Length || layer.hideWhen[i];
                if (works == wantOn)
                {
                    on = true;
                    break;
                }
            }
        }
        stack.Remove(layer.id);
        return on;
    }

    static bool Armed(EffectLayer layer, Func<int, bool> bound, Func<int, EffectLayer> find)
    {
        if (bound != null && bound(layer.id))
            return true;
        if (find == null || layer.hideWatch == null)
            return false;
        for (int i = 0; i < layer.hideWatch.Length; i++)
        {
            int id = layer.hideWatch[i];
            if (id <= 0 || id == layer.id)
                continue;
            EffectLayer other = find(id);
            if (other != null && other.effectId == "hide")
                return true;
        }
        return false;
    }
}
