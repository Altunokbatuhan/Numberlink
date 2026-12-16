using System;

namespace NumberLink.Core
{
    /// Puan kuralları (GameConfig'ten gelir). Saf C#.
    public readonly struct ScoreRules
    {
        public readonly int EasyPoints, MediumPoints, HardPoints;
        public readonly bool ComboEnabled;
        public readonly int StepPercent, MaxPercent;

        public ScoreRules(int easy, int medium, int hard, bool comboEnabled, int stepPercent, int maxPercent)
        {
            EasyPoints = easy; MediumPoints = medium; HardPoints = hard;
            ComboEnabled = comboEnabled; StepPercent = stepPercent; MaxPercent = maxPercent;
        }

        public int BasePoints(PuzzleDifficulty d) =>
            d == PuzzleDifficulty.Easy ? EasyPoints : d == PuzzleDifficulty.Medium ? MediumPoints : HardPoints;

        /// Çarpan yüzde olarak: 100 = x1.0. Seri 0 iken de 100.
        public int MultiplierPercent(int streak)
        {
            if (!ComboEnabled || streak <= 1) return 100;
            return Math.Min(100 + StepPercent * (streak - 1), MaxPercent);
        }
    }

    /// Kayıt edilen puan durumu.
    [Serializable]
    public class ScoreState
    {
        public int seriesScore;
        public int streak;
        public int record;
        public bool recordBrokenThisSeries;
    }

    public struct SolveResult
    {
        public int Gained;
        public int Streak;
        public int MultiplierPercent;
        public int SeriesScore;
        public bool RecordChanged;
        public bool RecordBroken;   // "Rekor kırıldı" bildirilecek mi
        public int OldRecord;
        public int Record;
    }

    public struct SkipResult
    {
        public int LostStreak;      // 0 ise ComboReset yayınlanmaz
        public bool StreakChanged;
        public bool ScoreChanged;
    }

    /// Seri puanı, kombo ve rekor (Docs/Tasarim.md §2.2–2.4).
    public class ScoreKeeper
    {
        public ScoreRules Rules;
        public ScoreState State { get; private set; }

        public ScoreKeeper(ScoreRules rules, ScoreState state = null)
        {
            Rules = rules;
            State = state ?? new ScoreState();
        }

        public int MultiplierPercent => Rules.MultiplierPercent(State.streak);

        public SolveResult Solve(PuzzleDifficulty difficulty)
        {
            var s = State;
            s.streak++;
            int mult = Rules.MultiplierPercent(s.streak);
            int gained = Rules.BasePoints(difficulty) * mult / 100;
            s.seriesScore += gained;

            var r = new SolveResult
            {
                Gained = gained, Streak = s.streak, MultiplierPercent = mult,
                SeriesScore = s.seriesScore, OldRecord = s.record
            };
            if (s.seriesScore > s.record)
            {
                r.RecordChanged = true;
                // Seride rekor ilk kez geçildiğinde işaretlenir; önceki rekor 0 ise
                // (ilk oyun) bildirim yapılmaz ama işaret yine konur, yoksa aynı
                // serinin sonraki çözümü kendi puanını "kırmış" sayılırdı.
                if (!s.recordBrokenThisSeries)
                {
                    s.recordBrokenThisSeries = true;
                    r.RecordBroken = s.record > 0;
                }
                s.record = s.seriesScore;
            }
            r.Record = s.record;
            return r;
        }

        public SkipResult Skip()
        {
            var s = State;
            var r = new SkipResult
            {
                LostStreak = s.streak,
                StreakChanged = s.streak != 0,
                ScoreChanged = s.seriesScore != 0
            };
            s.streak = 0;
            s.seriesScore = 0;
            s.recordBrokenThisSeries = false;
            return r;
        }
    }
}
