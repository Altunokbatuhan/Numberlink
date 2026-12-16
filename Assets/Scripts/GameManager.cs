using System.Collections;
using System.Collections.Generic;
using NumberLink;
using NumberLink.Core;
using UnityEngine;
using UnityEngine.EventSystems;

/// Oyun akışı: bulmaca yükleme, girdi, kurallar (HashiBoard), puan (ScoreKeeper), sıra, kayıt, olaylar.
/// Hücre (r, c) dünya konumu: (c * aralık, r * aralık); satır 0 en altta.
public class GameManager : MonoBehaviour
{
    [SerializeField] private GameConfig _config;
    [SerializeField] private PuzzleSet _puzzles;
    public PuzzleSet Puzzles => _puzzles;
    [SerializeField] private Cell _cellPrefab;
    [SerializeField] private SpriteRenderer _bgSprite;
    [SerializeField] private SpriteRenderer _highlightSprite;
    [SerializeField] private Vector2 _highlightSize;   // x = vurgu çubuğunun kalınlığı
    [SerializeField] private float _cellGap;
    [SerializeField] private float _cellSize;
    [SerializeField] private float _levelGap;

    private static readonly Vector2Int[] Dirs = { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down }; // (sütun, satır)

    private HashiBoard _board;
    private PuzzleDef _puzzle;
    private Cell[] _cells;
    private ScoreKeeper _score;
    private PuzzleSequence _sequence;
    private string _setHash;
    private Camera _camera;
    private Rect _fittedSafeArea;
    private Vector2Int _fittedScreen;

    private bool _pressing;
    private Vector2 _pressScreen;
    private int _pressCell = -1;   // basılan ada hücresi (r * n + c) ya da -1

    public PuzzleDef CurrentPuzzle => _puzzle;
    public HashiBoard Board => _board;
    public bool IsTransitioning { get; private set; }
    private float Pitch => _cellSize + _cellGap;
    private int N => _puzzle.size;

    private void OnEnable() => GameEvents.SkipRequested += OnSkipRequested;
    private void OnDisable() => GameEvents.SkipRequested -= OnSkipRequested;

    private void Start()
    {
        _camera = Camera.main;
        _highlightSprite.gameObject.SetActive(false);
        _setHash = _puzzles.Fingerprint();
        Begin(SaveSystem.Load(_puzzles.Count, _puzzles.PatternLength, _setHash));
    }

    /// Kaydı siler ve ilk oynanıştan başlar (geliştirme menüsü kullanır).
    public void ResetProgress()
    {
        SaveSystem.Clear();
        Begin(null);
    }

    private void Begin(SaveData save)
    {
        StopAllCoroutines();
        var difficulties = new PuzzleDifficulty[_puzzles.Count];
        for (int i = 0; i < difficulties.Length; i++) difficulties[i] = _puzzles.puzzles[i].difficulty;
        _sequence = new PuzzleSequence(_puzzles.difficultyPattern, difficulties, new System.Random());

        int id;
        List<SavedBridge> bridges = null;
        if (save != null && save.puzzleId >= 0)
        {
            _score = new ScoreKeeper(_config.ToScoreRules(), save.ToScoreState());
            _sequence.Restore(save.patternIndex, save.lastPlayedId, save.easyQueue, save.mediumQueue, save.hardQueue);
            id = save.puzzleId;
            bridges = save.bridges;
        }
        else
        {
            _score = new ScoreKeeper(_config.ToScoreRules());
            _sequence.StartFresh();
            id = _sequence.Next();
        }

        var s = _score.State;
        GameEvents.RaiseScoreChanged(s.seriesScore, 0);
        GameEvents.RaiseComboChanged(s.streak, _score.MultiplierPercent / 100f, _score.Rules.ComboEnabled);
        GameEvents.RaiseRecordChanged(s.record);
        LoadPuzzle(id, bridges);
    }

    private void LoadPuzzle(int id, List<SavedBridge> bridges)
    {
        if (_cells != null)
            foreach (var cell in _cells) if (cell != null) Destroy(cell.gameObject);

        _puzzle = _puzzles.puzzles[id];
        _board = new HashiBoard(N, _puzzle.clues);
        if (bridges != null && !SaveSystem.ApplyBridges(_board, bridges))
            _board = new HashiBoard(N, _puzzle.clues);   // kayıtlı köprüler uymuyorsa boş tahta

        _cells = new Cell[N * N];
        for (int r = 0; r < N; r++)
        for (int c = 0; c < N; c++)
        {
            if (!_board.IsIsland(r, c)) continue;
            var cell = Instantiate(_cellPrefab, CellWorld(r, c), Quaternion.identity);
            cell.Init(r, c);
            cell.SetRemaining(_board.RemainingAt(r, c));
            _cells[r * N + c] = cell;
        }
        for (int r = 0; r < N; r++)
        for (int c = 0; c < N; c++)
        {
            if (_cells[r * N + c] == null) continue;
            RefreshBridge(r, c, 0);
            RefreshBridge(r, c, 1);
        }

        float size = Pitch * N - _cellGap + _levelGap;
        _bgSprite.size = new Vector2(size, size);
        _bgSprite.transform.position = BoardCenter;
        FitCamera();

        IsTransitioning = false;
        _pressing = false;
        _highlightSprite.gameObject.SetActive(false);
        Save(_puzzle.id, true);
        GameEvents.RaisePuzzleStarted(_puzzle.id, _puzzle.difficulty);
    }

    public float CellPitch => Pitch;
    public Vector3 CellWorld(int r, int c) => new Vector3(c * Pitch, r * Pitch, 0f);
    private Vector3 BoardCenter => new Vector3((N - 1) * Pitch / 2f, (N - 1) * Pitch / 2f, 0f);

    /// Tahtayı güvenli alanın HUD bantları arasındaki kısmına hem genişlik hem yükseklikle sığdırır.
    private void FitCamera()
    {
        _fittedScreen = new Vector2Int(Screen.width, Screen.height);
        _fittedSafeArea = Screen.safeArea;
        Rect sa = _fittedSafeArea;
        float sw = Mathf.Max(1, Screen.width), sh = Mathf.Max(1, Screen.height);
        float bottom = (sa.yMin + sa.height * _config.boardBandBottom) / sh;
        float top = (sa.yMin + sa.height * _config.boardBandTop) / sh;
        float left = (sa.xMin + sa.width * _config.boardSideMargin) / sw;
        float right = (sa.xMax - sa.width * _config.boardSideMargin) / sw;

        float board = Pitch * N - _cellGap + _levelGap;
        float aspect = _camera.aspect;
        float ortho = Mathf.Max(board / (2f * (top - bottom)), board / (2f * aspect * (right - left)));
        _camera.orthographicSize = ortho;
        Vector3 center = BoardCenter;
        _camera.transform.position = new Vector3(
            center.x - ((left + right) / 2f - 0.5f) * 2f * ortho * aspect,
            center.y - ((bottom + top) / 2f - 0.5f) * 2f * ortho,
            _camera.transform.position.z);
    }

    // ---------- Girdi ----------

    private void Update()
    {
        if (_puzzle == null) return;
        if (Screen.width != _fittedScreen.x || Screen.height != _fittedScreen.y || Screen.safeArea != _fittedSafeArea) FitCamera();

        if (Input.GetMouseButtonDown(0))
        {
            if (!PointerOverUI()) Press(Input.mousePosition);
        }
        else if (_pressing && Input.GetMouseButton(0))
        {
            Drag(Input.mousePosition);
        }
        else if (_pressing && Input.GetMouseButtonUp(0))
        {
            Release(Input.mousePosition);
        }
    }

    private static bool PointerOverUI()
    {
        var es = EventSystem.current;
        if (es == null) return false;
        return Input.touchCount > 0 ? es.IsPointerOverGameObject(Input.GetTouch(0).fingerId) : es.IsPointerOverGameObject();
    }

    private Vector2 ScreenToWorld(Vector2 screen) => _camera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -_camera.transform.position.z));

    public void Press(Vector2 screen)
    {
        if (IsTransitioning) return;
        _pressing = true;
        _pressScreen = screen;
        // Sürüklemeyi başlatmak için hücrenin biraz dışı da sayılır (parmak payı).
        _pressCell = CellAt(ScreenToWorld(screen), _cellSize / 2f + _cellGap * 0.25f);
        if (_pressCell >= 0)
        {
            _highlightSprite.size = new Vector2(_highlightSize.x, 0f);
            _highlightSprite.transform.position = CellWorld(_pressCell / N, _pressCell % N);
            _highlightSprite.gameObject.SetActive(true);
        }
    }

    public void Drag(Vector2 screen)
    {
        if (_pressCell < 0 || IsTransitioning) return;
        Vector2 delta = ScreenToWorld(screen) - ScreenToWorld(_pressScreen);
        int dir = DominantDir(delta);
        float length = Mathf.Abs(dir % 2 == 0 ? delta.x : delta.y);
        var target = Neighbor(_pressCell / N, _pressCell % N, dir);
        if (target.x >= 0) length = Mathf.Min(length, (Mathf.Abs(target.x - _pressCell / N) + Mathf.Abs(target.y - _pressCell % N)) * Pitch);
        _highlightSprite.size = new Vector2(_highlightSize.x, length);
        _highlightSprite.transform.eulerAngles = new Vector3(0f, 0f, -90f + 90f * dir);
    }

    public void Release(Vector2 screen)
    {
        _pressing = false;
        _highlightSprite.gameObject.SetActive(false);
        if (IsTransitioning) return;

        Vector2 world = ScreenToWorld(screen);
        if ((screen - _pressScreen).magnitude <= _config.tapMaxDistancePixels)
        {
            // Dokunma: hücrenin üstünde değilse en yakın köprüyü sil.
            if (CellAt(world, _cellSize / 2f) >= 0) return;
            if (BridgeAt(world, out var a, out var b)) RemoveBridge(a.x, a.y, b.x, b.y);
            return;
        }

        if (_pressCell < 0) return;
        Vector2 delta = world - ScreenToWorld(_pressScreen);
        int dir = DominantDir(delta);
        if (Mathf.Abs(dir % 2 == 0 ? delta.x : delta.y) < _config.dragMinCells * Pitch) return;
        int r = _pressCell / N, c = _pressCell % N;
        var to = Neighbor(r, c, dir);
        if (to.x >= 0) AddBridge(r, c, to.x, to.y);
    }

    private static int DominantDir(Vector2 d) =>
        Mathf.Abs(d.x) >= Mathf.Abs(d.y) ? (d.x >= 0 ? 0 : 2) : (d.y >= 0 ? 1 : 3);

    /// halfSize içinde kalan ada hücresi (r * n + c) ya da -1.
    private int CellAt(Vector2 world, float halfSize)
    {
        int c = Mathf.RoundToInt(world.x / Pitch), r = Mathf.RoundToInt(world.y / Pitch);
        if (r < 0 || c < 0 || r >= N || c >= N || !_board.IsIsland(r, c)) return -1;
        Vector3 p = CellWorld(r, c);
        return Mathf.Abs(world.x - p.x) <= halfSize && Mathf.Abs(world.y - p.y) <= halfSize ? r * N + c : -1;
    }

    /// (satır, sütun) yönünde ilk ada; yoksa (-1, -1).
    private Vector2Int Neighbor(int r, int c, int dir)
    {
        var d = Dirs[dir];
        for (int rr = r + d.y, cc = c + d.x; rr >= 0 && cc >= 0 && rr < N && cc < N; rr += d.y, cc += d.x)
            if (_board.IsIsland(rr, cc)) return new Vector2Int(rr, cc);
        return new Vector2Int(-1, -1);
    }

    /// Dokunulan noktaya en yakın köprü (tolerans: GameConfig.bridgeTapTolerance × aralık).
    public bool BridgeAt(Vector2 world, out Vector2Int from, out Vector2Int to)
    {
        from = to = new Vector2Int(-1, -1);
        float best = _config.bridgeTapTolerance * Pitch;
        bool found = false;
        for (int r = 0; r < N; r++)
        for (int c = 0; c < N; c++)
        {
            if (!_board.IsIsland(r, c)) continue;
            for (int dir = 0; dir < 2; dir++)
            {
                var n = Neighbor(r, c, dir);
                if (n.x < 0 || _board.BridgeCount(r, c, n.x, n.y) <= 0) continue;
                Vector3 a = CellWorld(r, c), b = CellWorld(n.x, n.y);
                bool horizontal = dir == 0;
                float along = horizontal ? world.x : world.y;
                float lo = horizontal ? a.x : a.y, hi = horizontal ? b.x : b.y;
                float dist = Mathf.Abs(horizontal ? world.y - a.y : world.x - a.x);
                if (along <= lo || along >= hi || dist > best) continue;
                best = dist; found = true;
                from = new Vector2Int(r, c); to = n;
            }
        }
        return found;
    }

    // ---------- Kurallar ve olaylar ----------

    public void AddBridge(int r1, int c1, int r2, int c2)
    {
        if (IsTransitioning) return;
        var res = _board.TryAdd(r1, c1, r2, c2);
        switch (res.Outcome)
        {
            case AddOutcome.Added:
                RefreshPair(r1, c1, r2, c2);
                GameEvents.RaiseBridgeAdded(r1, c1, r2, c2, res.Count);
                if (res.FromCompleted) GameEvents.RaiseCellCompleted(r1, c1);
                if (res.ToCompleted) GameEvents.RaiseCellCompleted(r2, c2);
                if (_board.IsSolved) OnSolved();
                else Save(_puzzle.id, true);
                break;
            case AddOutcome.ZeroCell:
                if (res.FromIsZero) GameEvents.RaiseBridgeRejected(r1, c1, BridgeRejectReason.ZeroCell);
                if (res.ToIsZero) GameEvents.RaiseBridgeRejected(r2, c2, BridgeRejectReason.ZeroCell);
                break;
            case AddOutcome.Crossing:
                GameEvents.RaiseBridgeRejected(r1, c1, BridgeRejectReason.Crossing);
                GameEvents.RaiseBridgeRejected(r2, c2, BridgeRejectReason.Crossing);
                break;
            // AlreadyMax: sessiz. NotNeighbors: olmaz (Neighbor ile bulunur).
        }
    }

    public void RemoveBridge(int r1, int c1, int r2, int c2)
    {
        if (IsTransitioning) return;
        var res = _board.RemoveConnection(r1, c1, r2, c2);
        if (res.Removed == 0) return;
        RefreshPair(r1, c1, r2, c2);
        GameEvents.RaiseBridgeRemoved(r1, c1, r2, c2);
        if (res.FromReopened) GameEvents.RaiseCellReopened(r1, c1);
        if (res.ToReopened) GameEvents.RaiseCellReopened(r2, c2);
        Save(_puzzle.id, true);
    }

    private void RefreshPair(int r1, int c1, int r2, int c2)
    {
        // Köprü sol/alt uçtaki hücrede çizilir.
        bool horizontal = r1 == r2;
        if (horizontal) RefreshBridge(r1, Mathf.Min(c1, c2), 0);
        else RefreshBridge(Mathf.Min(r1, r2), c1, 1);
        _cells[r1 * N + c1].SetRemaining(_board.RemainingAt(r1, c1));
        _cells[r2 * N + c2].SetRemaining(_board.RemainingAt(r2, c2));
    }

    private void RefreshBridge(int r, int c, int dir)
    {
        var n = Neighbor(r, c, dir);
        int count = n.x < 0 ? 0 : _board.BridgeCount(r, c, n.x, n.y);
        float length = (Mathf.Abs(n.x - r) + Mathf.Abs(n.y - c)) * Pitch;
        _cells[r * N + c].SetBridge(dir == 0, count, length);
    }

    private void OnSolved()
    {
        IsTransitioning = true;
        int id = _puzzle.id;
        var difficulty = _puzzle.difficulty;
        var r = _score.Solve(difficulty);
        GameEvents.RaisePuzzleSolved(id, difficulty, r.Gained, _config.nextPuzzleDelay);
        GameEvents.RaiseComboChanged(r.Streak, r.MultiplierPercent / 100f, _score.Rules.ComboEnabled);
        GameEvents.RaiseScoreChanged(r.SeriesScore, r.Gained);
        if (r.RecordChanged) GameEvents.RaiseRecordChanged(r.Record);
        if (r.RecordBroken) GameEvents.RaiseRecordBroken(r.Record, r.OldRecord);

        _sequence.Finish(id, false);
        int next = _sequence.Next();
        Save(next, false);   // bekleme sırasında kapanırsa sıradaki bulmacadan devam
        StartCoroutine(LoadAfterDelay(next));
    }

    private IEnumerator LoadAfterDelay(int id)
    {
        yield return new WaitForSeconds(_config.nextPuzzleDelay);
        LoadPuzzle(id, null);
    }

    private void OnSkipRequested()
    {
        if (IsTransitioning || _puzzle == null) return;
        int id = _puzzle.id;
        GameEvents.RaisePuzzleSkipped(id, _puzzle.difficulty);
        var r = _score.Skip();
        if (r.LostStreak > 0) GameEvents.RaiseComboReset(r.LostStreak);
        if (r.StreakChanged) GameEvents.RaiseComboChanged(0, 1f, _score.Rules.ComboEnabled);
        if (r.ScoreChanged) GameEvents.RaiseScoreChanged(0, 0);
        _sequence.Finish(id, true);
        LoadPuzzle(_sequence.Next(), null);
    }

    // ---------- Kayıt ----------

    private void Save(int puzzleId, bool withBridges)
    {
        var data = new SaveData
        {
            setHash = _setHash,
            puzzleId = puzzleId,
            patternIndex = _sequence.PatternIndex,
            lastPlayedId = _sequence.LastPlayedId,
            easyQueue = new List<int>(_sequence.Queue(PuzzleDifficulty.Easy)),
            mediumQueue = new List<int>(_sequence.Queue(PuzzleDifficulty.Medium)),
            hardQueue = new List<int>(_sequence.Queue(PuzzleDifficulty.Hard)),
        };
        data.SetScore(_score.State);
        if (withBridges) data.bridges = CurrentBridges();
        SaveSystem.Save(data);
    }

    public List<SavedBridge> CurrentBridges()
    {
        var list = new List<SavedBridge>();
        for (int r = 0; r < N; r++)
        for (int c = 0; c < N; c++)
        {
            if (!_board.IsIsland(r, c)) continue;
            for (int dir = 0; dir < 2; dir++)
            {
                var n = Neighbor(r, c, dir);
                int count = n.x < 0 ? 0 : _board.BridgeCount(r, c, n.x, n.y);
                if (count > 0) list.Add(new SavedBridge { r1 = r, c1 = c, r2 = n.x, c2 = n.y, count = count });
            }
        }
        return list;
    }
}
