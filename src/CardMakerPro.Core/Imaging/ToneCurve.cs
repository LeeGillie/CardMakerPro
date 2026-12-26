namespace CardMakerPro.Imaging;

/// <summary>
/// The measured correction for a 6 W UV laser on black anodized aluminium at 20 %, 50 kHz,
/// 1016 DPI and 100 µs per dot (Jarvis dithering).
/// <para>
/// Laser dots on black anodizing brighten a card far faster than their number suggests: a few
/// per cent of dots already looks mid grey, so an uncorrected picture comes out washed out. The
/// curve says what fraction of dots gives each wanted brightness. It was made from two rounds of
/// engraved grey-tone grids measured under a microscope, then adjusted once on a finished card.
/// It belongs to those settings and that material; other settings need their own.
/// </para>
/// </summary>
public static class ToneCurve
{
    // Wanted brightness -> fraction of dots.
    private static readonly double[] X = [0, .025, .04, .10, .20, .30, .40, .50, .60, .70, .80, .90, 1];
    private static readonly double[] Y = [0, .000, .030, .045, .070, .098, .13, .17, .24, .32, .46, .67, 1];

    public static double Dots(double brightness) => Lerp(X, Y, brightness);

    /// <summary>How bright a given fraction of dots looks: what an uncorrected picture turns into.</summary>
    public static double Brightness(double dots)
    {
        if (dots <= 0) return 0;
        for (int i = 2; i < Y.Length; i++)
            if (dots <= Y[i]) return Y[i] <= Y[i - 1] ? X[i] : X[i - 1] + (X[i] - X[i - 1]) * (dots - Y[i - 1]) / (Y[i] - Y[i - 1]);
        return 1;
    }

    private static double Lerp(double[] x, double[] y, double v)
    {
        if (v <= x[0]) return y[0];
        for (int i = 1; i < x.Length; i++)
            if (v <= x[i]) return y[i - 1] + (y[i] - y[i - 1]) * (v - x[i - 1]) / (x[i] - x[i - 1]);
        return y[^1];
    }
}
