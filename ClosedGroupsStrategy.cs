using System;
using System.Numerics;

namespace lab1;

public sealed class ClosedGroupsStrategy : ISkipStrategy
{
    public string Name => "Closed Groups";

    private const int Subjects = 6;
    private const int SemesterDays = 100;
    private const int AllSubjects = (1 << Subjects) - 1;
    private const int AllRules = (1 << 21) - 1;
    private static readonly int[] Predictions = MakePredictions();

    private static int[] MakePredictions()
    {
        var predictions = new int[1 << Subjects];
        for (int x = 0; x < predictions.Length; x++)
        {
            int mask = x, index = Subjects;
            for (int i = 0; i < Subjects; i++)
                for (int j = 0; j < i; j++, index++)
                    mask |= (((x >> i) ^ (x >> j)) & 1) << index;
            predictions[x] = mask;
        }
        return predictions;
    }

    private static int Count(int mask) => BitOperations.PopCount((uint)mask);

    private static int Weight(int rules) => 2 * Count(rules) + 3 * Count(rules & AllSubjects);

    public bool[] DecideDay(int day, IReadOnlyStudentHistory history)
    {
        Span<int> valid = stackalloc int[Subjects];
        valid.Fill(AllRules);
        int yesterday = 0, seen = 0, score = SemesterDays;

        for (int d = 0; d < day; d++)
        {
            int today = 0, predictions = Predictions[yesterday];
            for (int i = 0; i < Subjects; i++)
            {
                var subject = (Subject)i;
                bool attended = history.Attended(d, subject);
                if (!attended) score++;
                bool asked = attended && history.WasAsked(d, subject) == true;
                if (asked) today |= 1 << i;
                valid[i] &= asked ? predictions : ~predictions;
            }
            seen |= today;
            yesterday = today;
        }

        int skip = Plan(valid, yesterday, day, score, seen);
        var attend = new bool[Subjects];
        for (int i = 0; i < Subjects; i++) attend[i] = (skip & (1 << i)) == 0;
        return attend;
    }

    private static double ExpectedClosed(int n, double totalWeight)
    {
        Span<double> noExtension = stackalloc double[Subjects + 1];
        double mean = 0;
        for (int b = n; b >= 0; b--)
        {
            double sum = 0, choose = 1;
            for (int k = 1; k <= n - b; k++)
            {
                choose *= (double)(n - b - k + 1) / k;
                int m = b + k;
                double probability = m * (m + 4) / totalWeight;
                double mass = choose * Math.Pow(probability, k) * noExtension[m];
                sum += mass;
                if (b == 0) mean += k * mass;
            }
            noExtension[b] = 1 - sum;
        }
        return mean;
    }

    private static int Plan(ReadOnlySpan<int> valid, int yesterday, int day, int score, int seen)
    {
        if (day < 5) return 0;
        double randomWeight = Math.ScaleB(30, -day);
        double deterministic = 0;
        for (int i = 0; i < Subjects; i++)
        {
            int weight = Weight(valid[i]);
            deterministic += weight / (weight + randomWeight);
        }

        Span<double> margin = stackalloc double[Subjects];
        for (int i = 0; i < Subjects; i++)
        {
            double totalWeight = Weight(valid[i]) + randomWeight;
            double risk = (Weight(valid[i] & Predictions[yesterday]) + randomWeight * .5) / totalWeight;

            int silent = AllSubjects & ~(seen | (1 << i));
            double closed = silent == 0 ? 0 : ExpectedClosed(Count(silent),
                Weight(valid[BitOperations.TrailingZeroCount(silent)]) + randomWeight);
            double dailySkips = .5 * (deterministic - Weight(valid[i]) / totalWeight + closed);
            margin[i] = 1 / risk - 1 - score - dailySkips * (SemesterDays - day - 1);
        }

        int skip = 0;
        for (int k = 0; k < Subjects; k++)
        {
            int best = -1;
            for (int i = 0; i < Subjects; i++)
                if ((skip & (1 << i)) == 0 && margin[i] > k && (best < 0 || margin[i] > margin[best]))
                    best = i;
            if (best < 0) break;
            skip |= 1 << best;
        }
        return skip;
    }
}
