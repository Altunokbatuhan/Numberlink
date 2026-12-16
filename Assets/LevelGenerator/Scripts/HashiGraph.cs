using System;
using System.Collections.Generic;

namespace NumberLink.LevelGenerator
{
    /// Bulmacanın değişmeyen yapısı: adalar, komşu bağlantılar, kesişen bağlantı çiftleri.
    /// Çözücü, zorluk ölçer ve üretici bunu paylaşır. Hücre indeksi row * Size + col.
    public sealed class HashiGraph
    {
        public struct Link
        {
            public int A, B;          // ada indeksleri (A < B)
            public int CellA, CellB;
            public bool Horizontal;
            public int Fixed, Lo, Hi; // yatay: satır, sütun aralığı; dikey: sütun, satır aralığı
        }

        public readonly int Size;
        public readonly int[] Clues;
        public readonly int[] IslandCell;     // ada → hücre
        public readonly int[] IslandOf;       // hücre → ada ya da -1
        public readonly Link[] Links;
        public readonly int[][] LinksOf;      // ada → bağlantılar
        public readonly int[][] Crossings;    // bağlantı → kestiği bağlantılar

        public int IslandCount => IslandCell.Length;

        public HashiGraph(int size, int[] clues)
        {
            if (clues == null || clues.Length != size * size) throw new ArgumentException("clues");
            Size = size;
            Clues = (int[])clues.Clone();
            IslandOf = new int[clues.Length];
            var cells = new List<int>();
            for (int i = 0; i < clues.Length; i++)
            {
                IslandOf[i] = clues[i] > 0 ? cells.Count : -1;
                if (clues[i] > 0) cells.Add(i);
            }
            IslandCell = cells.ToArray();

            var links = new List<Link>();
            foreach (int cell in IslandCell)
            {
                int r = cell / size, c = cell % size;
                for (int cc = c + 1; cc < size; cc++)
                {
                    int other = r * size + cc;
                    if (clues[other] > 0) { links.Add(Make(cell, other, true, r, c, cc)); break; }
                }
                for (int rr = r + 1; rr < size; rr++)
                {
                    int other = rr * size + c;
                    if (clues[other] > 0) { links.Add(Make(cell, other, false, c, r, rr)); break; }
                }
            }
            Links = links.ToArray();

            var of = new List<int>[IslandCell.Length];
            for (int i = 0; i < of.Length; i++) of[i] = new List<int>();
            for (int l = 0; l < Links.Length; l++) { of[Links[l].A].Add(l); of[Links[l].B].Add(l); }
            LinksOf = new int[of.Length][];
            for (int i = 0; i < of.Length; i++) LinksOf[i] = of[i].ToArray();

            Crossings = new int[Links.Length][];
            for (int a = 0; a < Links.Length; a++)
            {
                var list = new List<int>();
                for (int b = 0; b < Links.Length; b++)
                    if (a != b && Cross(Links[a], Links[b])) list.Add(b);
                Crossings[a] = list.ToArray();
            }
        }

        private Link Make(int cellA, int cellB, bool horizontal, int fix, int lo, int hi) => new Link
        {
            A = IslandOf[cellA], B = IslandOf[cellB], CellA = cellA, CellB = cellB,
            Horizontal = horizontal, Fixed = fix, Lo = lo, Hi = hi
        };

        private static bool Cross(Link x, Link y)
        {
            if (x.Horizontal == y.Horizontal) return false;
            Link h = x.Horizontal ? x : y, v = x.Horizontal ? y : x;
            return h.Lo < v.Fixed && v.Fixed < h.Hi && v.Lo < h.Fixed && h.Fixed < v.Hi;
        }

        /// Köprülü bağlantılar tüm adaları tek parça yapıyor mu?
        public bool IsConnected(int[] counts)
        {
            if (IslandCount == 0) return true;
            var parent = new int[IslandCount];
            for (int i = 0; i < parent.Length; i++) parent[i] = i;
            int Find(int x) { while (parent[x] != x) x = parent[x] = parent[parent[x]]; return x; }
            int groups = IslandCount;
            for (int l = 0; l < Links.Length; l++)
            {
                if (counts[l] == 0) continue;
                int a = Find(Links[l].A), b = Find(Links[l].B);
                if (a != b) { parent[a] = b; groups--; }
            }
            return groups == 1;
        }

        /// 8 simetri dönüşümünden sözlük sırasında en küçüğü (aynalı/döndürülmüş kopyaları elemek için).
        public static string CanonicalKey(int size, int[] clues)
        {
            string best = null;
            var buf = new char[size * size];
            for (int t = 0; t < 8; t++)
            {
                for (int r = 0; r < size; r++)
                for (int c = 0; c < size; c++)
                {
                    int rr = r, cc = c;
                    if ((t & 1) != 0) cc = size - 1 - cc;           // yatay ayna
                    if ((t & 2) != 0) rr = size - 1 - rr;           // dikey ayna
                    if ((t & 4) != 0) { int tmp = rr; rr = cc; cc = tmp; } // köşegen
                    buf[r * size + c] = (char)('0' + clues[rr * size + cc]);
                }
                string s = new string(buf);
                if (best == null || string.CompareOrdinal(s, best) < 0) best = s;
            }
            return size + ":" + best;
        }
    }
}
