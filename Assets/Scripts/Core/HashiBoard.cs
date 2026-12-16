using System;
using System.Collections.Generic;

namespace NumberLink.Core
{
    public enum AddOutcome { Added, AlreadyMax, NotNeighbors, ZeroCell, Crossing }

    public struct AddResult
    {
        public AddOutcome Outcome;
        public int Count;            // eklemeden sonraki köprü sayısı
        public bool FromIsZero;      // ZeroCell: hangi uç(lar) 0
        public bool ToIsZero;
        public bool FromCompleted;   // Added: uç 0'a indi mi
        public bool ToCompleted;
    }

    public struct RemoveResult
    {
        public int Removed;          // silinen köprü sayısı (0, 1 ya da 2)
        public bool FromReopened;    // uç 0'dan çıktı mı
        public bool ToReopened;
    }

    /// Hashi kuralları (Docs/Tasarim.md §1, §3). Saf C#, Unity'ye bağımlı değil.
    /// Hücre indeksi: row * Size + col. clue 0 = boş hücre.
    public class HashiBoard
    {
        public const int MaxBridges = 2;

        private struct Link
        {
            public int A, B;          // ada indeksleri (A sol/alt tarafta, B sağ/üst tarafta)
            public bool Horizontal;
            public int Fixed;         // yatayda satır, dikeyde sütun
            public int Lo, Hi;        // yatayda sütunlar, dikeyde satırlar
        }

        public int Size { get; }
        private readonly int[] clues;
        private readonly int[] islandAt;      // hücre → ada indeksi ya da -1
        private readonly List<int> islandCell = new List<int>();
        private readonly int[] remaining;     // ada başına kalan sayı
        private readonly List<Link> links = new List<Link>();
        private readonly int[] counts;        // bağlantı başına köprü sayısı
        private readonly Dictionary<long, int> linkByPair = new Dictionary<long, int>();

        public HashiBoard(int size, int[] cellClues)
        {
            if (size <= 0) throw new ArgumentException("size");
            if (cellClues == null || cellClues.Length != size * size) throw new ArgumentException("clues");
            Size = size;
            clues = (int[])cellClues.Clone();
            islandAt = new int[clues.Length];
            for (int i = 0; i < clues.Length; i++)
            {
                if (clues[i] < 0 || clues[i] > 8) throw new ArgumentException("clue out of range at " + i);
                islandAt[i] = clues[i] > 0 ? islandCell.Count : -1;
                if (clues[i] > 0) islandCell.Add(i);
            }
            remaining = new int[islandCell.Count];
            for (int k = 0; k < islandCell.Count; k++) remaining[k] = clues[islandCell[k]];

            // Her adanın sağındaki ve üstündeki en yakın ada ile bağlantı.
            foreach (int cell in islandCell)
            {
                int r = cell / size, c = cell % size;
                for (int cc = c + 1; cc < size; cc++)
                    if (clues[r * size + cc] > 0) { AddLink(cell, r * size + cc, true, r, c, cc); break; }
                for (int rr = r + 1; rr < size; rr++)
                    if (clues[rr * size + c] > 0) { AddLink(cell, rr * size + c, false, c, r, rr); break; }
            }
            counts = new int[links.Count];
        }

        /// "2.2/.../..." biçimi: '/' satır ayırır, '.' ya da '0' boş hücre.
        public static HashiBoard Parse(string rows)
        {
            string[] parts = rows.Split('/');
            int n = parts.Length;
            var data = new int[n * n];
            for (int r = 0; r < n; r++)
            {
                if (parts[r].Length != n) throw new ArgumentException("row " + r + " length");
                for (int c = 0; c < n; c++)
                {
                    char ch = parts[r][c];
                    data[r * n + c] = ch == '.' ? 0 : ch - '0';
                }
            }
            return new HashiBoard(n, data);
        }

        private void AddLink(int cellA, int cellB, bool horizontal, int fix, int lo, int hi)
        {
            int a = islandAt[cellA], b = islandAt[cellB];
            linkByPair[Key(a, b)] = links.Count;
            links.Add(new Link { A = a, B = b, Horizontal = horizontal, Fixed = fix, Lo = lo, Hi = hi });
        }

        private static long Key(int a, int b) => a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;

        private int Cell(int r, int c) => (r < 0 || c < 0 || r >= Size || c >= Size) ? -1 : r * Size + c;

        private int Island(int r, int c)
        {
            int cell = Cell(r, c);
            return cell < 0 ? -1 : islandAt[cell];
        }

        private int FindLink(int r1, int c1, int r2, int c2)
        {
            int a = Island(r1, c1), b = Island(r2, c2);
            if (a < 0 || b < 0 || a == b) return -1;
            return linkByPair.TryGetValue(Key(a, b), out int l) ? l : -1;
        }

        public int ClueAt(int r, int c) { int cell = Cell(r, c); return cell < 0 ? 0 : clues[cell]; }
        public bool IsIsland(int r, int c) => Island(r, c) >= 0;
        public int RemainingAt(int r, int c) { int i = Island(r, c); return i < 0 ? 0 : remaining[i]; }
        public bool AreNeighbors(int r1, int c1, int r2, int c2) => FindLink(r1, c1, r2, c2) >= 0;

        /// Komşu değilse -1.
        public int BridgeCount(int r1, int c1, int r2, int c2)
        {
            int l = FindLink(r1, c1, r2, c2);
            return l < 0 ? -1 : counts[l];
        }

        public bool IsSolved
        {
            get
            {
                for (int i = 0; i < remaining.Length; i++) if (remaining[i] != 0) return false;
                return true;
            }
        }

        /// TryAdd'in sonucu, tahtayı değiştirmeden (önizleme için).
        public AddOutcome Check(int r1, int c1, int r2, int c2) => Evaluate(r1, c1, r2, c2, out _, out _, out _);

        private AddOutcome Evaluate(int r1, int c1, int r2, int c2, out int l, out bool fromZero, out bool toZero)
        {
            fromZero = toZero = false;
            l = FindLink(r1, c1, r2, c2);
            if (l < 0) return AddOutcome.NotNeighbors;
            if (counts[l] >= MaxBridges) return AddOutcome.AlreadyMax;
            fromZero = remaining[Island(r1, c1)] == 0;
            toZero = remaining[Island(r2, c2)] == 0;
            if (fromZero || toZero) return AddOutcome.ZeroCell;
            if (counts[l] == 0 && CrossesExisting(l)) return AddOutcome.Crossing;
            return AddOutcome.Added;
        }

        public AddResult TryAdd(int r1, int c1, int r2, int c2)
        {
            var outcome = Evaluate(r1, c1, r2, c2, out int l, out bool fromZero, out bool toZero);
            switch (outcome)
            {
                case AddOutcome.NotNeighbors: return new AddResult { Outcome = outcome };
                case AddOutcome.AlreadyMax: return new AddResult { Outcome = outcome, Count = counts[l] };
                case AddOutcome.ZeroCell: return new AddResult { Outcome = outcome, Count = counts[l], FromIsZero = fromZero, ToIsZero = toZero };
                case AddOutcome.Crossing: return new AddResult { Outcome = outcome, Count = 0 };
            }

            int from = Island(r1, c1), to = Island(r2, c2);
            counts[l]++;
            remaining[from]--;
            remaining[to]--;
            return new AddResult
            {
                Outcome = AddOutcome.Added, Count = counts[l],
                FromCompleted = remaining[from] == 0, ToCompleted = remaining[to] == 0
            };
        }

        /// Bağlantıyı tamamen siler (çift köprü de).
        public RemoveResult RemoveConnection(int r1, int c1, int r2, int c2)
        {
            int l = FindLink(r1, c1, r2, c2);
            if (l < 0 || counts[l] == 0) return new RemoveResult();
            int from = Island(r1, c1), to = Island(r2, c2);
            int n = counts[l];
            bool fromWasZero = remaining[from] == 0, toWasZero = remaining[to] == 0;
            counts[l] = 0;
            remaining[from] += n;
            remaining[to] += n;
            return new RemoveResult { Removed = n, FromReopened = fromWasZero, ToReopened = toWasZero };
        }

        private bool CrossesExisting(int l)
        {
            Link a = links[l];
            for (int i = 0; i < links.Count; i++)
            {
                if (i == l || counts[i] == 0) continue;
                Link b = links[i];
                if (a.Horizontal == b.Horizontal) continue;
                Link h = a.Horizontal ? a : b, v = a.Horizontal ? b : a;
                if (h.Lo < v.Fixed && v.Fixed < h.Hi && v.Lo < h.Fixed && h.Fixed < v.Hi) return true;
            }
            return false;
        }
    }
}
