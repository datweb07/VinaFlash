namespace VinaFlash.Application.Effects;

/// <summary>Giá trị theo mốc thời gian, chuyển êm giữa hai mốc (vào chậm, ra chậm).</summary>
public static class Keyframes
{
    public static double At(double t, params ReadOnlySpan<(double At, double Value)> keys)
    {
        if (t <= keys[0].At) return keys[0].Value;
        for (int i = 1; i < keys.Length; i++)
        {
            if (t > keys[i].At) continue;
            double u = (t - keys[i - 1].At) / (keys[i].At - keys[i - 1].At);
            u = u < 0.5 ? 4 * u * u * u : 1 - Math.Pow(2 - 2 * u, 3) / 2;
            return keys[i - 1].Value + (keys[i].Value - keys[i - 1].Value) * u;
        }

        return keys[^1].Value;
    }
}
