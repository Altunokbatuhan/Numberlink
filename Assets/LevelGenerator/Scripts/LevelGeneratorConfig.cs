using UnityEngine;

namespace NumberLink.LevelGenerator
{
    /// Generator ayarları (Assets/LevelGenerator/Data/LevelGeneratorConfig.asset).
    [CreateAssetMenu(fileName = "LevelGeneratorConfig", menuName = "NumberLink/Level Generator Config")]
    public class LevelGeneratorConfig : ScriptableObject
    {
        public const string ConfigPath = "Assets/LevelGenerator/Data/LevelGeneratorConfig.asset";
        public const string PuzzleSetPath = "Assets/LevelGenerator/Data/PuzzleSet.asset";

        [Tooltip("Generate All'un varsayılan seed'i (sahnede değiştirilebilir).")]
        public int baseSeed = 20261216;
        [Tooltip("30 adımlık zorluk deseni: K = kolay, O = orta, Z = zor (10 / 12 / 8).")]
        public string difficultyPattern = "KKKOOZKOZKOOZKOZKOOZKOZKOOZKOZ";
    }
}
