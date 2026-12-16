using System;
using System.Collections.Generic;

namespace NumberLink
{
    /// Dalgalı zorluk sırası ve zorluk kuyrukları (Docs/Tasarim.md §2.1). Saf C#.
    /// PatternIndex: o anki bulmacanın desendeki yeri (-1 = henüz başlamadı).
    public class PuzzleSequence
    {
        private readonly string _pattern;
        private readonly PuzzleDifficulty[] _difficultyOf;   // id → zorluk
        private readonly Random _rng;
        private readonly List<int>[] _queues = { new List<int>(), new List<int>(), new List<int>() };

        public int PatternIndex { get; private set; } = -1;
        public int LastPlayedId { get; private set; } = -1;

        public PuzzleSequence(string pattern, PuzzleDifficulty[] difficultyOfId, Random rng)
        {
            _pattern = pattern;
            _difficultyOf = difficultyOfId;
            _rng = rng;
        }

        public List<int> Queue(PuzzleDifficulty d) => _queues[(int)d];

        /// İlk oynanış: kuyruklar setin sırasıyla (üretici ilk adımları buna göre dizdi).
        public void StartFresh()
        {
            foreach (var q in _queues) q.Clear();
            for (int id = 0; id < _difficultyOf.Length; id++) _queues[(int)_difficultyOf[id]].Add(id);
            PatternIndex = -1;
            LastPlayedId = -1;
        }

        public void Restore(int patternIndex, int lastPlayedId, List<int> easy, List<int> medium, List<int> hard)
        {
            PatternIndex = patternIndex;
            LastPlayedId = lastPlayedId;
            _queues[0].Clear(); _queues[0].AddRange(easy);
            _queues[1].Clear(); _queues[1].AddRange(medium);
            _queues[2].Clear(); _queues[2].AddRange(hard);
        }

        /// Desende bir adım ilerler ve sıradaki bulmacayı o zorluğun kuyruğundan alır.
        public int Next()
        {
            PatternIndex = (PatternIndex + 1) % _pattern.Length;
            var d = GameConfig.DifficultyOf(_pattern[PatternIndex]);
            var q = _queues[(int)d];
            if (q.Count == 0)
            {
                for (int id = 0; id < _difficultyOf.Length; id++) if (_difficultyOf[id] == d) q.Add(id);
                for (int i = q.Count - 1; i > 0; i--) { int j = _rng.Next(i + 1); (q[i], q[j]) = (q[j], q[i]); }
            }
            // Son oynanan hemen tekrar gelmez (kuyrukta başkası varsa).
            int pick = q[0] == LastPlayedId && q.Count > 1 ? 1 : 0;
            int next = q[pick];
            q.RemoveAt(pick);
            return next;
        }

        /// Bulmaca bitti: çözüldü ya da atlandı. Atlanan kendi kuyruğunun sonuna gider.
        public void Finish(int id, bool skipped)
        {
            LastPlayedId = id;
            if (skipped) _queues[(int)_difficultyOf[id]].Add(id);
        }
    }
}
