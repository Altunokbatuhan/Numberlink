using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NumberLink.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NumberLink.EditorTools
{
    /// Play modunda: basış noktası gerçek UI ışın atıcılarından geçer (EventSystem.RaycastAll, oyunun
    /// kullandığı raycaster'lar). Kutunun ortası, sayının üstü, kenarı ve kutular arası UI değildir ve
    /// sürükleme köprü kurar; Atla düğmesi UI'dır ve basış tahtaya geçmez. İlk 3x3 ve ilk 5x5 bulmacada.
    /// Not: bulmaca yükler ve sonunda kaydı sıfırlar.
    public static class UiPressTest
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private static readonly Vector2Int[] Dirs = { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down };
        private static GameManager gm;
        private static readonly List<string> errors = new List<string>();
        private static readonly List<string> passed = new List<string>();

        /// Menü editör GUI bağlamında çalışır; orada Screen simüle edilen cihazı değil paneli bildirir.
        /// Test bu yüzden oyunun bir sonraki çizim adımında (Screen = cihaz) bir kez koşar.
        [MenuItem("Tools/NumberLink/Dogrula/Kutu Girdisi (Play)")]
        public static void Run()
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("[KutuGirdisi] Play modunda calistir."); return; }
            UnityEngine.Rendering.RenderPipelineManager.beginContextRendering += OnRender;
        }

        private static void OnRender(UnityEngine.Rendering.ScriptableRenderContext ctx, List<Camera> cams)
        {
            UnityEngine.Rendering.RenderPipelineManager.beginContextRendering -= OnRender;
            RunInFrame();
        }

        internal static void RunInFrame()
        {
            gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            errors.Clear(); passed.Clear();
            gm.SuppressPointerPolling = true;
            try
            {
                if (EventSystem.current == null) throw new Exception("EventSystem yok");
                passed.Add($"  (ekran {Screen.width}x{Screen.height}, kamera {Camera.main.pixelWidth}x{Camera.main.pixelHeight})");
                foreach (int size in new[] { 3, 5 })
                    RunSize(gm.Puzzles.puzzles.First(p => p.size == size).id, size);
            }
            catch (Exception e) { errors.Add("istisna: " + e); }
            finally
            {
                gm.SuppressPointerPolling = false;
                gm.ResetProgress();
            }
            string res = errors.Count == 0
                ? $"[KutuGirdisi] GECTI ({passed.Count} kontrol)\n" + string.Join("\n", passed)
                : $"[KutuGirdisi] KALDI {errors.Count} hata:\n- " + string.Join("\n- ", errors) + "\n" + string.Join("\n", passed);
            if (errors.Count == 0) Debug.Log(res); else Debug.LogError(res);
        }

        private static void RunSize(int id, int size)
        {
            typeof(GameManager).GetMethod("LoadPuzzle", Any).Invoke(gm, new object[] { id, null });
            string tag = $"{size}x{size} #{id}";
            float P = gm.CellPitch;
            var (a, b, dir) = FirstValidPair();
            Vector3 d = new Vector3(Dirs[dir].x, Dirs[dir].y, 0f);
            Vector3 perp = new Vector3(-d.y, d.x, 0f);
            Vector3 A = gm.CellWorld(a.x, a.y), B = gm.CellWorld(b.x, b.y);

            // Yapı: kutular hiçbir zaman UI girdisi yakalamaz. (Cihazda World Space Canvas'taki sayı metni
            // basışı yakalıyordu; editör Simulator'da bu ışın isabeti oluşmadığı için ayrıca yapıdan denetlenir.)
            var cellObjs = UnityEngine.Object.FindObjectsByType<Cell>(FindObjectsInactive.Exclude);
            Check(cellObjs.Length > 0 && cellObjs.All(cl => cl.GetComponentsInChildren<BaseRaycaster>(true).Length == 0),
                $"{tag} kutularda UI raycaster yok");
            Check(cellObjs.All(cl => cl.GetComponentsInChildren<Graphic>(true).All(g => !g.raycastTarget)),
                $"{tag} kutulardaki yazilarda Raycast Target kapali");

            var starts = new (string name, Vector3 w)[]
            {
                ("kutunun tam ortasi", A),
                ("sayinin ustu", A + perp * 0.06f * P + d * 0.04f * P),
                ("kutunun kenari", A + d * 0.22f * P + perp * 0.2f * P),
                ("kutular arasi", A + d * 0.45f * P),
            };
            foreach (var (name, w) in starts)
            {
                Vector2 s = Camera.main.WorldToScreenPoint(w);
                bool ui = OverUI(s, out string hit);
                Check(!ui, $"{tag} {name}: UI degil" + (ui ? $" (isabet: {hit})" : ""));
                int before = gm.Board.BridgeCount(a.x, a.y, b.x, b.y);
                if (!ui)
                {
                    gm.Press(s);
                    gm.Drag(Camera.main.WorldToScreenPoint(Vector3.Lerp(w, B, 0.5f)));
                    gm.Drag(Camera.main.WorldToScreenPoint(B));
                    gm.Release(Camera.main.WorldToScreenPoint(B));
                }
                Check(gm.Board.BridgeCount(a.x, a.y, b.x, b.y) == before + 1, $"{tag} {name}: surukleme kopru kurdu");
                gm.RemoveBridge(a.x, a.y, b.x, b.y);
            }

            // Atla düğmesi: UI'dır, basış tahtaya geçmez.
            var skip = UnityEngine.Object.FindObjectsByType<Button>(FindObjectsInactive.Exclude)
                .FirstOrDefault(bt => bt.GetComponentInChildren<TMPro.TMP_Text>()?.text == "Atla");
            if (skip == null) { errors.Add($"{tag}: Atla dugmesi bulunamadi"); return; }
            var rt = (RectTransform)skip.transform;
            var canvas = skip.GetComponentInParent<Canvas>();
            Camera ccam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            Vector2 sk = RectTransformUtility.WorldToScreenPoint(ccam, rt.TransformPoint(rt.rect.center));
            bool skipUi = OverUI(sk, out string skipHit);
            Check(skipUi, $"{tag} Atla dugmesi: UI ({skipHit})");
            int total = gm.CurrentBridges().Sum(x => x.count);
            if (!skipUi) { gm.Press(sk); gm.Release(sk); }
            Check(gm.CurrentBridges().Sum(x => x.count) == total && !gm.PreviewShown, $"{tag} Atla dugmesi: basis tahtaya gecmedi");
        }

        /// Oyunun EventSystem'iyle aynı ışın atıcılar; konum bu basışın konumu.
        private static bool OverUI(Vector2 screen, out string hit)
        {
            var es = EventSystem.current;
            var results = new List<RaycastResult>();
            es.RaycastAll(new PointerEventData(es) { position = screen }, results);
            hit = results.Count > 0 ? results[0].gameObject.name : "";
            return results.Count > 0;
        }

        private static (Vector2Int a, Vector2Int b, int dir) FirstValidPair()
        {
            int n = gm.CurrentPuzzle.size;
            for (int r = 0; r < n; r++)
            for (int c = 0; c < n; c++)
            {
                if (!gm.Board.IsIsland(r, c)) continue;
                for (int dir = 0; dir < 4; dir++)
                    for (int k = 1; ; k++)
                    {
                        int rr = r + Dirs[dir].y * k, cc = c + Dirs[dir].x * k;
                        if (rr < 0 || cc < 0 || rr >= n || cc >= n) break;
                        if (!gm.Board.IsIsland(rr, cc)) continue;
                        if (gm.Board.Check(r, c, rr, cc) == AddOutcome.Added) return (new Vector2Int(r, c), new Vector2Int(rr, cc), dir);
                        break;
                    }
            }
            throw new Exception("gecerli cift yok");
        }

        private static void Check(bool ok, string what)
        {
            if (ok) passed.Add("  " + what); else errors.Add(what);
        }
    }
}
