using Seasbroker.Modules.Matching.Application.Engine;

namespace Seasbroker.Modules.Matching.Tests;

public class CharterScoreCalculatorTests
{
    private static readonly IReadOnlyDictionary<string, decimal> Defaults = CharterCriteria.DefaultWeights;

    private static CharterCandidate Candidate(
        string name = "V", double capacity = 1000, decimal total = 10000, AreaFit fit = AreaFit.Exact, int done = 0, int failed = 0) =>
        new(Guid.NewGuid(), name, "Co", capacity, total, fit, done, failed);

    [Fact]
    public void ScoreNeverExceeds100_AndIsRoundedToTwoDecimals()
    {
        var c = Candidate(capacity: 500, total: 100, done: 10);

        var s = CharterScoreCalculator.Score(c, requiredCapacity: 500, cheapestTotal: 100, Defaults);

        Assert.InRange(s.TotalScore, 0m, 100m);
        Assert.Equal(Math.Round(s.TotalScore, 2), s.TotalScore);
    }

    [Fact]
    public void PerfectCandidate_ScoresFullMarks()
    {
        var c = Candidate(capacity: 500, total: 100, done: 5, failed: 0);

        var s = CharterScoreCalculator.Score(c, 500, 100, Defaults);

        Assert.Equal(100m, s.TotalScore);
    }

    [Fact]
    public void ExactArea_BeatsSameGroupArea()
    {
        var exact = CharterScoreCalculator.Score(Candidate(fit: AreaFit.Exact), 500, 10000, Defaults);
        var group = CharterScoreCalculator.Score(Candidate(fit: AreaFit.SameGroup), 500, 10000, Defaults);

        Assert.True(exact.TotalScore > group.TotalScore);
        Assert.Equal(35m * CharterScoreCalculator.SameGroupAreaRatio / 100m * 100m, group.Breakdown[CharterCriteria.Area]);
    }

    [Fact]
    public void CheaperTotalCost_ScoresHigher()
    {
        var cheap = CharterScoreCalculator.Score(Candidate(total: 5000), 500, 5000, Defaults);
        var dear = CharterScoreCalculator.Score(Candidate(total: 10000), 500, 5000, Defaults);

        Assert.Equal(30m, cheap.Breakdown[CharterCriteria.Price]);
        Assert.Equal(15m, dear.Breakdown[CharterCriteria.Price]);
    }

    [Fact]
    public void TighterCapacityFit_ScoresHigher()
    {
        var tight = CharterScoreCalculator.Score(Candidate(capacity: 600), 500, 10000, Defaults);
        var loose = CharterScoreCalculator.Score(Candidate(capacity: 5000), 500, 10000, Defaults);

        Assert.True(tight.Breakdown[CharterCriteria.Capacity] > loose.Breakdown[CharterCriteria.Capacity]);
    }

    [Fact]
    public void NoTonnageRequested_CostsNoPoints()
    {
        var s = CharterScoreCalculator.Score(Candidate(capacity: 0), 0, 10000, Defaults);

        Assert.Equal(20m, s.Breakdown[CharterCriteria.Capacity]);
        Assert.Contains("no minimum tonnage", s.Explanation);
    }

    [Fact]
    public void NoHistory_IsNeutral_NotPerfectAndNotZero()
    {
        var s = CharterScoreCalculator.Score(Candidate(), 500, 10000, Defaults);

        Assert.Equal(9m, s.Breakdown[CharterCriteria.Reliability]); // 0.6 x 15
    }

    [Fact]
    public void FailedBookings_LowerReliability()
    {
        var clean = CharterScoreCalculator.Score(Candidate(done: 4, failed: 0), 500, 10000, Defaults);
        var flaky = CharterScoreCalculator.Score(Candidate(done: 2, failed: 2), 500, 10000, Defaults);

        Assert.True(clean.Breakdown[CharterCriteria.Reliability] > flaky.Breakdown[CharterCriteria.Reliability]);
    }

    [Fact]
    public void WeightsAreNormalised_SoScalingThemChangesNothing()
    {
        var doubled = Defaults.ToDictionary(kv => kv.Key, kv => kv.Value * 2);
        var c = Candidate(fit: AreaFit.SameGroup, done: 1);

        var a = CharterScoreCalculator.Score(c, 500, 8000, Defaults);
        var b = CharterScoreCalculator.Score(c, 500, 8000, doubled);

        Assert.Equal(a.TotalScore, b.TotalScore);
    }

    [Fact]
    public void ZeroOrMissingWeights_DoNotCrash()
    {
        var zero = Defaults.ToDictionary(kv => kv.Key, _ => 0m);

        Assert.Equal(0m, CharterScoreCalculator.Score(Candidate(), 500, 10000, zero).TotalScore);
        Assert.InRange(CharterScoreCalculator.Score(Candidate(), 500, 10000, new Dictionary<string, decimal>()).TotalScore, 1m, 100m);
    }

    [Fact]
    public void ScoreAll_OrdersByScore_ThenPrice_ThenName_Deterministically()
    {
        var list = new[]
        {
            Candidate("B", total: 10000),
            Candidate("A", total: 10000),
            Candidate("Cheap", total: 5000),
        };

        var ranked = CharterScoreCalculator.ScoreAll(list, 500, Defaults);

        Assert.Equal(["Cheap", "A", "B"], ranked.Select(r => r.Candidate.VesselName));
    }

    [Fact]
    public void ScoreAll_WithNoCandidates_IsEmpty() =>
        Assert.Empty(CharterScoreCalculator.ScoreAll([], 500, Defaults));

    [Fact]
    public void ResolveAreaFit_ExactSameGroupAndNone()
    {
        string? GroupOf(string a) => a switch { "Red Sea" or "Gulf of Suez" => "ME", "North Sea" => "EU", _ => null };

        Assert.Equal(AreaFit.Exact, CharterScoreCalculator.ResolveAreaFit("red sea", " Red Sea ", GroupOf));
        Assert.Equal(AreaFit.SameGroup, CharterScoreCalculator.ResolveAreaFit("Red Sea", "Gulf of Suez", GroupOf));
        Assert.Equal(AreaFit.None, CharterScoreCalculator.ResolveAreaFit("Red Sea", "North Sea", GroupOf));
        Assert.Equal(AreaFit.None, CharterScoreCalculator.ResolveAreaFit("Red Sea", null, GroupOf));   // never guess
        Assert.Equal(AreaFit.None, CharterScoreCalculator.ResolveAreaFit("Nowhere", "Elsewhere", GroupOf));
    }

    [Fact]
    public void Explanation_MentionsVesselCompanyAndWhyItWasPicked()
    {
        var s = CharterScoreCalculator.Score(Candidate("MV Atlas", done: 3), 500, 10000, Defaults);

        Assert.Contains("MV Atlas", s.Explanation);
        Assert.Contains("requested area", s.Explanation);
        Assert.Contains("lowest estimated total cost", s.Explanation);
        Assert.Contains("3 of 3", s.Explanation);
    }
}
