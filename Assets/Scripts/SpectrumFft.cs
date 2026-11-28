using System;
using UnityEngine;

/// <summary>
/// Minimal radix-2 real FFT → magnitude spectrum (first N/2 bins).
/// </summary>
public static class SpectrumFft
{
    /// <param name="timeDomain">Real samples, length = fftSize</param>
    /// <param name="complexWorkspace">Length >= fftSize * 2</param>
    /// <param name="magnitudesOut">Length >= fftSize / 2</param>
    public static void ComputeMagnitudes(float[] timeDomain, float[] complexWorkspace, float[] magnitudesOut)
    {
        int n = timeDomain.Length;
        if ((n & (n - 1)) != 0)
            throw new ArgumentException("FFT size must be power of two.");
        if (complexWorkspace.Length < n * 2)
            throw new ArgumentException("Workspace too small.");
        if (magnitudesOut.Length < n / 2)
            throw new ArgumentException("Magnitude buffer too small.");

        for (int i = 0; i < n; i++)
        {
            float w = 0.5f * (1f - Mathf.Cos(2f * Mathf.PI * i / (n - 1)));
            complexWorkspace[i * 2] = timeDomain[i] * w;
            complexWorkspace[i * 2 + 1] = 0f;
        }

        FftInPlace(complexWorkspace, n);

        float scale = 2f / n;
        for (int i = 0; i < n / 2; i++)
        {
            float re = complexWorkspace[i * 2];
            float im = complexWorkspace[i * 2 + 1];
            magnitudesOut[i] = Mathf.Sqrt(re * re + im * im) * scale;
        }
    }

    static void FftInPlace(float[] data, int n)
    {
        for (int i = 1, j = 0; i < n; i++)
        {
            int bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1)
                j ^= bit;
            j ^= bit;

            if (i >= j)
                continue;

            Swap(data, i * 2, j * 2);
            Swap(data, i * 2 + 1, j * 2 + 1);
        }

        for (int len = 2; len <= n; len <<= 1)
        {
            float angle = -2f * Mathf.PI / len;
            float wlenRe = Mathf.Cos(angle);
            float wlenIm = Mathf.Sin(angle);

            for (int i = 0; i < n; i += len)
            {
                float wRe = 1f;
                float wIm = 0f;
                int half = len >> 1;
                for (int j = 0; j < half; j++)
                {
                    int u = i + j;
                    int v = u + half;
                    float uRe = data[u * 2];
                    float uIm = data[u * 2 + 1];
                    float vRe = data[v * 2] * wRe - data[v * 2 + 1] * wIm;
                    float vIm = data[v * 2] * wIm + data[v * 2 + 1] * wRe;

                    data[u * 2] = uRe + vRe;
                    data[u * 2 + 1] = uIm + vIm;
                    data[v * 2] = uRe - vRe;
                    data[v * 2 + 1] = uIm - vIm;

                    float nextWRe = wRe * wlenRe - wIm * wlenIm;
                    wIm = wRe * wlenIm + wIm * wlenRe;
                    wRe = nextWRe;
                }
            }
        }
    }

    static void Swap(float[] data, int a, int b)
    {
        float tmp = data[a];
        data[a] = data[b];
        data[b] = tmp;
    }
}
