using System.Text;
using UnityEditor;
using UnityEngine;

static class StackPassTests
{
    [InitializeOnLoadMethod]
    static void RunOnLoad()
    {
        string failure = Run();
        if (failure != null)
            Debug.LogError("DropGlitch: проверка порядка слоёв не прошла.\n" + failure);
    }

    [MenuItem("DropGlitch/Проверить порядок слоёв")]
    static void RunFromMenu()
    {
        string failure = Run();
        if (failure == null)
            Debug.Log("DropGlitch: порядок слоёв совпал с правилом зерна.");
        else
            Debug.LogError("DropGlitch: проверка порядка слоёв не прошла.\n" + failure);
    }

    public static string Run()
    {
        var errors = new StringBuilder();
        ExpectBake(errors, "плавка выше точек печётся в картинку", melt: 0, points: 1, snap: -1);
        ExpectVertex(errors, "плавка ниже точек двигает полёт", melt: 1, points: 0, snap: -1, slot: 2);
        ExpectVertex(errors, "плавка между точками и расщеплением сидит посередине", melt: 1, points: 0, snap: 2, slot: 1);
        ExpectVertex(errors, "плавка между расщеплением и точками сидит посередине", melt: 1, points: 2, snap: 0, slot: 1);
        ExpectNoGrain(errors);
        return errors.Length == 0 ? null : errors.ToString();
    }

    static void ExpectBake(StringBuilder errors, string name, int melt, int points, int snap)
    {
        StackPass.Resolve(points, snap, out int first, out _, out _);
        if (StackPass.MovesVertices(melt, first, "melt"))
            errors.AppendLine(name);
        if (StackPass.Slot(melt, first, -1) != 0 && snap < 0)
            errors.AppendLine(name + " — слот не стартовая картинка");
    }

    static void ExpectVertex(StringBuilder errors, string name, int melt, int points, int snap, int slot)
    {
        StackPass.Resolve(points, snap, out int first, out int second, out _);
        if (!StackPass.MovesVertices(melt, first, "melt"))
            errors.AppendLine(name + " — эффект снова попал в текстуру");
        if (StackPass.Slot(melt, first, second) != slot)
            errors.AppendLine(name + " — слот " + StackPass.Slot(melt, first, second) + " вместо " + slot);
    }

    static void ExpectNoGrain(StringBuilder errors)
    {
        StackPass.Resolve(-1, -1, out int first, out int second, out bool pointsFirst);
        if (first != -1 || second != -1 || pointsFirst)
            errors.AppendLine("без зерна вся плавка должна остаться в картинке");
        if (StackPass.MovesVertices(0, first, "melt"))
            errors.AppendLine("без зерна плавка ушла в вершины");
    }
}
