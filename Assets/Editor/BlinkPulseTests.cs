using System.Text;
using UnityEditor;
using UnityEngine;

static class BlinkPulseTests
{
    [InitializeOnLoadMethod]
    static void RunOnLoad()
    {
        string failure = Run();
        if (failure != null)
            Debug.LogError("DropGlitch: проверка моргания не прошла.\n" + failure);
    }

    [MenuItem("DropGlitch/Проверить моргание")]
    static void RunFromMenu()
    {
        string failure = Run();
        if (failure == null)
            Debug.Log("DropGlitch: моргание гаснет и загорается снова.");
        else
            Debug.LogError("DropGlitch: проверка моргания не прошла.\n" + failure);
    }

    public static string Run()
    {
        var errors = new StringBuilder();
        Expect(errors, "нулевая длительность держит вспышку", BlinkPulse.Lit(0f, 4f), true);
        Expect(errors, "вспышка начинается сразу", BlinkPulse.Lit(0.1f, 0f), true);
        Expect(errors, "внутри длительности ещё горит", BlinkPulse.Lit(0.1f, 0.09f), true);
        Expect(errors, "после длительности гаснет", BlinkPulse.Lit(0.1f, 0.1f), false);
        Expect(errors, "пауза держится до конца такта", BlinkPulse.Lit(0.1f, 0.19f), false);
        Expect(errors, "следующий такт снова вспыхивает", BlinkPulse.Lit(0.1f, 0.21f), true);
        Expect(errors, "вторая вспышка тоже гаснет", BlinkPulse.Lit(0.1f, 0.31f), false);
        return errors.Length == 0 ? null : errors.ToString();
    }

    static void Expect(StringBuilder errors, string name, bool got, bool want)
    {
        if (got != want)
            errors.AppendLine(name);
    }
}
