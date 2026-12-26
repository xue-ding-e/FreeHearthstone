using SoloStone.Server.Core;

// Deterministic checks for the Glicko-2 core. Reference: Mark E. Glickman, "Example of the Glicko-2
// system", revised 22 March 2022 (https://www.glicko.net/glicko/glicko2.pdf), public domain.
internal static class Glicko2Checks
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Glicko-2: " + message);
    }

    private static bool Sane(Glicko2Rating rating) =>
        double.IsFinite(rating.Rating) && double.IsFinite(rating.RatingDeviation) && double.IsFinite(rating.Volatility) &&
        rating.Volatility > 0.0 && rating.RatingDeviation is >= Glicko2Rating.MinRd and <= Glicko2Rating.MaxRd;

    private static void RejectScore(Action operation, string message)
    {
        try { operation(); }
        catch (ArgumentOutOfRangeException) { return; }
        throw new InvalidOperationException("Glicko-2: expected score rejection: " + message);
    }

    private static void RejectState(Action operation, string message)
    {
        try { operation(); }
        catch (ArgumentOutOfRangeException) { return; }
        throw new InvalidOperationException("Glicko-2: expected state rejection: " + message);
    }

    public static void Run()
    {
        var initial = Glicko2Rating.Initial;
        Check(initial == new Glicko2Rating(1500, 350, 0.06), "initial state must be (1500, 350, 0.06)");
        Check(Glicko2Rating.Anchor == 1500 && Glicko2Rating.Tau == 0.5 && Glicko2Rating.MinRd == 50 &&
            Glicko2Rating.MaxRd == 350 && Glicko2Rating.PlacementGames == 10 && Glicko2Rating.Scale == 173.7178,
            "published constants");

        // 1. Glickman's worked example: (1500, RD 200, sigma 0.06) vs (1400, RD 30) win,
        //    (1550, RD 100) loss, (1700, RD 300) loss => 1464.06, RD 151.52, sigma 0.05999.
        var examplePlayer = new Glicko2Rating(1500, 200, 0.06);
        var golden = Glicko2.UpdatePeriod(examplePlayer, [
            (new Glicko2Rating(1400, 30, 0.06), 1.0),
            (new Glicko2Rating(1550, 100, 0.06), 0.0),
            (new Glicko2Rating(1700, 300, 0.06), 0.0),
        ]);
        Check(Math.Abs(golden.Rating - 1464.06) <= 0.02, $"golden rating should be 1464.06 (+/-0.02), got {golden.Rating:R}");
        Check(Math.Abs(golden.RatingDeviation - 151.52) <= 0.02, $"golden RD should be 151.52 (+/-0.02), got {golden.RatingDeviation:R}");
        Check(Math.Abs(golden.Volatility - 0.05999) <= 0.0001, $"golden volatility should be 0.05999, got {golden.Volatility:R}");
        Check(Math.Abs(Math.Round(golden.Volatility, 2) - 0.06) < 1e-12, "golden volatility rounds to 0.06");
        Check(Sane(golden), "golden vector finite and within RD bounds");

        // The one-opponent convenience is the same computation as a one-game period update.
        var opponent = new Glicko2Rating(1400, 30, 0.06);
        var single = Glicko2.Update(initial, opponent, 1.0);
        var singlePeriod = Glicko2.UpdatePeriod(initial, [(opponent, 1.0)]);
        Check(single == singlePeriod, "Update(player, opponent, score) equals UpdatePeriod with one result");

        // 2. A win raises and a loss lowers; equal ratings are symmetric and have no fixed K.
        var win = Glicko2.Update(initial, initial, 1.0);
        var loss = Glicko2.Update(initial, initial, 0.0);
        Check(win.Rating > initial.Rating, $"a win must raise rating: {win.Rating}");
        Check(loss.Rating < initial.Rating, $"a loss must lower rating: {loss.Rating}");
        Check(Math.Abs((win.Rating - initial.Rating) - (initial.Rating - loss.Rating)) < 1e-9,
            "equal-rating win and loss are symmetric in rating");
        Check(Math.Abs(win.RatingDeviation - loss.RatingDeviation) < 1e-9 && Math.Abs(win.Volatility - loss.Volatility) < 1e-12,
            "equal-rating win and loss are symmetric in RD and volatility");
        Check(Sane(win) && Sane(loss), "normal win/loss stay finite and inside RD bounds");
        // Different players at the same rating but different RD get different rating changes (no fixed K).
        var establishedWin = Glicko2.Update(new Glicko2Rating(1500, 60, 0.06), new Glicko2Rating(1500, 60, 0.06), 1.0);
        Check(Math.Abs(establishedWin.Rating - 1500) < Math.Abs(win.Rating - 1500),
            "an established player's rating moves less than a provisional player's for the same result");

        // 3. An equal-rating draw is symmetric and shrinks RD for both.
        var draw = Glicko2.Update(initial, initial, 0.5);
        Check(draw.Rating == initial.Rating, $"equal-rating draw keeps rating, got {draw.Rating}");
        Check(draw.RatingDeviation < initial.RatingDeviation && draw.RatingDeviation >= Glicko2Rating.MinRd,
            $"equal-rating draw shrinks RD from 350, got {draw.RatingDeviation}");
        Check(Sane(draw), "draw finite and inside RD bounds");
        var established = new Glicko2Rating(1500, 100, 0.06);
        var establishedDraw = Glicko2.Update(established, established, 0.5);
        Check(establishedDraw.Rating == 1500 && establishedDraw.RatingDeviation < 100 &&
            establishedDraw.RatingDeviation >= Glicko2Rating.MinRd, "established draw keeps rating and shrinks RD");
        var balanced = Glicko2.UpdatePeriod(new Glicko2Rating(1500, 200, 0.06), [
            (new Glicko2Rating(1500, 200, 0.06), 1.0),
            (new Glicko2Rating(1500, 200, 0.06), 0.0),
        ]);
        Check(Math.Abs(balanced.Rating - 1500) < 1e-9, "a win and a loss against equal opposition net to the same rating");
        Check(balanced.RatingDeviation < 200, "win+loss balance still shrinks RD");

        // 4. No rating floor and no loss protection: every loss lowers rating, including a top player
        //    losing to a lower-rated opponent and a player already far below the initial rating.
        var top = new Glicko2Rating(3000, 50, 0.06);
        var lower = new Glicko2Rating(1500, 350, 0.06);
        var topLoss = Glicko2.Update(top, lower, 0.0);
        Check(topLoss.Rating < top.Rating, $"top player must drop after losing to a lower-rated player: {top.Rating} -> {topLoss.Rating}");
        Check(Sane(topLoss), "top loss finite and inside RD bounds");
        var streak = initial;
        double previous = streak.Rating;
        for (int i = 0; i < 40; i++)
        {
            // Always against a fresh 1500 / RD 350 opponent; losses must keep lowering the rating.
            var next = Glicko2.Update(streak, initial, 0.0);
            Check(next.Rating < previous, $"loss {i + 1} must lower rating: {previous} -> {next.Rating}");
            Check(Sane(next), $"loss {i + 1} finite and inside RD bounds");
            streak = next;
            previous = next.Rating;
        }
        Check(streak.Rating < 1000 && streak.Rating < initial.Rating - 500,
            $"40 straight losses must fall far below the initial rating, got {streak.Rating}");
        var deep = new Glicko2Rating(-5000, 50, 0.06);
        var deepLoss = Glicko2.Update(deep, initial, 0.0);
        Check(deepLoss.Rating < deep.Rating, $"a loss below zero still lowers rating: {deep.Rating} -> {deepLoss.Rating}");
        var deepEstablished = Glicko2.Update(new Glicko2Rating(-5000, 350, 0.06), initial, 0.0);
        Check(deepEstablished.Rating < -5000, "no hidden floor at 0 for a high-RD player either");
        // The underdog winning is rewarded, and beating a stronger opponent gains more than beating a weaker one.
        var upset = Glicko2.Update(new Glicko2Rating(1500, 150, 0.06), new Glicko2Rating(1800, 100, 0.06), 1.0);
        var expected = Glicko2.Update(new Glicko2Rating(1500, 150, 0.06), new Glicko2Rating(1200, 100, 0.06), 1.0);
        Check(upset.Rating > 1500 && expected.Rating > 1500 && upset.Rating > expected.Rating,
            "beating a higher-rated opponent gains more than beating a lower-rated one");
        var heavyFavouriteWin = Glicko2.Update(new Glicko2Rating(1800, 100, 0.06), new Glicko2Rating(1200, 300, 0.06), 1.0);
        Check(heavyFavouriteWin.Rating > 1800 && heavyFavouriteWin.Rating - 1800 < upset.Rating - 1500,
            "an expected win gains little; an upset gains more");

        // 5. RD bounds: output is always clamped to [50, 350], including tiny/huge input deviations.
        var bounded = initial;
        for (int i = 0; i < 24; i++)
        {
            bounded = Glicko2.Update(bounded, initial, i % 4 == 0 ? 1.0 : 0.0);
            Check(bounded.RatingDeviation is >= Glicko2Rating.MinRd and <= Glicko2Rating.MaxRd,
                $"RD after game {i + 1} out of bounds: {bounded.RatingDeviation}");
            Check(bounded.Volatility > 0 && double.IsFinite(bounded.Volatility), "volatility stays finite and positive");
        }
        var tinyRd = Glicko2.Update(new Glicko2Rating(1500, 0, 0.06), initial, 1.0);
        Check(tinyRd.RatingDeviation >= Glicko2Rating.MinRd && tinyRd.RatingDeviation <= Glicko2Rating.MaxRd,
            $"RD 0 input clamps to operational bounds, got {tinyRd.RatingDeviation}");
        var oversizeRd = Glicko2.Update(new Glicko2Rating(1500, 5000, 0.06), initial, 1.0);
        Check(oversizeRd.RatingDeviation >= Glicko2Rating.MinRd && oversizeRd.RatingDeviation <= Glicko2Rating.MaxRd,
            $"oversized RD input clamps to operational bounds, got {oversizeRd.RatingDeviation}");
        // No games in a period: only Step 6 applies. Rating and volatility are unchanged (no decay);
        // RD inflates by sigma and is clamped to 350.
        var idle = Glicko2.UpdatePeriod(new Glicko2Rating(1600, 100, 0.06), []);
        Check(idle.Rating == 1600 && idle.Volatility == 0.06, "idle period keeps rating and volatility (no rating decay)");
        Check(idle.RatingDeviation > 100 && idle.RatingDeviation <= 350, $"idle period inflates RD, got {idle.RatingDeviation}");
        var idleNearCap = Glicko2.UpdatePeriod(new Glicko2Rating(1600, 349, 0.06), []);
        Check(idleNearCap.RatingDeviation > 349 && idleNearCap.RatingDeviation < 350, "idle RD inflates slightly from 349");
        var idleCapped = Glicko2.UpdatePeriod(new Glicko2Rating(1600, 350, 0.06), []);
        Check(idleCapped.RatingDeviation == Glicko2Rating.MaxRd, "idle RD inflation clamps at 350");
        Check(Sane(idle) && Sane(idleCapped), "idle RD results finite and inside bounds");

        // 6. Extreme (but finite, valid) inputs must never produce NaN or Infinity.
        var extremes = new (Glicko2Rating Player, Glicko2Rating Opponent, double Score, string Name)[]
        {
            (new(1e9, 350, 0.06), new(1500, 350, 0.06), 1.0, "huge rating wins"),
            (new(1e9, 350, 0.06), new(1500, 350, 0.06), 0.0, "huge rating loses"),
            (new(-1e9, 350, 0.06), new(1500, 350, 0.06), 0.0, "very low rating loses"),
            (new(-1e9, 350, 0.06), new(1500, 350, 0.06), 1.0, "very low rating wins"),
            (new(1500, 350, 0.06), new(1e9, 350, 0.06), 1.0, "1500 beats 1e9"),
            (new(1500, 350, 0.06), new(-1e9, 350, 0.06), 0.0, "1500 loses to -1e9"),
            (new(1e300, 350, 0.06), new(-1e300, 350, 0.06), 1.0, "1e300 beats -1e300"),
            (new(1e300, 350, 0.06), new(-1e300, 350, 0.06), 0.0, "1e300 loses to -1e300"),
            (new(double.MaxValue, 350, 0.06), new(-double.MaxValue, 350, 0.06), 1.0, "double.MaxValue beats -double.MaxValue"),
            (new(double.MaxValue, 350, 0.06), new(0, 350, 0.06), 0.0, "double.MaxValue loses to 0"),
            (new(1500, 0, 0.06), new(1500, 0, 0.06), 1.0, "zero RD both sides"),
            (new(1500, 1e4, 0.06), new(1500, 1e4, 0.06), 0.5, "very high RD draw"),
            (new(1500, 350, 1e-300), new(1500, 350, 0.06), 1.0, "subnormal tiny volatility"),
            (new(1500, 350, 100), new(1500, 350, 0.06), 1.0, "large volatility"),
            (new(1500, 350, 1e9), new(1500, 350, 0.06), 0.0, "absurd volatility"),
            (new(-1e12, 350, 0.06), new(-1e12, 350, 0.06), 0.5, "very low equal draw"),
        };
        foreach (var (p, o, score, name) in extremes)
        {
            Glicko2Rating result;
            try { result = Glicko2.Update(p, o, score); }
            catch (Exception e) { throw new InvalidOperationException($"Glicko-2: extreme input threw for {name}: {e.GetType().Name}: {e.Message}"); }
            Check(Sane(result), $"extreme input {name} must stay finite with RD in [50,350], got ({result.Rating}, {result.RatingDeviation}, {result.Volatility})");
        }
        // A multi-opponent extreme period is equally safe.
        var extremePeriod = Glicko2.UpdatePeriod(new Glicko2Rating(1e300, 350, 0.06), [
            (new Glicko2Rating(-1e300, 350, 0.06), 1.0),
            (new Glicko2Rating(1e300, 0, 1e-300), 0.0),
            (new Glicko2Rating(0, 1e4, 1e9), 0.5),
        ]);
        Check(Sane(extremePeriod), "extreme multi-opponent period finite");

        // 7. Determinism: identical inputs give bit-identical outputs (also across repeated periods).
        var repeat1 = Glicko2.UpdatePeriod(examplePlayer, [
            (new Glicko2Rating(1400, 30, 0.06), 1.0),
            (new Glicko2Rating(1550, 100, 0.06), 0.0),
            (new Glicko2Rating(1700, 300, 0.06), 0.0),
        ]);
        var repeat2 = Glicko2.UpdatePeriod(examplePlayer, [
            (new Glicko2Rating(1400, 30, 0.06), 1.0),
            (new Glicko2Rating(1550, 100, 0.06), 0.0),
            (new Glicko2Rating(1700, 300, 0.06), 0.0),
        ]);
        Check(repeat1 == golden && repeat2 == golden, "repeated updates are bit-identical");
        var chainA = Glicko2.Update(Glicko2.Update(win, loss, 1.0), initial, 0.5);
        var chainB = Glicko2.Update(Glicko2.Update(win, loss, 1.0), initial, 0.5);
        Check(chainA == chainB, "deterministic chained updates");

        // 8. Score and input validation.
        foreach (double bad in new[] { -0.1, 0.25, 0.75, 1.1, 2.0, -1.0, double.NaN, double.PositiveInfinity, double.NegativeInfinity })
        {
            RejectScore(() => Glicko2.Update(initial, initial, bad), $"single score {bad}");
            RejectScore(() => Glicko2.UpdatePeriod(initial, [(initial, bad)]), $"period score {bad}");
            RejectScore(() => Glicko2.UpdatePeriod(initial, [(initial, 0.5), (initial, bad)]), $"period later score {bad}");
        }
        foreach (double ok in new[] { 0.0, 0.5, 1.0 })
        {
            var accepted = Glicko2.Update(initial, initial, ok);
            Check(Sane(accepted), $"valid score {ok} accepted");
        }
        var badStates = new (Glicko2Rating Rating, string Name)[]
        {
            (new(double.NaN, 350, 0.06), "NaN rating"),
            (new(double.PositiveInfinity, 350, 0.06), "infinite rating"),
            (new(double.NegativeInfinity, 350, 0.06), "-infinite rating"),
            (new(1500, double.NaN, 0.06), "NaN RD"),
            (new(1500, double.PositiveInfinity, 0.06), "infinite RD"),
            (new(1500, -1, 0.06), "negative RD"),
            (new(1500, 350, double.NaN), "NaN volatility"),
            (new(1500, 350, double.PositiveInfinity), "infinite volatility"),
            (new(1500, 350, 0), "zero volatility"),
            (new(1500, 350, -0.06), "negative volatility"),
        };
        foreach (var (bad, name) in badStates)
        {
            RejectState(() => Glicko2.Update(bad, initial, 1.0), $"player {name}");
            RejectState(() => Glicko2.Update(initial, bad, 1.0), $"opponent {name}");
            RejectState(() => Glicko2.UpdatePeriod(bad, [(initial, 1.0)]), $"period player {name}");
            RejectState(() => Glicko2.UpdatePeriod(initial, [(bad, 1.0)]), $"period opponent {name}");
        }
        bool nullRejected = false;
        try { Glicko2.UpdatePeriod(initial, null!); }
        catch (ArgumentNullException) { nullRejected = true; }
        Check(nullRejected, "null result list is rejected");

        Console.WriteLine("GLICKO2 PASS golden=1464.05/151.52/0.059996 (paper 1464.06/151.52/0.05999), no floor, RD bounds, finite extremes, validation, determinism");
    }
}
