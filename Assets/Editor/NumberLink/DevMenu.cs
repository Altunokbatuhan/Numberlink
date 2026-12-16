using UnityEditor;
using UnityEngine;

namespace NumberLink.EditorTools
{
    /// Geliştirme kısayolları.
    public static class DevMenu
    {
        /// Kaydı siler. Play'deyse oyunu da ilk oynanıştan yeniden başlatır.
        [MenuItem("Tools/NumberLink/Gelistirme/Kaydi Sifirla")]
        public static void ResetSave()
        {
            SaveSystem.Clear();
            PlayerPrefs.Save();
            var gm = EditorApplication.isPlaying ? Object.FindAnyObjectByType<GameManager>() : null;
            if (gm != null) gm.ResetProgress();
            Debug.Log("[Gelistirme] Kayit silindi" + (gm != null ? "; oyun ilk oynanistan yeniden basladi." : "."));
        }
    }
}
