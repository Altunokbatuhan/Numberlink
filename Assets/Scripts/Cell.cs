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

    public void Init(int row, int col)
    {
        Row = row;
        Column = col;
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
        GameObject one = horizontal ? _right1 : _top1;
        GameObject two = horizontal ? _right2 : _top2;
        one.SetActive(count == 1);
        two.SetActive(count == 2);
        if (count == 0) return;
        foreach (var sprite in (count == 1 ? one : two).GetComponentsInChildren<SpriteRenderer>(true))
            sprite.size = new Vector2(sprite.size.x, length);
    }
}
