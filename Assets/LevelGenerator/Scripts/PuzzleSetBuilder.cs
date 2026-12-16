using System;
using System.Collections.Generic;
using System.Linq;
using NumberLink.Core;

namespace NumberLink.LevelGenerator
{
    /// 30 bulmacalık seti üretir, seçer ve doğrular. Sahne (LevelGeneratorScene) ve rapor menüsü
    /// (PuzzleGenMenu) bunu kullanır. Saf C#; üretim HashiGenerator'da, kurallar HashiBoard'da.
    public static class PuzzleSetBuilder
    {
        public const int AttemptsPerSize = 20000;
        public const int MaxAttemptFactor = 10;   // aday azsa deneme en fazla 10 katına çıkar
        public const int RerollSeedOffset = 900000;   // reroll seed'leri üretimdekilerle çakışmaz
        public const int MaxRerollAttempts = 200000;
        public static readonly int[] Sizes = { 3, 4, 5 };
        public static readonly Dictionary<PuzzleDifficulty, int> Targets = new Dictionary<PuzzleDifficulty, int>
        {
            { PuzzleDifficulty.Easy, 10 }, { PuzzleDifficulty.Medium, 12 }, { PuzzleDifficulty.Hard, 8 }
        };
        /// Zorluk → boyut → adet (Docs/LevelGenerator.md).
        public static readonly Dictionary<PuzzleDifficulty, Dictionary<int, int>> Quotas = new Dictionary<PuzzleDifficulty, Dictionary<int, int>>
        {
            { PuzzleDifficulty.Easy,   new Dictionary<int, int> { { 3, 3 }, { 4, 4 }, { 5, 3 } } },
            { PuzzleDifficulty.Medium, new Dictionary<int, int> { { 4, 6 }, { 5, 6 } } },
            { PuzzleDifficulty.Hard,   new Dictionary<int, int> { { 4, 4 }, { 5, 4 } } },
        };
        /// İlk oynanışta desenin ilk adımlarının boyutu: 1-2 → 3x3, 3-6 → 4x4.
        public static readonly int[] FirstPlaySizes = { 3, 3, 4, 4, 4, 4 };

        public class Result
        {
            public List<GeneratedPuzzle> Ordered;   // desen sırasıyla 30 bulmaca; kotalar dolmadıysa null
            public readonly Dictionary<PuzzleDifficulty, Dictionary<string, GeneratedPuzzle>> Pools =
                new Dictionary<PuzzleDifficulty, Dictionary<string, GeneratedPuzzle>>();
            public readonly List<string> Log = new List<string>();
        }

        /// Desen geçerliyse null, değilse hata metni.
        public static string CheckPattern(string pattern)
        {
            if (string.IsNullOrEmpty(pattern)) return "desen yok";
            bool ok = pattern.Length == 30 && pattern.All(ch => ch == 'K' || ch == 'O' || ch == 'Z');
            foreach (var kv in Targets)
                ok &= pattern.Count(ch => PuzzleSet.DifficultyOf(ch) == kv.Key) == kv.Value;
            return ok ? null : $"desen gecersiz ({pattern}); 30 harf, 10 K / 12 O / 8 Z olmali";
        }

        /// Aynı seed ve desen her zaman aynı seti verir.
        public static Result Build(int baseSeed, string pattern)
        {
            var res = new Result();
            var L = res.Log;
            string patternError = CheckPattern(pattern);
            if (patternError != null) { L.Add("DUR: " + patternError); return res; }
            L.Add("Desen: " + pattern);

            var settings = GeneratorSettings.Default;
            foreach (PuzzleDifficulty d in Targets.Keys) res.Pools[d] = new Dictionary<string, GeneratedPuzzle>();
            var rejects = new Dictionary<HashiGenerator.Reject, int>();
            int duplicates = 0;
            var done = new Dictionary<int, int>();   // boyut → denenen seed sayısı
            foreach (int s in Sizes) done[s] = 0;
            var pickLog = new List<string>();

            for (int factor = 1; factor <= MaxAttemptFactor && res.Ordered == null; factor++)
            {
                foreach (int size in Sizes)
                {
                    for (; done[size] < AttemptsPerSize * factor; done[size]++)
                    {
                        var p = HashiGenerator.TryGenerate(size, baseSeed + size * 1000000 + done[size], settings, out var reason);
                        if (p == null) { rejects[reason] = rejects.TryGetValue(reason, out int c) ? c + 1 : 1; continue; }
                        if (res.Pools.Values.Any(x => x.ContainsKey(p.Key))) { duplicates++; continue; }
                        res.Pools[p.Difficulty][p.Key] = p;
                    }
                }
                pickLog.Clear();
                var picked = Pick(res.Pools, pattern, baseSeed, pickLog);
                L.Add($"Deneme: boyut basina {AttemptsPerSize * factor} ({factor}x) -> " + (picked != null ? "kotalar doldu" : "kotalar dolmadi"));
                if (picked == null) continue;
                var queues = picked.ToDictionary(kv => kv.Key, kv => new Queue<GeneratedPuzzle>(kv.Value));
                res.Ordered = pattern.Select(ch => queues[PuzzleSet.DifficultyOf(ch)].Dequeue()).ToList();
            }

            L.Add("Reddedilen: " + string.Join(", ", rejects.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}={kv.Value}")) + $", Kopya(simetri dahil)={duplicates}");
            foreach (var kv in res.Pools)
                L.Add($"{kv.Key}: {kv.Value.Count} aday [" + string.Join(" ", Sizes.Select(s => $"{s}x{s}:{kv.Value.Values.Count(p => p.Size == s)}")) + "]");
            L.AddRange(pickLog);
            if (res.Ordered == null)
                L.Add($"DUR: deneme {MaxAttemptFactor} katina cikti, kotalar yine dolmadi. Esikler DEGISTIRILMEDI.");
            return res;
        }

        /// Seçili bulmacayı aynı boyut ve zorlukta yenisiyle değiştirmek için aday üretir. Yenisi
        /// diğerlerinin hiçbirine (simetri dahil) ve hücre yerleşimine benzemez; bulunamazsa null.
        /// nextSeed: sahne her reroll'da ilerletir (aynı sırayla aynı sonuç).
        public static GeneratedPuzzle Reroll(IList<PuzzleDef> puzzles, int index, int baseSeed, ref int nextSeed)
        {
            var target = puzzles[index];
            var keys = new HashSet<string>();
            var layouts = new HashSet<string>();
            for (int i = 0; i < puzzles.Count; i++)
            {
                keys.Add(HashiGraph.CanonicalKey(puzzles[i].size, puzzles[i].clues));
                if (i != index) layouts.Add(LayoutKey(puzzles[i].size, puzzles[i].clues));
            }
            var settings = GeneratorSettings.Default;
            for (int n = 0; n < MaxRerollAttempts; n++, nextSeed++)
            {
                var p = HashiGenerator.TryGenerate(target.size, baseSeed + target.size * 1000000 + RerollSeedOffset + nextSeed, settings, out _);
                if (p == null || p.Difficulty != target.difficulty || keys.Contains(p.Key) || layouts.Contains(LayoutKey(p.Size, p.Clues))) continue;
                nextSeed++;
                return p;
            }
            return null;
        }

        /// Kotalara göre seçer; aynı yerleşim iki kez seçilmez; ilk oynanış boyutları başa konur.
        private static Dictionary<PuzzleDifficulty, List<GeneratedPuzzle>> Pick(
            Dictionary<PuzzleDifficulty, Dictionary<string, GeneratedPuzzle>> pools, string pattern, int baseSeed, List<string> log)
        {
            var rng = new Random(baseSeed);
            var usedLayouts = new HashSet<string>();
            var result = new Dictionary<PuzzleDifficulty, List<GeneratedPuzzle>>();
            // En kıt olandan başla ki yerleşim çakışmasında o kaybetmesin.
            foreach (var d in new[] { PuzzleDifficulty.Hard, PuzzleDifficulty.Medium, PuzzleDifficulty.Easy })
            {
                var bySize = new Dictionary<int, List<GeneratedPuzzle>>();
                foreach (var kv in Quotas[d])
                {
                    var list = pools[d].Values.Where(p => p.Size == kv.Key).OrderBy(p => p.Key, StringComparer.Ordinal).ToList();
                    Shuffle(list, rng);
                    var chosen = new List<GeneratedPuzzle>();
                    foreach (var p in list)
                    {
                        if (chosen.Count == kv.Value) break;
                        if (usedLayouts.Add(LayoutKey(p.Size, p.Clues))) chosen.Add(p);
                    }
                    log.Add($"{d} {kv.Key}x{kv.Key}: aday {list.Count}, farkli yerlesim {list.Select(p => LayoutKey(p.Size, p.Clues)).Distinct().Count()}, secilen {chosen.Count}/{kv.Value}");
                    if (chosen.Count < kv.Value) return null;
                    bySize[kv.Key] = chosen;
                }

                // Desenin ilk adımlarında bu zorluğa düşen boyutlar sırayla başa.
                var ordered = new List<GeneratedPuzzle>();
                for (int i = 0; i < FirstPlaySizes.Length; i++)
                {
                    if (PuzzleSet.DifficultyOf(pattern[i]) != d) continue;
                    if (!bySize.TryGetValue(FirstPlaySizes[i], out var bucket) || bucket.Count == 0)
                    {
                        log.Add($"{d}: ilk oynanis icin {FirstPlaySizes[i]}x{FirstPlaySizes[i]} yok");
                        return null;
                    }
                    ordered.Add(bucket[0]);
                    bucket.RemoveAt(0);
                }
                var rest = bySize.Values.SelectMany(x => x).ToList();
                Shuffle(rest, rng);
                ordered.AddRange(rest);
                result[d] = ordered;
            }
            log.Add($"Benzersiz hucre yerlesimi (simetri dahil): {usedLayouts.Count} / 30");
            return result;
        }

        private static void Shuffle<T>(List<T> list, Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (list[i], list[j]) = (list[j], list[i]); }
        }

        /// Hücre yerleşimi (dolu/boş deseni), 8 simetri dahil.
        public static string LayoutKey(int size, int[] clues)
        {
            var mask = new int[clues.Length];
            for (int i = 0; i < mask.Length; i++) mask[i] = clues[i] > 0 ? 1 : 0;
            return HashiGraph.CanonicalKey(size, mask);
        }

        public static PuzzleDef ToDef(GeneratedPuzzle p, int id)
        {
            var g = new HashiGraph(p.Size, p.Clues);
            var def = new PuzzleDef
            {
                id = id, size = p.Size, difficulty = p.Difficulty, technique = p.Rating.MaxTechnique,
                clues = (int[])p.Clues.Clone()
            };
            for (int l = 0; l < g.Links.Length; l++)
            {
                if (p.Solution[l] == 0) continue;
                var L = g.Links[l];
                def.solution.Add(new PuzzleBridge { r1 = L.CellA / p.Size, c1 = L.CellA % p.Size, r2 = L.CellB / p.Size, c2 = L.CellB % p.Size, count = p.Solution[l] });
            }
            return def;
        }

        public static PuzzleDef Copy(PuzzleDef d) => new PuzzleDef
        {
            id = d.id, size = d.size, difficulty = d.difficulty, technique = d.technique,
            clues = (int[])d.clues.Clone(),
            solution = d.solution.Select(b => new PuzzleBridge { r1 = b.r1, c1 = b.c1, r2 = b.r2, c2 = b.c2, count = b.count }).ToList()
        };

        /// Çözümdeki çift köprülü bağlantıların oranı.
        public static float DoubleRatio(PuzzleDef d) =>
            d.solution.Count == 0 ? 0f : d.solution.Count(b => b.count == 2) / (float)d.solution.Count;

        public static int Islands(PuzzleDef d) => d.clues.Count(c => c > 0);

        /// Bütün kontroller: tek çözüm, bağlılık, kayıtlı çözümün kurallara uyması, kalite kuralları
        /// (ada, kenar, çift oranı), desen, kotalar, ilk 6 boyut, kopya ve yerleşim tekrarı.
        /// badIndices: hatalı bulmacaların indeksleri (genel bakışta kırmızı çerçeve).
        public static List<string> Validate(IList<PuzzleDef> puzzles, string pattern, HashSet<int> badIndices = null)
        {
            var errors = new List<string>();
            string patternError = CheckPattern(pattern);
            if (patternError != null) errors.Add(patternError);
            var keys = new HashSet<string>();
            var layouts = new HashSet<string>();
            var settings = GeneratorSettings.Default;
            for (int i = 0; i < puzzles.Count; i++)
            {
                var e = puzzles[i];
                string tag = $"#{i + 1}";
                int before = errors.Count;
                if (e.id != i) errors.Add(tag + " id sira ile ayni degil");
                var g = new HashiGraph(e.size, e.clues);
                var sols = new List<int[]>(2);
                if (HashiSolver.CountSolutions(g, 2, sols) != 1) errors.Add(tag + " tek cozumlu degil");
                else if (!g.IsConnected(sols[0])) errors.Add(tag + " cozum bagli degil");
                else if (HashiGenerator.DoubleRatio(sols[0]) > settings.MaxDoubleRatio + 1e-6f) errors.Add(tag + " cift orani yuksek");
                var board = new HashiBoard(e.size, e.clues);
                bool rulesOk = true;
                foreach (var b in e.solution)
                    for (int k = 0; k < b.count; k++)
                        rulesOk &= board.TryAdd(b.r1, b.c1, b.r2, b.c2).Outcome == AddOutcome.Added;
                if (!rulesOk || !board.IsSolved) errors.Add(tag + " kayitli cozum tahtayi kurallara uygun bitirmiyor");
                if (g.IslandCount < HashiGenerator.MinIslands(e.size)) errors.Add(tag + " ada az");
                if (!HashiGenerator.HasEdgeIslands(e.size, e.clues)) errors.Add(tag + " bos kenar");
                if (patternError == null && i < pattern.Length && e.difficulty != PuzzleSet.DifficultyOf(pattern[i])) errors.Add(tag + " desene uymuyor");
                if (i < FirstPlaySizes.Length && e.size != FirstPlaySizes[i]) errors.Add(tag + " ilk oynanis boyutu yanlis");
                if (!Quotas[e.difficulty].ContainsKey(e.size)) errors.Add(tag + $" {e.difficulty} {e.size}x{e.size} olmaz");
                if (!keys.Add(HashiGraph.CanonicalKey(e.size, e.clues))) errors.Add(tag + " kopya");
                if (!layouts.Add(LayoutKey(e.size, e.clues))) errors.Add(tag + " yerlesim tekrar");
                if (errors.Count > before) badIndices?.Add(i);
            }
            foreach (var d in Quotas)
                foreach (var q in d.Value)
                {
                    int n = puzzles.Count(e => e.difficulty == d.Key && e.size == q.Key);
                    if (n != q.Value) errors.Add($"{d.Key} {q.Key}x{q.Key} kotasi {n}/{q.Value}");
                }
            if (puzzles.Count != 30) errors.Add($"30 bulmaca yok ({puzzles.Count})");
            return errors;
        }
    }
}
