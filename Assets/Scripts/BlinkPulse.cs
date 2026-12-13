/// <summary>
/// How long a blink stays lit while its band is still above the gate.
/// A span of 0 keeps the flash up the whole time. Any longer span lights
/// for that many seconds, goes dark for the same span, and repeats.
/// </summary>
public static class BlinkPulse
{
    public static bool Lit(float span, float openFor)
    {
        if (span <= 0.001f)
            return true;
        if (openFor < 0f)
            openFor = 0f;
        float cycle = span * 2f;
        return openFor % cycle < span;
    }
}
