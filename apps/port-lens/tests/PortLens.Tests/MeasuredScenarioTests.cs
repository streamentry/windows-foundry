using PortLens.Core;
using Xunit;
using Xunit.Abstractions;

namespace PortLens.Tests;

/// <summary>
/// Regression tests driven by real-socket measurements recorded on Windows 11 x64 (no live sockets here, so they are
/// deterministic on CI). Each row of Fixtures/measured-2026-12-19.tsv holds the netstat rows a separate holder process
/// produced for one port, the real Winsock result of a default and an exclusive bind (or a connect), and the verdict
/// recorded by the harness Fixtures/measure-port-scenarios.cs.txt. The measuring PC had no excluded port ranges.
/// Fixtures/measured-2026-12-15.tsv is an earlier independent run of 80 of the same cases (different diagnosis engine);
/// only its measured outcomes are used here, to check that the Winsock behavior reproduced.
/// </summary>
public class MeasuredScenarioTests(ITestOutputHelper output)
{
    public sealed record Case(string Scenario, string Probe, int Port, string Default, string Exclusive, Verdict Recorded, string Snapshot)
    {
        public bool Connect => Probe.StartsWith("connect ", StringComparison.Ordinal);
        public string Protocol => Probe.Split(' ')[1];
        public string Target => Probe.Split(' ')[2];
        public string NormalizedSnapshot => Snapshot.Replace(":" + Port + "|", ":P|", StringComparison.Ordinal);
        public override string ToString() => $"{Scenario} / {Probe}";
    }

    private static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "Fixtures", name);

    private static IEnumerable<string[]> Rows(string name) =>
        File.ReadAllLines(Fixture(name)).Where(l => l.Length > 0 && !l.StartsWith('#')).Skip(1).Select(l => l.Split('\t'));

    public static readonly IReadOnlyList<Case> Cases = Rows("measured-2026-12-19.tsv")
        .Select(c => new Case(c[0], c[1], int.Parse(c[2]), c[3], c[4], Enum.Parse<Verdict>(c[5]), c.Length > 6 ? c[6] : ""))
        .ToArray();

    public static TheoryData<int> CaseIndexes()
    {
        var data = new TheoryData<int>();
        for (int i = 0; i < Cases.Count; i++) data.Add(i);
        return data;
    }

    private static Endpoint[] Snapshot(Case c) => c.Snapshot.Length == 0 ? [] : c.Snapshot.Split(" ; ").Select(r =>
    {
        var f = r.Split('|');
        return new Endpoint(f[0], f[1], f[2], f[3], int.Parse(f[4]), int.Parse(f[1][(f[1].LastIndexOf(':') + 1)..]));
    }).ToArray();

    private static Diagnosis Diagnose(Case c) =>
        PortDiagnosis.Analyze(Snapshot(c), c.Protocol, c.Target, c.Port, c.Connect, reservations: [], processNames: null);

    /// <summary>The Winsock result a verdict commits to; null for Unknown.</summary>
    private static string? Predicted(Verdict v) => v switch
    {
        Verdict.InUse => "AddressAlreadyInUse",
        Verdict.Reserved => "AccessDenied",
        Verdict.AddressMismatch or Verdict.NoListener => "ConnectionRefused",
        Verdict.ListenerPresent or Verdict.NoConflictObserved => "ok",
        _ => null,
    };

    private static bool Matches(Case c, string predicted) => predicted == c.Default && (c.Connect || predicted == c.Exclusive);

    /// <summary>An Unknown is justified when socket options change the result, the default bind fails anyway, or another
    /// measured case with the same netstat rows and probe had a different result.</summary>
    private static bool UnknownJustified(Case c) =>
        c.Default != c.Exclusive && !c.Connect || c.Default != "ok" ||
        Cases.Any(o => o.Probe == c.Probe && o.NormalizedSnapshot == c.NormalizedSnapshot && (o.Default != c.Default || o.Exclusive != c.Exclusive));

    [Theory]
    [MemberData(nameof(CaseIndexes))]
    public void VerdictMatchesRecordedAndNeverContradictsWinsock(int index)
    {
        var c = Cases[index];
        var d = Diagnose(c);
        Assert.Equal(c.Recorded, d.Verdict);
        string? predicted = Predicted(d.Verdict);
        if (predicted is not null)
            Assert.True(Matches(c, predicted), $"{c}: {d.Verdict} predicts {predicted}, measured {c.Default}/{c.Exclusive}");
        Assert.NotEmpty(d.NextChecks);
        Assert.NotEmpty(d.Limits);
    }

    [Fact]
    public void DualModeAndTwoSeparateWildcardsLookIdenticalButBehaveDifferently()
    {
        var dual = Cases.Single(c => c.Scenario == "tcp :: dual-stack" && c.Probe == "bind TCP 0.0.0.0");
        var two = Cases.Single(c => c.Scenario == "tcp 0.0.0.0 + :: v6only" && c.Probe == "bind TCP 0.0.0.0");
        Assert.Equal(dual.NormalizedSnapshot, two.NormalizedSnapshot);
        Assert.Equal("ok", dual.Default);
        Assert.Equal("AddressAlreadyInUse", two.Default);
        Assert.Equal(Verdict.Unknown, Diagnose(dual).Verdict);
    }

    private sealed record Score(int Correct, int Justified, int Hedge, int Wrong, int ListRight, int ListPartial, int ListWrong,
        int ListWrongDoctorCorrect, int ListWrongDoctorUnknown);

    private static Score Evaluate(IEnumerable<Case> cases)
    {
        int correct = 0, justified = 0, hedge = 0, wrong = 0;
        int listRight = 0, listPartial = 0, listWrong = 0, listWrongDoctorCorrect = 0, listWrongDoctorUnknown = 0;
        foreach (var c in cases)
        {
            string? predicted = Predicted(Diagnose(c).Verdict);
            bool doctorCorrect = predicted is not null && Matches(c, predicted);
            if (predicted is null) { if (UnknownJustified(c)) justified++; else hedge++; }
            else if (doctorCorrect) correct++;
            else wrong++;

            // How a person reads TCPView or `netstat -ano`: the port is listed for that protocol -> a bind fails and a
            // connect works; not listed -> a bind works and a connect is refused.
            bool listed = Snapshot(c).Any(r => r.Protocol == c.Protocol);
            bool Agrees(string actual) => c.Connect ? listed == (actual == "ok") : listed == (actual != "ok");
            int agreements = c.Connect ? (Agrees(c.Default) ? 2 : 0) : (Agrees(c.Default) ? 1 : 0) + (Agrees(c.Exclusive) ? 1 : 0);
            if (agreements == 2) listRight++;
            else if (agreements == 1) listPartial++;
            else
            {
                listWrong++;
                if (doctorCorrect) listWrongDoctorCorrect++;
                else if (predicted is null) listWrongDoctorUnknown++;
            }
        }
        return new(correct, justified, hedge, wrong, listRight, listPartial, listWrong, listWrongDoctorCorrect, listWrongDoctorUnknown);
    }

    /// <summary>
    /// "Hedge" = Unknown where this data set did not show a different outcome (for example a specific bind under a
    /// non-exclusive wildcard holder). Not wrong, but a definite answer would have been right on this PC.
    /// </summary>
    [Fact]
    public void ScoreAgainstReadingTheConnectionList()
    {
        var all = Evaluate(Cases);
        var shared = Evaluate(Cases.Where(c => c.Scenario != "tcp 0.0.0.0 + :: v6only"));
        output.WriteLine($"All {Cases.Count}: {all}");
        output.WriteLine($"The 80 cases of the earlier run: {shared}");
        Assert.Equal(88, Cases.Count);
        Assert.Equal(new Score(68, 11, 9, 0, 59, 5, 24, 12, 12), all);
        Assert.Equal(new Score(64, 9, 7, 0, 53, 5, 22, 12, 10), shared);
    }

    [Fact]
    public void EarlierRunMeasuredTheSameWinsockOutcomes()
    {
        var earlier = Rows("measured-2026-12-15.tsv").ToDictionary(c => (c[0], c[1]), c => (c[2], c[3]));
        Assert.Equal(80, earlier.Count);
        foreach (var ((scenario, probe), outcome) in earlier)
        {
            var now = Cases.Single(c => c.Scenario == scenario && c.Probe == probe);
            Assert.Equal(outcome, (now.Default, now.Exclusive));
        }
    }
}
