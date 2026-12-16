using NumberLink;
using UnityEngine;

/// Sürükleme önizlemesinin görüntüsü. Kural tutmaz: GameManager her değişimde hedef durumu verir,
/// bu sınıf yalnızca arkadan gelir (girdiyi asla bekletmez). Yeni bir sürükleme ya da Clear,
/// yarım kalan görüntüyü hemen siler. Docs/Tasarim.md §3.
public class DragPreview : MonoBehaviour
{
    public struct Target
    {
        public bool Active;
        public Vector3 Origin;   // tutulan kutunun merkezi
        public int Dir;          // 0 sağ, 1 yukarı, 2 sol, 3 aşağı
        public float Length;     // kural uzunluğu (merkezden, dünya birimi)
        public bool Snapped;
        public bool Invalid;     // komşusuz ya da kural dışı yön
        public int Lines;        // yapışıkken bırakılırsa oluşacak köprü sayısı (1|2)
    }

    private enum Ending { None, Commit, Retract }

    private readonly SpriteRenderer[] _lines = new SpriteRenderer[2];
    private GameConfig _cfg;
    private float _pitch, _bridgeThickness, _doubleOffset, _edge;
    private Color _bridgeColor;

    private Target _target;
    private bool _shown;
    private int _dir = -1;
    private float _len;
    private float _lenFrom, _lenT = 1f, _lenDur;   // uzunluk geçişi (yapışma, yön değişimi)
    private float _snapBlend, _doubleBlend;         // 0 arama → 1 yapışık; 0 tek → 1 çift çizgi
    private Ending _ending;
    private float _endT;

    public bool Active => _target.Active;
    public bool Visible => _shown;

    public void Init(SpriteRenderer template, GameConfig cfg, Color bridgeColor, float bridgeThickness, float doubleOffset)
    {
        _cfg = cfg;
        _bridgeColor = bridgeColor;
        _bridgeThickness = bridgeThickness;
        _doubleOffset = doubleOffset;
        for (int i = 0; i < 2; i++)
        {
            var go = new GameObject(i == 0 ? "Line A" : "Line B");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.drawMode = SpriteDrawMode.Sliced;   // sprite'tan önce: kenarlıksız sprite size ile ölçeklenir
            sr.sprite = template.sprite;
            sr.sharedMaterial = template.sharedMaterial;
            sr.sortingLayerID = template.sortingLayerID;
            sr.sortingOrder = template.sortingOrder;   // köprülerle aynı sıra (0), kutuların (1) altında; z ile köprülerin önünde
            _lines[i] = sr;
        }
        transform.position = new Vector3(0f, 0f, -0.01f);   // aynı sıradaki köprülerin önünde
        Clear();
    }

    /// Kutu aralığı ve kutunun yarı genişliği (çubuk kenardan başlar).
    public void SetGeometry(float pitch, float edge) { _pitch = pitch; _edge = edge; }

    public void SetTarget(Target t)
    {
        if (t.Active)
        {
            if (!_target.Active || _ending != Ending.None || !_shown)
            {
                // Yeni sürükleme: kalan görüntü atılır, kenardan başlar.
                _ending = Ending.None;
                _shown = true;
                _dir = t.Dir;
                _snapBlend = t.Snapped ? 1f : 0f;
                _doubleBlend = t.Snapped && t.Lines == 2 ? 1f : 0f;
                StartLength(_edge, _cfg.directionSwitchDuration);
            }
            else if (t.Dir != _dir)
            {
                _dir = t.Dir;
                _snapBlend = 0f;
                _doubleBlend = 0f;
                StartLength(_edge, _cfg.directionSwitchDuration);
            }
            else if (t.Snapped != _target.Snapped)
            {
                StartLength(_len, _cfg.snapDuration);
            }
        }
        else if (_target.Active && _shown && _ending == Ending.None)
        {
            // Bitti: işaretlenmediyse geri çekilir.
            _ending = Ending.Retract;
            _endT = 0f;
        }
        _target = t.Active ? t : new Target { Active = false, Origin = _target.Origin, Dir = _target.Dir, Length = _target.Length, Snapped = false, Invalid = _target.Invalid, Lines = _target.Lines };
        Apply();
    }

    /// Bırakma köprü kurduysa SetTarget(inactive)'ten önce çağrılır: önizleme yerinde söner,
    /// gerçek köprü kendi animasyonuyla oturur.
    public void MarkCommit()
    {
        if (!_shown) return;
        _ending = Ending.Commit;
        _endT = 0f;
        _len = _target.Length;
        _lenT = 1f;
    }

    /// Hemen gizler (bulmaca değişimi, geçiş).
    public void Clear()
    {
        _target = default;
        _shown = false;
        _ending = Ending.None;
        _dir = -1;
        _len = 0f;
        _lenT = 1f;
        _snapBlend = _doubleBlend = 0f;
        foreach (var sr in _lines) if (sr != null) sr.gameObject.SetActive(false);
    }

    private void StartLength(float from, float duration)
    {
        _lenFrom = from;
        _lenDur = duration;
        _lenT = duration > 0f ? 0f : 1f;
        _len = from;
    }

    private void Update()
    {
        if (!_shown) return;
        float dt = Time.unscaledDeltaTime;
        if (_ending != Ending.None)
        {
            float dur = _ending == Ending.Commit ? _cfg.bridgeAddDuration : _cfg.cancelDuration;
            _endT += dur > 0f ? dt / dur : 1f;
            if (_endT >= 1f) { Clear(); return; }
        }
        else
        {
            if (_lenT < 1f) _lenT = Mathf.Min(1f, _lenT + (_lenDur > 0f ? dt / _lenDur : 1f));
            float rate = _cfg.snapDuration > 0f ? dt / _cfg.snapDuration : 1f;
            _snapBlend = Mathf.MoveTowards(_snapBlend, _target.Snapped ? 1f : 0f, rate);
            _doubleBlend = Mathf.MoveTowards(_doubleBlend, _target.Snapped && _target.Lines == 2 ? 1f : 0f, rate);
        }
        Apply();
    }

    private static float EaseOutQuint(float t) { t = 1f - t; return 1f - t * t * t * t * t; }
    private static float EaseOutCubic(float t) { t = 1f - t; return 1f - t * t * t; }

    private void Apply()
    {
        if (!_shown || _lines[0] == null || _lines[1] == null) return;   // editörde Play içi yeniden derleme
        float len, alphaMul = 1f;
        if (_ending == Ending.Retract)
        {
            float k = EaseOutCubic(Mathf.Clamp01(_endT));
            len = Mathf.Lerp(_len, 0f, k);
            alphaMul = 1f - k;
        }
        else if (_ending == Ending.Commit)
        {
            len = _len;
            alphaMul = 1f - EaseOutCubic(Mathf.Clamp01(_endT));
        }
        else
        {
            len = _lenT >= 1f ? _target.Length : Mathf.Lerp(_lenFrom, _target.Length, EaseOutQuint(_lenT));
            _len = len;
        }

        float s = EaseOutCubic(_snapBlend), d = EaseOutCubic(_doubleBlend);
        float thickness = Mathf.Lerp(_cfg.previewSearchThicknessCells * _pitch, _bridgeThickness, s);
        Color baseColor = _target.Invalid && s < 1f ? _cfg.previewInvalidColor : _bridgeColor;
        float alpha = _target.Invalid ? _cfg.previewInvalidAlpha : Mathf.Lerp(_cfg.previewSearchAlpha, _cfg.previewSnapAlpha, s);
        float offset = _doubleOffset * d;

        Vector3 origin = _target.Origin;
        float angle = -90f + 90f * _dir;
        Vector3 perp = Quaternion.Euler(0f, 0f, angle) * Vector3.right;   // çubuğa dik
        for (int i = 0; i < 2; i++)
        {
            var sr = _lines[i];
            bool on = i == 0 || d > 0f;
            sr.gameObject.SetActive(on && len > 0f);
            if (!on) continue;
            float side = i == 0 ? -offset : offset;
            sr.transform.position = new Vector3(origin.x, origin.y, transform.position.z) + perp * side;
            sr.transform.rotation = Quaternion.Euler(0f, 0f, angle);
            sr.size = new Vector2(thickness, len);
            var c = baseColor;
            c.a = alpha * alphaMul * (i == 0 ? 1f : d);
            sr.color = c;
        }
    }
}
