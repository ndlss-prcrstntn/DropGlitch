using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

static class HideGateTests
{
    [InitializeOnLoadMethod]
    static void RunOnLoad()
    {
        string failure = Run();
        if (failure != null)
            Debug.LogError("DropGlitch: проверка скрытия не прошла.\n" + failure);
    }

    [MenuItem("DropGlitch/Проверить скрытие")]
    static void RunFromMenu()
    {
        string failure = Run();
        if (failure == null)
            Debug.Log("DropGlitch: скрытие совпало с порогом.");
        else
            Debug.LogError("DropGlitch: проверка скрытия не прошла.\n" + failure);
    }

    public static string Run()
    {
        var errors = new StringBuilder();
        Expect(errors, "без интервала объект остаётся", HideGate.Shown(true, false, 0f), 1f);
        Expect(errors, "показать ниже порога прячет", HideGate.Shown(true, true, 0f), 0f);
        Expect(errors, "показать выше порога открывает", HideGate.Shown(true, true, 0.4f), 1f);
        Expect(errors, "скрыть ниже порога оставляет", HideGate.Shown(false, true, 0f), 1f);
        Expect(errors, "скрыть выше порога прячет", HideGate.Shown(false, true, 0.4f), 0f);

        var layers = new List<EffectLayer>
        {
            new EffectLayer { id = 1, effectId = "hide", enabled = true, hideShow = false },
            new EffectLayer { id = 2, effectId = "melt", enabled = true },
            new EffectLayer { id = 3, effectId = "hide", enabled = false, hideShow = true }
        };
        Expect(errors, "выключенный слой не считается", HideGate.Combine(layers, id => true, id => 0f), 1f);
        Expect(errors, "скрыть с сигналом прячет стопку", HideGate.Combine(layers, id => id == 1, id => 0.5f), 0f);

        layers[0].hideShow = true;
        Expect(errors, "показать без сигнала прячет стопку", HideGate.Combine(layers, id => id == 1, id => 0f), 0f);
        Expect(errors, "показать с сигналом открывает стопку", HideGate.Combine(layers, id => id == 1, id => 0.5f), 1f);
        Expect(errors, "слой без интервала не трогает объект", HideGate.Combine(layers, id => false, id => 0f), 1f);

        var source = new EffectLayer { id = 10, effectId = "hide", enabled = true, hideShow = false };
        var follow = new EffectLayer
        {
            id = 11,
            effectId = "hide",
            enabled = true,
            hideShow = true,
            hideWatch = new[] { 10 },
            hideWhen = new[] { true }
        };
        var all = new List<EffectLayer> { source, follow };
        EffectLayer Lookup(int id)
        {
            for (int i = 0; i < all.Count; i++)
                if (all[i].id == id)
                    return all[i];
            return null;
        }
        var onlyFollow = new List<EffectLayer> { follow };
        Expect(errors, "привязка пока источник работает открывает", HideGate.Combine(onlyFollow, id => id == 10, id => id == 10 ? 0.5f : 0f, Lookup), 1f);
        Expect(errors, "привязка пока источник молчит прячет показ", HideGate.Combine(onlyFollow, id => id == 10, id => 0f, Lookup), 0f);
        follow.hideWhen[0] = false;
        Expect(errors, "привязка к молчанию при сигнале прячет", HideGate.Combine(onlyFollow, id => id == 10, id => 0.5f, Lookup), 0f);
        Expect(errors, "привязка к молчанию без сигнала открывает", HideGate.Combine(onlyFollow, id => id == 10, id => 0f, Lookup), 1f);
        follow.hideWatch = new[] { 99 };
        Expect(errors, "пропавшая привязка не трогает объект", HideGate.Combine(onlyFollow, id => false, id => 0f, Lookup), 1f);

        var loopA = new EffectLayer { id = 1, effectId = "hide", enabled = true, hideShow = true, hideWatch = new[] { 2 }, hideWhen = new[] { true } };
        var loopB = new EffectLayer { id = 2, effectId = "hide", enabled = true, hideShow = true, hideWatch = new[] { 1 }, hideWhen = new[] { true } };
        var loop = new List<EffectLayer> { loopA, loopB };
        EffectLayer LoopLookup(int id) => id == 1 ? loopA : id == 2 ? loopB : null;
        Expect(errors, "кольцо привязок не зацикливается", HideGate.Combine(loop, id => false, id => 0f, LoopLookup), 0f);
        return errors.Length == 0 ? null : errors.ToString();
    }

    static void Expect(StringBuilder errors, string name, float got, float want)
    {
        if (Mathf.Abs(got - want) > 0.001f)
            errors.AppendLine(name);
    }
}
