using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace NumberLink.LevelGenerator
{
    /// LevelGenerator sahnesi (yalnız editörde, Play modunda). Üretim mantığı yok:
    /// PuzzleSetBuilder'ı çağırır, sonucu gösterir ve PuzzleSet asset'ine kaydeder.
    public class LevelGeneratorScene : MonoBehaviour
    {
        [Header("Veri")]
        [SerializeField] private LevelGeneratorConfig _config;
        [SerializeField] private PuzzleSet _puzzleSet;

        [Header("Önizleme (oyunun Cell.prefab'ı)")]
        [SerializeField] private Cell _cellPrefab;
        [SerializeField] private Transform _previewRoot;
        [SerializeField] private SpriteRenderer _boardBg;   // oyundaki tahta zemini (sliced)
        [SerializeField] private RectTransform _gridArea;
        [SerializeField] private float _cellPitch = 4f;     // oyundaki hücre aralığı (dünya birimi)
        [SerializeField, Range(0f, 0.5f)] private float _padding = 0.06f;

        [Header("UI")]
        [SerializeField] private TextMeshProUGUI _infoText;
        [SerializeField] private TextMeshProUGUI _statusText;
        [SerializeField] private TextMeshProUGUI _unsavedText;
        [SerializeField] private TMP_InputField _seedInput;
        [SerializeField] private Button _generateAllButton;
        [SerializeField] private Button _overviewButton;
        [SerializeField] private Button _prevButton;
        [SerializeField] private Button _nextButton;
        [SerializeField] private Button _solutionButton;
        [SerializeField] private Button _rerollButton;
        [SerializeField] private Button _validateButton;
        [SerializeField] private Button _saveButton;

        [Header("Genel bakış")]
        [SerializeField] private int _overviewColumns = 5;
        [SerializeField] private int _thumbCellPixels = 24;
        [SerializeField] private Color _thumbBackground = new Color(0.96f, 0.95f, 0.92f, 1f);
        [SerializeField] private Color _islandColor = new Color(0.22f, 0.27f, 0.36f, 1f);
        [SerializeField] private Color _bridgeColor = new Color(0.45f, 0.62f, 0.85f, 1f);
        [SerializeField] private Color _failFrameColor = new Color(0.9f, 0.1f, 0.1f, 1f);
        [SerializeField] private float _frameThickness = 6f;

        private readonly List<PuzzleDef> _puzzles = new List<PuzzleDef>();
        private string _pattern;
        private int _seed;
        private int _rerollSeed;
        private int _index;
        private bool _showSolution;
        private readonly HashSet<int> _bad = new HashSet<int>();
        private readonly List<Cell> _cells = new List<Cell>();
        private RectTransform _overviewRoot;
        private readonly List<Texture2D> _thumbs = new List<Texture2D>();
        private bool OverviewOpen => _overviewRoot != null;

        public IReadOnlyList<PuzzleDef> Puzzles => _puzzles;
        public bool HasUnsavedChanges { get; private set; }

        private void Start()
        {
#if UNITY_EDITOR
            if (_config == null) _config = AssetDatabase.LoadAssetAtPath<LevelGeneratorConfig>(LevelGeneratorConfig.ConfigPath);
            if (_puzzleSet == null) _puzzleSet = AssetDatabase.LoadAssetAtPath<PuzzleSet>(LevelGeneratorConfig.PuzzleSetPath);
#endif
            _seed = _config != null ? _config.baseSeed : 0;
            _seedInput.text = _seed.ToString();
            _generateAllButton.onClick.AddListener(GenerateAll);
            _overviewButton.onClick.AddListener(ToggleOverview);
            _prevButton.onClick.AddListener(() => Show(_index - 1));
            _nextButton.onClick.AddListener(() => Show(_index + 1));
            _solutionButton.onClick.AddListener(ToggleSolution);
            _rerollButton.onClick.AddListener(Reroll);
            _validateButton.onClick.AddListener(() => ValidateAll());
            _saveButton.onClick.AddListener(() => Save(true));

            if (_puzzleSet != null && _puzzleSet.Count > 0)
            {
                LoadFrom(_puzzleSet);
                SetStatus($"Kayıtlı {_puzzles.Count} bulmaca yüklendi ({AssetName()}).");
                BuildOverview();
            }
            else
            {
                SetStatus("Kayıtlı bulmaca yok. Generate All ile başla.");
                UpdateInfo();
            }
            RefreshUnsaved();
        }

        // ---------------------------------------------------------------- butonlar

        public void GenerateAll()
        {
            if (!int.TryParse(_seedInput.text.Trim(), out int seed)) { SetStatus("Seed bir tam sayı olmalı."); return; }
            string pattern = _config != null ? _config.difficultyPattern : null;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var res = PuzzleSetBuilder.Build(seed, pattern);
            sw.Stop();
            Debug.Log("[LevelGenerator] Generate All\n" + string.Join("\n", res.Log));
            if (res.Ordered == null)
            {
                SetStatus($"DUR: kotalar dolmadı (seed {seed}); bellekteki set değişmedi.\n" + res.Log.Last());
                return;
            }
            _puzzles.Clear();
            for (int i = 0; i < res.Ordered.Count; i++) _puzzles.Add(PuzzleSetBuilder.ToDef(res.Ordered[i], i));
            _pattern = pattern;
            _seed = seed;
            _rerollSeed = 0;
            _bad.Clear();
            SetStatus($"{_puzzles.Count} bulmaca bellekte üretildi (seed {seed}, {sw.ElapsedMilliseconds} ms). " +
                      $"Adaylar: kolay {res.Pools[PuzzleDifficulty.Easy].Count}, orta {res.Pools[PuzzleDifficulty.Medium].Count}, zor {res.Pools[PuzzleDifficulty.Hard].Count}.");
            RefreshUnsaved();
            Redraw();
        }

        public void Reroll()
        {
            if (!HasPuzzles()) return;
            var old = _puzzles[_index];
            var p = PuzzleSetBuilder.Reroll(_puzzles, _index, _seed, ref _rerollSeed);
            if (p == null) { SetStatus($"#{_index + 1}: aynı boyut ve zorlukta yeni bulmaca bulunamadı."); return; }
            _puzzles[_index] = PuzzleSetBuilder.ToDef(p, _index);
            _bad.Remove(_index);
            SetStatus($"#{_index + 1} değiştirildi: {old.size}x{old.size} {DifficultyName(old.difficulty)}, T{old.technique} -> T{_puzzles[_index].technique}.");
            RefreshUnsaved();
            Show(_index);
        }

        /// Hata yoksa true. Hatalı bulmacalar genel bakışta kırmızı çerçeveli.
        public bool ValidateAll()
        {
            if (!HasPuzzles()) return false;
            _bad.Clear();
            var errors = PuzzleSetBuilder.Validate(_puzzles, _pattern, _bad);
            if (errors.Count == 0)
            {
                SetStatus($"Validate All: {_puzzles.Count}/{_puzzles.Count} geçti (tek çözüm, bağlılık, kalite kuralları, sıra, kotalar).");
                Debug.Log("[LevelGenerator] Validate All gecti.");
            }
            else
            {
                SetStatus($"Validate All: {errors.Count} hata\n" + string.Join("\n", errors.Take(3)) + (errors.Count > 3 ? "\n..." : ""));
                Debug.LogWarning("[LevelGenerator] Validate All hatalari:\n" + string.Join("\n", errors));
            }
            if (OverviewOpen) BuildOverview();
            return errors.Count == 0;
        }

        /// ask: onay penceresi. Doğrulama hatası varsa kaydetmez. Asset aynı nesne olarak yazılır (GUID korunur).
        public bool Save(bool ask)
        {
#if UNITY_EDITOR
            if (!HasPuzzles()) return false;
            if (!ValidateAll()) { SetStatus("Save yapılmadı: önce doğrulama hatalarını gider.\n" + _statusText.text); return false; }
            bool create = _puzzleSet == null;
            string path = create ? LevelGeneratorConfig.PuzzleSetPath : AssetDatabase.GetAssetPath(_puzzleSet);
            if (ask && !EditorUtility.DisplayDialog("Bulmacaları kaydet",
                    $"{_puzzles.Count} bulmaca ve zorluk sırası {path} üzerine yazılacak. Devam edilsin mi?", "Kaydet", "İptal"))
            {
                SetStatus("Save iptal edildi.");
                return false;
            }
            if (create)
            {
                _puzzleSet = ScriptableObject.CreateInstance<PuzzleSet>();
                AssetDatabase.CreateAsset(_puzzleSet, path);
            }
            _puzzleSet.difficultyPattern = _pattern;
            _puzzleSet.puzzles = _puzzles.Select(PuzzleSetBuilder.Copy).ToList();
            EditorUtility.SetDirty(_puzzleSet);
            AssetDatabase.SaveAssetIfDirty(_puzzleSet);
            SetStatus($"{_puzzles.Count} bulmaca ve zorluk sırası kaydedildi: {path}");
            Debug.Log($"[LevelGenerator] Kaydedildi: {path}");
            RefreshUnsaved();
            return true;
#else
            return false;
#endif
        }

        public void ToggleSolution()
        {
            _showSolution = !_showSolution;
            SetButtonLabel(_solutionButton, _showSolution ? "Çözümü Gizle" : "Çözümü Göster");
            if (!OverviewOpen && HasPuzzles()) Show(_index);
        }

        public void ToggleOverview()
        {
            if (!HasPuzzles()) return;
            if (OverviewOpen) Show(_index); else BuildOverview();
        }

        // ---------------------------------------------------------------- büyük önizleme

        public void Show(int index)
        {
            if (!HasPuzzles()) return;
            DestroyOverview();
            _index = (index % _puzzles.Count + _puzzles.Count) % _puzzles.Count;
            ClearCells();
            var p = _puzzles[_index];
            int n = p.size;
            var byCell = new Cell[n * n];
            for (int r = 0; r < n; r++)
            for (int c = 0; c < n; c++)
            {
                int clue = p.clues[r * n + c];
                if (clue == 0) continue;
                var cell = Instantiate(_cellPrefab, _previewRoot);
                cell.transform.localPosition = new Vector3(c * _cellPitch, r * _cellPitch, 0f);
                cell.Init(r, c);
                cell.SetRemaining(clue);
                byCell[r * n + c] = cell;
                _cells.Add(cell);
            }
            if (_showSolution)
                foreach (var b in p.solution)
                {
                    bool horizontal = b.r1 == b.r2;
                    int r = Mathf.Min(b.r1, b.r2), c = Mathf.Min(b.c1, b.c2);
                    float length = (Mathf.Abs(b.r1 - b.r2) + Mathf.Abs(b.c1 - b.c2)) * _cellPitch;
                    byCell[r * n + c].SetBridge(horizontal, b.count, length);
                }
            _boardBg.gameObject.SetActive(true);
            _boardBg.size = Vector2.one * (n * _cellPitch);
            _boardBg.transform.localPosition = new Vector3((n - 1) * 0.5f * _cellPitch, (n - 1) * 0.5f * _cellPitch, 0.1f);
            FitPreview(n);
            UpdateInfo();
        }

        /// Tahtayı _gridArea'ya sığdırır ve ortalar.
        private void FitPreview(int n)
        {
            Canvas.ForceUpdateCanvases();
            var corners = new Vector3[4];
            _gridArea.GetWorldCorners(corners);   // 0 = sol alt, 2 = sağ üst
            Vector3 center = (corners[0] + corners[2]) * 0.5f;
            float w = corners[2].x - corners[0].x, h = corners[2].y - corners[0].y;
            float boardUnits = n * _cellPitch;
            float scale = Mathf.Min(w, h) * (1f - _padding) / boardUnits;
            _previewRoot.localScale = Vector3.one * scale;
            float half = (n - 1) * 0.5f * _cellPitch * scale;
            _previewRoot.position = new Vector3(center.x - half, center.y - half, _previewRoot.position.z);
        }

        private void ClearCells()
        {
            foreach (var cell in _cells)
            {
                if (cell == null) continue;
                cell.gameObject.SetActive(false);
                Destroy(cell.gameObject);
            }
            _cells.Clear();
        }

        // ---------------------------------------------------------------- genel bakış

        private void BuildOverview()
        {
            DestroyOverview();
            ClearCells();
            _boardBg.gameObject.SetActive(false);
            Canvas.ForceUpdateCanvases();
            int cols = Mathf.Max(1, _overviewColumns);
            int rows = Mathf.CeilToInt(_puzzles.Count / (float)cols);
            float tileW = _gridArea.rect.width / cols, tileH = _gridArea.rect.height / rows;

            _overviewRoot = NewUi("Overview", _gridArea);
            Stretch(_overviewRoot, 0f);
            for (int i = 0; i < _puzzles.Count; i++)
            {
                var p = _puzzles[i];
                var tile = NewUi($"#{i + 1:00}", _overviewRoot);
                int r = i / cols, c = i % cols;
                tile.anchorMin = new Vector2((float)c / cols, 1f - (float)(r + 1) / rows);
                tile.anchorMax = new Vector2((float)(c + 1) / cols, 1f - (float)r / rows);
                tile.offsetMin = tile.offsetMax = Vector2.zero;
                var frame = tile.gameObject.AddComponent<Image>();
                frame.color = _bad.Contains(i) ? _failFrameColor : new Color(0f, 0f, 0f, 0f);
                int index = i;
                tile.gameObject.AddComponent<Button>().onClick.AddListener(() => Show(index));

                var bg = NewUi("Bg", tile);
                Stretch(bg, _frameThickness);
                var bgImage = bg.gameObject.AddComponent<Image>();
                bgImage.color = _thumbBackground;
                bgImage.raycastTarget = false;

                float label = tileH * 0.32f;
                float side = Mathf.Min(tileW - 2f * _frameThickness, tileH - 2f * _frameThickness - label) * 0.85f;
                var thumb = NewUi("Thumb", bg);
                thumb.anchorMin = thumb.anchorMax = new Vector2(0.5f, 1f);
                thumb.pivot = new Vector2(0.5f, 1f);
                thumb.sizeDelta = new Vector2(side, side);
                thumb.anchoredPosition = new Vector2(0f, -tileH * 0.03f);
                var raw = thumb.gameObject.AddComponent<RawImage>();
                raw.texture = BuildThumbnail(p);
                raw.raycastTarget = false;

                var text = NewUi("Label", bg).gameObject.AddComponent<TextMeshProUGUI>();
                var tr = (RectTransform)text.transform;
                tr.anchorMin = Vector2.zero; tr.anchorMax = new Vector2(1f, 0f);
                tr.pivot = new Vector2(0.5f, 0f);
                tr.sizeDelta = new Vector2(0f, label);
                tr.anchoredPosition = Vector2.zero;
                text.font = _infoText.font;
                text.fontSize = label * 0.34f;
                text.alignment = TextAlignmentOptions.Center;
                text.color = _islandColor;
                text.raycastTarget = false;
                text.text = $"<b>#{i + 1}</b>  {p.size}x{p.size}\n{DifficultyName(p.difficulty)}  T{p.technique}";
            }
            SetButtonLabel(_overviewButton, "Önizleme");
            UpdateInfo();
        }

        /// Adalar koyu kare, çözüm köprüleri mavi çizgi (çift köprü iki çizgi).
        private Texture2D BuildThumbnail(PuzzleDef p)
        {
            int px = Mathf.Max(8, _thumbCellPixels), n = p.size, size = n * px;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var pixels = Enumerable.Repeat((Color32)_thumbBackground, size * size).ToArray();
            int line = Mathf.Max(1, px / 10);
            foreach (var b in p.solution)
            {
                bool horizontal = b.r1 == b.r2;
                int[] offsets = b.count == 1 ? new[] { 0 } : new[] { -px / 7, px / 7 };
                foreach (int o in offsets)
                {
                    int x0 = Mathf.Min(b.c1, b.c2) * px + px / 2, x1 = Mathf.Max(b.c1, b.c2) * px + px / 2;
                    int y0 = Mathf.Min(b.r1, b.r2) * px + px / 2, y1 = Mathf.Max(b.r1, b.r2) * px + px / 2;
                    if (horizontal) Fill(pixels, size, x0, y0 + o - line, x1, y0 + o + line, _bridgeColor);
                    else Fill(pixels, size, x0 + o - line, y0, x0 + o + line, y1, _bridgeColor);
                }
            }
            int inset = px / 5;
            for (int r = 0; r < n; r++)
            for (int c = 0; c < n; c++)
                if (p.clues[r * n + c] > 0)
                    Fill(pixels, size, c * px + inset, r * px + inset, (c + 1) * px - inset - 1, (r + 1) * px - inset - 1, _islandColor);
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            _thumbs.Add(tex);
            return tex;
        }

        private static void Fill(Color32[] pixels, int size, int x0, int y0, int x1, int y1, Color color)
        {
            for (int y = Mathf.Max(0, y0); y <= Mathf.Min(size - 1, y1); y++)
            for (int x = Mathf.Max(0, x0); x <= Mathf.Min(size - 1, x1); x++)
                pixels[y * size + x] = color;
        }

        private void DestroyOverview()
        {
            if (_overviewRoot != null)
            {
                _overviewRoot.gameObject.SetActive(false);
                Destroy(_overviewRoot.gameObject);
                _overviewRoot = null;
            }
            foreach (var t in _thumbs) if (t != null) Destroy(t);
            _thumbs.Clear();
            SetButtonLabel(_overviewButton, "Genel Bakış");
        }

        // ---------------------------------------------------------------- yardımcılar

        private void Redraw()
        {
            if (OverviewOpen || _cells.Count == 0) BuildOverview(); else Show(_index);
        }

        private void LoadFrom(PuzzleSet set)
        {
            _puzzles.Clear();
            _puzzles.AddRange(set.puzzles.Select(PuzzleSetBuilder.Copy));
            _pattern = set.difficultyPattern;
            _bad.Clear();
            _index = 0;
        }

        /// Bellekteki set kayıtlı asset'ten farklıysa ekranda uyarı.
        private void RefreshUnsaved()
        {
            HasUnsavedChanges = _puzzles.Count > 0 && !SameAsSaved();
            _unsavedText.gameObject.SetActive(HasUnsavedChanges);
            _unsavedText.text = "KAYDEDİLMEMİŞ DEĞİŞİKLİK VAR";
        }

        private bool SameAsSaved()
        {
            if (_puzzleSet == null || _puzzleSet.Count != _puzzles.Count || _puzzleSet.difficultyPattern != _pattern) return false;
            for (int i = 0; i < _puzzles.Count; i++)
            {
                var a = _puzzles[i];
                var b = _puzzleSet.puzzles[i];
                if (a.size != b.size || a.difficulty != b.difficulty || a.technique != b.technique || !a.clues.SequenceEqual(b.clues)) return false;
            }
            return true;
        }

        private void UpdateInfo()
        {
            if (_puzzles.Count == 0) { _infoText.text = $"Bulmaca yok\nSeed {_seed}"; return; }
            if (OverviewOpen)
            {
                _infoText.text = $"Genel bakış  ·  {_puzzles.Count} bulmaca  ·  sıra {_pattern}\n" +
                                 $"<size=70%>Küçük resme tıkla: büyük önizleme. Kırmızı çerçeve: doğrulama hatası ({_bad.Count}).</size>";
                return;
            }
            var p = _puzzles[_index];
            _infoText.text = $"#{_index + 1} / {_puzzles.Count}  ·  {p.size}x{p.size}  ·  {DifficultyName(p.difficulty)}  ·  T{p.technique}\n" +
                             $"<size=70%>ada {PuzzleSetBuilder.Islands(p)}  ·  çift köprü %{Mathf.RoundToInt(PuzzleSetBuilder.DoubleRatio(p) * 100f)}  ·  " +
                             $"çözüm {(_showSolution ? "açık" : "kapalı")}{(_bad.Contains(_index) ? "  ·  <color=#E01A1A>HATALI</color>" : "")}</size>";
        }

        private static string DifficultyName(PuzzleDifficulty d) =>
            d == PuzzleDifficulty.Easy ? "Kolay" : d == PuzzleDifficulty.Medium ? "Orta" : "Zor";

        private string AssetName() => _puzzleSet != null ? _puzzleSet.name : "-";

        private void SetStatus(string msg) => _statusText.text = msg;

        private bool HasPuzzles()
        {
            if (_puzzles.Count > 0) return true;
            SetStatus("Önce Generate All.");
            return false;
        }

        private static void SetButtonLabel(Button b, string label)
        {
            var t = b != null ? b.GetComponentInChildren<TMP_Text>() : null;
            if (t != null) t.text = label;
        }

        private static RectTransform NewUi(string name, Transform parent)
        {
            var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rt.SetParent(parent, false);
            return rt;
        }

        private static void Stretch(RectTransform rt, float inset)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
        }

        private void OnDestroy()
        {
            DestroyOverview();
            ClearCells();
        }
    }
}
