using UnityEngine;

namespace NumberLink.LevelGenerator
{
    /// Generator ayarları (Assets/LevelGenerator/Data/LevelGeneratorConfig.asset).
    [CreateAssetMenu(fileName = "LevelGeneratorConfig", menuName = "NumberLink/Level Generator Config")]
    public class LevelGeneratorConfig : ScriptableObject
    {
        [Tooltip("30 adımlık zorluk deseni: K = kolay, O = orta, Z = zor (10 / 12 / 8).")]
        public string difficultyPattern = "KKKOOZKOZKOOZKOZKOOZKOZKOOZKOZ";
    }
}
