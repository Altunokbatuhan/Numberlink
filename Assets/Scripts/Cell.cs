using NumberLink;
using TMPro;
using UnityEngine;

/// Bir ada hücresinin görünümü. Kural bilgisi tutmaz; GameManager HashiBoard'dan okuyup çizer.
/// Hücre sprite'ı ve sayı `Visual` çocuğundadır (CellFeedback onu oynatır); köprüler kökte.
/// Köprü, bağlantının sol/alt ucundaki hücrenin Right/Top sprite'ıyla çizilir.
public class Cell : MonoBehaviour, IGridCell
{
    [SerializeField] private TMP_Text _numberText;
    [SerializeField] private SpriteRenderer _cellSprite;

    [SerializeField] private GameObject _right1;
    [SerializeField] private GameObject _right2;
    [SerializeField] private GameObject _top1;
    [SerializeField] private GameObject _top2;

    [SerializeField] private Color _defaultColor;
    [SerializeField] private Color _solvedColor;

    public int Row { get; private set; }
    public int Column { get; private set; }

    /// Köprü görüntü animasyonu (yön başına bir tane; 0 yatay, 1 dikey). Kural durumunu taşımaz.
    private struct BridgeAnim
    {
        public GameObject Obj;
        public SpriteRenderer[] Sprites;
        public float T, Duration, FromScale, ToScale, FromAlpha, ToAlpha;
        public bool HideAtEnd, Active;
    }

    private readonly BridgeAnim[] _anims = new BridgeAnim[2];
    private readonly int[] _counts = new int[2];
    private readonly bool[] _hideSingle = new bool[2];   // çift önizleme sırasında tek köprü gizli (yalnızca görüntü)
    private float _baseThickness = -1f;
    private float _baseAlpha = 1f;

    /// Prefab'tan köprü görünümü (sürükleme önizlemesi için).
    public SpriteRenderer BridgeSample => _right1.GetComponentInChildren<SpriteRenderer>(true);
    public float DoubleBridgeOffset => Mathf.Abs(_right2.GetComponentInChildren<SpriteRenderer>(true).transform.localPosition.x);

    public void Init(int row, int col)
    {
        Row = row;
        Column = col;
        var sample = BridgeSample;
        _baseThickness = sample.size.x;
        _baseAlpha = sample.color.a;
        SetBridge(true, 0, 0f);
        SetBridge(false, 0, 0f);
    }

    /// Kalan köprü sayısını gösterir; 0 olunca tamamlanmış rengi.
    public void SetRemaining(int remaining)
    {
        bool done = remaining == 0;
        _numberText.text = remaining.ToString();
        _numberText.gameObject.SetActive(!done);
        _cellSprite.color = done ? _solvedColor : _defaultColor;
    }

    /// horizontal: sağdaki komşuya, değilse üstteki komşuya giden köprü. length: dünya birimi.
    public void SetBridge(bool horizontal, int count, float length)
    {
        int i = horizontal ? 0 : 1;
        StopAnim(i);
        _counts[i] = count;
        GameObject one = horizontal ? _right1 : _top1;
        GameObject two = horizontal ? _right2 : _top2;
        one.SetActive(count == 1 && !_hideSingle[i]);
        two.SetActive(count == 2);
        if (count == 0) return;
        foreach (var sprite in (count == 1 ? one : two).GetComponentsInChildren<SpriteRenderer>(true))
            sprite.size = new Vector2(sprite.size.x, length);
    }

    /// Önizleme ikinci köprüyü çift çizgi gösterirken mevcut tek çizgiyi gizler; kural durumunu değiştirmez.
    public void SetSingleHidden(bool horizontal, bool hidden)
    {
        int i = horizontal ? 0 : 1;
        if (_hideSingle[i] == hidden) return;
        _hideSingle[i] = hidden;
        if (_anims[i].Active && _anims[i].HideAtEnd) return;   // silme hayaleti kendi sonunu yönetir
        (horizontal ? _right1 : _top1).SetActive(_counts[i] == 1 && !hidden);
    }

    /// Yeni kurulan köprü: kalınlık overshoot'tan 1'e oturur. SetBridge'den sonra çağrılır.
    public void AnimateBridgeAdded(bool horizontal, int count, float duration, float overshoot)
    {
        if (duration <= 0f || count <= 0) return;
        GameObject obj = count == 1 ? (horizontal ? _right1 : _top1) : (horizontal ? _right2 : _top2);
        StartAnim(horizontal ? 0 : 1, obj, duration, overshoot, 1f, 1f, 1f, false);
    }

    /// Silinen köprü: tahta çoktan güncellendi; eski görüntü incelip söner, sonra gizlenir.
    public void AnimateBridgeRemoved(bool horizontal, int removedCount, float length, float duration)
    {
        if (duration <= 0f || removedCount <= 0) return;
        GameObject obj = removedCount == 1 ? (horizontal ? _right1 : _top1) : (horizontal ? _right2 : _top2);
        obj.SetActive(true);
        foreach (var sprite in obj.GetComponentsInChildren<SpriteRenderer>(true))
            sprite.size = new Vector2(sprite.size.x, length);
        StartAnim(horizontal ? 0 : 1, obj, duration, 1f, 0f, 1f, 0f, true);
    }

    private void StartAnim(int i, GameObject obj, float duration, float fromScale, float toScale, float fromAlpha, float toAlpha, bool hideAtEnd)
    {
        StopAnim(i);
        _anims[i] = new BridgeAnim
        {
            Obj = obj, Sprites = obj.GetComponentsInChildren<SpriteRenderer>(true), T = 0f, Duration = duration,
            FromScale = fromScale, ToScale = toScale, FromAlpha = fromAlpha, ToAlpha = toAlpha, HideAtEnd = hideAtEnd, Active = true
        };
        ApplyAnim(i, 0f);
    }

    /// Yarım kalan animasyonu bitmiş hâline getirir (temel kalınlık/opaklık; silmede gizli).
    private void StopAnim(int i)
    {
        if (!_anims[i].Active) return;
        var a = _anims[i];
        _anims[i].Active = false;
        foreach (var sprite in a.Sprites) SetLook(sprite, 1f, 1f);
        if (a.HideAtEnd) a.Obj.SetActive(false);
    }

    private void Update()
    {
        for (int i = 0; i < 2; i++)
        {
            if (!_anims[i].Active) continue;
            _anims[i].T += Time.unscaledDeltaTime / _anims[i].Duration;
            if (_anims[i].T >= 1f) StopAnim(i);
            else ApplyAnim(i, _anims[i].T);
        }
    }

    private void ApplyAnim(int i, float t)
    {
        var a = _anims[i];
        // Kurma: ease-out cubic (hızlı oturur). Silme: ease-in cubic (yavaş başlar, hızla söner).
        float k = a.HideAtEnd ? t * t * t : 1f - (1f - t) * (1f - t) * (1f - t);
        float scale = Mathf.Lerp(a.FromScale, a.ToScale, k);
        float alpha = Mathf.Lerp(a.FromAlpha, a.ToAlpha, k);
        foreach (var sprite in a.Sprites) SetLook(sprite, scale, alpha);
    }

    private void SetLook(SpriteRenderer sprite, float thicknessScale, float alphaScale)
    {
        if (_baseThickness < 0f) return;
        sprite.size = new Vector2(_baseThickness * thicknessScale, sprite.size.y);
        var c = sprite.color;
        c.a = _baseAlpha * alphaScale;
        sprite.color = c;
    }
}
