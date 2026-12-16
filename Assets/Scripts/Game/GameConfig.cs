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

        public ScoreRules ToScoreRules() => new ScoreRules(
            easyPoints, mediumPoints, hardPoints,
            comboEnabled, multiplierStepPercent, multiplierMaxPercent);
    }
}
