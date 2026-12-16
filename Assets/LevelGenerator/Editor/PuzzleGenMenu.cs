using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using NumberLink.Core;
using UnityEditor;
using Debug = UnityEngine.Debug;

namespace NumberLink.LevelGenerator
{
    /// Üretici menüsü. Sayıları raporlar, adayları Library/NumberLink/candidates.json'a yazar.
    /// "Uret ve Kaydet" kotalar dolar ve doğrulamalar geçerse Assets/LevelGenerator/Data/PuzzleSet.asset'i yazar.
    public static class PuzzleGenMenu
    {
        public const int BaseSeed = 20261216;
        public const int AttemptsPerSize = 20000;
        public const int MaxAttemptFactor = 10;   // aday azsa deneme en fazla 10 katına çıkar
        public const string ConfigPath = "Assets/LevelGenerator/Data/LevelGeneratorConfig.asset";
        public const string AssetPath = "Assets/LevelGenerator/Data/PuzzleSet.asset";
        public const string OutPath = "Library/NumberLink/candidates.json";
        public static readonly int[] Sizes = { 3, 4, 5 };
        public static readonly Dictionary<PuzzleDifficulty, int> Targets = new Dictionary<PuzzleDifficulty, int>
        {
            { PuzzleDifficulty.Easy, 10 }, { PuzzleDifficulty.Medium, 12 }, { PuzzleDifficulty.Hard, 8 }
        };
        /// Zorluk → boyut → adet (Docs/Tasarim.md §4).
        public static readonly Dictionary<PuzzleDifficulty, Dictionary<int, int>> Quotas = new Dictionary<PuzzleDifficulty, Dictionary<int, int>>
        {
            { PuzzleDifficulty.Easy,   new Dictionary<int, int> { { 3, 3 }, { 4, 4 }, { 5, 3 } } },
            { PuzzleDifficulty.Medium, new Dictionary<int, int> { { 4, 6 }, { 5, 6 } } },
            { PuzzleDifficulty.Hard,   new Dictionary<int, int> { { 4, 4 }, { 5, 4 } } },
        };
        /// İlk oynanışta desenin ilk adımlarının boyutu: 1-2 → 3x3, 3-6 → 4x4.
        public static readonly int[] FirstPlaySizes = { 3, 3, 4, 4, 4, 4 };

        [Serializable] public class Bridge { public int r1, c1, r2, c2, count; }
        [Serializable] public class Entry
        {
            public int order, id, size, technique, steps, t3, t4, islands, seed;
            public float doubleRatio;
            public string difficulty, key;
            public int[] clues;
            public List<Bridge> solution = new List<Bridge>();
        }
        [Serializable] public class Report
        {
            public int baseSeed, attemptsPerSize;
            public string settings, pattern;
            public List<string> lines = new List<string>();
            public List<Entry> puzzles = new List<Entry>();
        }

        [MenuItem("Tools/NumberLink/LevelGenerator/Uret ve Raporla")]
        public static string RunReport() => Run(false);

        [MenuItem("Tools/NumberLink/LevelGenerator/Uret ve Kaydet")]
        public static string RunAndSave() => Run(true);

        public static string Run(bool save)
        {
            var config = AssetDatabase.LoadAssetAtPath<LevelGeneratorConfig>(ConfigPath);
            string pattern = config != null ? config.difficultyPattern : null;
            var settings = GeneratorSettings.Default;
            var report = new Report
            {
                baseSeed = BaseSeed, attemptsPerSize = AttemptsPerSize, pattern = pattern,
                settings = $"MinIslands=2*Size-1, MaxIslandRatio={settings.MaxIslandRatio}, RequireEdgeIslands={settings.RequireEdgeIslands}, " +
                           $"MaxDoubleRatio={settings.MaxDoubleRatio}, LoopChance={settings.LoopChance}, DoubleChance={settings.DoubleChance}, MediumMinSteps={settings.MediumMinSteps} (0=kapali)"
            };
            var L = report.lines;
            if (!PatternOk(pattern, L)) return Finish(report, false, save);

            var pools = new Dictionary<PuzzleDifficulty, Dictionary<string, GeneratedPuzzle>>();
            foreach (PuzzleDifficulty d in Targets.Keys) pools[d] = new Dictionary<string, GeneratedPuzzle>();
            var rejects = new Dictionary<HashiGenerator.Reject, int>();
            int duplicates = 0;
            var done = new Dictionary<int, int>();   // boyut → denenen seed sayısı
            foreach (int s in Sizes) done[s] = 0;
            var total = Stopwatch.StartNew();
            Dictionary<PuzzleDifficulty, List<GeneratedPuzzle>> picked = null;
            var pickLog = new List<string>();

            for (int factor = 1; factor <= MaxAttemptFactor && picked == null; factor++)
            {
                foreach (int size in Sizes)
                {
                    for (; done[size] < AttemptsPerSize * factor; done[size]++)
                    {
                        int seed = BaseSeed + size * 1000000 + done[size];
                        var p = HashiGenerator.TryGenerate(size, seed, settings, out var reason);
                        if (p == null) { rejects[reason] = rejects.TryGetValue(reason, out int c) ? c + 1 : 1; continue; }
                        if (pools.Values.Any(x => x.ContainsKey(p.Key))) { duplicates++; continue; }
                        pools[p.Difficulty][p.Key] = p;
                    }
                }
                pickLog.Clear();
                picked = Pick(pools, pattern, pickLog);
                L.Add($"Deneme: boyut basina {AttemptsPerSize * factor} ({factor}x) -> " + (picked != null ? "kotalar doldu" : "kotalar dolmadi"));
            }
            total.Stop();

            L.Add($"Toplam sure: {total.ElapsedMilliseconds} ms");
            L.Add("Reddedilen: " + string.Join(", ", rejects.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}={kv.Value}")) + $", Kopya(simetri dahil)={duplicates}");
            foreach (var kv in pools)
                L.Add($"{kv.Key}: {kv.Value.Count} aday [" + string.Join(" ", Sizes.Select(s => $"{s}x{s}:{kv.Value.Values.Count(p => p.Size == s)}")) + "]");
            L.AddRange(pickLog);
            if (picked == null)
            {
                L.Add($"DUR: deneme {MaxAttemptFactor} katina cikti, kotalar yine dolmadi. Secim ve kayit yapilmadi, esikler DEGISTIRILMEDI.");
                return Finish(report, false, save);
            }

            var queues = picked.ToDictionary(kv => kv.Key, kv => new Queue<GeneratedPuzzle>(kv.Value));
            for (int order = 0; order < pattern.Length; order++)
                report.puzzles.Add(ToEntry(queues[PuzzleSet.DifficultyOf(pattern[order])].Dequeue(), order));
            foreach (PuzzleDifficulty d in Targets.Keys)
            {
                var chosen = report.puzzles.Where(e => e.difficulty == d.ToString()).ToList();
                L.Add($"Secilen {d}: boyut " + string.Join(" ", Sizes.Select(s => $"{s}x{s}:{chosen.Count(e => e.size == s)}"))
                      + ", teknik " + string.Join(" ", Enumerable.Range(1, 4).Select(t => $"T{t}:{chosen.Count(e => e.technique == t)}"))
                      + $", ada {chosen.Min(e => e.islands)}-{chosen.Max(e => e.islands)}, cift orani en fazla {chosen.Max(e => e.doubleRatio):0.00}");
            }
            L.Add("Ilk 6 boyut: " + string.Join(" ", report.puzzles.Take(FirstPlaySizes.Length).Select(e => $"{e.size}x{e.size}")));

            bool ok = Verify(report, pattern, L);
            return Finish(report, ok, save);
        }

        private static bool PatternOk(string pattern, List<string> log)
        {
            if (pattern == null) { log.Add($"DUR: {ConfigPath} bulunamadi."); return false; }
            bool ok = pattern.Length == 30 && pattern.All(ch => ch == 'K' || ch == 'O' || ch == 'Z');
            foreach (var kv in Targets)
                ok &= pattern.Count(ch => PuzzleSet.DifficultyOf(ch) == kv.Key) == kv.Value;
            log.Add(ok ? "Desen: " + pattern : $"DUR: desen gecersiz ({pattern}); 30 harf, 10 K / 12 O / 8 Z olmali.");
            return ok;
        }

        /// Kotalara göre seçer; aynı yerleşim iki kez seçilmez; ilk oynanış boyutları başa konur.
        private static Dictionary<PuzzleDifficulty, List<GeneratedPuzzle>> Pick(
            Dictionary<PuzzleDifficulty, Dictionary<string, GeneratedPuzzle>> pools, string pattern, List<string> log)
        {
            var rng = new Random(BaseSeed);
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
                        if (usedLayouts.Add(LayoutKey(p))) chosen.Add(p);
                    }
                    log.Add($"{d} {kv.Key}x{kv.Key}: aday {list.Count}, farkli yerlesim {list.Select(LayoutKey).Distinct().Count()}, secilen {chosen.Count}/{kv.Value}");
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
        public static string LayoutKey(GeneratedPuzzle p) => LayoutKey(p.Size, p.Clues);

        public static string LayoutKey(int size, int[] clues)
        {
            var mask = new int[clues.Length];
            for (int i = 0; i < mask.Length; i++) mask[i] = clues[i] > 0 ? 1 : 0;
            return HashiGraph.CanonicalKey(size, mask);
        }

        /// Kaydetmeden önce bağımsız denetim.
        private static bool Verify(Report r, string pattern, List<string> log)
        {
            var errors = new List<string>();
            var keys = new HashSet<string>();
            var layouts = new HashSet<string>();
            var settings = GeneratorSettings.Default;
            foreach (var e in r.puzzles)
            {
                string tag = $"#{e.order}";
                var g = new HashiGraph(e.size, e.clues);
                var sols = new List<int[]>(2);
                if (HashiSolver.CountSolutions(g, 2, sols) != 1) { errors.Add(tag + " tek cozumlu degil"); continue; }
                if (!g.IsConnected(sols[0])) errors.Add(tag + " cozum bagli degil");
                var board = new HashiBoard(e.size, e.clues);
                foreach (var b in e.solution)
                    for (int k = 0; k < b.count; k++)
                        if (board.TryAdd(b.r1, b.c1, b.r2, b.c2).Outcome != AddOutcome.Added) errors.Add(tag + " cozum kurallara uymuyor");
                if (!board.IsSolved) errors.Add(tag + " cozum tahtayi bitirmiyor");
                if (g.IslandCount < HashiGenerator.MinIslands(e.size)) errors.Add(tag + " ada az");
                if (!HashiGenerator.HasEdgeIslands(e.size, e.clues)) errors.Add(tag + " bos kenar");
                if (HashiGenerator.DoubleRatio(sols[0]) > settings.MaxDoubleRatio + 1e-6f) errors.Add(tag + " cift orani yuksek");
                if (e.difficulty != PuzzleSet.DifficultyOf(pattern[e.order - 1]).ToString()) errors.Add(tag + " desene uymuyor");
                if (e.difficulty == "Hard" && e.size == 3) errors.Add(tag + " zor 3x3");
                if (e.order <= FirstPlaySizes.Length && e.size != FirstPlaySizes[e.order - 1]) errors.Add(tag + " ilk oynanis boyutu yanlis");
                if (!keys.Add(e.key)) errors.Add(tag + " kopya");
                if (!layouts.Add(LayoutKey(e.size, e.clues))) errors.Add(tag + " yerlesim tekrar");
            }
            foreach (var d in Quotas)
                foreach (var q in d.Value)
                    if (r.puzzles.Count(e => e.difficulty == d.Key.ToString() && e.size == q.Key) != q.Value) errors.Add($"{d.Key} {q.Key}x{q.Key} kotasi tutmuyor");
            if (r.puzzles.Count != 30) errors.Add("30 bulmaca yok");
            log.Add(errors.Count == 0 ? "Dogrulama: 30/30 gecti (tek cozum, bagli, kurallar, ada, kenar, cift orani, desen, kota, ilk 6 boyut, kopya, yerlesim)"
                                      : "Dogrulama HATALI: " + string.Join("; ", errors));
            return errors.Count == 0;
        }

        private static string Finish(Report report, bool ok, bool save)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(OutPath));
            File.WriteAllText(OutPath, UnityEngine.JsonUtility.ToJson(report, true), Encoding.UTF8);
            string saved = "asset kaydedilmedi";
            if (save && ok)
            {
                SaveAsset(report);
                saved = "asset kaydedildi: " + AssetPath;
            }
            else if (save) saved = "DUR: dogrulama/kota basarisiz, asset kaydedilmedi";
            string summary = "[Uretici]\n" + string.Join("\n", report.lines) + $"\nYazildi: {OutPath}; {saved}";
            if (ok) Debug.Log(summary); else Debug.LogWarning(summary);
            return summary;
        }

        private static void SaveAsset(Report report)
        {
            var set = AssetDatabase.LoadAssetAtPath<PuzzleSet>(AssetPath);
            bool create = set == null;
            if (create) set = UnityEngine.ScriptableObject.CreateInstance<PuzzleSet>();
            set.difficultyPattern = report.pattern;
            set.puzzles = report.puzzles.Select(e => new PuzzleDef
            {
                id = e.id, size = e.size, technique = e.technique, clues = (int[])e.clues.Clone(),
                difficulty = (PuzzleDifficulty)Enum.Parse(typeof(PuzzleDifficulty), e.difficulty),
                solution = e.solution.Select(b => new PuzzleBridge { r1 = b.r1, c1 = b.c1, r2 = b.r2, c2 = b.c2, count = b.count }).ToList()
            }).ToList();
            if (create) AssetDatabase.CreateAsset(set, AssetPath);
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
        }

        private static Entry ToEntry(GeneratedPuzzle p, int order)
        {
            var g = new HashiGraph(p.Size, p.Clues);
            var e = new Entry
            {
                order = order + 1, id = order, size = p.Size, difficulty = p.Difficulty.ToString(),
                technique = p.Rating.MaxTechnique, steps = p.Rating.Steps, t3 = p.Rating.T3Count, t4 = p.Rating.T4Count,
                islands = g.IslandCount, seed = p.Seed, key = p.Key, clues = p.Clues,
                doubleRatio = HashiGenerator.DoubleRatio(p.Solution)
            };
            for (int l = 0; l < g.Links.Length; l++)
            {
                if (p.Solution[l] == 0) continue;
                var L = g.Links[l];
                e.solution.Add(new Bridge { r1 = L.CellA / p.Size, c1 = L.CellA % p.Size, r2 = L.CellB / p.Size, c2 = L.CellB % p.Size, count = p.Solution[l] });
            }
            return e;
        }
    }
}
