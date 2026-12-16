using System;
using System.Collections.Generic;
using UnityEngine;

namespace NumberLink
{
    /// Üreticinin kaydettiği bir bulmaca. clues: row * size + col, satır 0 en alt.
    [Serializable]
    public class PuzzleDef
    {
        public int id;
        public int size;
        public PuzzleDifficulty difficulty;
        public int technique;
        public int[] clues;
        public List<SavedBridge> solution = new List<SavedBridge>();
    }

    /// 30 bulmaca. Liste sırası = ilk oynanış sırası; id = liste indeksi.
    /// Tools/NumberLink/Uretici/Uret ve Kaydet ile yazılır, elle düzenlenmez.
    [CreateAssetMenu(fileName = "PuzzleSet", menuName = "NumberLink/Puzzle Set")]
    public class PuzzleSet : ScriptableObject
    {
        public List<PuzzleDef> puzzles = new List<PuzzleDef>();
        public int Count => puzzles.Count;
    }
}
