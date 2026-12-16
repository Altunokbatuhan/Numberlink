using System;
using System.Collections.Generic;
using NumberLink.Core;
using UnityEngine;

namespace NumberLink
{
    [Serializable]
    public class SavedBridge
    {
        public int r1, c1, r2, c2, count;
    }

    /// Kaldığı yerden devam (Docs/Tasarim.md §2.5).
    [Serializable]
    public class SaveData
    {
        public int version;   // 0 = sürümsüz/eski; Serialize yazarken CurrentVersion koyar
        public string setHash;   // PuzzleSet.Fingerprint(); set değişince kayıt geçersiz
        public int puzzleId = -1;
        public List<SavedBridge> bridges = new List<SavedBridge>();
        public int seriesScore;
        public int streak;
        public int record;
        public bool recordBrokenThisSeries;
        public int patternIndex;
        public int lastPlayedId = -1;
        public List<int> easyQueue = new List<int>();
        public List<int> mediumQueue = new List<int>();
        public List<int> hardQueue = new List<int>();

        public ScoreState ToScoreState() => new ScoreState
        {
            seriesScore = seriesScore, streak = streak, record = record,
            recordBrokenThisSeries = recordBrokenThisSeries
        };

        public void SetScore(ScoreState s)
        {
            seriesScore = s.seriesScore; streak = s.streak; record = s.record;
            recordBrokenThisSeries = s.recordBrokenThisSeries;
        }
    }

    /// PlayerPrefs içinde tek JSON. Bozuk ya da eski kayıt hata vermez: null döner, oyun temiz başlar.
    public static class SaveSystem
    {
        public const int CurrentVersion = 1;
        public const string GameKey = "NumberLink.Save";
        /// Oyun GameKey'i kullanır; doğrulama testleri geçici olarak başka anahtara çevirir.
        public static string Key = GameKey;

        public static string Serialize(SaveData data)
        {
            data.version = CurrentVersion;
            return JsonUtility.ToJson(data);
        }

        /// Geçersizse null. setHash null değilse kayıt aynı bulmaca setine ait olmalı.
        public static SaveData Deserialize(string json, int puzzleCount, int patternLength, string setHash = null)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            SaveData d;
            try { d = JsonUtility.FromJson<SaveData>(json); }
            catch (Exception) { return null; }
            return IsValid(d, puzzleCount, patternLength, setHash) ? d : null;
        }

        public static bool IsValid(SaveData d, int puzzleCount, int patternLength, string setHash = null)
        {
            if (d == null || d.version != CurrentVersion) return false;
            if (setHash != null && d.setHash != setHash) return false;
            if (d.puzzleId < -1 || d.puzzleId >= puzzleCount) return false;
            if (d.lastPlayedId < -1 || d.lastPlayedId >= puzzleCount) return false;
            if (d.seriesScore < 0 || d.streak < 0 || d.record < d.seriesScore) return false;
            if (d.streak == 0 && d.seriesScore != 0) return false;
            if (d.patternIndex < 0 || d.patternIndex >= patternLength) return false;
            if (d.bridges == null || d.easyQueue == null || d.mediumQueue == null || d.hardQueue == null) return false;
            foreach (var b in d.bridges) if (b == null || b.count < 1 || b.count > HashiBoard.MaxBridges) return false;

            var seen = new HashSet<int>();
            foreach (var q in new[] { d.easyQueue, d.mediumQueue, d.hardQueue })
                foreach (int id in q)
                    if (id < 0 || id >= puzzleCount || !seen.Add(id)) return false;
            return true;
        }

        /// Kayıtlı köprüleri boş tahtaya kurallarla uygular. Biri bile uymazsa false.
        public static bool ApplyBridges(HashiBoard board, List<SavedBridge> bridges)
        {
            foreach (var b in bridges)
                for (int k = 0; k < b.count; k++)
                    if (board.TryAdd(b.r1, b.c1, b.r2, b.c2).Outcome != AddOutcome.Added) return false;
            return true;
        }

        public static SaveData Load(int puzzleCount, int patternLength, string setHash = null)
        {
            if (!PlayerPrefs.HasKey(Key)) return null;
            string json = PlayerPrefs.GetString(Key);
            var d = Deserialize(json, puzzleCount, patternLength, setHash);
            if (d == null)
            {
                bool setChanged = setHash != null && Deserialize(json, puzzleCount, patternLength) != null;
                Debug.LogWarning(setChanged ? "[SaveSystem] Bulmaca seti degismis; eski kayit silindi, temiz baslaniyor."
                                            : "[SaveSystem] Kayit gecersiz ya da eski; temiz baslaniyor.");
                PlayerPrefs.DeleteKey(Key);
            }
            return d;
        }

        public static void Save(SaveData data)
        {
            PlayerPrefs.SetString(Key, Serialize(data));
            PlayerPrefs.Save();
        }

        public static void Clear() => PlayerPrefs.DeleteKey(Key);
    }
}
