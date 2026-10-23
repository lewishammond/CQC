using System.Linq;
using System.Text;
using CQC.Game.GameModes;
using CQC.Game.Menu.GameModeSelect;
using CQC.Game.Menu.MapSelect;
using CQC.Game.Menu.Transitions;
using CQC.Game.UI.InputGlyphs;
using CQC.Game.UI.Palette;
using Eflatun.SceneReference;
using TMPro;
using CQC.Editor.Localization;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

namespace CQC.Game.Menu.PlaylistMenu.Editor
{
    /// <summary>
    /// Builds the Playlist menu scene from Map Select so it shares its background, plates, fonts and hint glyphs, then
    /// wires the flow: Map Select → Playlist → Join, Playlist → Game Mode Select (add more), and Game Mode Select's
    /// Cancel back to the Playlist. Re-running rebuilds the scene from scratch.
    /// </summary>
    public static class PlaylistMenuSceneBuilder
    {
        private const string SourceScene = "Assets/Scenes/Menu/MapSelect.unity";
        private const string TargetScene = "Assets/Scenes/Menu/PlaylistMenu.unity";
        private const string GameModeSelectScene = "Assets/Scenes/Menu/GameModeSelect.unity";
        private const string JoinScene = "Assets/Scenes/Menu/JoinMenu.unity";
        private const string ButtonPrefab = "Assets/Prefabs/Menu/GameModeSelectButton.prefab";
        private const string KeyPrefab = "Assets/Prefabs/Menu/KeyboardKey.prefab";
        private const string InputActions = "Assets/CQC.inputactions";
        private const string GameModeDatabasePath = "Assets/Data/GameModes/GameModeDB.asset";

        [MenuItem("CQC/Scene Builders/Playlist Menu", priority = 300)]
        public static void BuildMenuItem() => Debug.Log(Build());

        public static string Build()
        {
            var log = new StringBuilder("[PlaylistMenuSceneBuilder]\n");
            for (int i = 0; i < EditorSceneManager.sceneCount; i++) {
                var open = EditorSceneManager.GetSceneAt(i);
                // A half-built Playlist scene from an earlier run is rebuilt anyway.
                if (open.isDirty && open.path != TargetScene)
                    return "[PlaylistMenuSceneBuilder] Save or discard the open scenes first.";
            }

            BuildKeyPrefab(log);

            // Overwritten in place rather than deleted and copied, so the scene keeps its GUID and every
            // SceneReference to it (Map Select, Game Mode Select) stays valid.
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(TargetScene) != null) {
                System.IO.File.Copy(SourceScene, TargetScene, true);
                AssetDatabase.ImportAsset(TargetScene, ImportAssetOptions.ForceUpdate);
            } else {
                AssetDatabase.CopyAsset(SourceScene, TargetScene);
            }
            var scene = EditorSceneManager.OpenScene(TargetScene, OpenSceneMode.Single);
            // Loaded after opening the scene: opening it unloads assets nothing references, which would null it.
            BuildPlaylistScene(LoadPrefabComponent<GameModeSelectButton>(KeyPrefab), log);
            EditorSceneManager.SaveScene(scene);
            log.AppendLine($"Built {TargetScene}");

            AddToBuildSettings(log);
            // SceneReference resolves GUIDs through a generated map that doesn't know the new scene yet.
            Eflatun.SceneReference.Editor.SceneDataMapsGenerator.Run(false);
            WireMapSelect(log);
            WireGameModeSelect(log);

            EditorSceneManager.OpenScene(TargetScene, OpenSceneMode.Single);
            return log.ToString();
        }

        private static GameModeSelectButton BuildKeyPrefab(StringBuilder log)
        {
            // Kept once made, so tweaks to the key survive rebuilding the scene.
            var existing = LoadPrefabComponent<GameModeSelectButton>(KeyPrefab);
            if (existing != null)
                return existing;

            var source = AssetDatabase.LoadAssetAtPath<GameObject>(ButtonPrefab);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
            instance.name = "KeyboardKey";
            var layout = instance.GetComponent<HorizontalLayoutGroup>();
            if (layout != null) {
                layout.childAlignment = TextAnchor.MiddleCenter;
                layout.padding = new RectOffset(4, 4, 4, 4);
            }
            var icon = instance.transform.Find("Icon");
            if (icon != null)
                icon.gameObject.SetActive(false);
            var label = instance.GetComponentInChildren<TMP_Text>(true);
            label.alignment = TextAlignmentOptions.Center;
            label.fontSizeMin = 18;
            if (label.TryGetComponent(out LayoutElement labelLayout))
                labelLayout.flexibleWidth = 1;

            PrefabUtility.SaveAsPrefabAsset(instance, KeyPrefab);
            Object.DestroyImmediate(instance);
            log.AppendLine($"Saved {KeyPrefab} (variant of {ButtonPrefab})");
            // Loaded again: the object SaveAsPrefabAsset returns doesn't survive the import.
            return LoadPrefabComponent<GameModeSelectButton>(KeyPrefab);
        }

        private static void BuildPlaylistScene(GameModeSelectButton keyPrefab, StringBuilder log)
        {
            var canvas = GameObject.Find("Canvas").transform;
            var root = canvas.Find("MapSelect");
            var mapSelect = root.GetComponent<MapSelectController>();
            var mapSo = new SerializedObject(mapSelect);
            var randomPreview = mapSo.FindProperty("randomPreview").objectReferenceValue as Sprite;
            var randomColor = mapSo.FindProperty("randomThemeColor").colorValue;
            var tint = mapSo.FindProperty("backgroundTint").objectReferenceValue as MenuBackgroundTint;
            var start = mapSo.FindProperty("next").objectReferenceValue as SceneTransitionTrigger;
            var back = mapSo.FindProperty("back").objectReferenceValue as SceneTransitionTrigger;
            Object.DestroyImmediate(mapSelect);
            root.name = "PlaylistMenu";
            start.name = "TransitionStart";
            // Map Select's own "next" points here once wired, so the copy's target is set explicitly.
            start.NextScene = new SceneReference(AssetDatabase.AssetPathToGUID(JoinScene));
            back.name = "TransitionGameModeSelect";

            // Map Select parts the playlist doesn't use.
            var counter = (RectTransform)root.Find("Strip/Counter");
            counter.SetParent(root, false);
            DestroyChild(root, "Strip");
            DestroyChild(root, "LockedOverlay");
            DestroyChild(root, "EmptyState");
            DestroyChild(root, "Info/VariantRow");
            DestroyChild(root, "Preview/LayerB");
            DestroyChild(root, "Preview/Video");
            var previewRoot = root.Find("Preview");
            Object.DestroyImmediate(previewRoot.GetComponent<MapBackdrop>());
            Object.DestroyImmediate(previewRoot.GetComponent<VideoPlayer>());
            var info = root.Find("Info");
            Object.DestroyImmediate(info.GetComponent<MapDetailsPanel>());
            var namePlate = info.Find("NamePlate");
            // The carousel drove the plate's colours; keep the resting look it showed on Map Select.
            var carousel = namePlate.GetComponent<MapCarousel>();
            var plateColors = new SerializedObject(carousel).FindProperty("idle");
            var plateBackground = plateColors.FindPropertyRelative("background").colorValue;
            var plateForeground = plateColors.FindPropertyRelative("foreground").colorValue;
            Object.DestroyImmediate(carousel);
            if (namePlate.TryGetComponent(out Graphic plateGraphic)) {
                plateGraphic.color = plateBackground;
                plateGraphic.canvasRenderer.SetColor(Color.white);
            }
            foreach (var plateText in namePlate.GetComponentsInChildren<TMP_Text>(true))
                plateText.color = plateForeground;

            // Header: the screen's breadcrumb; the counter under the preview: the selected entry's position.
            var header = root.Find("ModeName").GetComponent<TMP_Text>();
            header.name = "Header";
            header.text = "Playlist";
            counter.name = "Position";
            var previewFrame = (RectTransform)root.Find("PreviewFrame");
            Place(counter, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-88, -764), new Vector2(1072, 36));
            var summary = counter.GetComponent<TMP_Text>();
            summary.alignment = TextAlignmentOptions.Right;

            // The playlist itself: plate = name, description = match count, chip = players every entry allows.
            namePlate.name = "PlaylistName";
            var playlistName = namePlate.GetComponentInChildren<TMP_Text>(true);
            var matchCount = info.Find("Description").GetComponent<TMP_Text>();
            matchCount.name = "MatchCount";
            ((RectTransform)matchCount.transform).sizeDelta = new Vector2(620, 44);
            var chipRow = (RectTransform)info.Find("ChipRow");
            chipRow.anchoredPosition = new Vector2(0, -176);
            var chip = chipRow.Find("ChipTemplate");
            chip.name = "PlayersChip";
            chip.gameObject.SetActive(true);
            var players = chip.GetComponentInChildren<TMP_Text>(true);
            var layerA = previewRoot.Find("LayerA");
            if (layerA.TryGetComponent(out CanvasGroup layerGroup))
                layerGroup.alpha = 1f;
            var preview = layerA.Find("Image").GetComponent<Image>();

            var content = BuildEntryList(root);
            var status = Object.Instantiate(summary.gameObject, root).GetComponent<TMP_Text>();
            status.name = "Status";
            Place((RectTransform)status.transform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-96, 48), new Vector2(900, 40));
            status.text = string.Empty;

            BuildHints(root);

            var controller = root.gameObject.AddComponent<PlaylistMenuController>();
            var so = new SerializedObject(controller);
            Set(so, "rowPrefab", LoadPrefabComponent<GameModeSelectButton>(ButtonPrefab));
            Set(so, "rowParent", content);
            Set(so, "playlistName", playlistName);
            Set(so, "matchCount", matchCount);
            Set(so, "position", summary);
            Set(so, "preview", preview);
            Set(so, "randomPreview", randomPreview);
            Set(so, "players", players);
            Set(so, "backgroundTint", tint);
            so.FindProperty("randomThemeColor").colorValue = randomColor;
            Set(so, "status", status);
            Set(so, "start", start);
            Set(so, "gameModeSelect", back);
            Set(so, "addMoreAction", ActionReference("UI/AddMore"));
            Set(so, "saveAction", ActionReference("UI/Save"));
            Set(so, "removeAction", ActionReference("UI/Remove"));
            var db = AssetDatabase.LoadAssetAtPath<GameModeDatabase>(GameModeDatabasePath);
            var previewModes = db != null ? db.GameModes.Where(m => m != null && m.IsAvailableInCurrentRelease).ToArray() : new GameModeDescription[0];
            var modes = so.FindProperty("previewModes");
            modes.arraySize = previewModes.Length;
            for (int i = 0; i < previewModes.Length; i++)
                modes.GetArrayElementAtIndex(i).objectReferenceValue = previewModes[i];
            so.ApplyModifiedPropertiesWithoutUndo();

            var cancelHint = root.Find("ControlHints/CancelHint");
            BuildKeyboard(canvas, header, namePlate, summary, cancelHint, previewFrame, keyPrefab);
            // B doesn't edit the playlist, so the screen itself has no Cancel hint.
            Object.DestroyImmediate(cancelHint.gameObject);
            log.AppendLine("Playlist screen and keyboard built");
        }

        private static RectTransform BuildEntryList(Transform root)
        {
            var list = NewRect("Entries", root);
            Place(list, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(96, 150), new Vector2(640, 560), new Vector2(0, 1));
            var scroll = list.gameObject.AddComponent<ScrollRect>();
            list.gameObject.AddComponent<ScrollToSelected>();

            var viewport = NewRect("Viewport", list);
            Stretch(viewport);
            viewport.gameObject.AddComponent<RectMask2D>();

            var content = NewRect("Content", viewport);
            Place(content, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, new Vector2(0, 0), new Vector2(0.5f, 1));
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 8;
            layout.padding = new RectOffset(0, 0, 4, 4);
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.inertia = false;
            scroll.scrollSensitivity = 30;
            return content;
        }

        private static void BuildHints(Transform root)
        {
            var hints = (RectTransform)root.Find("ControlHints");
            hints.sizeDelta = new Vector2(1728, hints.sizeDelta.y);
            var startHint = hints.Find("BrowseHint");
            var addHint = hints.Find("SelectHint");
            var backHint = hints.Find("BackHint");
            var saveHint = Object.Instantiate(addHint.gameObject, hints).transform;
            var removeHint = Object.Instantiate(addHint.gameObject, hints).transform;

            SetHint(startHint, "StartHint", "<size=125%>[Input:UI/Submit]</size> Start");
            SetHint(addHint, "AddMoreHint", "<size=125%>[Input:UI/AddMore]</size> Add More");
            SetHint(saveHint, "SaveHint", "<size=125%>[Input:UI/Save]</size> Save");
            SetHint(removeHint, "RemoveHint", "<size=125%>[Input:UI/Remove]</size> Remove");
            // Kept until the keyboard's hint has been copied from it; BuildPlaylistScene removes it afterwards.
            SetHint(backHint, "CancelHint", "<size=125%>[Input:UI/Cancel]</size> Cancel");
            startHint.SetSiblingIndex(0);
            addHint.SetSiblingIndex(1);
            saveHint.SetSiblingIndex(2);
            removeHint.SetSiblingIndex(3);
            backHint.SetSiblingIndex(4);
        }

        private static void BuildKeyboard(Transform canvas, TMP_Text titleSource, Transform plateSource, TMP_Text counterSource,
            Transform hintSource, RectTransform frameSource, GameModeSelectButton keyPrefab)
        {
            var keyboardRoot = NewRect("NameEntry", canvas);
            Stretch(keyboardRoot);
            keyboardRoot.SetAsLastSibling();
            var keyboard = keyboardRoot.gameObject.AddComponent<OnScreenKeyboard>();

            var panel = NewRect("Panel", keyboardRoot);
            Stretch(panel);
            var dim = panel.gameObject.AddComponent<Image>();
            var dimColor = Superficial35Palette.Black;
            dimColor.a = 0.85f;
            dim.color = dimColor;

            var box = NewRect("Box", panel);
            Place(box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1120, 640));
            var fill = box.gameObject.AddComponent<Image>();
            fill.color = Superficial35Palette.Ink;
            var frame = Object.Instantiate(frameSource.gameObject, box).GetComponent<RectTransform>();
            frame.name = "Frame";
            foreach (Transform child in frame)
                Object.DestroyImmediate(child.gameObject);
            Stretch(frame);

            var title = Object.Instantiate(titleSource.gameObject, box).GetComponent<TMP_Text>();
            title.name = "Title";
            Place((RectTransform)title.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(32, -24), new Vector2(1056, 40), new Vector2(0, 1));
            title.text = "Name Playlist";

            var plate = Object.Instantiate(plateSource.gameObject, box).GetComponent<RectTransform>();
            plate.name = "Field";
            Place(plate, new Vector2(0, 1), new Vector2(0, 1), new Vector2(32, -72), new Vector2(1056, 96), new Vector2(0, 1));
            var field = plate.GetComponentInChildren<TMP_Text>(true);
            field.text = string.Empty;

            var counter = Object.Instantiate(counterSource.gameObject, box).GetComponent<TMP_Text>();
            counter.name = "Counter";
            Place((RectTransform)counter.transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-32, -172), new Vector2(300, 32), new Vector2(1, 1));
            counter.text = string.Empty;

            var keys = NewRect("Keys", box);
            Place(keys, new Vector2(0, 1), new Vector2(0, 1), new Vector2(32, -212), new Vector2(1056, 280), new Vector2(0, 1));
            var grid = keys.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(98, 64);
            grid.spacing = new Vector2(8, 8);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 10;
            grid.childAlignment = TextAnchor.UpperCenter;

            var actions = NewRect("Actions", box);
            Place(actions, new Vector2(0, 1), new Vector2(0, 1), new Vector2(32, -500), new Vector2(1056, 64), new Vector2(0, 1));
            var row = actions.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.spacing = 8;
            row.childControlWidth = true;
            row.childControlHeight = true;
            row.childForceExpandWidth = true;
            row.childForceExpandHeight = true;

            var hint = Object.Instantiate(hintSource.gameObject, box).transform;
            SetHint(hint, "Hints", "<size=125%>[Input:UI/AddMore]</size> Delete   <size=125%>[Input:UI/Save]</size> Space   <size=125%>[Input:UI/Cancel]</size> Cancel");
            Place((RectTransform)hint, new Vector2(0, 0), new Vector2(0, 0), new Vector2(32, 16), new Vector2(1056, 52), new Vector2(0, 0));

            var so = new SerializedObject(keyboard);
            Set(so, "panel", panel.gameObject);
            Set(so, "title", title);
            Set(so, "field", field);
            Set(so, "counter", counter);
            Set(so, "keyPrefab", keyPrefab);
            Set(so, "keyGrid", keys);
            Set(so, "actionRow", actions);
            Set(so, "backspaceAction", ActionReference("UI/AddMore"));
            Set(so, "spaceAction", ActionReference("UI/Save"));
            so.ApplyModifiedPropertiesWithoutUndo();
            panel.gameObject.SetActive(false);
        }

        private static void WireMapSelect(StringBuilder log)
        {
            var scene = EditorSceneManager.OpenScene(SourceScene, OpenSceneMode.Single);
            var mapSelect = Object.FindAnyObjectByType<MapSelectController>(FindObjectsInactive.Include);
            var next = new SerializedObject(mapSelect).FindProperty("next").objectReferenceValue as SceneTransitionTrigger;
            Undo.RecordObject(next, "Retarget Map Select");
            next.NextScene = new SceneReference(AssetDatabase.AssetPathToGUID(TargetScene));
            EditorUtility.SetDirty(next);
            EditorSceneManager.SaveScene(scene);
            log.AppendLine($"Map Select now continues to {TargetScene}");
        }

        private static void WireGameModeSelect(StringBuilder log)
        {
            var scene = EditorSceneManager.OpenScene(GameModeSelectScene, OpenSceneMode.Single);
            var progress = Object.FindAnyObjectByType<GameModeMenuProgress>(FindObjectsInactive.Include);
            var so = new SerializedObject(progress);
            var next = so.FindProperty("next").objectReferenceValue as SceneTransitionTrigger;
            var existing = so.FindProperty("backToPlaylist").objectReferenceValue as SceneTransitionTrigger;
            var trigger = existing != null ? existing : new GameObject("TransitionPlaylist").AddComponent<SceneTransitionTrigger>();
            trigger.NextScene = new SceneReference(AssetDatabase.AssetPathToGUID(TargetScene));
            if (next != null) {
                var triggerSo = new SerializedObject(trigger);
                triggerSo.FindProperty("curtainMaterial").objectReferenceValue = new SerializedObject(next).FindProperty("curtainMaterial").objectReferenceValue;
                triggerSo.ApplyModifiedPropertiesWithoutUndo();
            }
            so.FindProperty("backToPlaylist").objectReferenceValue = trigger;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(trigger);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            log.AppendLine("Game Mode Select's Cancel returns to the playlist while it has entries");
        }

        private static void AddToBuildSettings(StringBuilder log)
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.Any(s => s.path == TargetScene))
                return;
            int index = scenes.FindIndex(s => s.path == SourceScene);
            scenes.Insert(index < 0 ? scenes.Count : index + 1, new EditorBuildSettingsScene(TargetScene, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            log.AppendLine($"Added {TargetScene} to the build scene list");
        }

        private static T LoadPrefabComponent<T>(string path) where T : Component
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            return prefab != null ? prefab.GetComponent<T>() : null;
        }

        private static InputActionReference ActionReference(string path)
            => AssetDatabase.LoadAllAssetsAtPath(InputActions).OfType<InputActionReference>()
                .FirstOrDefault(r => r.action != null && $"{r.action.actionMap.name}/{r.action.name}" == path);

        private static void SetHint(Transform hint, string name, string template)
        {
            hint.name = name;
            var glyph = hint.GetComponent<EventSystemGlyphText>();
            var so = new SerializedObject(glyph);
            so.FindProperty("templateText").boxedValue = LocalizedTextAuthoring.UiEntry($"PlaylistMenu.{name}", template);
            so.ApplyModifiedPropertiesWithoutUndo();
            glyph.Refresh();
        }

        private static void Set(SerializedObject so, string property, Object value)
        {
            var p = so.FindProperty(property);
            if (p == null)
                throw new System.ArgumentException($"{so.targetObject.GetType().Name} has no '{property}'.");
            p.objectReferenceValue = value;
        }

        private static void DestroyChild(Transform root, string path)
        {
            var child = root.Find(path);
            if (child != null)
                Object.DestroyImmediate(child.gameObject);
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.zero;
        }

        private static void Place(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size, Vector2? pivot = null)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot ?? anchorMin;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }
    }
}
