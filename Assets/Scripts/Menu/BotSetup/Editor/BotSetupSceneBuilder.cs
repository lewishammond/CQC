using System.Linq;
using System.Text;
using CQC.Game.Menu.GameModeSelect;
using CQC.Game.Menu.PlayerJoin;
using CQC.Game.Menu.PlaylistMenu;
using CQC.Game.Menu.Transitions;
using CQC.Game.Player.Names;
using CQC.Game.UI.InputGlyphs;
using Eflatun.SceneReference;
using TMPro;
using CQC.Editor.Localization;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CQC.Game.Menu.BotSetup.Editor
{
    /// <summary>
    /// Builds the Bot Setup scene from the Playlist menu so it shares its background, plates, rows, fonts and hint
    /// glyphs, then wires the flow: Join (as soon as everyone is ready) → Bot Setup → Loading, and Bot Setup's Cancel
    /// back to Join. Re-running rebuilds
    /// the scene from scratch.
    /// </summary>
    public static class BotSetupSceneBuilder
    {
        private const string SourceScene = "Assets/Scenes/Menu/PlaylistMenu.unity";
        private const string TargetScene = "Assets/Scenes/Menu/BotSetup.unity";
        private const string JoinScene = "Assets/Scenes/Menu/JoinMenu.unity";
        private const string LoadingScene = "Assets/Scenes/LoadingScene.unity";
        private const string ButtonPrefab = "Assets/Prefabs/Menu/GameModeSelectButton.prefab";
        private const string InputActions = "Assets/CQC.inputactions";
        private const string NamesRegistry = "Assets/Data/Players/DefaultNamesSet.asset";

        [MenuItem("CQC/Scene Builders/Bot Setup", priority = 302)]
        public static void BuildMenuItem() => Debug.Log(Build());

        public static string Build()
        {
            var log = new StringBuilder("[BotSetupSceneBuilder]\n");
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return "[BotSetupSceneBuilder] Exit Play Mode first.";
            for (int i = 0; i < EditorSceneManager.sceneCount; i++) {
                var open = EditorSceneManager.GetSceneAt(i);
                if (open.isDirty && open.path != TargetScene)
                    return "[BotSetupSceneBuilder] Save or discard the open scenes first.";
            }

            // Overwritten in place rather than deleted and copied, so the scene keeps its GUID and every
            // SceneReference to it (Join) stays valid.
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(TargetScene) != null) {
                System.IO.File.Copy(SourceScene, TargetScene, true);
                AssetDatabase.ImportAsset(TargetScene, ImportAssetOptions.ForceUpdate);
            } else {
                AssetDatabase.CopyAsset(SourceScene, TargetScene);
            }
            var scene = EditorSceneManager.OpenScene(TargetScene, OpenSceneMode.Single);
            var curtain = BuildBotSetupScene(log);
            EditorSceneManager.SaveScene(scene);
            log.AppendLine($"Built {TargetScene}");

            AddToBuildSettings(log);
            // SceneReference resolves GUIDs through a generated map that doesn't know the new scene yet.
            Eflatun.SceneReference.Editor.SceneDataMapsGenerator.Run(false);
            WireJoinMenu(curtain, log);

            EditorSceneManager.OpenScene(TargetScene, OpenSceneMode.Single);
            return log.ToString();
        }

        /// <summary>Builds the screen; returns the curtain material its transitions use, for Join's to match.</summary>
        private static Material BuildBotSetupScene(StringBuilder log)
        {
            var canvas = GameObject.Find("Canvas").transform;
            var root = canvas.Find("PlaylistMenu");
            var playlist = root.GetComponent<PlaylistMenuController>();
            var playlistSo = new SerializedObject(playlist);
            var start = playlistSo.FindProperty("start").objectReferenceValue as SceneTransitionTrigger;
            var back = playlistSo.FindProperty("gameModeSelect").objectReferenceValue as SceneTransitionTrigger;
            Object.DestroyImmediate(playlist);
            DestroyChild(canvas, "NameEntry");
            root.name = "BotSetup";
            start.name = "TransitionLoading";
            start.NextScene = new SceneReference(AssetDatabase.AssetPathToGUID(LoadingScene));
            back.name = "TransitionJoin";
            back.NextScene = new SceneReference(AssetDatabase.AssetPathToGUID(JoinScene));

            root.Find("Header").GetComponent<TMP_Text>().text = "Match Settings";

            // Info panel: plate = screen title, description = what to do (or the bots still needed), chip = players
            // the playlist allows.
            var info = root.Find("Info");
            var plate = info.Find("PlaylistName");
            plate.name = "Title";
            plate.GetComponentInChildren<TMP_Text>(true).text = "Match Settings";
            var plateImage = plate.GetComponent<Image>();
            var summary = info.Find("MatchCount").GetComponent<TMP_Text>();
            summary.name = "Summary";
            var players = info.Find("ChipRow/PlayersChip").GetComponentInChildren<TMP_Text>(true);

            // The preview frame becomes the match roster: a title strip and a card per slot.
            DestroyChild(root, "Preview");
            var frame = (RectTransform)root.Find("PreviewFrame");
            frame.name = "RosterFrame";
            var header = root.Find("Header").GetComponent<TMP_Text>();
            var rosterTitle = CloneText(header, frame, "RosterTitle", "Match Roster");
            Place((RectTransform)rosterTitle.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -28), new Vector2(-80, 40), new Vector2(0, 1));
            var slotCount = CloneText(header, frame, "SlotCount", "0 / 4");
            slotCount.alignment = TextAlignmentOptions.Right;
            Place((RectTransform)slotCount.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(-40, -28), new Vector2(-80, 40), new Vector2(1, 1));

            var grid = NewRect("Slots", frame);
            Stretch(grid);
            grid.offsetMin = new Vector2(40, 40);
            grid.offsetMax = new Vector2(-40, -88);
            var layout = grid.gameObject.AddComponent<GridLayoutGroup>();
            layout.cellSize = new Vector2(484, 225);
            layout.spacing = new Vector2(24, 24);
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = 2;
            layout.childAlignment = TextAnchor.UpperLeft;

            var position = root.Find("Position").GetComponent<TMP_Text>();
            var slotTemplate = BuildSlotTemplate(grid, plateImage, plate.GetComponentInChildren<TMP_Text>(true), header, summary);
            Object.DestroyImmediate(position.gameObject);
            DestroyChild(root, "Status");

            BuildHints(root);

            var controller = root.gameObject.AddComponent<BotSetupController>();
            var so = new SerializedObject(controller);
            Set(so, "rowPrefab", LoadPrefabComponent<GameModeSelectButton>(ButtonPrefab));
            Set(so, "rowParent", root.Find("Entries/Viewport/Content"));
            Set(so, "slotTemplate", slotTemplate);
            Set(so, "slotParent", grid);
            Set(so, "slotCount", slotCount);
            Set(so, "summary", summary);
            Set(so, "players", players);
            so.FindProperty("pilotPlate").colorValue = plateImage.color;
            Set(so, "start", start);
            Set(so, "back", back);
            var hints = root.Find("ControlHints");
            var changeHint = hints.Find("ChangeHint").GetComponent<EventSystemGlyphText>();
            Set(so, "selectHint", hints.Find("SelectHint").GetComponent<EventSystemGlyphText>());
            Set(so, "changeHint", changeHint);
            Set(so, "backHint", hints.Find("BackHint").GetComponent<EventSystemGlyphText>());
            Set(so, "editRosterAction", ActionReference("UI/NextTab"));

            // RB hint beside the Match Roster title, sized to the title.
            var rosterHint = Object.Instantiate(changeHint.gameObject, frame).GetComponent<EventSystemGlyphText>();
            rosterHint.name = "RosterHint";
            var rosterHintText = rosterHint.GetComponent<TMP_Text>();
            rosterHintText.enableAutoSizing = false;
            rosterHintText.fontSize = rosterTitle.fontSize;
            rosterHintText.alignment = TextAlignmentOptions.Left;
            Place((RectTransform)rosterHint.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(300, -24), new Vector2(420, 48), new Vector2(0, 1));
            SetHint(rosterHint.transform, "RosterHint", "<size=125%>[Input:UI/NextTab]</size> Edit");
            Set(so, "rosterHint", rosterHint);

            // Why the match can't start, under the roster; hidden while it can.
            var blocked = CloneText(summary, root, "BlockedMessage", string.Empty);
            Place((RectTransform)blocked.transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-88, -772), new Vector2(1072, 44), new Vector2(1, 1));
            blocked.gameObject.SetActive(false);
            Set(so, "blockedMessage", blocked);
            Set(so, "botNames", AssetDatabase.LoadAssetAtPath<DefaultNamesRegistry>(NamesRegistry));
            so.ApplyModifiedPropertiesWithoutUndo();
            log.AppendLine("Bot Setup screen built");
            return new SerializedObject(back).FindProperty("curtainMaterial").objectReferenceValue as Material;
        }

        // A slot card in the menu's plate style: tag (P1 / BOT / OPEN) over the name and a detail line, with a colour
        // strip down the left edge.
        private static BotSetupSlot BuildSlotTemplate(Transform parent, Image plateSource, TMP_Text titleSource,
            TMP_Text tagSource, TMP_Text detailSource)
        {
            var card = NewRect("SlotTemplate", parent);
            var plate = card.gameObject.AddComponent<Image>();
            plate.sprite = plateSource.sprite;
            plate.type = plateSource.type;
            plate.pixelsPerUnitMultiplier = plateSource.pixelsPerUnitMultiplier;
            plate.color = plateSource.color;
            plate.raycastTarget = false;
            // Only fades open slots; bot slots stay selectable for their difficulty.
            var group = card.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;

            var accent = NewRect("Accent", card);
            Place(accent, new Vector2(0, 0), new Vector2(0, 1), new Vector2(12, 0), new Vector2(12, -24), new Vector2(0, 0.5f));
            var accentImage = accent.gameObject.AddComponent<Image>();
            accentImage.sprite = plateSource.sprite;
            accentImage.type = plateSource.type;
            accentImage.pixelsPerUnitMultiplier = plateSource.pixelsPerUnitMultiplier;
            accentImage.raycastTarget = false;

            var tag = CloneText(tagSource, card, "Tag", "P1");
            Place((RectTransform)tag.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(44, -24), new Vector2(-68, 36), new Vector2(0, 1));
            var title = CloneText(titleSource, card, "Name", "Pilot");
            title.enableAutoSizing = true;
            title.fontSizeMin = 28;
            title.fontSizeMax = 52;
            title.alignment = TextAlignmentOptions.Left;
            title.overflowMode = TextOverflowModes.Ellipsis;
            Place((RectTransform)title.transform, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(44, 4), new Vector2(-68, 64), new Vector2(0, 0.5f));
            var detail = CloneText(detailSource, card, "Detail", "Ship");
            detail.alignment = TextAlignmentOptions.Left;
            Place((RectTransform)detail.transform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(44, 24), new Vector2(-68, 40), new Vector2(0, 0));

            var slot = card.gameObject.AddComponent<BotSetupSlot>();
            var so = new SerializedObject(slot);
            Set(so, "plate", plate);
            Set(so, "accent", accentImage);
            Set(so, "tagLabel", tag);
            Set(so, "title", title);
            Set(so, "detail", detail);
            Set(so, "group", group);
            so.ApplyModifiedPropertiesWithoutUndo();
            return slot;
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
            copy.alignment = TextAlignmentOptions.Left;
            copy.textWrappingMode = TextWrappingModes.NoWrap;
            copy.raycastTarget = false;
            copy.text = text;
            return copy;
        }

        private static void Place(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size, Vector2? pivot = null)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot ?? anchorMin;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static void BuildHints(Transform root)
        {
            var hints = root.Find("ControlHints");
            SetHint(hints.Find("StartHint"), "SelectHint", "<size=125%>[Input:UI/Submit]</size> Select");
            SetHint(hints.Find("AddMoreHint"), "ChangeHint", "<size=125%>[Input:UI/Previous]</size><size=125%>[Input:UI/Next]</size> Change");
            SetHint(hints.Find("SaveHint"), "BackHint", "<size=125%>[Input:UI/Cancel]</size> Back");
            DestroyChild(hints, "RemoveHint");
        }

        // Join moves on with the same curtain wipe as the other menus the moment everyone is ready; the old ready
        // countdown and its canvas are removed.
        private static void WireJoinMenu(Material curtain, StringBuilder log)
        {
            var scene = EditorSceneManager.OpenScene(JoinScene, OpenSceneMode.Single);
            var countdown = GameObject.Find("EveryoneIsReadyCanvas");
            if (countdown != null) {
                Object.DestroyImmediate(countdown);
                log.AppendLine("Removed the ready countdown");
            }

            var transition = Object.FindAnyObjectByType<EveryoneReadyTransition>(FindObjectsInactive.Include);
            var host = transition != null ? transition.gameObject : GameObject.Find("LoadingStarter");
            if (host == null)
                host = new GameObject("BotSetupTransition");
            host.name = "BotSetupTransition";
            // The old LoadingScreenStarter's script is gone; drop the empty component it left.
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(host);

            if (!host.TryGetComponent(out SceneTransitionTrigger trigger))
                trigger = host.AddComponent<SceneTransitionTrigger>();
            trigger.NextScene = new SceneReference(AssetDatabase.AssetPathToGUID(TargetScene));
            var triggerSo = new SerializedObject(trigger);
            triggerSo.FindProperty("curtainMaterial").objectReferenceValue = curtain;
            triggerSo.ApplyModifiedPropertiesWithoutUndo();

            if (transition == null)
                transition = host.AddComponent<EveryoneReadyTransition>();
            transition.ReadyManager = Object.FindAnyObjectByType<PlayerReadyManager>(FindObjectsInactive.Include);
            transition.Next = trigger;
            EditorUtility.SetDirty(trigger);
            EditorUtility.SetDirty(transition);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            log.AppendLine($"Join now wipes to {TargetScene} once everyone is ready");
        }

        private static void AddToBuildSettings(StringBuilder log)
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.Any(s => s.path == TargetScene))
                return;
            int index = scenes.FindIndex(s => s.path == JoinScene);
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
            so.FindProperty("templateText").boxedValue = LocalizedTextAuthoring.UiEntry($"BotSetup.{name}", template);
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
    }
}
