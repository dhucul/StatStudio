using MathNet.Numerics;

namespace StatStudio.Core.Statistics;

internal static class UpperTail
{
    public static double F(double statistic, int numeratorDf, int denominatorDf)
    {
        if (statistic <= 0) return 1;
        double ratio = (double)denominatorDf / numeratorDf;
        return SpecialFunctions.BetaRegularized(denominatorDf / 2.0, numeratorDf / 2.0,
            ratio / (statistic + ratio));
    }

    public static double ChiSquared(double statistic, int df) =>
        statistic <= 0 ? 1 : double.IsPositiveInfinity(statistic) ? 0 :
        SpecialFunctions.GammaUpperRegularized(df / 2.0, statistic / 2.0);
}
