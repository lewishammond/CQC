using System.Linq;
using System.Text;
using CQC.Editor.Localization;
using CQC.Game.GameModes;
using CQC.Game.UI.InputGlyphs;
using CQC.Game.UI.Palette;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CQC.Game.Menu.GameModeSelect.Editor
{
    /// <summary>
    /// Adds the rules dialog to the Game Mode Select scene in the menu's style (button rows, header font, hint glyphs),
    /// adds its Y / R hint to the control bar, creates the UI string table entries it and the built-in rules use, and
    /// saves every game mode implementation so required rules are written into the assets. Re-running rebuilds the
    /// dialog.
    /// </summary>
    public static class GameModeRulesDialogBuilder
    {
        private const string TargetScene = "Assets/Scenes/Menu/GameModeSelect.unity";
        private const string ButtonPrefab = "Assets/Prefabs/Menu/GameModeSelectButton.prefab";
        private const string InputActions = "Assets/CQC.inputactions";
        private const string DialogName = "RulesDialog";
        private const string OpenHintName = "RulesHint";

        [MenuItem("CQC/Scene Builders/Game Mode Rules Dialog", priority = 301)]
        public static void BuildMenuItem() => Debug.Log(Build());

        public static string Build()
        {
            var log = new StringBuilder("[GameModeRulesDialogBuilder]\n");
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return "[GameModeRulesDialogBuilder] Exit Play Mode first.";
            for (int i = 0; i < EditorSceneManager.sceneCount; i++) {
                var open = EditorSceneManager.GetSceneAt(i);
                if (open.isDirty && open.path != TargetScene)
                    return "[GameModeRulesDialogBuilder] Save or discard the open scenes first.";
            }

            AddRuleEntries(log);
            SaveImplementations(log);

            var scene = EditorSceneManager.OpenScene(TargetScene, OpenSceneMode.Single);
            UseProjectUiActions(log);
            BuildDialog(log);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            log.AppendLine($"Built {TargetScene}");
            return log.ToString();
        }

        // Labels the built-in rules point at by key; new rules add their own entries.
        private static void AddRuleEntries(StringBuilder log)
        {
            LocalizedTextAuthoring.UiEntry("Rules.TimeLimit", "Time Limit");
            LocalizedTextAuthoring.UiEntry("Rules.KillLimit", "Kill Limit");
            log.AppendLine("Rule labels in the UI table");
        }

        // Loading runs OnValidate, which adds [RequireMatchRule] rules; saving keeps them.
        private static void SaveImplementations(StringBuilder log)
        {
            foreach (string guid in AssetDatabase.FindAssets($"t:{nameof(AbstractGameModeImplementation)}")) {
                var implementation = AssetDatabase.LoadAssetAtPath<AbstractGameModeImplementation>(AssetDatabase.GUIDToAssetPath(guid));
                if (implementation == null)
                    continue;
                EditorUtility.SetDirty(implementation);
                log.AppendLine($"Saved {implementation.name}");
            }
            AssetDatabase.SaveAssets();
        }

        // The scene shipped with the package's DefaultInputActions; the other menus drive UI from CQC.inputactions,
        // which has Previous/Next and EditRules, so the hint glyphs resolve and match. Each module action is swapped
        // for the same-named one in the project asset.
        private static void UseProjectUiActions(StringBuilder log)
        {
            var module = Object.FindAnyObjectByType<UnityEngine.InputSystem.UI.InputSystemUIInputModule>(FindObjectsInactive.Include);
            var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActions);
            if (module == null || asset == null || module.actionsAsset == asset)
                return;

            var so = new SerializedObject(module);
            var property = so.GetIterator();
            while (property.NextVisible(true)) {
                if (property.propertyType != SerializedPropertyType.ObjectReference
                    || property.objectReferenceValue is not InputActionReference current || current.action == null)
                    continue;
                property.objectReferenceValue = ActionReference($"{current.action.actionMap.name}/{current.action.name}");
            }
            so.FindProperty("m_ActionsAsset").objectReferenceValue = asset;
            so.ApplyModifiedPropertiesWithoutUndo();
            log.AppendLine("EventSystem now uses CQC.inputactions");
        }

        private static void BuildDialog(StringBuilder log)
        {
            var canvas = GameObject.Find("Canvas").transform;
            var existing = canvas.Find(DialogName);
            if (existing != null)
                Object.DestroyImmediate(existing.gameObject);

            var header = canvas.GetComponentsInChildren<TMP_Text>(true).First(t => t.name == "Header");
            var hints = canvas.GetComponentsInChildren<Transform>(true).First(t => t.name == "ControlHints");
            var startHint = hints.Find("StartHint");
            var rowPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ButtonPrefab).GetComponent<GameModeSelectButton>();
            var plateSource = new SerializedObject(rowPrefab).FindProperty("background").objectReferenceValue as Image;

            // Full-screen root on top of the menu; its Dim blocks the pointer from the mode list while open.
            var root = NewRect(DialogName, canvas);
            Stretch(root);
            root.SetAsLastSibling();
            var dialog = NewRect("Dialog", root);
            Stretch(dialog);
            var dim = dialog.gameObject.AddComponent<Image>();
            var dimColor = Superficial35Palette.Black;
            dimColor.a = 0.8f;
            dim.color = dimColor;

            var panel = NewRect("Panel", dialog);
            Place(panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1100, 760), new Vector2(0.5f, 0.5f));
            var panelImage = panel.gameObject.AddComponent<Image>();
            if (plateSource != null) {
                panelImage.sprite = plateSource.sprite;
                panelImage.type = plateSource.type;
                panelImage.pixelsPerUnitMultiplier = plateSource.pixelsPerUnitMultiplier;
            }
            panelImage.color = Superficial35Palette.Ink;
            panelImage.raycastTarget = false;

            var title = CloneText(header, panel, "Title", "Deathmatch Rules");
            title.alignment = TextAlignmentOptions.Center;
            Place((RectTransform)title.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -40), new Vector2(-80, 72), new Vector2(0.5f, 1));

            var rows = NewRect("Rows", panel);
            Stretch(rows);
            rows.offsetMin = new Vector2(60, 140);
            rows.offsetMax = new Vector2(-60, -140);
            var layout = rows.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 16;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childForceExpandWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandHeight = false;

            var dialogHints = NewRect("ControlHints", panel);
            Place(dialogHints, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 40), new Vector2(-80, 56), new Vector2(0.5f, 0));
            var hintLayout = dialogHints.gameObject.AddComponent<HorizontalLayoutGroup>();
            hintLayout.spacing = 48;
            hintLayout.childAlignment = TextAnchor.MiddleCenter;
            hintLayout.childControlWidth = true;
            hintLayout.childControlHeight = true;
            hintLayout.childForceExpandWidth = false;
            CloneHint(startHint, dialogHints, "ChangeHint", "Rules.ChangeHint",
                "<size=125%>[Input:UI/Previous]</size><size=125%>[Input:UI/Next]</size> Change");
            CloneHint(startHint, dialogHints, "DoneHint", "Rules.DoneHint", "<size=125%>[Input:UI/Submit]</size> Done");
            CloneHint(startHint, dialogHints, "ResetHint", "Rules.ResetHint", "<size=125%>[Input:UI/ResetRules]</size> Reset");
            CloneHint(startHint, dialogHints, "DiscardHint", "Rules.DiscardHint", "<size=125%>[Input:UI/Cancel]</size> Discard");

            // Y / R hint at the right end of the details title row, beside the mode it edits. The control bar has no
            // room: a third hint there runs into the description column.
            var detailsTitle = (RectTransform)canvas.GetComponentInChildren<GameModeDetailsPanel>(true)
                .GetComponentsInChildren<TMP_Text>(true).First(t => t.name == "Title").transform;
            bool titleMadeRoom = false;
            foreach (var old in canvas.GetComponentsInChildren<Transform>(true).Where(t => t.name == OpenHintName).ToArray()) {
                titleMadeRoom |= old.parent == detailsTitle.parent;
                Object.DestroyImmediate(old.gameObject);
            }
            var openHint = CloneHint(startHint, detailsTitle.parent, OpenHintName, "Rules.OpenHint", "<size=125%>[Input:UI/EditRules]</size> Rules");
            var openHintRect = (RectTransform)openHint;
            const float openHintWidth = 220f;
            // Right edge flush with the banner image above; vertically on the title row. Measured from the banner rather
            // than the title, which is narrowed for the hint below.
            var titleRowParent = (RectTransform)detailsTitle.parent;
            var banner = canvas.GetComponentInChildren<GameModeDetailsPanel>(true).GetComponentsInChildren<RectTransform>(true)
                .First(t => t.name == "Banner");
            var bannerCorners = new Vector3[4];
            banner.GetWorldCorners(bannerCorners);
            float bannerRight = titleRowParent.InverseTransformPoint(bannerCorners[2]).x;
            openHintRect.anchorMin = new Vector2(titleRowParent.pivot.x, detailsTitle.anchorMin.y);
            openHintRect.anchorMax = new Vector2(titleRowParent.pivot.x, detailsTitle.anchorMax.y);
            openHintRect.pivot = new Vector2(1f, detailsTitle.pivot.y);
            openHintRect.anchoredPosition = new Vector2(bannerRight, detailsTitle.anchoredPosition.y);
            openHintRect.sizeDelta = new Vector2(openHintWidth, detailsTitle.sizeDelta.y);
            if (openHint.TryGetComponent(out TMP_Text openHintText))
                openHintText.alignment = TextAlignmentOptions.Right;
            if (openHint.TryGetComponent(out LayoutElement openHintLayout))
                openHintLayout.ignoreLayout = true;
            // Narrow the title so long mode names stop short of the hint (once; re-runs find the hint already there).
            if (!titleMadeRoom) {
                if (detailsTitle.parent.TryGetComponent(out HorizontalOrVerticalLayoutGroup titleRow))
                    titleRow.padding.right += (int)openHintWidth + 24;
                else
                    detailsTitle.offsetMax -= new Vector2(openHintWidth + 24f, 0f);
            }

            var controller = root.gameObject.AddComponent<GameModeRulesDialog>();
            var so = new SerializedObject(controller);
            Set(so, "registry", AssetDatabase.FindAssets($"t:{nameof(GameModeImplementationRegistry)}")
                .Select(g => AssetDatabase.LoadAssetAtPath<GameModeImplementationRegistry>(AssetDatabase.GUIDToAssetPath(g)))
                .FirstOrDefault());
            Set(so, "editRulesAction", ActionReference("UI/EditRules"));
            Set(so, "resetAction", ActionReference("UI/ResetRules"));
            so.FindProperty("unlimitedText").boxedValue = LocalizedTextAuthoring.UiEntry("Rules.Unlimited", "Unlimited");
            Set(so, "dialog", dialog.gameObject);
            Set(so, "title", title);
            so.FindProperty("titleFormatText").boxedValue = LocalizedTextAuthoring.UiEntry("Rules.TitleFormat", "{0} Rules");
            Set(so, "rowPrefab", rowPrefab);
            Set(so, "rowParent", rows);
            Set(so, "openHint", openHint.gameObject);

            // The mode list ignores the pointer while the dialog is open.
            var populator = Object.FindAnyObjectByType<GamemodePopulator>(FindObjectsInactive.Include);
            // The buttons' parent, not the populator, which may sit higher up (e.g. on the canvas) above the dialog.
            var listContent = (Transform)new SerializedObject(populator).FindProperty("Transform").objectReferenceValue;
            var listGroup = listContent.TryGetComponent(out CanvasGroup existingGroup)
                ? existingGroup
                : listContent.gameObject.AddComponent<CanvasGroup>();
            var locked = so.FindProperty("lockedWhileOpen");
            locked.arraySize = 1;
            locked.GetArrayElementAtIndex(0).objectReferenceValue = listGroup;
            so.ApplyModifiedPropertiesWithoutUndo();

            dialog.gameObject.SetActive(false);
            log.AppendLine("Rules dialog built");
        }

        private static Transform CloneHint(Transform source, Transform parent, string name, string key, string template)
        {
            var hint = Object.Instantiate(source.gameObject, parent).transform;
            hint.name = name;
            var glyph = hint.GetComponent<EventSystemGlyphText>();
            var so = new SerializedObject(glyph);
            so.FindProperty("templateText").boxedValue = LocalizedTextAuthoring.UiEntry($"GameModeSelect.{key}", template);
            so.ApplyModifiedPropertiesWithoutUndo();
            glyph.Refresh();
            return hint;
        }

        // A fresh text with the source's font, material, size and colour, so it matches the menu's type styles.
        private static TMP_Text CloneText(TMP_Text source, Transform parent, string name, string text)
        {
            var rect = NewRect(name, parent);
            var copy = rect.gameObject.AddComponent<TextMeshProUGUI>();
            copy.font = source.font;
            copy.fontSharedMaterial = source.fontSharedMaterial;
            copy.fontSize = source.fontSize;
            copy.fontStyle = source.fontStyle;
            copy.characterSpacing = source.characterSpacing;
            copy.color = source.color;
            copy.textWrappingMode = TextWrappingModes.NoWrap;
            copy.raycastTarget = false;
            copy.text = text;
            return copy;
        }

        private static InputActionReference ActionReference(string path)
            => AssetDatabase.LoadAllAssetsAtPath(InputActions).OfType<InputActionReference>()
                .FirstOrDefault(r => r.action != null && $"{r.action.actionMap.name}/{r.action.name}" == path);

        private static void Set(SerializedObject so, string property, Object value)
        {
            var p = so.FindProperty(property);
            if (p == null)
                throw new System.ArgumentException($"{so.targetObject.GetType().Name} has no '{property}'.");
            p.objectReferenceValue = value;
        }

        private static void Place(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size, Vector2 pivot)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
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
    }
}
