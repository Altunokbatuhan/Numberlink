using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace NumberLink.EditorTools
{
    /// Play modunda oyun akışı testi: kaydı sıfırlar, her bulmacayı çözücünün çözümüyle
    /// bas-sürükle-bırak hareketleri üzerinden çözer (köprüye dokunarak silmeyi de dener),
    /// 4. bulmacayı atlar ve 30 bulmacanın hepsi çözülene kadar devam eder.
    /// Puanı ve rekoru bağımsız hesapla karşılaştırır. Kareleri duraklat + Step ile ilerletir
    /// (Unity arka plandayken de çalışsın diye).
    public static class PlayFlowTest
    {
        public static string LastResult { get; private set; }

        private static GameManager gm;
        private static GameConfig cfg;
        private static readonly List<string> errors = new List<string>();
        private static readonly List<int> order = new List<int>();
        private static readonly HashSet<int> solvedIds = new HashSet<int>();
        private static int startedId = -1, handledId = -1, solves, skips, frames, recordBrokenCount, lastBrokenOld;
        private static int expScore, expStreak, expRecord, shownScore, shownRecord;
        private static bool expBrokenThisSeries, skippedOnce, waitingStart;
        private static float solvedAt;
        private static readonly List<float> delays = new List<float>();
        private static int tapRemovals, transitionIgnored;

        [MenuItem("Tools/NumberLink/Dogrula/Oyun Akisi (Play)")]
        public static void Run()
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("[OyunAkisi] Play modunda calistir."); return; }
            gm = Object.FindAnyObjectByType<GameManager>();
            cfg = AssetDatabase.LoadAssetAtPath<GameConfig>(PuzzleGenMenu.ConfigPath);
            errors.Clear(); order.Clear(); solvedIds.Clear(); delays.Clear();
            startedId = handledId = -1; solves = skips = frames = recordBrokenCount = lastBrokenOld = 0;
            expScore = expStreak = expRecord = shownScore = shownRecord = 0;
            expBrokenThisSeries = skippedOnce = false; tapRemovals = transitionIgnored = 0;
            LastResult = null;

            GameEvents.PuzzleStarted += OnStarted;
            GameEvents.PuzzleSolved += OnSolved;
            GameEvents.ScoreChanged += OnScore;
            GameEvents.RecordChanged += OnRecord;
            GameEvents.RecordBroken += OnBroken;
            EditorApplication.isPaused = true;
            gm.ResetProgress();
            EditorApplication.update += Tick;
        }

        private static void OnStarted(int id, PuzzleDifficulty d) { startedId = id; waitingStart = false; if (solvedAt > 0) { delays.Add(Time.time - solvedAt); solvedAt = 0; } }
        private static void OnSolved(int id, PuzzleDifficulty d, int gained, float delay) { solvedAt = Time.time; }
        private static void OnScore(int score, int gained) => shownScore = score;
        private static void OnRecord(int record) => shownRecord = record;
        private static void OnBroken(int rec, int old) { recordBrokenCount++; lastBrokenOld = old; }

        private static Vector2 Screen(int r, int c) => Camera.main.WorldToScreenPoint(gm.CellWorld(r, c));

        private static void Tick()
        {
            frames++;
            if (!EditorApplication.isPlaying || frames > 20000) { Done("zaman asimi ya da Play bitti"); return; }

            if (solvedIds.Count == 30 && !waitingStart) { Done(null); return; }
            if (!waitingStart && startedId >= 0 && startedId != handledId)
            {
                handledId = startedId;
                var p = gm.CurrentPuzzle;
                int step = order.Count;
                order.Add(p.id);
                if (p.difficulty != cfg.DifficultyAt(step % cfg.PatternLength)) errors.Add($"adim {step + 1}: zorluk desene uymuyor");
                if (step > 0 && order[step - 1] == p.id) errors.Add($"adim {step + 1}: ayni bulmaca art arda");

                if (solves == 3 && !skippedOnce)
                {
                    skippedOnce = true; skips++;
                    GameEvents.RequestSkip();
                    expScore = 0; expStreak = 0; expBrokenThisSeries = false;
                    if (shownScore != 0) errors.Add("atla sonrasi puan 0 degil");
                    if (startedId == handledId) errors.Add("atla yeni bulmaca getirmedi");
                }
                else
                {
                    SolveCurrent(p);
                }
            }

            EditorApplication.Step();
        }

        private static void SolveCurrent(PuzzleDef p)
        {
            var first = p.solution[0];
            // Köprüye dokunarak silme: ekle, köprünün yanına (0.3 aralık) dokun, silindiğini gör.
            Gesture(first.r1, first.c1, first.r2, first.c2);
            Vector3 mid = (gm.CellWorld(first.r1, first.c1) + gm.CellWorld(first.r2, first.c2)) / 2f;
            Vector3 off = first.r1 == first.r2 ? Vector3.up : Vector3.right;
            Vector2 tap = Camera.main.WorldToScreenPoint(mid + off * gm.CellPitch * 0.3f);
            gm.Press(tap); gm.Release(tap);
            if (gm.Board.BridgeCount(first.r1, first.c1, first.r2, first.c2) == 0) tapRemovals++;
            else errors.Add($"#{p.id}: dokunma koprüyu silmedi");

            foreach (var b in p.solution)
                for (int k = 0; k < b.count; k++)
                {
                    // Yönü karışık dene: bazen uzak uçtan başla.
                    if ((b.r1 + b.c1 + k) % 2 == 0) Gesture(b.r1, b.c1, b.r2, b.c2); else Gesture(b.r2, b.c2, b.r1, b.c1);
                }

            if (!gm.Board.IsSolved || !gm.IsTransitioning) { errors.Add($"#{p.id}: cozum tahtayi bitirmedi"); return; }
            solves++; solvedIds.Add(p.id);
            int mult = Mathf.Min(100 + cfg.multiplierStepPercent * expStreak, cfg.multiplierMaxPercent);
            expStreak++;
            int basePts = p.difficulty == PuzzleDifficulty.Easy ? cfg.easyPoints : p.difficulty == PuzzleDifficulty.Medium ? cfg.mediumPoints : cfg.hardPoints;
            expScore += basePts * (cfg.comboEnabled ? mult : 100) / 100;
            if (expScore > expRecord) { if (!expBrokenThisSeries) expBrokenThisSeries = true; expRecord = expScore; }
            if (shownScore != expScore) errors.Add($"#{p.id}: puan {shownScore}, beklenen {expScore}");
            if (shownRecord != expRecord) errors.Add($"#{p.id}: rekor {shownRecord}, beklenen {expRecord}");

            // Geçişte girdi ve Atla yok sayılır.
            int before = gm.Board.BridgeCount(first.r1, first.c1, first.r2, first.c2);
            gm.RemoveBridge(first.r1, first.c1, first.r2, first.c2);
            int startedBefore = startedId;
            GameEvents.RequestSkip();
            if (gm.Board.BridgeCount(first.r1, first.c1, first.r2, first.c2) == before && startedId == startedBefore) transitionIgnored++;
            else errors.Add($"#{p.id}: gecis sirasinda girdi islendi");
            waitingStart = true;
        }

        private static void Gesture(int r1, int c1, int r2, int c2)
        {
            Vector2 a = Screen(r1, c1), b = Screen(r2, c2);
            gm.Press(a);
            gm.Drag(Vector2.Lerp(a, b, 0.5f));
            gm.Release(b);
        }

        private static void Done(string fatal)
        {
            EditorApplication.update -= Tick;
            GameEvents.PuzzleStarted -= OnStarted;
            GameEvents.PuzzleSolved -= OnSolved;
            GameEvents.ScoreChanged -= OnScore;
            GameEvents.RecordChanged -= OnRecord;
            GameEvents.RecordBroken -= OnBroken;
            if (fatal != null) errors.Add(fatal);
            if (recordBrokenCount != 1) errors.Add($"RecordBroken {recordBrokenCount} kez (beklenen 1: atlamadan sonraki seride)");
            if (order.Take(6).Any(id => id != order.IndexOf(id)) || order.Count < 6) errors.Add("ilk 6 bulmaca set sirasinda degil");
            var sizes = order.Take(6).Select(id => gm != null ? SizeOf(id) : 0).ToList();
            if (!sizes.SequenceEqual(new[] { 3, 3, 4, 4, 4, 4 })) errors.Add("ilk 6 boyut " + string.Join(",", sizes));
            if (delays.Any(d => d < cfg.nextPuzzleDelay - 0.001f || d > cfg.nextPuzzleDelay + 0.1f)) errors.Add("bekleme suresi disinda: " + string.Join(",", delays.Select(d => d.ToString("0.00"))));

            LastResult = $"[OyunAkisi] {(errors.Count == 0 ? "GECTI" : "HATALI")}: {solves} cozum, {skips} atla, {solvedIds.Count}/30 farkli bulmaca cozuldu; " +
                         $"son seri puani {shownScore} (beklenen {expScore}), rekor {shownRecord} (beklenen {expRecord}); RecordBroken {recordBrokenCount} kez (eski rekor {lastBrokenOld}); " +
                         $"dokunarak silme {tapRemovals}/{solves}, geciste girdi/Atla yok sayildi {transitionIgnored}/{solves}; " +
                         $"bekleme {(delays.Count > 0 ? delays.Min().ToString("0.00") + "-" + delays.Max().ToString("0.00") : "-")} sn; kare {frames}\n" +
                         "Sira (id): " + string.Join(" ", order.Select(id => $"{id + 1}")) +
                         (errors.Count > 0 ? "\nHatalar: " + string.Join("; ", errors.Take(20)) : "");
            EditorApplication.isPaused = false;
            if (errors.Count == 0) Debug.Log(LastResult); else Debug.LogError(LastResult);
        }

        private static int SizeOf(int id) => AssetDatabase.LoadAssetAtPath<PuzzleSet>(PuzzleGenMenu.AssetPath).puzzles[id].size;
    }
}
