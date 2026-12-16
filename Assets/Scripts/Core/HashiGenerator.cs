using System;
using System.Collections.Generic;

namespace NumberLink.Core
{
    public sealed class GeneratedPuzzle
    {
        public int Size;
        public int[] Clues;           // row * Size + col, satır 0 en alt
        public int[] Solution;        // HashiGraph bağlantı sırasına göre köprü sayıları
        public PuzzleDifficulty Difficulty;
        public RateResult Rating;
        public string Key;            // kanonik anahtar
        public int Seed;
    }

    public struct GeneratorSettings
    {
        public int MinIslandsExtra;   // en az Size + bu kadar ada
        public float MaxIslandRatio;  // en fazla Size*Size * bu oran
        public float LoopChance;      // ağaç kurulduktan sonra ek bağlantı olasılığı
        public float DoubleChance;    // köprünün çift olma olasılığı
        public int MediumMinSteps;    // T1–T2 ile çözülse de bu kadar adım ve üstü → Orta (0 = kapalı)

        public static GeneratorSettings Default => new GeneratorSettings
        {
            MinIslandsExtra = 1, MaxIslandRatio = 0.6f, LoopChance = 0.35f, DoubleChance = 0.45f, MediumMinSteps = 0
        };
    }

    /// Seed'li küçük üretici: tek parça bir çözüm kurar, sayıları çıkarır, tekilliği çözücüyle sınar.
    public static class HashiGenerator
    {
        public enum Reject { None, TooFewIslands, NotUnique, Unrated }

        /// Bir aday üretir. Kabul edilmezse null ve sebep döner.
        public static GeneratedPuzzle TryGenerate(int size, int seed, GeneratorSettings s, out Reject reason)
        {
            var rng = new Random(seed);
            int[] clues = BuildConnectedLayout(size, rng, s);
            int islands = 0;
            foreach (int c in clues) if (c > 0) islands++;
            if (islands < size + s.MinIslandsExtra) { reason = Reject.TooFewIslands; return null; }

            var g = new HashiGraph(size, clues);
            var sols = new List<int[]>(2);
            if (HashiSolver.CountSolutions(g, 2, sols) != 1) { reason = Reject.NotUnique; return null; }
            // Kurulan çözüm tek parça; tek çözüm o olmak zorunda. Yine de doğrula.
            if (!g.IsConnected(sols[0])) { reason = Reject.NotUnique; return null; }

            var rating = DifficultyRater.Rate(g);
            if (!rating.Solved) { reason = Reject.Unrated; return null; }

            reason = Reject.None;
            return new GeneratedPuzzle
            {
                Size = size, Clues = clues, Solution = sols[0], Rating = rating, Seed = seed,
                Difficulty = Classify(rating, s), Key = HashiGraph.CanonicalKey(size, clues)
            };
        }

        public static PuzzleDifficulty Classify(RateResult r, GeneratorSettings s)
        {
            if (r.MaxTechnique >= 4) return PuzzleDifficulty.Hard;
            if (r.MaxTechnique == 3) return PuzzleDifficulty.Medium;
            if (s.MediumMinSteps > 0 && r.Steps >= s.MediumMinSteps) return PuzzleDifficulty.Medium;
            return PuzzleDifficulty.Easy;
        }

        private static readonly int[] DR = { 0, 1, 0, -1 };
        private static readonly int[] DC = { 1, 0, -1, 0 };

        /// Ağaç biçiminde büyür (tek parça garantisi), sonra bazı komşular arasına ek köprü koyar.
        private static int[] BuildConnectedLayout(int n, Random rng, GeneratorSettings s)
        {
            var clue = new int[n * n];
            var island = new bool[n * n];
            var used = new bool[n * n];          // köprü geçen hücre
            var islandList = new List<int>();
            var bridges = new Dictionary<long, int>(); // ada çifti → köprü sayısı
            int target = rng.Next(n + s.MinIslandsExtra, Math.Max(n + s.MinIslandsExtra + 1, (int)(n * n * s.MaxIslandRatio) + 1));

            int start = rng.Next(n * n);
            island[start] = true; islandList.Add(start);

            for (int attempt = 0; attempt < 200 && islandList.Count < target; attempt++)
            {
                int from = islandList[rng.Next(islandList.Count)];
                int d = rng.Next(4);
                int dist = 1 + rng.Next(n - 1);
                int r = from / n, c = from % n;
                bool ok = true;
                for (int k = 1; k < dist && ok; k++)
                {
                    int rr = r + DR[d] * k, cc = c + DC[d] * k;
                    if (rr < 0 || cc < 0 || rr >= n || cc >= n) { ok = false; break; }
                    int cell = rr * n + cc;
                    if (island[cell] || used[cell]) ok = false;
                }
                int tr = r + DR[d] * dist, tc = c + DC[d] * dist;
                if (!ok || tr < 0 || tc < 0 || tr >= n || tc >= n) continue;
                int to = tr * n + tc;
                if (island[to] || used[to]) continue;

                island[to] = true; islandList.Add(to);
                for (int k = 1; k < dist; k++) used[(r + DR[d] * k) * n + (c + DC[d] * k)] = true;
                int b = rng.NextDouble() < s.DoubleChance ? 2 : 1;
                clue[from] += b; clue[to] += b;
                bridges[Pair(from, to)] = b;
            }

            // Ek bağlantılar: aradaki hücreler boşsa ve köprü geçmiyorsa.
            foreach (int a in islandList)
            {
                int r = a / n, c = a % n;
                for (int d = 0; d < 2; d++) // sağ ve üst
                {
                    int k = 1;
                    while (true)
                    {
                        int rr = r + DR[d] * k, cc = c + DC[d] * k;
                        if (rr >= n || cc >= n) { k = -1; break; }
                        int cell = rr * n + cc;
                        if (island[cell]) break;
                        if (used[cell]) { k = -1; break; }
                        k++;
                    }
                    if (k < 0 || rng.NextDouble() >= s.LoopChance) continue;
                    int other = (r + DR[d] * k) * n + (c + DC[d] * k);
                    if (bridges.ContainsKey(Pair(a, other))) continue; // ağaçta zaten bağlı
                    int b = rng.NextDouble() < s.DoubleChance ? 2 : 1;
                    for (int j = 1; j < k; j++) used[(r + DR[d] * j) * n + (c + DC[d] * j)] = true;
                    clue[a] += b; clue[other] += b;
                    bridges[Pair(a, other)] = b;
                }
            }
            return clue;
        }

        private static long Pair(int a, int b) => a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
    }
}
