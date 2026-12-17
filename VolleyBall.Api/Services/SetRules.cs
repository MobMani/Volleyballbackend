using VolleyBall.Api.Models;

namespace VolleyBall.Api.Services;

/// <summary>
/// When a set and a match are over. A set is won by the first team to reach the set's points
/// (25, or 15 in the deciding set) with a lead of 2; if it is close, play goes on until one team
/// leads by 2 (26-24, 27-25, ...). Change the points with setPoints and decidingSetPoints in
/// tournament.json. The same rules are in the Angular app, src/app/services/set-rules.ts.
/// </summary>
public static class SetRules
{
    public const int DefaultSetPoints = 25;
    public const int DefaultDecidingSetPoints = 15;

    /// <summary>Points needed to win set number <paramref name="index"/> (0 for the first set).</summary>
    public static int Target(Tournament t, int index) =>
        t.BestOf > 1 && index == t.BestOf - 1
            ? t.DecidingSetPoints ?? DefaultDecidingSetPoints
            : t.SetPoints ?? DefaultSetPoints;

    /// <summary>True when the set has a winner.</summary>
    public static bool IsFinished(SetScore s, int target)
    {
        var high = Math.Max(s.Home, s.Away);
        return high >= target && Math.Abs(s.Home - s.Away) >= 2;
    }

    /// <summary>Why the set score cannot happen, or null when it can.</summary>
    public static string? Problem(SetScore s, int target)
    {
        if (s.Home < 0 || s.Away < 0 || s.Home > 99 || s.Away > 99) return "Points must be 0 to 99";
        var high = Math.Max(s.Home, s.Away);
        // Past the target, the set ends as soon as a team leads by 2.
        if (high > target && Math.Abs(s.Home - s.Away) > 2) return $"Past {target} the set ends at a 2-point lead";
        return null;
    }

    /// <summary>
    /// Why the score cannot be saved, or null when it can. While a match is live, the last set may
    /// still be going on; a completed match needs every set finished and a winner.
    /// </summary>
    public static string? CheckMatch(string status, IReadOnlyList<SetScore> sets, Tournament t)
    {
        if (!MatchStatus.All.Contains(status)) return "The status must be upcoming, live or completed.";
        if (status == MatchStatus.Upcoming)
            return sets.Count == 0 ? null : "A match that has not started has no set scores.";
        if (sets.Count > t.BestOf) return $"A best-of-{t.BestOf} match has {t.BestOf} sets at most.";

        var needed = Standings.SetsNeeded(t.BestOf);
        int home = 0, away = 0;
        for (var i = 0; i < sets.Count; i++)
        {
            var s = sets[i];
            var target = Target(t, i);
            if (Problem(s, target) is { } problem) return $"Set {i + 1}: {problem}.";
            if (home == needed || away == needed) return $"Set {i + 1} was not needed: the match was already won.";
            var last = i == sets.Count - 1;
            if (!IsFinished(s, target))
            {
                if (status == MatchStatus.Completed || !last)
                    return $"Set {i + 1} is not finished: a team needs {target} points and a 2-point lead.";
                continue;
            }
            if (s.Home > s.Away) home++;
            else away++;
        }
        if (status == MatchStatus.Completed && home != needed && away != needed)
            return $"A finished match needs a team to win {needed} set{(needed == 1 ? "" : "s")}.";
        return null;
    }
}
