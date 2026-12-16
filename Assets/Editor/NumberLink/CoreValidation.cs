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

        // Kaba kuvvet: her bağlantıya 0..2 dener, sayıları ve kesişmeyi kontrol eder.
        private static int BruteCount(HashiGraph g)
        {
            int n = g.Links.Length, found = 0;
            var counts = new int[n];
            int total = 1; for (int i = 0; i < n; i++) total *= 3;
            for (int code = 0; code < total; code++)
            {
                int x = code;
                for (int i = 0; i < n; i++) { counts[i] = x % 3; x /= 3; }
                var rem = new int[g.IslandCount];
                for (int i = 0; i < g.IslandCount; i++) rem[i] = g.Clues[g.IslandCell[i]];
                bool ok = true;
                for (int l = 0; l < n && ok; l++)
                {
                    rem[g.Links[l].A] -= counts[l]; rem[g.Links[l].B] -= counts[l];
                    if (counts[l] > 0) foreach (int c in g.Crossings[l]) if (counts[c] > 0) ok = false;
                }
                for (int i = 0; i < rem.Length && ok; i++) if (rem[i] != 0) ok = false;
                if (ok) found++;
            }
            return found;
        }

        [MenuItem("Tools/NumberLink/Dogrula/Cozucu")]
        public static string RunSolver()
        {
            failures = new List<string>(); total = 0;

            // Satır 0 en alt: [2,2,0, 4,7,4, 2,3,2] → tam 3 çözüm
            var g = new HashiGraph(3, new[] { 2, 2, 0, 4, 7, 4, 2, 3, 2 });
            var all = new List<int[]>();
            Check("ornek tahta 3 cozum", HashiSolver.CountSolutions(g, 0, all) == 3 && all.Count == 3);
            Check("ornek tahta kaba kuvvet 3", BruteCount(g) == 3);
            Check("iki cozumde durur", HashiSolver.CountSolutions(g, 2) == 2 && !HashiSolver.IsUnique(g));
            bool allValid = true;
            foreach (var sol in all)
            {
                var b = new HashiBoard(3, new[] { 2, 2, 0, 4, 7, 4, 2, 3, 2 });
                for (int l = 0; l < sol.Length; l++)
                    for (int k = 0; k < sol[l]; k++)
                    {
                        var L = g.Links[l];
                        if (b.TryAdd(L.CellA / 3, L.CellA % 3, L.CellB / 3, L.CellB % 3).Outcome != AddOutcome.Added) allValid = false;
                    }
                if (!b.IsSolved) allValid = false;
            }
            Check("bulunan cozumler HashiBoard'da gecerli", allValid);

            // Kesişme sayılıyor mu: + şekli, ortada boşluk → 2 değil 0 çözüm ya da kesişmesiz olanlar
            var plus = new HashiGraph(3, new[] { 0, 1, 0, 1, 0, 1, 0, 1, 0 });
            Check("kesisme kaba kuvvetle ayni", HashiSolver.CountSolutions(plus, 0) == BruteCount(plus));

            // Rastgele küçük tahtalar: çözücü = kaba kuvvet
            var rng = new System.Random(12345);
            int compared = 0, mismatches = 0;
            for (int t = 0; t < 400; t++)
            {
                int size = 3 + rng.Next(2);
                var clues = new int[size * size];
                for (int i = 0; i < clues.Length; i++) clues[i] = rng.NextDouble() < 0.45 ? 1 + rng.Next(5) : 0;
                var rg = new HashiGraph(size, clues);
                if (rg.Links.Length > 12) continue;
                compared++;
                if (HashiSolver.CountSolutions(rg, 0) != BruteCount(rg)) mismatches++;
            }
            Check($"rastgele {compared} tahta kaba kuvvetle ayni", compared > 100 && mismatches == 0);

            // Üretilen bulmacalar: tek çözüm, tek parça; zorluk ölçerin çözümü çözücününkiyle aynı
            int gen = 0, bad = 0;
            for (int seed = 1; seed <= 300; seed++)
            {
                var p = HashiGenerator.TryGenerate(3 + seed % 3, seed, GeneratorSettings.Default, out _);
                if (p == null) continue;
                gen++;
                var pg = new HashiGraph(p.Size, p.Clues);
                var sols = new List<int[]>();
                if (HashiSolver.CountSolutions(pg, 0, sols) != 1 || !pg.IsConnected(sols[0])) { bad++; continue; }
                for (int l = 0; l < sols[0].Length; l++) if (sols[0][l] != p.Rating.Solution[l]) { bad++; break; }
                if (pg.Links.Length <= 12 && BruteCount(pg) != 1) bad++;
            }
            Check($"uretilen {gen} bulmaca tek cozum, tek parca, olcer ayni cozum", gen > 20 && bad == 0);

            // Simetri anahtarı
            var a = new[] { 1, 2, 0, 0, 0, 0, 0, 0, 3 };
            var mirror = new[] { 0, 2, 1, 0, 0, 0, 3, 0, 0 };
            Check("ayna kopyasi ayni anahtar", HashiGraph.CanonicalKey(3, a) == HashiGraph.CanonicalKey(3, mirror));
            Check("farkli bulmaca farkli anahtar", HashiGraph.CanonicalKey(3, a) != HashiGraph.CanonicalKey(3, new[] { 1, 2, 0, 0, 0, 0, 0, 3, 0 }));

            return Finish("Cozucu");
        }

        [MenuItem("Tools/NumberLink/Dogrula/Kayit")]
        public static string RunSave()
        {
            failures = new List<string>(); total = 0;
            const int count = 30, pattern = 30;

            var d = new SaveData
            {
                puzzleId = 7, seriesScore = 420, streak = 2, record = 900, patternIndex = 5, lastPlayedId = 3,
                easyQueue = new List<int> { 1, 2 }, mediumQueue = new List<int> { 10 }, hardQueue = new List<int> { 25, 26 },
                bridges = new List<SavedBridge> { new SavedBridge { r1 = 0, c1 = 0, r2 = 0, c2 = 2, count = 2 } }
            };
            var back = SaveSystem.Deserialize(SaveSystem.Serialize(d), count, pattern);
            Check("gidis-donus", back != null && back.puzzleId == 7 && back.seriesScore == 420 && back.streak == 2
                && back.record == 900 && back.patternIndex == 5 && back.lastPlayedId == 3
                && back.easyQueue.Count == 2 && back.hardQueue[1] == 26 && back.bridges.Count == 1 && back.bridges[0].count == 2);

            Check("bos", SaveSystem.Deserialize("", count, pattern) == null);
            Check("bozuk json", SaveSystem.Deserialize("{{{ bozuk", count, pattern) == null);
            Check("json degil", SaveSystem.Deserialize("merhaba", count, pattern) == null);
            Check("eski surum", SaveSystem.Deserialize(SaveSystem.Serialize(d).Replace("\"version\":1", "\"version\":0"), count, pattern) == null);
            Check("surumsuz eski kayit", SaveSystem.Deserialize("{\"puzzleId\":3}", count, pattern) == null);

            SaveData Mut(System.Action<SaveData> m) { var x = SaveSystem.Deserialize(SaveSystem.Serialize(d), count, pattern); m(x); return x; }
            Check("bulmaca araligi", !SaveSystem.IsValid(Mut(x => x.puzzleId = 30), count, pattern));
            Check("eksi puan", !SaveSystem.IsValid(Mut(x => x.seriesScore = -1), count, pattern));
            Check("rekor < seri puani", !SaveSystem.IsValid(Mut(x => x.record = 100), count, pattern));
            Check("seri 0 ama puan var", !SaveSystem.IsValid(Mut(x => x.streak = 0), count, pattern));
            Check("desen araligi", !SaveSystem.IsValid(Mut(x => x.patternIndex = 30), count, pattern));
            Check("kuyrukta gecersiz id", !SaveSystem.IsValid(Mut(x => x.mediumQueue.Add(99)), count, pattern));
            Check("kuyrukta tekrar", !SaveSystem.IsValid(Mut(x => x.hardQueue.Add(1)), count, pattern));
            Check("kopru sayisi 3", !SaveSystem.IsValid(Mut(x => x.bridges[0].count = 3), count, pattern));
            Check("bos kayit gecerli", SaveSystem.Deserialize(SaveSystem.Serialize(new SaveData()), count, pattern) != null);

            // Köprüleri tahtaya uygulama
            Check("kopruler uygulanir", SaveSystem.ApplyBridges(HashiBoard.Parse("2.2/.../..."), d.bridges));
            Check("uymayan kopru reddedilir", !SaveSystem.ApplyBridges(HashiBoard.Parse("1.1/.../..."), d.bridges));
            var crossing = new List<SavedBridge>
            {
                new SavedBridge { r1 = 0, c1 = 1, r2 = 2, c2 = 1, count = 1 },
                new SavedBridge { r1 = 1, c1 = 0, r2 = 1, c2 = 2, count = 1 }
            };
            Check("kesisen kayit reddedilir", !SaveSystem.ApplyBridges(HashiBoard.Parse(".2./1.1/.2."), crossing));

            // PlayerPrefs: bozuk kayıt silinir, null döner
            string old = PlayerPrefs.HasKey(SaveSystem.Key) ? PlayerPrefs.GetString(SaveSystem.Key) : null;
            PlayerPrefs.SetString(SaveSystem.Key, "{{{");
            Check("bozuk PlayerPrefs temiz baslar", SaveSystem.Load(count, pattern) == null && !PlayerPrefs.HasKey(SaveSystem.Key));
            SaveSystem.Save(d);
            Check("PlayerPrefs gidis-donus", SaveSystem.Load(count, pattern)?.record == 900);
            if (old != null) PlayerPrefs.SetString(SaveSystem.Key, old); else PlayerPrefs.DeleteKey(SaveSystem.Key);

            return Finish("Kayit");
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

        [MenuItem("Tools/NumberLink/Dogrula/Sira")]
        public static string RunSequence()
        {
            failures = new List<string>(); total = 0;
            const string pattern = "KKKOOZKOZKOOZKOZKOOZKOZKOOZKOZ";
            var diff = new PuzzleDifficulty[30];
            for (int i = 0; i < 30; i++) diff[i] = GameConfig.DifficultyOf(pattern[i]);   // kayıtlı set gibi: id = ilk sıra

            Check("desen 10/12/8", System.Linq.Enumerable.Count(pattern, ch => ch == 'K') == 10
                && System.Linq.Enumerable.Count(pattern, ch => ch == 'O') == 12 && System.Linq.Enumerable.Count(pattern, ch => ch == 'Z') == 8);
            var cfg = ScriptableObject.CreateInstance<GameConfig>();
            Check("GameConfig deseni", cfg.difficultyPattern == pattern && cfg.PatternLength == 30);
            Object.DestroyImmediate(cfg);

            // İlk oynanış: hepsi çözülürse 0..29 sırayla gelir.
            var q = new PuzzleSequence(pattern, diff, new System.Random(1));
            q.StartFresh();
            bool inOrder = true;
            for (int i = 0; i < 30; i++) { int id = q.Next(); if (id != i) inOrder = false; q.Finish(id, false); }
            Check("ilk oynanis set sirasiyla", inOrder);
            Check("desen basa doner", q.PatternIndex == 29);

            // Kuyruk boşalınca yeniden doldurulur; zorluk desene uyar; art arda aynı bulmaca yok.
            bool diffOk = true, noRepeat = true; int last = 29;
            var seen = new HashSet<int>();
            for (int i = 0; i < 300; i++)
            {
                int id = q.Next();
                if (diff[id] != GameConfig.DifficultyOf(pattern[q.PatternIndex])) diffOk = false;
                if (id == last) noRepeat = false;
                if (i < 30) seen.Add(id);
                q.Finish(id, false); last = id;
            }
            Check("yeniden dolumda zorluk desene uyar", diffOk);
            Check("art arda ayni bulmaca gelmez", noRepeat);
            Check("ikinci turda 30 bulmacanin hepsi", seen.Count == 30);

            // Atlanan kendi kuyruğunun sonuna gider.
            q = new PuzzleSequence(pattern, diff, new System.Random(2));
            q.StartFresh();
            int first = q.Next();                 // 0 (K)
            q.Finish(first, true);
            var easy = q.Queue(PuzzleDifficulty.Easy);
            Check("atlanan kuyruk sonunda", easy[easy.Count - 1] == first && easy.Count == 10);
            int second = q.Next();
            Check("atlanandan sonra baskasi", second == 1);

            // Kuyrukta yalnız son oynanan varsa o gelir (başkası yok).
            q = new PuzzleSequence("K", new[] { PuzzleDifficulty.Easy }, new System.Random(3));
            q.StartFresh();
            int only = q.Next(); q.Finish(only, true);
            Check("tek bulmaca tekrar gelebilir", q.Next() == only);

            // Geri yükleme
            q = new PuzzleSequence(pattern, diff, new System.Random(4));
            q.Restore(5, 4, new List<int> { 6, 9 }, new List<int> { 7 }, new List<int> { 8 });
            int r1 = q.Next();
            Check("geri yukleme deseni surdurur", q.PatternIndex == 6 && r1 == 6);

            return Finish("Sira");
        }
    }
}
