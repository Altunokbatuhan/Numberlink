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

        [Header("Kontrol")]
        [Tooltip("Bu mesafeden (piksel) az hareket eden basış dokunma sayılır.")]
        [Min(0f)] public float tapMaxDistancePixels = 20f;
        [Tooltip("Köprüye dokunma alanı: köprü çizgisinden en fazla bu kadar hücre aralığı (0.5 = iki köprünün tam ortası).")]
        [Range(0.1f, 0.5f)] public float bridgeTapTolerance = 0.4f;
        [Tooltip("Sürüklemenin köprü sayılması için gereken en az uzunluk (hücre aralığı cinsinden).")]
        [Range(0.1f, 1f)] public float dragMinCells = 0.5f;

        [Header("Tahta yerleşimi (güvenli alanın oranı; HUD bantları dışında)")]
        [Range(0f, 0.5f)] public float boardBandBottom = 0.2f;
        [Range(0.5f, 1f)] public float boardBandTop = 0.8f;
        [Range(0f, 0.2f)] public float boardSideMargin = 0.04f;

        public ScoreRules ToScoreRules() => new ScoreRules(
            easyPoints, mediumPoints, hardPoints,
            comboEnabled, multiplierStepPercent, multiplierMaxPercent);
    }
}
