using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace NumberLink.UI.Editor
{
    /// <summary>
    /// Builds/updates Assets/UI/Prefabs/HUD.prefab and idempotently places it
    /// (plus an EventSystem if missing) into Assets/Scenes/Gameplay.unity.
    /// </summary>
    public static class HudPrefabBuilder
    {
        private const string UiRootFolder = "Assets/UI";
        private const string PrefabsFolder = "Assets/UI/Prefabs";
        private const string PrefabPath = "Assets/UI/Prefabs/HUD.prefab";
        private const string ScenePath = "Assets/Scenes/Gameplay.unity";
        private const string FontAssetPath = "Assets/Resources/Alata-Regular SDF.asset";
        private const string RoundedSpritePath = "Assets/Resources/SquareSliced32.png";
        private const string HudObjectName = "HUD";

        // Project palette (from Assets/Editor/Colors.colors)
        private static readonly Color ColorLight = new Color(0.9411765f, 0.9411765f, 0.9411765f, 1f);
        private static readonly Color ColorDark = new Color(0.16470589f, 0.18431373f, 0.30980393f, 1f);
        private static readonly Color ColorDarkMuted = new Color(0.16470589f, 0.18431373f, 0.30980393f, 0.68f);
        private static readonly Color ColorCoral = new Color(0.95686275f, 0.3137255f, 0.3137255f, 1f);
        private static readonly Color ColorMint = new Color(0f, 1f, 0.7921569f, 1f);

        [MenuItem("Tools/NumberLink/UI/HUD Kur")]
        public static void SetupHud()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[HudPrefabBuilder] Play modunda calistirilamaz.");
                return;
            }

            EnsureFolderExists(UiRootFolder);
            EnsureFolderExists(PrefabsFolder);
            SfxGenerator.GenerateAllIfMissing();

            GameObject hudPrefab = BuildAndSavePrefab();
            if (hudPrefab == null)
            {
                Debug.LogError("[HudPrefabBuilder] HUD.prefab olusturulamadi.");
                return;
            }

            SetupGameplayScene(hudPrefab);
        }

        private static GameObject BuildAndSavePrefab()
        {
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            if (font == null)
            {
                Debug.LogWarning($"[HudPrefabBuilder] Font bulunamadi: {FontAssetPath}");
            }

            Sprite roundedSprite = AssetDatabase.LoadAssetAtPath<Sprite>(RoundedSpritePath);
            int uiLayer = LayerMask.NameToLayer("UI");
            if (uiLayer < 0)
            {
                uiLayer = 5;
            }

            GameObject hudRoot = new GameObject(HudObjectName);

            try
            {
                Canvas canvas = hudRoot.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.pixelPerfect = false;
                canvas.sortingOrder = 0;

                CanvasScaler scaler = hudRoot.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1080f, 1920f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0.5f;
                scaler.referencePixelsPerUnit = 100f;

                hudRoot.AddComponent<GraphicRaycaster>();
                HudController controller = hudRoot.AddComponent<HudController>();

                AudioSource audioSource = hudRoot.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
                audioSource.loop = false;
                audioSource.spatialBlend = 0f;
                audioSource.volume = 1f;

                SfxPlayer sfxPlayer = hudRoot.AddComponent<SfxPlayer>();

                // Safe area root covering full screen (adjusted at runtime by SafeAreaFitter)
                RectTransform safeAreaRoot = CreateRect("SafeAreaRoot", hudRoot.transform);
                SetStretch(safeAreaRoot, Vector2.zero, Vector2.one);
                safeAreaRoot.gameObject.AddComponent<SafeAreaFitter>();

                // Top band: upper ~20% (middle ~60% stays completely empty for the board)
                RectTransform topBand = CreateRect("TopBand", safeAreaRoot);
                SetStretch(topBand, new Vector2(0f, 0.80f), new Vector2(1f, 1f));

                // Score group (left)
                RectTransform scoreGroup = CreateRect("ScoreGroup", topBand);
                SetStretch(scoreGroup, new Vector2(0.06f, 0.42f), new Vector2(0.46f, 0.92f));

                CreateLabel(
                    "ScoreLabel",
                    scoreGroup,
                    "Puan",
                    font,
                    34f,
                    ColorDarkMuted,
                    TextAlignmentOptions.BottomLeft,
                    FontStyles.Normal,
                    new Vector2(0f, 0.62f),
                    new Vector2(1f, 1f));

                TextMeshProUGUI scoreValueText = CreateLabel(
                    "ScoreValue",
                    scoreGroup,
                    "0",
                    font,
                    74f,
                    ColorDark,
                    TextAlignmentOptions.TopLeft,
                    FontStyles.Bold,
                    new Vector2(0f, 0f),
                    new Vector2(1f, 0.62f),
                    autoSizeMin: 36f);

                // Record group (right)
                RectTransform recordGroup = CreateRect("RecordGroup", topBand);
                SetStretch(recordGroup, new Vector2(0.54f, 0.42f), new Vector2(0.94f, 0.92f));

                CreateLabel(
                    "RecordLabel",
                    recordGroup,
                    "Rekor",
                    font,
                    34f,
                    ColorDarkMuted,
                    TextAlignmentOptions.BottomRight,
                    FontStyles.Normal,
                    new Vector2(0f, 0.62f),
                    new Vector2(1f, 1f));

                TextMeshProUGUI recordValueText = CreateLabel(
                    "RecordValue",
                    recordGroup,
                    "0",
                    font,
                    74f,
                    ColorDark,
                    TextAlignmentOptions.TopRight,
                    FontStyles.Bold,
                    new Vector2(0f, 0f),
                    new Vector2(1f, 0.62f),
                    autoSizeMin: 36f);
                // Right-center pivot keeps scale pulse expanding inward away from the screen edge.
                recordValueText.rectTransform.pivot = new Vector2(1f, 0.5f);
                recordValueText.rectTransform.offsetMin = Vector2.zero;
                recordValueText.rectTransform.offsetMax = Vector2.zero;

                // Combo badge (centered in lower part of TopBand, hidden by default)
                RectTransform comboBadge = CreateRect("ComboBadge", topBand);
                comboBadge.anchorMin = new Vector2(0.5f, 0.16f);
                comboBadge.anchorMax = new Vector2(0.5f, 0.16f);
                comboBadge.pivot = new Vector2(0.5f, 0.5f);
                comboBadge.anchoredPosition = Vector2.zero;
                comboBadge.sizeDelta = new Vector2(200f, 72f);

                Image comboBg = comboBadge.gameObject.AddComponent<Image>();
                ApplyRoundedImage(comboBg, roundedSprite, ColorDark, raycastTarget: false);

                TextMeshProUGUI comboText = CreateLabel(
                    "ComboText",
                    comboBadge,
                    "x1.0",
                    font,
                    40f,
                    ColorMint,
                    TextAlignmentOptions.Center,
                    FontStyles.Bold,
                    Vector2.zero,
                    Vector2.one,
                    autoSizeMin: 24f,
                    offsetMin: new Vector2(16f, 4f),
                    offsetMax: new Vector2(-16f, -4f));

                comboBadge.gameObject.SetActive(false);

                // Bottom band: lower ~20%
                RectTransform bottomBand = CreateRect("BottomBand", safeAreaRoot);
                SetStretch(bottomBand, new Vector2(0f, 0f), new Vector2(1f, 0.20f));

                // Skip button
                RectTransform skipButtonRect = CreateRect("SkipButton", bottomBand);
                skipButtonRect.anchorMin = new Vector2(0.5f, 0.5f);
                skipButtonRect.anchorMax = new Vector2(0.5f, 0.5f);
                skipButtonRect.pivot = new Vector2(0.5f, 0.5f);
                skipButtonRect.anchoredPosition = Vector2.zero;
                skipButtonRect.sizeDelta = new Vector2(380f, 112f);

                Image skipBg = skipButtonRect.gameObject.AddComponent<Image>();
                ApplyRoundedImage(skipBg, roundedSprite, ColorDark, raycastTarget: true);

                Button skipButton = skipButtonRect.gameObject.AddComponent<Button>();
                skipButton.targetGraphic = skipBg;
                skipButton.transition = Selectable.Transition.ColorTint;
                skipButton.colors = new ColorBlock
                {
                    normalColor = Color.white,
                    highlightedColor = new Color(0.92f, 0.92f, 0.96f, 1f),
                    pressedColor = new Color(0.78f, 0.78f, 0.85f, 1f),
                    selectedColor = Color.white,
                    disabledColor = new Color(0.65f, 0.65f, 0.70f, 0.45f),
                    colorMultiplier = 1f,
                    fadeDuration = 0.08f
                };

                TextMeshProUGUI skipButtonText = CreateLabel(
                    "SkipButtonText",
                    skipButtonRect,
                    "Atla",
                    font,
                    44f,
                    ColorLight,
                    TextAlignmentOptions.Center,
                    FontStyles.Bold,
                    Vector2.zero,
                    Vector2.one,
                    autoSizeMin: 28f,
                    offsetMin: new Vector2(28f, 8f),
                    offsetMax: new Vector2(-28f, -8f));

                SetLayerRecursively(hudRoot, uiLayer);

                // Wire HudController serialized references
                SerializedObject so = new SerializedObject(controller);
                AssignObjectReference(so, "_scoreValueText", scoreValueText);
                AssignObjectReference(so, "_recordValueText", recordValueText);
                AssignObjectReference(so, "_comboText", comboText);
                AssignObjectReference(so, "_comboContainer", comboBadge.gameObject);
                AssignObjectReference(so, "_skipButton", skipButton);
                AssignObjectReference(so, "_skipButtonText", skipButtonText);
                AssignObjectReference(so, "_skipButtonBackground", skipBg);

                SerializedProperty confirmDurationProp = so.FindProperty("_skipConfirmDuration");
                if (confirmDurationProp != null) confirmDurationProp.floatValue = 2f;

                SerializedProperty confirmColorProp = so.FindProperty("_skipConfirmColor");
                if (confirmColorProp != null) confirmColorProp.colorValue = ColorCoral;

                SerializedProperty recordFlashColorProp = so.FindProperty("_recordFlashColor");
                if (recordFlashColorProp != null) recordFlashColorProp.colorValue = ColorCoral;

                so.ApplyModifiedPropertiesWithoutUndo();

                // Wire SfxPlayer serialized references
                WireSfxPlayer(sfxPlayer, audioSource);

                GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(hudRoot, PrefabPath, out bool success);
                if (!success || savedPrefab == null)
                {
                    return null;
                }

                AssetDatabase.SaveAssets();
                Debug.Log($"[HudPrefabBuilder] Prefab kaydedildi: {PrefabPath}");
                return savedPrefab;
            }
            finally
            {
                Object.DestroyImmediate(hudRoot);
            }
        }

        private static void SetupGameplayScene(GameObject hudPrefab)
        {
            Scene activeScene = SceneManager.GetActiveScene();
            Scene scene;
            if (activeScene.path == ScenePath)
            {
                scene = activeScene;
            }
            else
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    Debug.LogWarning("[HudPrefabBuilder] Acik sahne kaydedilmedigi icin islem iptal edildi.");
                    return;
                }

                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            if (!scene.IsValid())
            {
                Debug.LogError($"[HudPrefabBuilder] Sahne acilamadi: {ScenePath}");
                return;
            }

            bool sceneModified = false;

            if (!HasHudInstance(scene, hudPrefab))
            {
                GameObject hudInstance = (GameObject)PrefabUtility.InstantiatePrefab(hudPrefab, scene);
                if (hudInstance != null)
                {
                    hudInstance.name = HudObjectName;
                    sceneModified = true;
                    Debug.Log("[HudPrefabBuilder] Sahneye HUD prefab ornegi eklendi.");
                }
            }
            else
            {
                Debug.Log("[HudPrefabBuilder] Sahnede HUD zaten mevcut, yenisi eklenmedi.");
            }

            if (!HasEventSystem(scene))
            {
                GameObject eventSystemGo = new GameObject("EventSystem");
                SceneManager.MoveGameObjectToScene(eventSystemGo, scene);
                eventSystemGo.AddComponent<EventSystem>();
                eventSystemGo.AddComponent<StandaloneInputModule>();
                sceneModified = true;
                Debug.Log("[HudPrefabBuilder] Sahneye EventSystem + StandaloneInputModule eklendi.");
            }
            else
            {
                Debug.Log("[HudPrefabBuilder] Sahnede EventSystem zaten mevcut, yenisi eklenmedi.");
            }

            if (sceneModified)
            {
                EditorSceneManager.MarkSceneDirty(scene);
            }

            if (sceneModified || scene.isDirty)
            {
                EditorSceneManager.SaveScene(scene);
                Debug.Log($"[HudPrefabBuilder] Sahne kaydedildi: {ScenePath}");
            }
            else
            {
                Debug.Log($"[HudPrefabBuilder] Sahne degisikligi gerekmedi: {ScenePath}");
            }
        }

        private static bool HasHudInstance(Scene scene, GameObject hudPrefab)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (ContainsHudRecursive(root.transform, hudPrefab))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool ContainsHudRecursive(Transform current, GameObject hudPrefab)
        {
            GameObject go = current.gameObject;
            if (go.name == HudObjectName)
            {
                return true;
            }

            if (hudPrefab != null && PrefabUtility.GetCorrespondingObjectFromSource(go) == hudPrefab)
            {
                return true;
            }

            for (int i = 0; i < current.childCount; i++)
            {
                if (ContainsHudRecursive(current.GetChild(i), hudPrefab))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool HasEventSystem(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.GetComponentInChildren<EventSystem>(true) != null)
                {
                    return true;
                }
            }

            return false;
        }

        private static void EnsureFolderExists(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath))
            {
                return;
            }

            int slash = folderPath.LastIndexOf('/');
            if (slash <= 0)
            {
                return;
            }

            string parent = folderPath.Substring(0, slash);
            string child = folderPath.Substring(slash + 1);
            EnsureFolderExists(parent);
            AssetDatabase.CreateFolder(parent, child);
        }

        private static RectTransform CreateRect(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.localScale = Vector3.one;
            rect.localRotation = Quaternion.identity;
            rect.localPosition = Vector3.zero;
            return rect;
        }

        private static void SetStretch(
            RectTransform rect,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2? offsetMin = null,
            Vector2? offsetMax = null)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = offsetMin ?? Vector2.zero;
            rect.offsetMax = offsetMax ?? Vector2.zero;
        }

        private static TextMeshProUGUI CreateLabel(
            string name,
            Transform parent,
            string text,
            TMP_FontAsset font,
            float fontSize,
            Color color,
            TextAlignmentOptions alignment,
            FontStyles fontStyle,
            Vector2 anchorMin,
            Vector2 anchorMax,
            float autoSizeMin = 0f,
            Vector2? offsetMin = null,
            Vector2? offsetMax = null)
        {
            RectTransform rect = CreateRect(name, parent);
            SetStretch(rect, anchorMin, anchorMax, offsetMin, offsetMax);

            TextMeshProUGUI tmp = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null)
            {
                tmp.font = font;
            }

            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = fontStyle;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.raycastTarget = false;

            if (autoSizeMin > 0f)
            {
                tmp.enableAutoSizing = true;
                tmp.fontSizeMin = autoSizeMin;
                tmp.fontSizeMax = fontSize;
            }

            return tmp;
        }

        private static void ApplyRoundedImage(Image image, Sprite roundedSprite, Color color, bool raycastTarget)
        {
            if (roundedSprite != null)
            {
                image.sprite = roundedSprite;
                image.type = Image.Type.Sliced;
            }
            else
            {
                image.type = Image.Type.Simple;
            }

            image.color = color;
            image.raycastTarget = raycastTarget;
        }

        private static void WireSfxPlayer(SfxPlayer sfxPlayer, AudioSource audioSource)
        {
            SerializedObject sfxSo = new SerializedObject(sfxPlayer);
            AssignObjectReference(sfxSo, "_audioSource", audioSource);

            SerializedProperty volumeProp = sfxSo.FindProperty("_volume");
            if (volumeProp != null)
            {
                volumeProp.floatValue = 0.8f;
            }

            AssignObjectReference(sfxSo, "_cellCompleteClip", LoadAudioClip(SfxGenerator.CellCompletePath));
            AssignObjectReference(sfxSo, "_bridgeAddClip", LoadAudioClip(SfxGenerator.BridgeAddPath));
            AssignObjectReference(sfxSo, "_bridgeRemoveClip", LoadAudioClip(SfxGenerator.BridgeRemovePath));
            AssignObjectReference(sfxSo, "_puzzleSolvedClip", LoadAudioClip(SfxGenerator.PuzzleSolvedPath));
            AssignObjectReference(sfxSo, "_recordBrokenClip", LoadAudioClip(SfxGenerator.RecordBrokenPath));
            AssignObjectReference(sfxSo, "_dragSnapClip", LoadAudioClip(SfxGenerator.DragSnapPath));
            AssignObjectReference(sfxSo, "_bridgeRejectClip", LoadAudioClip(SfxGenerator.BridgeRejectPath));

            sfxSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static AudioClip LoadAudioClip(string assetPath)
        {
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath);
            if (clip == null)
            {
                Debug.LogWarning($"[HudPrefabBuilder] AudioClip bulunamadi: {assetPath}");
            }

            return clip;
        }

        private static void AssignObjectReference(SerializedObject so, string propertyName, Object value)
        {
            SerializedProperty prop = so.FindProperty(propertyName);
            if (prop == null)
            {
                Debug.LogWarning($"[HudPrefabBuilder] Serialized property bulunamadi: {propertyName}");
                return;
            }

            prop.objectReferenceValue = value;
        }

        private static void SetLayerRecursively(GameObject go, int layer)
        {
            go.layer = layer;
            Transform t = go.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                SetLayerRecursively(t.GetChild(i).gameObject, layer);
            }
        }
    }
}
