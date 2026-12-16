using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NumberLink.Core;
using UnityEditor;
using UnityEngine;

namespace NumberLink.EditorTools
{
    /// Play modunda sürükleme davranışı testi (Docs/Tasarim.md §3): kısa/fazla çekme, çapraz,
    /// kutular arasından başlama, iptal (köprü yanında da), dokunarak silme, kalkarken kayma,
    /// uzak kutu, komşusuz yön, kural dışı hedef (sıfır, çapraz, üçüncü köprü), hızlı art arda
    /// köprü ve sürükleme sırasında Atla. İlk 3x3 ve ilk 5x5 bulmacada çalışır.
    /// Olay eşliğini (Started/Ended, Snapped/Unsnapped) ve sıralarını denetler.
    /// Not: bulmaca yükler ve sonunda kaydı sıfırlar (Oyun Akışı testi gibi).
    public static class DragFeelTest
    {
        public static string LastResult { get; private set; }

        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private static readonly Vector2Int[] Dirs = { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down };

        private static GameManager gm;
        private static readonly List<string> log = new List<string>();
        private static readonly List<string> errors = new List<string>();
        private static readonly List<string> passed = new List<string>();
        private static string ctx;
        private static int started, ended, snapped, unsnapped;

        [MenuItem("Tools/NumberLink/Dogrula/Surukleme (Play)")]
        public static void Run()
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("[Surukleme] Play modunda calistir."); return; }
            gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            errors.Clear(); passed.Clear();
            started = ended = snapped = unsnapped = 0;
            Subscribe(true);
            gm.SuppressPointerPolling = true;
            try
            {
                foreach (int size in new[] { 3, 5 })
                {
                    int id = gm.Puzzles.puzzles.First(p => p.size == size).id;
                    RunAll(id, size);
                }
            }
            catch (Exception e) { errors.Add("istisna: " + e); }
            finally
            {
                Subscribe(false);
                gm.SuppressPointerPolling = false;
                gm.ResetProgress();
            }
            if (started != ended) errors.Add($"DragStarted {started} / DragEnded {ended} esit degil");
            if (snapped != unsnapped) errors.Add($"DragSnapped {snapped} / DragUnsnapped {unsnapped} esit degil");
            LastResult = errors.Count == 0
                ? $"[Surukleme] GECTI ({passed.Count} kontrol). Started/Ended {started}/{ended}, Snapped/Unsnapped {snapped}/{unsnapped}"
                : $"[Surukleme] KALDI {errors.Count} hata:\n- " + string.Join("\n- ", errors) + "\n" + string.Join("\n", passed.Where(p => p.StartsWith("  (")));
            if (errors.Count == 0) Debug.Log(LastResult + "\n" + string.Join("\n", passed)); else Debug.LogError(LastResult);
        }

        // ---------- senaryolar ----------

        private static void RunAll(int id, int size)
        {
            string tag = $"{size}x{size} #{id}";
            Load(id);   // eşikler bu bulmacanın kamerasından okunur (mm tabanı ölçeğe bağlı)
            float P = gm.CellPitch;
            float enter = Prop("SnapEnter"), exit = Prop("SnapExit"), cellHalf = Prop("CellHalf"), dirStart = Prop("DirectionStart");
            float tapPx = Prop("TapThresholdPixels");
            float deadEnd = Config.deadEndMaxCells * P;
            Note($"{tag}: aralik {P:0.##}, tutma {enter / P:0.###}, birakma {exit / P:0.###}, yon {dirStart / P:0.###}, dokunma {tapPx:0.#} px");

            // Teşhis: tek uzun sürüklemenin iç durumu
            Load(id); var dg = ValidPair(1, 9);
            Press(W(dg.a));
            Vector2 s0 = S(W(dg.a)), s1 = S(W(dg.a) + D(dg.dir) * 2f * P);
            Drag(W(dg.a) + D(dg.dir) * 2f * P);
            Note($"{tag} teshis: cift {dg.a}->{dg.b} yon {dg.dir} | ekran {s0} -> {s1} | faz {Field<object>("_phase")} hucre {Field<int>("_pressCell")} yon {Field<int>("_dir")} ilerleme {Field<float>("_along"):0.###} hedef {Field<Vector2Int>("_dirTarget")} sonuc {Field<AddOutcome>("_dirOutcome")} yapisik {Field<bool>("_snapped")}");
            Release(W(dg.a));

            // Kısa çekme
            Load(id); var pr = ValidPair(1, 9);
            Begin($"{tag} kisa cekme");
            Press(W(pr.a)); Drag(W(pr.a) + D(pr.dir) * enter * 0.8f);
            Check(gm.PreviewShown, "onizleme gorunur");
            Check(!gm.Board.Equals(null) && Field<bool>("_snapped") == false, "yapismadi");
            Release(W(pr.a) + D(pr.dir) * enter * 0.8f);
            Check(Count(pr) == 0, "kopru yok");
            Expect("DragStarted", "DragCancelled", "DragEnded");
            Check(!gm.PreviewShown, "birakinca onizleme gizli");

            // Fazla çekme
            Load(id); pr = ValidPair(1, 9);
            Begin($"{tag} fazla cekme");
            Press(W(pr.a)); Drag(W(pr.a) + D(pr.dir) * (pr.dist + 1.5f) * P);
            Check(Field<bool>("_snapped"), "yapisti");
            Check(Mathf.Abs(gm.PreviewLength - pr.dist * P) < 1e-3f, $"onizleme hedefte durdu ({gm.PreviewLength / P:0.##} aralik)");
            Release(W(pr.a) + D(pr.dir) * (pr.dist + 1.5f) * P);
            Check(Count(pr) == 1, "kopru 1");
            Expect("DragStarted", "DragSnapped:1", "DragUnsnapped", "DragEnded", "BridgeAdded:1");

            // Çapraz çekme: yön kilidi ve histerezis
            Load(id); pr = ValidPair(1, 9);
            Begin($"{tag} capraz");
            int perp = (pr.dir + 1) % 4;
            Press(W(pr.a));
            Drag(W(pr.a) + D(pr.dir) * 0.6f * P + D(perp) * 0.5f * P);
            int first = Field<int>("_dir");
            Check(first == pr.dir, "baskin yon kilitlendi");
            int flips = 0, last = first;
            for (int k = 0; k < 12; k++)   // 45° çevresinde titreme
            {
                float w = k % 2 == 0 ? 0.95f : 1.25f;
                Drag(W(pr.a) + D(pr.dir) * 0.6f * P + D(perp) * 0.6f * w * P);
                int d = Field<int>("_dir"); if (d != last) flips++; last = d;
            }
            Check(flips == 0, $"45° cevresinde yon degismedi ({flips} degisim)");
            Drag(W(pr.a) + D(pr.dir) * 0.3f * P + D(perp) * 0.7f * P);
            Check(Field<int>("_dir") == perp, "diger eksen 1.5 kati gecince yon degisti");
            Release(W(pr.a));
            Check(Count(pr) == 0, "ilk yone kopru yok");

            // Kutular arasından başlama (eski ölü bölge 0.375–0.625)
            Load(id); pr = ValidPair(1, 1);
            if (pr.dist == 1)
            {
                Begin($"{tag} kutular arasindan baslama");
                Vector3 p0 = W(pr.a) + D(pr.dir) * 0.45f * P;
                Press(p0); Drag(p0 + D(pr.dir) * enter * 1.2f); Release(p0 + D(pr.dir) * enter * 1.2f);
                Check(Count(pr) == 1, "A'nin yanindan (0.45) A→B kuruldu");
                Vector3 p1 = W(pr.b) - D(pr.dir) * 0.45f * P;
                Press(p1); Drag(p1 - D(pr.dir) * enter * 1.2f); Release(p1 - D(pr.dir) * enter * 1.2f);
                Check(Count(pr) == 2, "B'nin yanindan (0.45) B→A ikinci kopru");
            }
            else Note($"{tag}: bitisik cift yok, kutular arasi atlandi");

            // İptal: yapıştıktan sonra başlangıca dönüş
            Load(id); pr = ValidPair(1, 9);
            Begin($"{tag} iptal");
            Press(W(pr.a)); Drag(W(pr.a) + D(pr.dir) * enter * 1.3f);
            Check(Field<bool>("_snapped"), "once yapisti");
            Drag(W(pr.a) + D(pr.dir) * 0.1f * P);
            Check(!Field<bool>("_snapped"), "geri cekince birakti");
            Drag(W(pr.a));
            Release(W(pr.a));
            Check(Count(pr) == 0, "kopru yok");
            Expect("DragStarted", "DragSnapped:1", "DragUnsnapped", "DragCancelled", "DragEnded");

            // İptal köprü yanında: eşiği geçen hareket dokunmaya dönmez, köprü silinmez
            Load(id); pr = ValidPair(1, 9);
            Gesture(W(pr.a), W(pr.a) + D(pr.dir) * pr.dist * P);
            Begin($"{tag} kopru yaninda iptal");
            Vector3 onBridge = W(pr.a) + D(pr.dir) * 0.4f * P;
            Press(onBridge);
            Drag(onBridge + D(perp) * PxToWorld(tapPx * 3f));
            Check(gm.PreviewShown || Field<int>("_dir") < 0, "esik gecildi");
            Drag(onBridge); Release(onBridge);
            Check(Count(pr) == 1, "kopru silinmedi");
            Expect("DragStarted", "DragCancelled", "DragEnded");

            // Dokunarak silme
            Load(id); pr = ValidPair(1, 9);
            Begin($"{tag} dokunarak silme");
            Gesture(W(pr.a), W(pr.b)); Gesture(W(pr.a), W(pr.b));
            Vector3 mid = (W(pr.a) + W(pr.b)) / 2f;
            Tap(mid); Check(Count(pr) == 0, "ortaya dokunma cift kopruyu sildi");
            Gesture(W(pr.a), W(pr.b));
            Tap(W(pr.a) + D(pr.dir) * 0.35f * P); Check(Count(pr) == 0, "A'nin tutma alaninda (0.35) dokunma sildi");
            Gesture(W(pr.a), W(pr.b));
            Press(mid); Drag(mid + D(perp) * PxToWorld(tapPx * 0.6f));
            Check(!gm.PreviewShown, "dokunma esigi gecilmeden onizleme gorunmez");
            Release(mid + D(perp) * PxToWorld(tapPx * 0.6f));
            Check(Count(pr) == 0, "esik altinda titreyen dokunma sildi");
            Gesture(W(pr.a), W(pr.b));
            Tap(W(pr.a)); Check(Count(pr) == 1, "kutunun ustune dokunma silmedi");

            // Parmak kalkarken kayma
            Load(id); pr = ValidPair(1, 9);
            Begin($"{tag} kalkarken kayma");
            Press(W(pr.a)); Drag(W(pr.a) + D(pr.dir) * enter * 1.3f);
            Drag(W(pr.a) + D(pr.dir) * enter * 1.3f + D(perp) * enter * 0.5f);
            Check(Field<int>("_dir") == pr.dir && Field<bool>("_snapped"), "kucuk yan kayma kilidi bozmadi");
            Release(W(pr.a) + D(perp) * 2f * P);
            Check(Count(pr) == 1, "birakma noktasi yok sayildi, kilitli hedefe kuruldu");

            // Hızlı fiske (telefonda 40 ms): son ara kare eşiğin altında, parmak hedefte kalkar
            Load(id); pr = ValidPair(1, 9);
            Begin($"{tag} hizli fiske");
            Press(W(pr.a)); Drag(W(pr.a) + D(pr.dir) * enter * 0.6f);
            Check(!Field<bool>("_snapped"), "son ara karede yapismadi");
            Release(W(pr.b));
            Check(Count(pr) == 1, "birakma noktasindaki ilerleme sayildi, kopru kuruldu");
            Press(W(pr.a)); Drag(W(pr.a) + D(pr.dir) * enter * 0.6f);
            Release(W(pr.a) + D(perp) * 2f * P);
            Check(Count(pr) == 1 && Total() == 1, "yana kalkis yon degistirmedi, iptal");

            // Uzak kutu
            Load(id); pr = ValidPair(2, 9);
            if (pr.dist >= 2)
            {
                Begin($"{tag} uzak kutu ({pr.dist} aralik)");
                Press(W(pr.a)); Drag(W(pr.a) + D(pr.dir) * enter * 1.2f);
                Check(Field<bool>("_snapped"), "hedefe varmadan yapisti");
                Check(Mathf.Abs(gm.PreviewLength - pr.dist * P) < 1e-3f, "onizleme uzak hedefe uzandi");
                Release(W(pr.a) + D(pr.dir) * enter * 1.2f);
                Check(Count(pr) == 1, "uzak kutuya kuruldu");
            }
            else Note($"{tag}: uzak cift yok");

            // Komşusuz yön
            Load(id);
            var dead = DeadEnd();
            Begin($"{tag} komsusuz yon");
            int before = Total();
            Press(W(dead.a)); Drag(W(dead.a) + D(dead.dir) * 2f * P);
            Check(gm.PreviewLength <= cellHalf + deadEnd + 1e-3f, $"onizleme kisa kaldi ({gm.PreviewLength / P:0.##} aralik)");
            Release(W(dead.a) + D(dead.dir) * 2f * P);
            Check(Total() == before, "kopru degismedi");
            Expect("DragStarted", "DragCancelled", "DragEnded");

            // Kural dışı: üçüncü köprü
            Load(id); pr = ValidPair(1, 9);
            Gesture(W(pr.a), W(pr.b)); Gesture(W(pr.a), W(pr.b));
            Begin($"{tag} ucuncu kopru");
            Press(W(pr.a)); Drag(W(pr.a) + D(pr.dir) * (pr.dist + 1f) * P);
            Check(!Field<bool>("_snapped"), "yapismadi");
            Check(gm.PreviewLength <= cellHalf + deadEnd + 1e-3f, "onizleme kisa kaldi");
            Release(W(pr.a) + D(pr.dir) * (pr.dist + 1f) * P);
            Check(Count(pr) == 2, "2'de kaldi");
            Expect("DragStarted", "DragEnded", "BridgeRejected:AlreadyMax", "BridgeRejected:AlreadyMax");

            // Kural dışı: sayısı 0 olan uç
            Load(id);
            if (FindZeroCase(out var full, out var other))
            {
                Begin($"{tag} sifir uc");
                Press(W(full.a)); Drag(W(full.a) + D(other.dir) * (other.dist + 1f) * P);
                Check(!Field<bool>("_snapped"), "yapismadi");
                Release(W(full.a) + D(other.dir) * (other.dist + 1f) * P);
                Check(Count(other) == 0, "kurulmadi");
                Check(log.Contains("BridgeRejected:ZeroCell"), "ZeroCell reddi");
            }
            else Note($"{tag}: sifir uc durumu kurulamadi");

            // Kural dışı: çapraz
            Load(id);
            if (FindCrossing(out var h, out var v))
            {
                Begin($"{tag} kesisen kopru");
                Gesture(W(v.a), W(v.b));
                Press(W(h.a)); Drag(W(h.a) + D(h.dir) * (h.dist + 1f) * P);
                Check(!Field<bool>("_snapped"), "yapismadi");
                Release(W(h.a) + D(h.dir) * (h.dist + 1f) * P);
                Check(Count(h) == 0, "kurulmadi");
                Check(log.Count(e => e == "BridgeRejected:Crossing") == 2, "iki uc Crossing reddi");
            }
            else Note($"{tag}: kesisme durumu yok");

            // Çok hızlı art arda köprü (aynı karede)
            Load(id);
            Begin($"{tag} hizli art arda");
            var pairs = AllPairs().Where(x => x.dir < 2).ToList();
            int gestures = 0, mismatches = 0;
            for (int k = 0; k < 16; k++)
            {
                var q = pairs[k % pairs.Count];
                var exp = gm.Board.Check(q.a.x, q.a.y, q.b.x, q.b.y);
                int c0 = Count(q);
                if (gm.IsTransitioning) break;
                Gesture(W(q.a), W(q.a) + D(q.dir) * enter * 1.1f);
                gestures++;
                if ((exp == AddOutcome.Added) != (Count(q) == c0 + 1)) mismatches++;
            }
            Check(mismatches == 0, $"{gestures} hareketin hepsi kurala uydu");
            Check(!gm.PreviewShown, "onizleme kapali");

            // Sürükleme sırasında Atla: süren sürükleme iptal sırasıyla kapanır
            Load(id); pr = ValidPair(1, 9);
            Begin($"{tag} surukleme sirasinda atla");
            Press(W(pr.a)); Drag(W(pr.a) + D(pr.dir) * enter * 1.3f);
            int pid = gm.CurrentPuzzle.id;
            GameEvents.RequestSkip();
            Check(gm.CurrentPuzzle.id != pid, "yeni bulmaca");
            Check(!gm.PreviewShown, "onizleme kapandi");
            Check(!Field<DragPreview>("_preview").Visible, "yarim kalan onizleme goruntusu temizlendi");
            Release(W(pr.a) + D(pr.dir) * enter * 1.3f);
            Expect("DragStarted", "DragSnapped:1", "DragUnsnapped", "DragCancelled", "DragEnded");
        }

        // ---------- yardımcılar ----------

        private struct Pair { public Vector2Int a, b; public int dir, dist; }

        private static Vector3 W(Vector2Int rc) => gm.CellWorld(rc.x, rc.y);
        private static Vector3 D(int dir) => new Vector3(Dirs[dir].x, Dirs[dir].y, 0f);
        private static Vector2 S(Vector3 w) => Camera.main.WorldToScreenPoint(w);
        private static float PxToWorld(float px) => 2f * Camera.main.orthographicSize / Camera.main.pixelHeight * px;
        private static GameConfig Config => (GameConfig)typeof(GameManager).GetField("_config", Any).GetValue(gm);

        private static void Press(Vector3 w) => gm.Press(S(w));
        private static void Drag(Vector3 w) => gm.Drag(S(w));
        private static void Release(Vector3 w) => gm.Release(S(w));
        private static void Tap(Vector3 w) { Press(w); Release(w); }
        private static void Gesture(Vector3 a, Vector3 b) { Press(a); Drag(Vector3.Lerp(a, b, 0.5f)); Drag(b); Release(b); }

        private static float Prop(string name) => (float)typeof(GameManager).GetProperty(name, Any).GetValue(gm);
        private static T Field<T>(string name) => (T)typeof(GameManager).GetField(name, Any).GetValue(gm);

        private static void Load(int id)
        {
            typeof(GameManager).GetMethod("LoadPuzzle", Any).Invoke(gm, new object[] { id, null });
            log.Clear();
        }

        private static int Count(Pair p) => gm.Board.BridgeCount(p.a.x, p.a.y, p.b.x, p.b.y);
        private static int Total() => gm.CurrentBridges().Sum(b => b.count);

        private static IEnumerable<Pair> AllPairs()
        {
            int n = gm.CurrentPuzzle.size;
            for (int r = 0; r < n; r++)
            for (int c = 0; c < n; c++)
            {
                if (!gm.Board.IsIsland(r, c)) continue;
                for (int dir = 0; dir < 4; dir++)
                {
                    var d = Dirs[dir];
                    for (int k = 1; ; k++)
                    {
                        int rr = r + d.y * k, cc = c + d.x * k;
                        if (rr < 0 || cc < 0 || rr >= n || cc >= n) break;
                        if (!gm.Board.IsIsland(rr, cc)) continue;
                        yield return new Pair { a = new Vector2Int(r, c), b = new Vector2Int(rr, cc), dir = dir, dist = k };
                        break;
                    }
                }
            }
        }

        /// İki köprü alabilen (sayılar ≥ 2) geçerli çift; uzaklık [min, max] tercih edilir.
        private static Pair ValidPair(int minDist, int maxDist)
        {
            var all = AllPairs().Where(p => gm.Board.Check(p.a.x, p.a.y, p.b.x, p.b.y) == AddOutcome.Added).ToList();
            var good = all.Where(p => p.dist >= minDist && p.dist <= maxDist
                && gm.Board.ClueAt(p.a.x, p.a.y) >= 2 && gm.Board.ClueAt(p.b.x, p.b.y) >= 2).ToList();
            return good.Count > 0 ? good[0] : all.OrderByDescending(p => p.dist >= minDist).First();
        }

        private static Pair DeadEnd()
        {
            int n = gm.CurrentPuzzle.size;
            var pairs = AllPairs().ToList();
            for (int r = 0; r < n; r++)
            for (int c = 0; c < n; c++)
            {
                if (!gm.Board.IsIsland(r, c)) continue;
                for (int dir = 0; dir < 4; dir++)
                    if (!pairs.Any(p => p.a == new Vector2Int(r, c) && p.dir == dir))
                        return new Pair { a = new Vector2Int(r, c), dir = dir };
            }
            throw new Exception("komsusuz yon yok");
        }

        /// Sayısı 1 olan bir kutuyu bir komşusuyla doldurur; diğer komşusunu döner.
        private static bool FindZeroCase(out Pair filled, out Pair other)
        {
            filled = other = default;
            foreach (var p in AllPairs())
            {
                if (gm.Board.ClueAt(p.a.x, p.a.y) != 1) continue;
                var o = AllPairs().FirstOrDefault(q => q.a == p.a && q.dir != p.dir);
                if (o.dist == 0 || gm.Board.ClueAt(o.b.x, o.b.y) == 0) continue;
                Gesture(W(p.a), W(p.b));
                if (gm.Board.RemainingAt(p.a.x, p.a.y) != 0) return false;
                log.Clear();
                filled = p; other = o;
                return true;
            }
            return false;
        }

        private static bool FindCrossing(out Pair h, out Pair v)
        {
            h = v = default;
            var hs = AllPairs().Where(p => p.dir == 0).ToList();
            var vs = AllPairs().Where(p => p.dir == 1).ToList();
            foreach (var a in hs)
            foreach (var b in vs)
            {
                int row = a.a.x, c0 = a.a.y, c1 = a.b.y, col = b.a.y, r0 = b.a.x, r1 = b.b.x;
                if (c0 < col && col < c1 && r0 < row && row < r1) { h = a; v = b; return true; }
            }
            return false;
        }

        // ---------- olaylar ----------

        private static void Subscribe(bool on)
        {
            if (on)
            {
                GameEvents.DragStarted += OnStarted; GameEvents.DragEnded += OnEnded;
                GameEvents.DragSnapped += OnSnapped; GameEvents.DragUnsnapped += OnUnsnapped;
                GameEvents.DragCancelled += OnCancelled; GameEvents.BridgeAdded += OnAdded;
                GameEvents.BridgeRemoved += OnRemoved; GameEvents.BridgeRejected += OnRejected;
            }
            else
            {
                GameEvents.DragStarted -= OnStarted; GameEvents.DragEnded -= OnEnded;
                GameEvents.DragSnapped -= OnSnapped; GameEvents.DragUnsnapped -= OnUnsnapped;
                GameEvents.DragCancelled -= OnCancelled; GameEvents.BridgeAdded -= OnAdded;
                GameEvents.BridgeRemoved -= OnRemoved; GameEvents.BridgeRejected -= OnRejected;
            }
        }

        private static void OnStarted(int r, int c) { started++; log.Add("DragStarted"); }
        private static void OnEnded(int r, int c) { ended++; log.Add("DragEnded"); }
        private static void OnSnapped(int a, int b, int c, int d, int n) { snapped++; log.Add("DragSnapped:" + n); }
        private static void OnUnsnapped(int a, int b, int c, int d) { unsnapped++; log.Add("DragUnsnapped"); }
        private static void OnCancelled(int r, int c) => log.Add("DragCancelled");
        private static void OnAdded(int a, int b, int c, int d, int n) => log.Add("BridgeAdded:" + n);
        private static void OnRemoved(int a, int b, int c, int d) => log.Add("BridgeRemoved");
        private static void OnRejected(int r, int c, BridgeRejectReason reason) => log.Add("BridgeRejected:" + reason);

        private static void Begin(string name) { ctx = name; log.Clear(); }
        private static void Note(string s) => passed.Add("  (" + s + ")");

        private static void Check(bool ok, string what)
        {
            if (ok) passed.Add($"  {ctx}: {what}");
            else errors.Add($"{ctx}: {what} [olaylar: {string.Join(", ", log)}]");
        }

        /// Olay günlüğünün baştan bu sırayla başlamasını bekler (sonrasında CellCompleted vb. olabilir).
        private static void Expect(params string[] seq)
        {
            bool ok = log.Count >= seq.Length && seq.Select((e, i) => log[i] == e).All(x => x);
            Check(ok, "olay sirasi " + string.Join(" > ", seq));
        }
    }
}
