using System.Collections.Generic;
using NumberLink.Core;
using UnityEditor;
using UnityEngine;

namespace NumberLink.EditorTools
{
    /// Test paketi yerine menüden çalışan doğrulama (Docs/Tasarim.md §5).
    public static class CoreValidation
    {
        private static List<string> failures;
        private static int total;

        private static void Check(string name, bool ok)
        {
            total++;
            if (!ok) failures.Add(name);
        }

        private static string Finish(string title)
        {
            string summary = $"[Dogrulama] {title}: {total - failures.Count}/{total} gecti";
            if (failures.Count == 0) Debug.Log(summary);
            else Debug.LogError(summary + "\nBasarisiz: " + string.Join(", ", failures));
            return summary;
        }

        [MenuItem("Tools/NumberLink/Dogrula/Kurallar")]
        public static string RunRules()
        {
            failures = new List<string>(); total = 0;

            // Ekleme 0→1→2, sonra değişmez; çözüm algılama
            var b = HashiBoard.Parse("2.2/.../...");
            var r = b.TryAdd(0, 0, 0, 2);
            Check("ekle 1", r.Outcome == AddOutcome.Added && r.Count == 1 && !r.FromCompleted);
            r = b.TryAdd(0, 2, 0, 0);
            Check("ekle 2 (ters yon)", r.Outcome == AddOutcome.Added && r.Count == 2 && r.FromCompleted && r.ToCompleted);
            r = b.TryAdd(0, 0, 0, 2);
            Check("2'den sonra degismez", r.Outcome == AddOutcome.AlreadyMax && b.BridgeCount(0, 0, 0, 2) == 2);
            Check("cozuldu", b.IsSolved);

            // Bağlantıyı tamamen silme
            var rm = b.RemoveConnection(0, 0, 0, 2);
            Check("cift kopru tek seferde silinir", rm.Removed == 2 && b.BridgeCount(0, 0, 0, 2) == 0);
            Check("silinince yeniden acilir", rm.FromReopened && rm.ToReopened && b.RemainingAt(0, 0) == 2 && !b.IsSolved);
            Check("bos baglanti silme", b.RemoveConnection(0, 0, 0, 2).Removed == 0);

            // Sayısı 0 olan uç
            b = HashiBoard.Parse("1.2/.../..2");
            b.TryAdd(0, 0, 0, 2);
            r = b.TryAdd(0, 0, 0, 2);
            Check("0 uca eklenmez", r.Outcome == AddOutcome.ZeroCell && r.FromIsZero && !r.ToIsZero);
            Check("0 reddi sayilari degistirmez", b.RemainingAt(0, 2) == 1 && b.BridgeCount(0, 0, 0, 2) == 1);
            Check("sayi eksiye dusmez", b.RemainingAt(0, 0) == 0);

            b = HashiBoard.Parse("1.1/.../...");
            b.TryAdd(0, 0, 0, 2);
            r = b.TryAdd(0, 0, 0, 2);
            Check("iki uc da 0", r.Outcome == AddOutcome.ZeroCell && r.FromIsZero && r.ToIsZero);

            // Kesişme
            b = HashiBoard.Parse(".2./1.1/.2.");
            Check("dikey eklenir", b.TryAdd(0, 1, 2, 1).Outcome == AddOutcome.Added);
            Check("kesisen eklenmez", b.TryAdd(1, 0, 1, 2).Outcome == AddOutcome.Crossing && b.BridgeCount(1, 0, 1, 2) == 0);
            Check("mevcut kopruye ikinci eklenir", b.TryAdd(0, 1, 2, 1).Outcome == AddOutcome.Added);
            b.RemoveConnection(0, 1, 2, 1);
            Check("silindikten sonra kesisme yok", b.TryAdd(1, 0, 1, 2).Outcome == AddOutcome.Added);

            // Komşuluk
            b = HashiBoard.Parse("1.2.1/...../...../...../1....");
            Check("arada ada varsa komsu degil", !b.AreNeighbors(0, 0, 0, 4));
            Check("bosluk atlanir", b.AreNeighbors(0, 0, 0, 2) && b.AreNeighbors(0, 0, 4, 0));
            Check("capraz komsu degil", b.TryAdd(0, 2, 4, 0).Outcome == AddOutcome.NotNeighbors);
            Check("ayni hucre", b.TryAdd(0, 0, 0, 0).Outcome == AddOutcome.NotNeighbors);
            Check("bos hucre", b.TryAdd(0, 1, 0, 2).Outcome == AddOutcome.NotNeighbors);

            // İndeks: row * Size + col
            b = HashiBoard.Parse("12./.../..3");
            Check("indeks", b.ClueAt(0, 1) == 2 && b.ClueAt(2, 2) == 3 && b.ClueAt(1, 0) == 0);

            return Finish("Kurallar");
        }

        [MenuItem("Tools/NumberLink/Dogrula/Puan")]
        public static string RunScore()
        {
            failures = new List<string>(); total = 0;
            var rules = new ScoreRules(100, 200, 350, true, 10, 200);

            var k = new ScoreKeeper(rules);
            var s = k.Solve(PuzzleDifficulty.Easy);
            Check("ilk cozum 100", s.Gained == 100 && s.Streak == 1 && s.MultiplierPercent == 100);
            Check("ilk rekor bildirilmez", s.RecordChanged && !s.RecordBroken && s.Record == 100);
            s = k.Solve(PuzzleDifficulty.Medium);
            Check("orta x1.1 = 220", s.Gained == 220 && s.SeriesScore == 320);
            Check("ayni seride kendini kirmaz", s.RecordChanged && !s.RecordBroken && s.Record == 320);

            k = new ScoreKeeper(rules);
            bool ladder = true;
            for (int i = 1; i <= 12; i++)
            {
                s = k.Solve(PuzzleDifficulty.Easy);
                int expected = i >= 11 ? 200 : 100 + 10 * (i - 1);
                if (s.MultiplierPercent != expected || s.Gained != expected) ladder = false;
            }
            Check("carpan 1.0→2.0, tavan 11. cozum", ladder);

            k = new ScoreKeeper(rules, new ScoreState { streak = 3 });
            Check("zor x1.3 = 455", k.Solve(PuzzleDifficulty.Hard).Gained == 455);

            // Atla
            k = new ScoreKeeper(rules);
            k.Solve(PuzzleDifficulty.Easy); k.Solve(PuzzleDifficulty.Easy);
            var sk = k.Skip();
            Check("atla seriyi sifirlar", sk.LostStreak == 2 && sk.StreakChanged && sk.ScoreChanged
                && k.State.streak == 0 && k.State.seriesScore == 0 && k.State.record == 210);
            sk = k.Skip();
            Check("seri 0 iken atla", sk.LostStreak == 0 && !sk.StreakChanged && !sk.ScoreChanged);

            // Rekor kırılması seride bir kez
            s = k.Solve(PuzzleDifficulty.Easy);
            Check("rekor altinda degismez", !s.RecordChanged && !s.RecordBroken && s.Record == 210);
            s = k.Solve(PuzzleDifficulty.Medium);
            Check("rekor kirildi", s.RecordChanged && s.RecordBroken && s.OldRecord == 210 && s.Record == 320);
            s = k.Solve(PuzzleDifficulty.Easy);
            Check("ayni seride ikinci bildirim yok", s.RecordChanged && !s.RecordBroken);
            k.Skip();
            s = k.Solve(PuzzleDifficulty.Hard); // 350 < 440
            Check("yeni seride rekor altinda", !s.RecordChanged);
            s = k.Solve(PuzzleDifficulty.Hard); // 350 + 385 = 735 > 440
            Check("yeni seride yeniden bildirilir", s.RecordBroken && s.OldRecord == 440 && s.Record == 735);

            // Kombo kapalı
            k = new ScoreKeeper(new ScoreRules(100, 200, 350, false, 10, 200));
            bool flat = true;
            for (int i = 0; i < 5; i++) if (k.Solve(PuzzleDifficulty.Medium).Gained != 200) flat = false;
            Check("kombo kapali carpan 1", flat && k.State.streak == 5 && k.State.record == 1000);

            // GameConfig varsayılanları
            var cfg = ScriptableObject.CreateInstance<GameConfig>();
            var cr = cfg.ToScoreRules();
            Check("GameConfig varsayilanlari", cr.EasyPoints == 100 && cr.MediumPoints == 200 && cr.HardPoints == 350
                && cr.ComboEnabled && cr.StepPercent == 10 && cr.MaxPercent == 200 && Mathf.Approximately(cfg.nextPuzzleDelay, 0.5f));
            Object.DestroyImmediate(cfg);

            return Finish("Puan");
        }
    }
}
