using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using Debug = UnityEngine.Debug;

namespace NumberLink.LevelGenerator
{
    /// Rapor menüsü: seti bellekte üretir (kaydetmez), sayıları raporlar ve adayları
    /// Library/NumberLink/candidates.json'a yazar. Kaydetme yalnız LevelGenerator sahnesinden.
    public static class PuzzleGenMenu
    {
        public const string OutPath = "Library/NumberLink/candidates.json";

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
        public static string RunReport()
        {
            var config = AssetDatabase.LoadAssetAtPath<LevelGeneratorConfig>(LevelGeneratorConfig.ConfigPath);
            string pattern = config != null ? config.difficultyPattern : null;
            int seed = config != null ? config.baseSeed : 0;
            var settings = GeneratorSettings.Default;
            var report = new Report
            {
                baseSeed = seed, attemptsPerSize = PuzzleSetBuilder.AttemptsPerSize, pattern = pattern,
                settings = $"MinIslands=2*Size-1, MaxIslandRatio={settings.MaxIslandRatio}, RequireEdgeIslands={settings.RequireEdgeIslands}, " +
                           $"MaxDoubleRatio={settings.MaxDoubleRatio}, LoopChance={settings.LoopChance}, DoubleChance={settings.DoubleChance}, MediumMinSteps={settings.MediumMinSteps} (0=kapali)"
            };
            var L = report.lines;
            if (config == null) { L.Add($"DUR: {LevelGeneratorConfig.ConfigPath} bulunamadi."); return Finish(report, false); }

            var total = Stopwatch.StartNew();
            var res = PuzzleSetBuilder.Build(seed, pattern);
            total.Stop();
            L.AddRange(res.Log);
            L.Add($"Seed: {seed}, toplam sure: {total.ElapsedMilliseconds} ms");
            if (res.Ordered == null) return Finish(report, false);

            for (int i = 0; i < res.Ordered.Count; i++) report.puzzles.Add(ToEntry(res.Ordered[i], i));
            foreach (PuzzleDifficulty d in PuzzleSetBuilder.Targets.Keys)
            {
                var chosen = report.puzzles.Where(e => e.difficulty == d.ToString()).ToList();
                L.Add($"Secilen {d}: boyut " + string.Join(" ", PuzzleSetBuilder.Sizes.Select(s => $"{s}x{s}:{chosen.Count(e => e.size == s)}"))
                      + ", teknik " + string.Join(" ", Enumerable.Range(1, 4).Select(t => $"T{t}:{chosen.Count(e => e.technique == t)}"))
                      + $", ada {chosen.Min(e => e.islands)}-{chosen.Max(e => e.islands)}, cift orani en fazla {chosen.Max(e => e.doubleRatio):0.00}");
            }
            L.Add("Ilk 6 boyut: " + string.Join(" ", report.puzzles.Take(PuzzleSetBuilder.FirstPlaySizes.Length).Select(e => $"{e.size}x{e.size}")));

            var defs = res.Ordered.Select((p, i) => PuzzleSetBuilder.ToDef(p, i)).ToList();
            var errors = PuzzleSetBuilder.Validate(defs, pattern);
            L.Add(errors.Count == 0 ? "Dogrulama: 30/30 gecti (tek cozum, bagli, kurallar, ada, kenar, cift orani, desen, kota, ilk 6 boyut, kopya, yerlesim)"
                                    : "Dogrulama HATALI: " + string.Join("; ", errors));
            return Finish(report, errors.Count == 0);
        }

        private static string Finish(Report report, bool ok)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(OutPath));
            File.WriteAllText(OutPath, UnityEngine.JsonUtility.ToJson(report, true), Encoding.UTF8);
            string summary = "[Uretici]\n" + string.Join("\n", report.lines) + $"\nYazildi: {OutPath}; asset kaydedilmedi (kayit sahneden)";
            if (ok) Debug.Log(summary); else Debug.LogWarning(summary);
            return summary;
        }

        private static Entry ToEntry(GeneratedPuzzle p, int order)
        {
            var def = PuzzleSetBuilder.ToDef(p, order);
            return new Entry
            {
                order = order + 1, id = order, size = p.Size, difficulty = p.Difficulty.ToString(),
                technique = p.Rating.MaxTechnique, steps = p.Rating.Steps, t3 = p.Rating.T3Count, t4 = p.Rating.T4Count,
                islands = PuzzleSetBuilder.Islands(def), seed = p.Seed, key = p.Key, clues = p.Clues,
                doubleRatio = HashiGenerator.DoubleRatio(p.Solution),
                solution = def.solution.Select(b => new Bridge { r1 = b.r1, c1 = b.c1, r2 = b.r2, c2 = b.c2, count = b.count }).ToList()
            };
        }
    }
}
