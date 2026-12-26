namespace SoloStone.Server.Core;

// Glicko-2 rating system. Mark E. Glickman's Glicko-2 paper and reference example are public domain:
//   https://www.glicko.net/glicko/glicko2.pdf  ("Example of the Glicko-2 system", revised 22 March 2022)
//   https://www.glicko.net/glicko.html          (Glicko-2 description and public-domain notice)
//
// This is a direct implementation of the paper's Steps 1-8, including the revised (22 March 2022)
// bracketed Illinois / regula-falsi volatility search of Step 5 with epsilon = 1e-6. It is NOT Elo:
// there is no fixed K, no rating floor and no loss protection. Every rated game lowers the loser's rating.
//
// Online adaptation: the paper describes updating a player over a "rating period" of several games.
// FreeHearthstone folds every finished ranked game as its own period, in chronological order, using the
// current state of both players as the pre-period state. That is the standard online/per-match adaptation
// of Glicko-2: UpdatePeriod is the paper's multi-opponent update and Update is the one-game convenience.
//
// The implementation is pure and deterministic: no clocks, no I/O, no caches, no mutable static state.
// Invalid inputs throw ArgumentOutOfRangeException / ArgumentNullException. Extreme but valid finite
// inputs are saturated (see guards below) so that the result is always finite and never NaN/Infinity.
public readonly record struct Glicko2Rating(double Rating, double RatingDeviation, double Volatility)
{
    // Glicko-2 scale conversion constant (paper Steps 2 and 8).
    public const double Scale = 173.7178;
    // Rating anchor: a new player starts at 1500 (paper Step 1a).
    public const double Anchor = 1500.0;
    // System constant tau constraining volatility change (paper Step 1).
    public const double Tau = 0.5;
    // Operational rating-deviation bounds applied after every update.
    public const double MinRd = 50.0;
    public const double MaxRd = 350.0;
    // Default volatility for a new player (paper Step 1a).
    public const double DefaultVolatility = 0.06;
    // Number of all-time rated games required before a ranked player appears on the ladder.
    public const int PlacementGames = 10;

    // Unrated / placement entry state (paper Step 1a): 1500, RD 350, volatility 0.06.
    public static Glicko2Rating Initial => new(Anchor, MaxRd, DefaultVolatility);
}

public static class Glicko2
{
    private const double Epsilon = 1e-6;
    private const int MaxIterations = 200;
    // Numerical guardrails. Real states always stay well inside these; they only exist so that
    // pathological finite inputs cannot overflow exp(), phi^2 or Delta^2 and produce NaN.
    private const double MaxInputRd = 10_000.0;
    private const double MinInputVolatility = 1e-6;
    private const double MaxInputVolatility = 100.0;
    // Probability saturation: keeps E(1-E) > 0 so v stays finite for arbitrarily large rating gaps.
    private const double MinExpectation = 1e-12;

    /// <summary>
    /// Applies the paper's full rating-period update (Steps 2-8) to one player against one or more
    /// opponents. Scores are 1 for a win, 0.5 for a draw and 0 for a loss. Opponent volatilities are
    /// not used by Glicko-2. An empty list applies Step 6 only: rating and volatility are unchanged and
    /// the rating deviation is inflated by sqrt(RD^2 + (Scale*sigma)^2), then clamped to [50, 350].
    /// </summary>
    public static Glicko2Rating UpdatePeriod(Glicko2Rating player, IReadOnlyList<(Glicko2Rating Opponent, double Score)> results)
    {
        ArgumentNullException.ThrowIfNull(results);
        Validate(player, nameof(player));
        for (int i = 0; i < results.Count; i++)
        {
            var (opponent, score) = results[i];
            Validate(opponent, nameof(results));
            if (score != 0.0 && score != 0.5 && score != 1.0)
                throw new ArgumentOutOfRangeException(nameof(results), score, "Glicko-2 score must be 0 (loss), 0.5 (draw) or 1 (win).");
        }

        // Step 1/2: convert the player onto the Glicko-2 scale.
        double mu = (player.Rating - Glicko2Rating.Anchor) / Glicko2Rating.Scale;
        double phi = SanitizeRd(player.RatingDeviation) / Glicko2Rating.Scale;
        double sigma = SanitizeVolatility(player.Volatility);
        double phi2 = phi * phi;

        // Step 6 only for an empty rating period: the player did not compete, so rating and
        // volatility are unchanged and RD drifts upward by sigma (no rating decay).
        if (results.Count == 0)
        {
            double inflated = Math.Sqrt(phi2 + sigma * sigma) * Glicko2Rating.Scale;
            return new Glicko2Rating(player.Rating, ClampRd(inflated), player.Volatility);
        }

        // Step 3 and Step 4: v and Delta.
        double sumG2E1E = 0.0;
        double sumGScore = 0.0;
        for (int i = 0; i < results.Count; i++)
        {
            var (opponent, score) = results[i];
            double muJ = (opponent.Rating - Glicko2Rating.Anchor) / Glicko2Rating.Scale;
            double phiJ = SanitizeRd(opponent.RatingDeviation) / Glicko2Rating.Scale;
            double g = G(phiJ);
            // E = 1 / (1 + exp(-g*(mu - muJ))), evaluated through a branch that cannot overflow exp().
            double expected = Expectation(g * (mu - muJ));
            expected = Math.Clamp(expected, MinExpectation, 1.0 - MinExpectation);
            sumG2E1E += g * g * expected * (1.0 - expected);
            sumGScore += g * (score - expected);
        }
        if (!(sumG2E1E > 0.0) || !double.IsFinite(sumG2E1E)) sumG2E1E = double.Epsilon;
        double v = 1.0 / sumG2E1E;
        double delta = v * sumGScore;
        if (!double.IsFinite(delta)) delta = Math.CopySign(1e15, delta);
        // Keep Delta^2 finite under every input.
        delta = Math.Clamp(delta, -1e15, 1e15);

        // Step 5: new volatility sigma' from the bracketed Illinois procedure.
        double sigmaNew = SolveVolatility(phi2, v, delta, sigma);

        // Step 6: phi* = sqrt(phi^2 + sigma'^2).
        double phiStar2 = phi2 + sigmaNew * sigmaNew;
        double phiStar = Math.Sqrt(phiStar2);

        // Step 7: phi' = 1 / sqrt(1/phi*^2 + 1/v); mu' = mu + phi'^2 * sum g(s - E).
        double phiNew2 = 1.0 / (1.0 / phiStar2 + 1.0 / v);
        double phiNew = Math.Sqrt(phiNew2);
        double muNew = mu + phiNew2 * sumGScore;

        // Step 8: back to the Glicko scale, then clamp RD to the operational bounds.
        double ratingNew = Glicko2Rating.Anchor + Glicko2Rating.Scale * muNew;
        double rdNew = Glicko2Rating.Scale * phiNew;
        // Only reachable for inputs at the very edge of the double range; keeps the result finite.
        if (!double.IsFinite(ratingNew)) ratingNew = player.Rating;
        if (!double.IsFinite(sigmaNew)) sigmaNew = player.Volatility;
        return new Glicko2Rating(ratingNew, ClampRd(rdNew), sigmaNew);
    }

    /// <summary>One-game convenience wrapper around <see cref="UpdatePeriod"/>.</summary>
    public static Glicko2Rating Update(Glicko2Rating player, Glicko2Rating opponent, double score) =>
        UpdatePeriod(player, [(opponent, score)]);

    private static void Validate(Glicko2Rating rating, string name)
    {
        if (!double.IsFinite(rating.Rating) || !double.IsFinite(rating.RatingDeviation) || !double.IsFinite(rating.Volatility))
            throw new ArgumentOutOfRangeException(name, "Glicko-2 rating, RD and volatility must be finite.");
        if (rating.RatingDeviation < 0.0)
            throw new ArgumentOutOfRangeException(name, "Glicko-2 RD must be non-negative.");
        if (rating.Volatility <= 0.0)
            throw new ArgumentOutOfRangeException(name, "Glicko-2 volatility must be positive.");
    }

    private static double SanitizeRd(double rd) => Math.Clamp(rd, 0.0, MaxInputRd);

    private static double SanitizeVolatility(double sigma) => Math.Clamp(sigma, MinInputVolatility, MaxInputVolatility);

    private static double ClampRd(double rd) => double.IsFinite(rd) ? Math.Clamp(rd, Glicko2Rating.MinRd, Glicko2Rating.MaxRd) : Glicko2Rating.MaxRd;

    // g(phi) = 1 / sqrt(1 + 3*phi^2/pi^2)  (paper Step 3).
    private static double G(double phi)
    {
        double value = 1.0 + 3.0 * phi * phi / (Math.PI * Math.PI);
        return 1.0 / Math.Sqrt(value);
    }

    // E = 1 / (1 + exp(-x)). For x >= 0 use exp(-x) (never overflows); for x < 0 use exp(x)/(1+exp(x)).
    private static double Expectation(double x) =>
        x >= 0.0 ? 1.0 / (1.0 + Math.Exp(-x)) : Math.Exp(x) / (1.0 + Math.Exp(x));

    // Paper Step 5 (22 March 2022 revision, "the iterative procedure ... is now stable").
    //
    //   a = ln(sigma^2), tau = 0.5
    //   f(x) = e^x (Delta^2 - phi^2 - v - e^x) / (2 (phi^2 + v + e^x)^2) - (x - a) / tau^2
    //
    // Bracket A = a and B (either ln(Delta^2 - phi^2 - v) when Delta^2 > phi^2 + v, or a - k*tau
    // for the smallest k >= 1 with f(a - k*tau) >= 0 otherwise). Then run the Illinois variant of
    // regula falsi until |B - A| <= epsilon and set sigma' = exp(A/2).
    private static double SolveVolatility(double phi2, double v, double delta, double sigma)
    {
        const double tau = Glicko2Rating.Tau;
        double d2 = delta * delta;
        double a = Math.Log(sigma * sigma);

        double F(double x)
        {
            double ex = Math.Exp(x);
            double baseValue = phi2 + v + ex;
            double numerator = ex * (d2 - phi2 - v - ex);
            double denominator = 2.0 * baseValue * baseValue;
            if (denominator == 0.0 || !double.IsFinite(denominator)) return numerator < 0 ? double.NegativeInfinity : double.PositiveInfinity;
            return numerator / denominator - (x - a) / (tau * tau);
        }

        // Paper Step 5.2: A = a and B starts the bracket on the other side of the root.
        // If Delta^2 > phi^2 + v, B = ln(Delta^2 - phi^2 - v); otherwise B = a - k*tau with the
        // smallest k >= 1 such that f(a - k*tau) >= 0 (f(a-k*tau) < 0 triggers k <- k+1).
        double A = a, B;
        if (d2 > phi2 + v)
        {
            B = Math.Log(d2 - phi2 - v);
        }
        else
        {
            int k = 1;
            while (k < 10_000 && F(a - k * tau) < 0.0) k++;
            B = a - k * tau;
        }
        if (!double.IsFinite(A) || !double.IsFinite(B)) return sigma;
        double fA = F(A), fB = F(B);
        if (double.IsNaN(fA) || double.IsNaN(fB)) return sigma;
        if (fA == 0.0) return Finite(Exp(A / 2.0), sigma);
        if (fB == 0.0) return Finite(Exp(B / 2.0), sigma);
        if (fA * fB > 0.0) return sigma; // cannot happen for a well-formed bracket; stable fallback

        // Paper Step 5.4 (Illinois variant of regula falsi):
        //   C = A + (A - B) * fA / (fB - fA)
        //   if fC*fB <= 0: A <- B, fA <- fB   (root is between C and old B)
        //   else:          fA <- fA / 2      (root is between A and C; damp the retained end)
        //   B <- C, fB <- fC
        // Stop when |B - A| <= epsilon (iteration cap only guards against pathological inputs).
        bool converged = false;
        for (int iteration = 0; iteration < MaxIterations; iteration++)
        {
            if (Math.Abs(B - A) <= Epsilon) { converged = true; break; }
            double denominator = fB - fA;
            double C = denominator != 0.0 && double.IsFinite(denominator)
                ? A + (A - B) * fA / denominator
                : 0.5 * (A + B);
            // Keep the false-position point strictly inside the bracket; fall back to bisection.
            if (!double.IsFinite(C) || !(C > Math.Min(A, B) && C < Math.Max(A, B))) C = 0.5 * (A + B);
            double fC = F(C);
            if (double.IsNaN(fC)) break;
            if (fC * fB <= 0.0)
            {
                A = B;
                fA = fB;
            }
            else
            {
                fA *= 0.5;
            }
            B = C;
            fB = fC;
        }
        // Paper Step 5.5: once converged, sigma' = exp(A/2). If the guard stopped early, use the
        // better of the two remaining bracket ends so the result is still finite and stable.
        double xStar = converged || Math.Abs(B - A) <= Epsilon ? A : (Math.Abs(fA) <= Math.Abs(fB) ? A : B);
        return Finite(Exp(xStar / 2.0), sigma);
    }

    private static double Exp(double x) => Math.Exp(Math.Clamp(x, -700.0, 700.0));

    private static double Finite(double value, double fallback) => double.IsFinite(value) && value > 0.0 ? value : fallback;
}
