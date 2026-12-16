using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using NumberLink.Core;
using UnityEditor;
using Debug = UnityEngine.Debug;

namespace NumberLink.EditorTools
{
    /// Üretici menüsü. Sayıları raporlar ve adayları Library/NumberLink/candidates.json'a yazar.
    /// Asset KAYDETMEZ (sahibin onayı bekleniyor, Docs/Tasarim.md §4).
    public static class PuzzleGenMenu
    {
        public const int BaseSeed = 20261216;
        public const int AttemptsPerSize = 20000;
        public const string Pattern = "KKOZKOOZKOZKOOZKKOZKOOZKOZKOOZ";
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
        public const int FirstSmallCount = 2;   // ilk oynanışta ilk iki bulmaca 3x3
        public const string OutPath = "Library/NumberLink/candidates.json";

        [Serializable] public class Bridge { public int r1, c1, r2, c2, count; }
        [Serializable] public class Entry
        {
            public int order, id, size, technique, steps, t3, t4, islands, seed;
            public string difficulty, key;
            public int[] clues;
            public List<Bridge> solution = new List<Bridge>();
        }
        [Serializable] public class Report
        {
            public int baseSeed, attemptsPerSize;
            public string settings;
            public List<string> lines = new List<string>();
            public List<Entry> puzzles = new List<Entry>();
        }

        [MenuItem("Tools/NumberLink/Uretici/Uret ve Raporla")]
        public static string Run()
        {
            var settings = GeneratorSettings.Default;
            var pools = new Dictionary<PuzzleDifficulty, Dictionary<string, GeneratedPuzzle>>();
            var reachedMs = new Dictionary<PuzzleDifficulty, long>();
            foreach (PuzzleDifficulty d in Targets.Keys) pools[d] = new Dictionary<string, GeneratedPuzzle>();
            var rejects = new Dictionary<HashiGenerator.Reject, int>();
            int duplicates = 0;
            var sizeMs = new Dictionary<int, long>();

            var total = Stopwatch.StartNew();
            foreach (int size in Sizes)
            {
                var sw = Stopwatch.StartNew();
                for (int i = 0; i < AttemptsPerSize; i++)
                {
                    int seed = BaseSeed + size * 1000000 + i;
                    var p = HashiGenerator.TryGenerate(size, seed, settings, out var reason);
                    if (p == null) { rejects[reason] = rejects.TryGetValue(reason, out int c) ? c + 1 : 1; continue; }
                    var pool = pools[p.Difficulty];
                    if (KeyUsed(pools, p.Key)) { duplicates++; continue; }
                    pool[p.Key] = p;
                    if (pool.Count == Targets[p.Difficulty] && !reachedMs.ContainsKey(p.Difficulty))
                        reachedMs[p.Difficulty] = total.ElapsedMilliseconds;
                }
                sizeMs[size] = sw.ElapsedMilliseconds;
            }
            total.Stop();

            var report = new Report
            {
                baseSeed = BaseSeed, attemptsPerSize = AttemptsPerSize,
                settings = $"MinIslands=Size+{settings.MinIslandsExtra}, MaxIslandRatio={settings.MaxIslandRatio}, LoopChance={settings.LoopChance}, DoubleChance={settings.DoubleChance}, MediumMinSteps={settings.MediumMinSteps} (0=kapali)"
            };
            var L = report.lines;
            L.Add($"Toplam sure: {total.ElapsedMilliseconds} ms; boyut basina deneme: {AttemptsPerSize}");
            L.Add("Boyut sureleri: " + string.Join(", ", Sizes.Select(s => $"{s}x{s}={sizeMs[s]} ms")));
            L.Add("Reddedilen: " + string.Join(", ", rejects.Select(kv => $"{kv.Key}={kv.Value}")) + $", Kopya(simetri dahil)={duplicates}");
            bool enough = true;
            foreach (var kv in pools)
            {
                var bySize = Sizes.Select(s => $"{s}x{s}:{kv.Value.Values.Count(p => p.Size == s)}");
                string reached = reachedMs.TryGetValue(kv.Key, out long ms) ? $"{Targets[kv.Key]} adede {ms} ms'de ulasildi" : "HEDEFE ULASILAMADI";
                L.Add($"{kv.Key}: {kv.Value.Count} farkli uygun bulmaca [{string.Join(" ", bySize)}]; {reached}");
                if (kv.Value.Count < Targets[kv.Key]) enough = false;
            }

            var picked = new Dictionary<PuzzleDifficulty, Queue<GeneratedPuzzle>>();
            if (enough)
            {
                var rng = new Random(BaseSeed);
                var usedLayouts = new HashSet<string>();
                // En kıt olandan başla ki yerleşim çakışmasında o kaybetmesin.
                foreach (var d in new[] { PuzzleDifficulty.Hard, PuzzleDifficulty.Medium, PuzzleDifficulty.Easy })
                {
                    var list = PickWithQuotas(pools[d].Values, Quotas[d], rng, usedLayouts, L, d);
                    if (list == null) { enough = false; break; }
                    picked[d] = new Queue<GeneratedPuzzle>(list);
                }
                L.Add($"Benzersiz hucre yerlesimi (simetri dahil): {usedLayouts.Count} / 30");
            }
            if (enough)
            {
                for (int order = 0; order < Pattern.Length; order++)
                {
                    var d = Pattern[order] == 'K' ? PuzzleDifficulty.Easy : Pattern[order] == 'O' ? PuzzleDifficulty.Medium : PuzzleDifficulty.Hard;
                    report.puzzles.Add(ToEntry(picked[d].Dequeue(), order));
                }
                foreach (PuzzleDifficulty d in Targets.Keys)
                {
                    var chosen = report.puzzles.Where(e => e.difficulty == d.ToString()).ToList();
                    L.Add($"Secilen {d}: boyut " + string.Join(" ", Sizes.Select(s => $"{s}x{s}:{chosen.Count(e => e.size == s)}"))
                          + ", teknik " + string.Join(" ", Enumerable.Range(1, 4).Select(t => $"T{t}:{chosen.Count(e => e.technique == t)}")));
                }
            }
            if (!enough) L.Add("Kotalar doldurulamadi: secim yapilmadi, esikler DEGISTIRILMEDI.");

            Directory.CreateDirectory(Path.GetDirectoryName(OutPath));
            File.WriteAllText(OutPath, UnityEngine.JsonUtility.ToJson(report, true), Encoding.UTF8);
            string summary = "[Uretici]\n" + string.Join("\n", L) + $"\nYazildi: {OutPath} (asset kaydedilmedi)";
            Debug.Log(summary);
            return summary;
        }

        private static bool KeyUsed(Dictionary<PuzzleDifficulty, Dictionary<string, GeneratedPuzzle>> pools, string key)
        {
            foreach (var p in pools.Values) if (p.ContainsKey(key)) return true;
            return false;
        }

        /// Hücre yerleşimi (dolu/boş deseni), 8 simetri dahil.
        public static string LayoutKey(GeneratedPuzzle p)
        {
            var mask = new int[p.Clues.Length];
            for (int i = 0; i < mask.Length; i++) mask[i] = p.Clues[i] > 0 ? 1 : 0;
            return HashiGraph.CanonicalKey(p.Size, mask);
        }

        /// Boyut kotalarına göre seçer; aynı yerleşim iki kez seçilmez. Kolayda ilk ikisi 3x3 olur.
        private static List<GeneratedPuzzle> PickWithQuotas(IEnumerable<GeneratedPuzzle> pool, Dictionary<int, int> quota,
            Random rng, HashSet<string> usedLayouts, List<string> log, PuzzleDifficulty d)
        {
            var bySize = new Dictionary<int, List<GeneratedPuzzle>>();
            foreach (var kv in quota)
            {
                var list = pool.Where(p => p.Size == kv.Key).OrderBy(p => p.Key, StringComparer.Ordinal).ToList();
                for (int i = list.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (list[i], list[j]) = (list[j], list[i]); }
                var chosen = new List<GeneratedPuzzle>();
                foreach (var p in list)
                {
                    if (chosen.Count == kv.Value) break;
                    string lk = LayoutKey(p);
                    if (usedLayouts.Contains(lk)) continue;
                    usedLayouts.Add(lk);
                    chosen.Add(p);
                }
                int distinct = list.Select(LayoutKey).Distinct().Count();
                log.Add($"{d} {kv.Key}x{kv.Key}: aday {list.Count}, farkli yerlesim {distinct}, secilen {chosen.Count}/{kv.Value}");
                if (chosen.Count < kv.Value) { log.Add($"{d} {kv.Key}x{kv.Key}: farkli yerlesimle kota DOLMADI"); return null; }
                bySize[kv.Key] = chosen;
            }

            var result = new List<GeneratedPuzzle>();
            if (d == PuzzleDifficulty.Easy && bySize.ContainsKey(3))
            {
                result.AddRange(bySize[3].Take(FirstSmallCount));
                bySize[3] = bySize[3].Skip(FirstSmallCount).ToList();
            }
            var rest = bySize.Values.SelectMany(x => x).ToList();
            for (int i = rest.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (rest[i], rest[j]) = (rest[j], rest[i]); }
            result.AddRange(rest);
            return result;
        }

        private static Entry ToEntry(GeneratedPuzzle p, int order)
        {
            var g = new HashiGraph(p.Size, p.Clues);
            var e = new Entry
            {
                order = order + 1, id = order, size = p.Size, difficulty = p.Difficulty.ToString(),
                technique = p.Rating.MaxTechnique, steps = p.Rating.Steps, t3 = p.Rating.T3Count, t4 = p.Rating.T4Count,
                islands = g.IslandCount, seed = p.Seed, key = p.Key, clues = p.Clues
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
