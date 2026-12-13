/// <summary>
/// Where a layer sits relative to the grain boundary.
/// 0 is baked into the picture. 1 sits between two grain layers. 2 follows the last grain.
/// </summary>
public static class StackPass
{
    public static void Resolve(int pointsIndex, int snapIndex, out int first, out int second, out bool pointsFirst)
    {
        pointsFirst = pointsIndex >= 0 && (snapIndex < 0 || pointsIndex < snapIndex);
        if (pointsIndex < 0 && snapIndex < 0)
        {
            first = -1;
            second = -1;
            return;
        }
        if (pointsIndex < 0)
        {
            first = snapIndex;
            second = -1;
            return;
        }
        if (snapIndex < 0)
        {
            first = pointsIndex;
            second = -1;
            return;
        }
        if (pointsIndex < snapIndex)
        {
            first = pointsIndex;
            second = snapIndex;
        }
        else
        {
            first = snapIndex;
            second = pointsIndex;
        }
    }

    public static int Slot(int index, int first, int second)
    {
        if (first < 0 || index < first)
            return 0;
        if (second >= 0 && index < second)
            return 1;
        return 2;
    }

    public static bool MovesVertices(int index, int firstGrain, string effectId)
    {
        return firstGrain >= 0
            && index >= firstGrain
            && (effectId == "melt" || effectId == "slice");
    }
}
