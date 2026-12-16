using System.Collections.Generic;
using NumberLink.Core;
using UnityEditor;
using UnityEngine;

namespace NumberLink.LevelGenerator
{
    /// Çözücü, üretici ve zorluk ölçer doğrulaması (CoreValidation'dan ayrıldı).
    public static class GeneratorValidation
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

        [MenuItem("Tools/NumberLink/LevelGenerator/Dogrula/Cozucu")]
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
    }
}
