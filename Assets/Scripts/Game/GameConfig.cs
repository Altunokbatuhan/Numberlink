using NumberLink.Core;
using UnityEngine;

namespace NumberLink
{
    /// Oyunun ayarlanabilir sayıları tek yerde (Docs/Tasarim.md §2.6).
    [CreateAssetMenu(fileName = "GameConfig", menuName = "NumberLink/Game Config")]
    public class GameConfig : ScriptableObject
    {
        [Header("Puan")]
        [Min(0)] public int easyPoints = 100;
        [Min(0)] public int mediumPoints = 200;
        [Min(0)] public int hardPoints = 350;

        [Header("Kombo (yüzde; 10 = +0.1, 200 = x2.0)")]
        public bool comboEnabled = true;
        [Min(0)] public int multiplierStepPercent = 10;
        [Min(100)] public int multiplierMaxPercent = 200;

        [Header("Akış")]
        [Min(0f)] public float nextPuzzleDelay = 0.5f;

        [Header("Kontrol (aralık = hücre aralığı; mm, Screen.dpi ile, dpi bilinmezse 160)")]
        [Tooltip("Fare: bu mesafeyi (piksel) geçmeyen basış dokunmadır. Bir kez geçen hareket sürüklemedir, geri dönmez.")]
        [Min(0f)] public float tapMaxDistancePixels = 8f;
        [Tooltip("Dokunmatik: bu mesafeyi (mm) geçmeyen basış dokunmadır. Bir kez geçen hareket sürüklemedir, geri dönmez.")]
        [Min(0f)] public float tapMaxDistanceMm = 3f;
        [Tooltip("Köprüye dokunma alanı: köprü çizgisinden en fazla bu kadar aralık (0.5 = iki köprünün tam ortası).")]
        [Range(0.1f, 0.5f)] public float bridgeTapTolerance = 0.4f;
        [Tooltip("Kutuyu tutma alanı: kutu merkezinden en fazla bu kadar aralık (kare). 0.5 = bitişik kutular arasında ölü bölge yok.")]
        [Range(0.25f, 0.5f)] public float pressRadiusCells = 0.5f;
        [Tooltip("Kutunun kendisi (merkezden aralık): buraya dokunmak köprü silmez; buraya basınca kutu hemen tutulur.")]
        [Range(0.1f, 0.5f)] public float cellGuardCells = 0.25f;
        [Tooltip("Yön, basıştan en az max(bu aralık, directionStartMm) uzaklaşınca seçilir; bunun içine dönünce yön çözülür.")]
        [Range(0f, 0.5f)] public float directionStartCells = 0.09f;
        [Min(0f)] public float directionStartMm = 1.5f;
        [Tooltip("Kilitli yönden diğer eksene geçmek için o eksen bu kat büyük olmalı (1.5 ≈ 56°).")]
        [Min(1f)] public float directionSwitchRatio = 1.5f;
        [Tooltip("Kilitli yönde max(bu aralık, snapEnterMm) ilerleyince önizleme hedefe yapışır; bırakınca köprü kurulur.")]
        [Range(0.1f, 1f)] public float snapEnterCells = 0.38f;
        [Min(0f)] public float snapEnterMm = 4f;
        [Tooltip("Yapışıkken ilerleme bu aralığın altına inince yapışma bozulur.")]
        [Range(0f, 1f)] public float snapExitCells = 0.26f;
        [Tooltip("Komşusuz ya da kural dışı yönde önizleme kutunun kenarından en fazla bu kadar aralık uzar.")]
        [Range(0f, 1f)] public float deadEndMaxCells = 0.35f;

        [Header("Sürükleme görüntüsü (yalnızca görüntü; girdiyi bekletmez)")]
        [Tooltip("Yapışmadan önce önizleme kalınlığı (aralık). Yapışınca gerçek köprü kalınlığına iner.")]
        [Range(0.02f, 0.4f)] public float previewSearchThicknessCells = 0.12f;
        [Range(0f, 1f)] public float previewSearchAlpha = 0.4f;
        [Range(0f, 1f)] public float previewSnapAlpha = 0.85f;
        [Tooltip("Kural dışı hedefte önizleme rengi (soluk mercan).")]
        public Color previewInvalidColor = new Color(0.93f, 0.55f, 0.5f, 1f);
        [Range(0f, 1f)] public float previewInvalidAlpha = 0.5f;
        [Tooltip("Hedefe yapışma / bırakma geçişi (sn).")]
        [Min(0f)] public float snapDuration = 0.1f;
        [Tooltip("Yön değişince yeni çubuğun kenardan büyümesi (sn).")]
        [Min(0f)] public float directionSwitchDuration = 0.06f;
        [Tooltip("İptal ya da ret sonrası önizlemenin geri çekilmesi (sn).")]
        [Min(0f)] public float cancelDuration = 0.1f;
        [Tooltip("Köprünün oturması: kalınlık overshoot'tan 1'e (sn).")]
        [Min(0f)] public float bridgeAddDuration = 0.11f;
        [Min(1f)] public float bridgeAddOvershoot = 1.15f;
        [Tooltip("Silinen köprünün incelip sönmesi (sn).")]
        [Min(0f)] public float bridgeRemoveDuration = 0.11f;

        [Header("Tahta yerleşimi (güvenli alanın oranı; HUD bantları dışında)")]
        [Range(0f, 0.5f)] public float boardBandBottom = 0.2f;
        [Range(0.5f, 1f)] public float boardBandTop = 0.8f;
        [Range(0f, 0.2f)] public float boardSideMargin = 0.04f;

        public ScoreRules ToScoreRules() => new ScoreRules(
            easyPoints, mediumPoints, hardPoints,
            comboEnabled, multiplierStepPercent, multiplierMaxPercent);
    }
}
