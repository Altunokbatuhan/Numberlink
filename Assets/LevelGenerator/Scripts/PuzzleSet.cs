using System;
using System.Collections.Generic;
using UnityEngine;

namespace NumberLink
{
    /// Oyun ile generator'ın paylaştığı tek veri: bulmaca asset'i ve tipleri.
    public enum PuzzleDifficulty { Easy, Medium, Hard }

    [Serializable]
    public class PuzzleBridge
    {
        public int r1, c1, r2, c2, count;
    }

    /// Generator'ın kaydettiği bir bulmaca. clues: row * size + col, satır 0 en alt.
    [Serializable]
    public class PuzzleDef
    {
        public int id;
        public int size;
        public PuzzleDifficulty difficulty;
        public int technique;
        public int[] clues;
        public List<PuzzleBridge> solution = new List<PuzzleBridge>();
    }

    /// 30 bulmaca. Liste sırası = ilk oynanış sırası; id = liste indeksi.
    /// Generator yazar (Tools/NumberLink/LevelGenerator), elle düzenlenmez.
    [CreateAssetMenu(fileName = "PuzzleSet", menuName = "NumberLink/Puzzle Set")]
    public class PuzzleSet : ScriptableObject
    {
        [Tooltip("Zorluk deseni: K = kolay, O = orta, Z = zor. Generator kaydederken yazar.")]
        public string difficultyPattern = "KKKOOZKOZKOOZKOZKOOZKOZKOOZKOZ";
        public List<PuzzleDef> puzzles = new List<PuzzleDef>();

        public int Count => puzzles.Count;
        public int PatternLength => difficultyPattern.Length;
        public PuzzleDifficulty DifficultyAt(int index) => DifficultyOf(difficultyPattern[index]);

        /// Setin içeriğinden (sıra, boyut, zorluk, sayılar) kısa bir iz. Kayıt, set değişince temiz başlar.
        public string Fingerprint()
        {
            uint h = 2166136261;
            void Add(int v) { unchecked { h = (h ^ (uint)v) * 16777619; } }
            foreach (char ch in difficultyPattern ?? "") Add(ch);
            foreach (var p in puzzles)
            {
                Add(p.size); Add((int)p.difficulty);
                foreach (int c in p.clues) Add(c);
            }
            return h.ToString("x8");
        }

        public static PuzzleDifficulty DifficultyOf(char c) =>
            c == 'K' ? PuzzleDifficulty.Easy : c == 'O' ? PuzzleDifficulty.Medium : PuzzleDifficulty.Hard;
    }
}
