using System;

namespace NumberLink.LevelGenerator
{
    public struct RateResult
    {
        public bool Solved;        // T1–T4 ile sonuna kadar çözülebildi mi
        public int MaxTechnique;   // 1..4 (çözülemediyse 0 değil, ulaşılan en yüksek)
        public int Steps;          // değişiklik yapan çıkarım sayısı
        public int T3Count, T4Count;
        public int[] Solution;     // Solved ise bağlantı başına köprü sayısı
    }

    /// İnsan tekniklerini kolaydan zora uygular (Docs/Tasarim.md §4.1).
    /// Her bağlantı için [lo, hi] aralığı tutulur.
    ///  T1 doyma: adanın kalan sayısı = bağlantılarının kalan kapasitesi → hepsi dolu.
    ///  T2 en az bir: kalan sayı, diğer bağlantıların kapasitesini aşıyorsa fark bu bağlantıya zorunlu.
    ///  T3 kesişme: kesin köprüsü olan bağlantının kestiği bağlantılar 0'a iner.
    ///  T4 deneme: bir değeri varsayıp T1–T3 ile çelişki göstererek eler (tek seviye).
    /// Kesişme kısıtı T1–T2'de kullanılmaz; o yüzden T3'ün ayrı bir anlamı vardır.
    public static class DifficultyRater
    {
        public static RateResult Rate(HashiGraph g)
        {
            int n = g.Links.Length;
            var lo = new int[n];
            var hi = new int[n];
            for (int l = 0; l < n; l++) hi[l] = 2;
            var r = new RateResult();

            while (true)
            {
                if (!Base(g, lo, hi)) return r; // tutarsız (olmamalı)
                if (AllFixed(lo, hi)) { r.Solved = true; r.Solution = lo; return r; }

                int t = ApplyT12(g, lo, hi, out int changes);
                if (t > 0) { r.Steps += changes; r.MaxTechnique = Math.Max(r.MaxTechnique, t); continue; }
                changes = ApplyT3(g, lo, hi);
                if (changes > 0) { r.Steps += changes; r.T3Count += changes; r.MaxTechnique = Math.Max(r.MaxTechnique, 3); continue; }
                if (ApplyT4(g, lo, hi)) { r.Steps++; r.T4Count++; r.MaxTechnique = 4; continue; }
                return r; // takıldı
            }
        }

        private static bool AllFixed(int[] lo, int[] hi)
        {
            for (int l = 0; l < lo.Length; l++) if (lo[l] != hi[l]) return false;
            return true;
        }

        private static int Remaining(HashiGraph g, int[] lo, int island)
        {
            int rem = g.Clues[g.IslandCell[island]];
            foreach (int l in g.LinksOf[island]) rem -= lo[l];
            return rem;
        }

        /// Ücretsiz sıkılaştırma: bağlantı, uçlarının kalan sayısını aşamaz. false = çelişki.
        private static bool Base(HashiGraph g, int[] lo, int[] hi)
        {
            for (int i = 0; i < g.IslandCount; i++)
            {
                int rem = Remaining(g, lo, i);
                if (rem < 0) return false;
                int slack = 0;
                foreach (int l in g.LinksOf[i])
                {
                    if (hi[l] > lo[l] + rem) hi[l] = lo[l] + rem;
                    slack += hi[l] - lo[l];
                }
                if (rem > slack) return false;
            }
            for (int l = 0; l < lo.Length; l++)
            {
                if (lo[l] > hi[l]) return false;
                if (lo[l] > 0)
                    foreach (int x in g.Crossings[l]) if (lo[x] > 0) return false;
            }
            return true;
        }

        /// Dönüş: 0 değişiklik yok, 1 yalnız doyma, 2 en-az-bir kullanıldı.
        private static int ApplyT12(HashiGraph g, int[] lo, int[] hi, out int changes)
        {
            changes = 0;
            int level = 0;
            for (int i = 0; i < g.IslandCount; i++)
            {
                int rem = Remaining(g, lo, i);
                int slack = 0;
                foreach (int l in g.LinksOf[i]) slack += hi[l] - lo[l];
                if (rem == 0 || slack == 0) continue;
                bool saturation = rem == slack;
                bool changed = false;
                foreach (int l in g.LinksOf[i])
                {
                    int need = rem - (slack - (hi[l] - lo[l]));
                    if (need > 0) { lo[l] += need; changed = true; }
                }
                if (changed)
                {
                    changes++;
                    level = Math.Max(level, saturation ? 1 : 2);
                    return level; // bir çıkarım; döngü baştan, en kolay teknikten devam eder
                }
            }
            return level;
        }

        private static int ApplyT3(HashiGraph g, int[] lo, int[] hi)
        {
            for (int l = 0; l < lo.Length; l++)
            {
                if (lo[l] == 0) continue;
                bool changed = false;
                foreach (int x in g.Crossings[l])
                    if (hi[x] > 0) { hi[x] = 0; changed = true; }
                if (changed) return 1;
            }
            return 0;
        }

        private static bool ApplyT4(HashiGraph g, int[] lo, int[] hi)
        {
            for (int l = 0; l < lo.Length; l++)
            {
                if (lo[l] == hi[l]) continue;
                // Uç değerleri dene: çelişki çıkarsa o değer elenir.
                if (Contradicts(g, lo, hi, l, lo[l])) { lo[l]++; return true; }
                if (Contradicts(g, lo, hi, l, hi[l])) { hi[l]--; return true; }
            }
            return false;
        }

        private static bool Contradicts(HashiGraph g, int[] lo, int[] hi, int link, int value)
        {
            var tlo = (int[])lo.Clone();
            var thi = (int[])hi.Clone();
            tlo[link] = thi[link] = value;
            while (true)
            {
                if (!Base(g, tlo, thi)) return true;
                if (AllFixed(tlo, thi)) return false;
                if (ApplyT12(g, tlo, thi, out _) > 0) continue;
                if (ApplyT3(g, tlo, thi) > 0) continue;
                return false;
            }
        }
    }
}
