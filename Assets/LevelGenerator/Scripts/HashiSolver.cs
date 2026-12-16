using System;
using System.Collections.Generic;

namespace NumberLink.LevelGenerator
{
    /// Yalnızca sayı kuralları + en fazla 2 köprü + kesişme yasağıyla çözüm sayar.
    /// Tek parça kuralı burada KULLANILMAZ (Docs/Tasarim.md §4).
    public static class HashiSolver
    {
        /// limit'e ulaşınca durur (ör. tekillik için 2). limit &lt;= 0: hepsini say.
        /// solutions verilirse bulunan çözümler (bağlantı başına köprü sayısı) eklenir.
        public static int CountSolutions(HashiGraph g, int limit, List<int[]> solutions = null)
        {
            var s = new Search(g, limit, solutions);
            s.Run(0);
            return s.Found;
        }

        public static bool IsUnique(HashiGraph g) => CountSolutions(g, 2) == 1;

        private sealed class Search
        {
            private readonly HashiGraph g;
            private readonly int limit;
            private readonly List<int[]> solutions;
            private readonly int[] counts;
            private readonly int[] remaining;
            private readonly int[] unassigned;   // ada başına atanmamış bağlantı sayısı
            public int Found;

            public Search(HashiGraph graph, int limit, List<int[]> solutions)
            {
                g = graph; this.limit = limit; this.solutions = solutions;
                counts = new int[g.Links.Length];
                remaining = new int[g.IslandCount];
                unassigned = new int[g.IslandCount];
                for (int i = 0; i < g.IslandCount; i++)
                {
                    remaining[i] = g.Clues[g.IslandCell[i]];
                    unassigned[i] = g.LinksOf[i].Length;
                }
            }

            private bool Done => limit > 0 && Found >= limit;

            // Bağlantılar A'ya göre sıralı; A'sı k olan son bağlantı atanınca k adası kapanır.
            public void Run(int l)
            {
                if (Done) return;
                if (l == g.Links.Length)
                {
                    for (int i = 0; i < remaining.Length; i++) if (remaining[i] != 0) return;
                    Found++;
                    solutions?.Add((int[])counts.Clone());
                    return;
                }

                var link = g.Links[l];
                int max = Math.Min(2, Math.Min(remaining[link.A], remaining[link.B]));
                foreach (int x in g.Crossings[l])
                    if (x < l && counts[x] > 0) { max = 0; break; }

                unassigned[link.A]--; unassigned[link.B]--;
                for (int v = 0; v <= max && !Done; v++)
                {
                    counts[l] = v;
                    remaining[link.A] -= v; remaining[link.B] -= v;
                    if (Feasible(link.A) && Feasible(link.B)) Run(l + 1);
                    remaining[link.A] += v; remaining[link.B] += v;
                }
                counts[l] = 0;
                unassigned[link.A]++; unassigned[link.B]++;
            }

            private bool Feasible(int island) =>
                remaining[island] <= 2 * unassigned[island] && (unassigned[island] > 0 || remaining[island] == 0);
        }
    }
}
