using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CQC.Game.Arena;
using CQC.Game.GameModes;
using CQC.Game.Loading.Editor;
using CQC.Game.Maps;
using CQC.Game.Props;
using CQC.Game.ShipSpawner;
using CQC.Game.UI.Palette;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace CQC.Game.Levels.Editor
{
    /// <summary>
    /// The Level Editor: a prop palette with drop-in art, switches for how each prop breaks, moves and is lit,
    /// Scene-view brushes, and live checks for the open level. Every button calls <see cref="LevelEditorApi"/>.
    /// </summary>
    [NoAutoStaticsCleanup]
    public sealed class LevelEditorWindow : EditorWindow
    {
        /// <summary>The window's parts, so a change only rebuilds what shows it.</summary>
        [Flags]
        private enum Part
        {
            None = 0,
            Header = 1,
            Setup = 2,
            Palette = 4,
            PropType = 8,
            Brush = 16,
            Selection = 32,
            Checks = 64,
            Spawners = 128,
            Objectives = 256,
            Level = Header | Setup | PropType | Selection | Checks | Spawners | Objectives,
            All = ~0,
        }

        private VisualElement m_Header, m_Setup, m_PaletteBody, m_PropType, m_Brush, m_Selection, m_Level, m_Spawners, m_Objectives;
        private VisualElement m_TabBar;
        private readonly VisualElement[] m_Pages = new VisualElement[4];
        private readonly VisualElement[] m_Sections = new VisualElement[9];
        private IVisualElementScheduledItem m_PendingRefresh, m_PendingLivePreview;
        private Texture2D m_LivePreview;
        private Part m_Dirty;
        private string m_Search = string.Empty;
        private bool m_ShowNewPlaceholder;

        private static LevelEditorState State => LevelEditorState.instance;

        [MenuItem("CQC/Windows/Level Editor", priority = 20)]
        public static void Open()
        {
            var window = GetWindow<LevelEditorWindow>();
            window.titleContent = new GUIContent("Level Editor", EditorGUIUtility.IconContent("Grid.PaintTool").image);
            window.minSize = new Vector2(320f, 400f);
        }

        private void OnEnable()
        {
            LevelEditorApi.Changed += QueueRefresh;
            Selection.selectionChanged += OnSelectionChanged;
            EditorApplication.hierarchyChanged += OnHierarchyChanged;
            Undo.undoRedoPerformed += QueueRefresh;
            EditorSceneManager.activeSceneChangedInEditMode += OnActiveSceneChanged;
            ObjectChangeEvents.changesPublished += OnChangesPublished;
            SceneView.duringSceneGui += OnSceneGUI;
        }

        private void OnDisable()
        {
            ObjectChangeEvents.changesPublished -= OnChangesPublished;
            SceneView.duringSceneGui -= OnSceneGUI;
            if (m_LivePreview != null)
                DestroyImmediate(m_LivePreview);
            m_LivePreview = null;
            LevelEditorApi.Changed -= QueueRefresh;
            Selection.selectionChanged -= OnSelectionChanged;
            EditorApplication.hierarchyChanged -= OnHierarchyChanged;
            Undo.undoRedoPerformed -= QueueRefresh;
            EditorSceneManager.activeSceneChangedInEditMode -= OnActiveSceneChanged;
        }

        private void OnActiveSceneChanged(Scene from, Scene to) => QueueRefresh();
        private void OnSelectionChanged() => QueueRefresh(Part.Selection);
        private void OnHierarchyChanged() => QueueRefresh(Part.Level);

        // Any edit in the level (moves, new props, the capture area itself) re-renders the live preview.
        private void OnChangesPublished(ref ObjectChangeEventStream stream)
        {
            QueueLivePreview();
            QueueRefresh(Part.Setup);
        }

        public void CreateGUI()
        {
            string folder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(MonoScript.FromScriptableObject(this)));
            var styles = AssetDatabase.LoadAssetAtPath<StyleSheet>($"{folder}/LevelEditorWindow.uss");
            if (styles != null)
                rootVisualElement.styleSheets.Add(styles);
            rootVisualElement.AddToClassList("le-root");

            m_Header = new VisualElement();
            m_Header.AddToClassList("le-header");
            rootVisualElement.Add(m_Header);

            m_TabBar = new VisualElement();
            m_TabBar.AddToClassList("le-tabbar");
            rootVisualElement.Add(m_TabBar);

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("le-grow");
            rootVisualElement.Add(scroll);
            for (int i = 0; i < m_Pages.Length; i++)
            {
                m_Pages[i] = new VisualElement();
                m_Pages[i].AddToClassList("le-page");
                scroll.Add(m_Pages[i]);
            }

            // Props page: brush, palette, the picked prop's art.
            m_Brush = Card(m_Pages[0]);
            VisualElement palette = Card(m_Pages[0]);
            m_PropType = Card(m_Pages[0]);
            m_Spawners = Card(m_Pages[1]);
            m_Objectives = Card(m_Pages[2]);
            m_Setup = Card(m_Pages[3]);
            m_Level = Card(m_Pages[3]);

            // Pinned under the scroll: what the Scene view has selected.
            m_Selection = new VisualElement();
            m_Selection.AddToClassList("le-pinned");
            rootVisualElement.Add(m_Selection);

            // The search box lives outside the rebuilt part of the palette so typing never loses focus.
            var search = new ToolbarSearchField { value = m_Search };
            search.style.width = StyleKeyword.Auto;
            search.RegisterValueChangedCallback(e =>
            {
                m_Search = e.newValue;
                QueueRefresh(Part.Palette);
            });
            m_PaletteBody = new VisualElement();
            palette.Add(Heading("Props"));
            palette.Add(search);
            palette.Add(m_PaletteBody);

            m_Sections[0] = m_Header;
            m_Sections[1] = m_Setup;
            m_Sections[2] = m_PaletteBody;
            m_Sections[3] = m_PropType;
            m_Sections[4] = m_Brush;
            m_Sections[5] = m_Selection;
            m_Sections[6] = m_Level;
            m_Sections[7] = m_Spawners;
            m_Sections[8] = m_Objectives;

            // A part skipped because it was being typed in rebuilds once focus leaves it.
            rootVisualElement.RegisterCallback<FocusOutEvent>(_ => QueueRefresh(Part.None));
            m_Dirty = Part.All;
            Refresh();
        }

        private static VisualElement Card(VisualElement parent)
        {
            var card = new VisualElement();
            card.AddToClassList("le-card");
            parent.Add(card);
            return card;
        }

        private static Label Heading(string text) => Label(text, "le-heading");

        // Tab bar: one big button per page, with a live count/warning on the ones that need attention.
        private void BuildTabs(LevelValidationReport report)
        {
            m_TabBar.Clear();
            LevelRoot root = LevelEditorApi.CurrentLevel;
            int spawnerIssues = report.Issues.Count(i => i.Severity >= LevelIssueSeverity.Warning && i.Message.Contains("spawner", StringComparison.OrdinalIgnoreCase));
            int objectiveIssues = report.Issues.Count(i => i.Severity >= LevelIssueSeverity.Warning && (i.Message.Contains("marker", StringComparison.OrdinalIgnoreCase) || i.Message.Contains("flag", StringComparison.OrdinalIgnoreCase) || i.Message.Contains("zone", StringComparison.OrdinalIgnoreCase)));
            int levelIssues = report.Count(LevelIssueSeverity.Error) + report.Count(LevelIssueSeverity.Warning) - spawnerIssues - objectiveIssues;
            AddTab(EditorTab.Props, "Props", 0);
            AddTab(EditorTab.Spawners, "Spawners", spawnerIssues);
            AddTab(EditorTab.Objectives, "Objectives", objectiveIssues);
            AddTab(EditorTab.Level, "Level", Mathf.Max(0, levelIssues), root == null);
            for (int i = 0; i < m_Pages.Length; i++)
                m_Pages[i].style.display = (int)State.tab == i ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void AddTab(EditorTab tab, string text, int issues, bool forceBadge = false)
        {
            var button = new Button(() => SelectTab(tab));
            button.AddToClassList("le-bigtab");
            if (State.tab == tab)
                button.AddToClassList("le-bigtab--on");
            button.Add(Label(text, "le-bigtab-text"));
            if (issues > 0 || forceBadge)
                button.Add(Label(forceBadge ? "!" : issues.ToString(), "le-badge"));
            m_TabBar.Add(button);
        }

        private void SelectTab(EditorTab tab)
        {
            State.tab = tab;
            switch (tab)
            {
                case EditorTab.Spawners:
                    PropBrushTool.Activate(BrushMode.Spawner);
                    break;
                case EditorTab.Objectives:
                    PropBrushTool.Activate(BrushMode.Marker);
                    break;
                case EditorTab.Props:
                    if (State.mode is BrushMode.Spawner or BrushMode.Marker)
                        State.mode = BrushMode.Place;
                    break;
            }

            QueueRefresh();
        }

        private void QueueRefresh() => QueueRefresh(Part.All);

        private void QueueRefresh(Part parts)
        {
            if (rootVisualElement == null || m_Header == null)
                return;
            m_Dirty |= parts;
            m_PendingRefresh?.Pause();
            m_PendingRefresh = rootVisualElement.schedule.Execute(Refresh).StartingIn(60);
        }

        private void Refresh()
        {
            if (m_Header == null)
                return;

            // Leave alone a part whose text field has the keyboard; it stays dirty until focus moves on.
            Part parts = m_Dirty & ~PartBeingTypedIn();
            m_Dirty &= ~parts;
            if (parts == Part.None)
                return;

            LevelValidationReport report = (parts & (Part.Header | Part.Setup | Part.Checks)) != 0 ? LevelEditorApi.Validate() : null;
            if ((parts & Part.Header) != 0)
            {
                BuildHeader(report);
                BuildTabs(report);
            }

            if ((parts & Part.Spawners) != 0)
                BuildSpawners();
            if ((parts & Part.Objectives) != 0)
                BuildObjectives();
            if ((parts & Part.Setup) != 0)
                BuildSetup();
            if ((parts & Part.Palette) != 0)
                BuildPalette();
            if ((parts & Part.PropType) != 0)
                BuildPropType();
            if ((parts & Part.Brush) != 0)
                BuildBrush();
            if ((parts & Part.Selection) != 0)
                BuildSelection();
            if ((parts & Part.Checks) != 0)
                BuildLevel(report);
        }

        private Part PartBeingTypedIn()
        {
            if (rootVisualElement.panel?.focusController?.focusedElement is not VisualElement focused)
                return Part.None;
            bool typing = false;
            for (VisualElement e = focused; e != null && !typing; e = e.parent)
                typing = e.ClassListContains("unity-base-text-field");
            if (!typing)
                return Part.None;
            for (int i = 0; i < m_Sections.Length; i++)
            {
                if (m_Sections[i] != null && m_Sections[i].Contains(focused))
                    return (Part)(1 << i);
            }

            return Part.None;
        }

        // ------------------------------------------------------------------ Header

        private void BuildHeader(LevelValidationReport report)
        {
            m_Header.Clear();
            m_Header.Add(Label(SceneManager.GetActiveScene().name, "le-title"));
            int errors = report.Count(LevelIssueSeverity.Error), warnings = report.Count(LevelIssueSeverity.Warning);
            m_Header.Add(Chip(errors > 0 ? $"{errors} errors" : warnings > 0 ? $"{warnings} warnings" : "Ready",
                errors > 0 ? "le-chip--error" : warnings > 0 ? "le-chip--warning" : "le-chip--ok"));

            var bots = new IntegerField("Bots") { value = State.bots, tooltip = "AI bots to add when you press Play." };
            bots.style.width = 80f;
            bots.style.marginLeft = 6f;
            bots.labelElement.style.minWidth = 32f;
            bots.RegisterValueChangedCallback(e => State.bots = Mathf.Clamp(e.newValue, 0, 7));
            m_Header.Add(bots);

            bool canPlay = LevelPlayLauncher.CanPlay(SceneManager.GetActiveScene().path);
            var play = new Button(() => LevelEditorApi.PlayLevel(1, State.bots)) { text = "▶ Play Level" };
            play.AddToClassList("le-play");
            play.SetEnabled(canPlay && !EditorApplication.isPlayingOrWillChangePlaymode);
            play.tooltip = canPlay ? "Save and play this level with bots." : "This scene isn't a map yet: add a Map Variant for it and list it in a game mode.";
            m_Header.Add(play);
        }

        // ------------------------------------------------------------------ Palette

        private void BuildPalette()
        {
            VisualElement palette = m_PaletteBody;
            palette.Clear();
            var tabs = new VisualElement();
            tabs.AddToClassList("le-tabs");
            tabs.Add(Tab("All", State.categoryFilter == null, () => State.categoryFilter = null));
            foreach (PropCategory category in Enum.GetValues(typeof(PropCategory)))
                tabs.Add(Tab(ObjectNames.NicifyVariableName(category.ToString()), State.categoryFilter == category, () => State.categoryFilter = category));
            palette.Add(tabs);

            // One tile per prop; its other looks are picked when placing.
            var grid = new VisualElement();
            grid.AddToClassList("le-grid");
            List<LevelProp> props = LevelEditorApi.GetProps(State.categoryFilter, m_Search)
                .Where(p => State.categoryFilter != null || !PropCategoryDefaults.HiddenFromAll(p.Category))
                .GroupBy(LevelEditorApi.LookGroup).Select(g => g.First()).ToList();
            foreach (LevelProp prop in props)
                grid.Add(Tile(prop));
            if (props.Count == 0)
                grid.Add(Label("No props here yet. Drop PNGs or prefabs below, or make a placeholder.", "le-empty"));
            palette.Add(grid);

            var drop = Label($"Drop PNG art here (or onto a prop to add a look or replace its placeholder); saved to {PropBaker.ArtRoot}/{DropCategory()}/.\n" +
                             "Drop a prefab here to make it a prop.", "le-drop-hint");
            AcceptDrops(drop, null);
            palette.Add(drop);

            var buttons = Row();
            buttons.Add(new Button(AddArtFromFile) { text = "Add Art…", tooltip = "Copy PNGs into the art folder for the current category." });
            buttons.Add(new Button(() =>
            {
                m_ShowNewPlaceholder = !m_ShowNewPlaceholder;
                QueueRefresh(Part.Palette);
            }) { text = m_ShowNewPlaceholder ? "Cancel" : "+ New Placeholder" });
            buttons.Add(new Button(() => EditorUtility.RevealInFinder(EnsureArtFolder(DropCategory()))) { text = "Open Art Folder" });
            palette.Add(buttons);

            if (m_ShowNewPlaceholder)
                palette.Add(NewPlaceholderForm());
        }

        private VisualElement Tile(LevelProp prop)
        {
            List<LevelProp> looks = LevelEditorApi.GetLooks(prop);
            string group = LevelEditorApi.LookGroup(prop);
            var tile = new VisualElement { tooltip = $"{group}\n{prop.Behaviour}\nDouble-click to open the prefab." };
            tile.AddToClassList("le-tile");
            if (State.selectedProp != null && looks.Contains(State.selectedProp))
                tile.AddToClassList("le-tile--selected");

            var image = new Image { sprite = prop.Sprite, scaleMode = ScaleMode.ScaleToFit };
            image.AddToClassList("le-tile-image");
            tile.Add(image);
            tile.Add(Label(group, "le-tile-name"));
            tile.Add(Label(looks.Count > 1 ? $"{LevelEditorApi.SizeInShips(prop):0.##} ships · {looks.Count} looks" : $"{LevelEditorApi.SizeInShips(prop):0.##} ships", "le-tile-size"));
            if (PropBaker.IsPlaceholder(prop))
                tile.Add(Chip("placeholder", "le-chip--placeholder"));
            if (looks.Any(PropBaker.IsStale))
                tile.Add(Chip("needs bake", "le-chip--warning"));

            tile.RegisterCallback<ClickEvent>(e =>
            {
                if (e.clickCount == 2)
                {
                    AssetDatabase.OpenAsset(prop.gameObject);
                    return;
                }

                State.selectedProp = prop;
                State.variant = 0;
                State.RollPlacement();
                PropBrushTool.Activate(BrushMode.Place);
                QueueRefresh();
            });
            AcceptDrops(tile, prop);
            return tile;
        }

        private VisualElement NewPlaceholderForm()
        {
            var form = new VisualElement();
            form.AddToClassList("le-section");
            PropCategory startCategory = State.categoryFilter ?? PropCategory.Asteroid;
            PlaceholderSpec defaults = PropCategoryDefaults.Placeholder(startCategory);
            var name = new TextField("Name") { value = "NewProp" };
            var category = new EnumField("Category", startCategory);
            var shape = new EnumField("Shape", defaults.shape);
            var size = new FloatField("Width (ships)") { value = defaults.sizeInShips };
            var aspect = new Slider("Height / width", 0.2f, 3f) { value = defaults.aspect, showInputField = true };
            var colour = new EnumField("Colour", defaults.colour);
            category.RegisterValueChangedCallback(e =>
            {
                PlaceholderSpec spec = PropCategoryDefaults.Placeholder((PropCategory)e.newValue);
                shape.value = spec.shape;
                size.value = spec.sizeInShips;
                aspect.value = spec.aspect;
                colour.value = spec.colour;
            });
            form.Add(name);
            form.Add(category);
            form.Add(shape);
            form.Add(size);
            form.Add(aspect);
            form.Add(colour);
            form.Add(new Button(() =>
            {
                var categoryValue = (PropCategory)category.value;
                PlaceholderSpec spec = PropCategoryDefaults.Placeholder(categoryValue);
                spec.shape = (PlaceholderShape)shape.value;
                spec.sizeInShips = Mathf.Max(0.05f, size.value);
                spec.aspect = aspect.value;
                spec.colour = (PlaceholderColour)colour.value;
                spec.seed = Mathf.Abs(name.value.GetHashCode());
                State.selectedProp = LevelEditorApi.CreatePlaceholderProp(name.value.Trim(), categoryValue, spec);
                m_ShowNewPlaceholder = false;
                QueueRefresh();
            }) { text = "Create Placeholder Prefab" });
            form.Add(Label("Makes a prop prefab with generated art. Drop real art named after it later and the art is swapped in place; the placeholder file is deleted.", "le-note"));
            return form;
        }

        // PNGs become prop art (named after <paramref name="into"/> when dropped on a tile); prefabs become props.
        private void AcceptDrops(VisualElement target, LevelProp into)
        {
            target.RegisterCallback<DragUpdatedEvent>(_ =>
            {
                if (DraggedPngs().Count == 0 && (into != null || DraggedPrefabs().Count == 0))
                    return;
                DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                target.AddToClassList("le-tile--drop");
            });
            target.RegisterCallback<DragLeaveEvent>(_ => target.RemoveFromClassList("le-tile--drop"));
            target.RegisterCallback<DragPerformEvent>(_ =>
            {
                target.RemoveFromClassList("le-tile--drop");
                List<string> files = DraggedPngs();
                List<GameObject> prefabs = into == null ? DraggedPrefabs() : new List<GameObject>();
                if (files.Count == 0 && prefabs.Count == 0)
                    return;
                DragAndDrop.AcceptDrag();
                if (files.Count > 0)
                    AddArt(files, into);
                foreach (GameObject prefab in prefabs)
                    State.selectedProp = LevelEditorApi.MakeProp(prefab, DropCategory());
                QueueRefresh();
            });
        }

        private static List<string> DraggedPngs() =>
            DragAndDrop.paths.Where(p => p.EndsWith(".png", StringComparison.OrdinalIgnoreCase)).ToList();

        private static List<GameObject> DraggedPrefabs() =>
            DragAndDrop.objectReferences.OfType<GameObject>().Where(PrefabUtility.IsPartOfPrefabAsset).ToList();

        private void AddArtFromFile()
        {
            string file = EditorUtility.OpenFilePanel("Add prop art", string.Empty, "png");
            if (!string.IsNullOrEmpty(file))
                AddArt(new List<string> { file }, null);
        }

        /// <summary>
        /// Puts PNGs into the art folder: named after <paramref name="into"/>'s prop when given (replacing its
        /// placeholder or adding looks), else under the current category keeping their names. The art importer then
        /// makes or updates the prefabs.
        /// </summary>
        private void AddArt(List<string> files, LevelProp into)
        {
            PropCategory category = into != null ? into.Category : DropCategory();
            string folder = EnsureArtFolder(category);
            int next = into != null ? LevelEditorApi.GetLooks(into).Count + 1 : 1;
            foreach (string file in files)
            {
                string fileName = into != null ? $"{LevelEditorApi.LookGroup(into)}_{next++:00}.png" : Path.GetFileName(file);
                string destination = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{fileName}");
                bool insideProject = file.Replace('\\', '/').StartsWith("Assets/");
                if (insideProject)
                    AssetDatabase.MoveAsset(file, destination);
                else
                    File.Copy(file, destination);
            }

            AssetDatabase.Refresh();
            QueueRefresh();
        }

        private static PropCategory DropCategory() =>
            State.categoryFilter ?? (State.selectedProp != null ? State.selectedProp.Category : PropCategory.Other);

        private static string EnsureArtFolder(PropCategory category)
        {
            string folder = $"{PropBaker.ArtRoot}/{category}";
            Directory.CreateDirectory(folder);
            return folder;
        }

        // ------------------------------------------------------------------ Selected prop

        /// <summary>
        /// The picked prop prefab: where it is used, its art (placeholder, looks, height map, bake). Everything else
        /// about it is edited on the prefab itself.
        /// </summary>
        private void BuildPropType()
        {
            m_PropType.Clear();
            m_PropType.Add(Heading("Selected prop"));
            LevelProp prop = State.selectedProp;
            if (prop == null)
            {
                m_PropType.Add(Label("Pick a prop above to place it and see its art.", "le-empty"));
                return;
            }

            List<LevelProp> looks = LevelEditorApi.GetLooks(prop);
            var title = Row();
            title.Add(Label($"{LevelEditorApi.LookGroup(prop)}  ·  {ObjectNames.NicifyVariableName(prop.Category.ToString())}  ·  {prop.Behaviour}", "le-grow"));
            title.Add(new Button(() => AssetDatabase.OpenAsset(prop.gameObject)) { text = "Open Prefab", tooltip = "Edit components, collider, physics and scripts in Prefab Mode." });
            title.Add(new Button(() =>
            {
                Selection.activeObject = prop.gameObject;
                EditorGUIUtility.PingObject(prop.gameObject);
            }) { text = "Select" });
            m_PropType.Add(title);

            List<LevelProp> copies = CopiesInLevel(looks);
            var usage = Row();
            usage.Add(Label(copies.Count == 0 ? "Not placed in this level yet." : $"Placed {copies.Count}× in this level.", "le-note le-grow"));
            if (copies.Count > 0)
                usage.Add(new Button(() => Selection.objects = copies.Select(p => (UnityEngine.Object)p.gameObject).ToArray()) { text = "Select All" });
            m_PropType.Add(usage);

            m_PropType.Add(Label(looks.Count > 1 ? $"{looks.Count} looks: " + string.Join(", ", looks.Select(l => l.name)) : "1 look. Drop more PNGs on its tile to add looks.", "le-note"));
            if (PropBaker.IsPlaceholder(prop))
                m_PropType.Add(Label($"Placeholder art. Drop real art on its tile (or save {PropBaker.ArtRoot}/{prop.Category}/{LevelEditorApi.LookGroup(prop)}.png) to replace it.", "le-note"));

            // Height map for the HeightLit2D lights, generated from the art (or a hand-made <art>_Height.png).
            m_PropType.Add(Label("Height map", "le-subtitle"));
            var roundness = new Slider("Roundness", 0f, 1f) { value = prop.HeightRoundness, showInputField = true, tooltip = "0 = flat with a bevelled edge, 1 = a full dome." };
            var bumps = new Slider("Surface bumps", 0f, 1f) { value = prop.HeightBumps, showInputField = true, tooltip = "How much the art's light and dark pixels raise and dent the surface." };
            Action applyHeight = () => LevelEditorApi.SetHeightMap(prop, roundness.value, bumps.value);
            Debounce(roundness, applyHeight);
            Debounce(bumps, applyHeight);
            m_PropType.Add(roundness);
            m_PropType.Add(bumps);

            var bake = Row();
            bool stale = looks.Any(PropBaker.IsStale);
            bake.Add(Label(stale ? "Out of date" : "Baked", stale ? "le-chip le-chip--warning" : "le-chip le-chip--ok"));
            bake.Add(new VisualElement { style = { flexGrow = 1 } });
            bake.Add(new Button(() => looks.ForEach(l => LevelEditorApi.Bake(l, true)))
            {
                text = "Bake",
                tooltip = "Rebuild the height and destruction maps, mass, and the collider (unless Custom Collider is ticked) for every look.",
            });
            m_PropType.Add(bake);
            m_PropType.Add(Label("Components, collider, physics and scripts live on the prefab: Open Prefab. Tick Custom Collider on its Level Prop to keep a hand-edited collider when re-baking.", "le-note"));
        }

        private static List<LevelProp> CopiesInLevel(List<LevelProp> looks)
        {
            var copies = new List<LevelProp>();
            LevelRoot root = LevelEditorApi.CurrentLevel;
            if (root != null)
            {
                root.GetProps(copies);
                copies.RemoveAll(p => !looks.Contains(LevelEditorApi.PrefabOf(p)));
            }

            return copies;
        }

        // ------------------------------------------------------------------ Brush

        private void BuildBrush()
        {
            m_Brush.Clear();
            m_Brush.Add(Heading("Brush"));
            var modes = Row();
            foreach (BrushMode mode in new[] { BrushMode.Place, BrushMode.Scatter, BrushMode.Erase })
            {
                bool on = PropBrushTool.IsActive && State.mode == mode;
                var button = new Button(() =>
                {
                    PropBrushTool.Activate(mode);
                    QueueRefresh();
                }) { text = mode.ToString() };
                button.AddToClassList("le-mode");
                if (on)
                    button.AddToClassList("le-mode--on");
                modes.Add(button);
            }

            m_Brush.Add(modes);

            if (State.mode == BrushMode.Place)
            {
                var row = Row();
                row.Add(BoundToggle("Random rotation", State.randomRotation, v => State.randomRotation = v));
                row.Add(BoundToggle("Random flip", State.randomFlip, v => State.randomFlip = v));
                m_Brush.Add(row);
                if (State.selectedProp != null && State.selectedProp.UsesKeyColour)
                    m_Brush.Add(KeyColourRow(State.keyColour, c => State.keyColour = c));
                m_Brush.Add(Label("Click to place · R rotate · F flip · [ ] change look (or the look of the prop under the cursor) · Esc to stop.", "le-note"));
            }
            else
            {
                var radius = new Slider("Brush radius", 1f, 40f) { value = State.brushRadius, showInputField = true };
                radius.RegisterValueChangedCallback(e => State.brushRadius = e.newValue);
                m_Brush.Add(radius);
            }

            if (State.mode == BrushMode.Scatter)
            {
                var density = new Slider("Density", 0.05f, 0.8f) { value = State.density, showInputField = true };
                density.RegisterValueChangedCallback(e => State.density = e.newValue);
                var sizes = new MinMaxSlider("Sizes (ships)", State.minShips, State.maxShips, 0.1f, 5f);
                sizes.RegisterValueChangedCallback(e =>
                {
                    State.minShips = e.newValue.x;
                    State.maxShips = e.newValue.y;
                });
                m_Brush.Add(density);
                m_Brush.Add(sizes);
                m_Brush.Add(BoundToggle("Mix the whole category", State.scatterWholeCategory, v => State.scatterWholeCategory = v));
                m_Brush.Add(new Button(AddFieldAtView) { text = "+ Asteroid Field Here", tooltip = "A re-bakeable field using the selected category at the Scene view's centre." });
            }
        }

        // ------------------------------------------------------------------ Spawners page

        private void BuildSpawners()
        {
            m_Spawners.Clear();
            LevelRoot root = LevelEditorApi.CurrentLevel;
            if (root == null)
            {
                m_Spawners.Add(NeedsLevel());
                return;
            }

            MapVariant variant = LevelEditorApi.FindMapVariant(SceneManager.GetActiveScene().path);
            int needed = variant != null && variant.Map != null ? variant.Map.MaxPlayers : 2;
            var starts = new List<StartingSpawner>();
            root.GetSpawners(starts);
            var respawns = new List<ShipSpawner.ShipSpawner>();
            root.GetRespawnPoints(respawns);

            m_Spawners.Add(Heading("Player starts"));
            m_Spawners.Add(Label($"Where each player's ship begins the match. One per player: {starts.Count} of {needed}.", "le-note"));
            var chips = Row();
            // Always offer P1-P8: the map's MaxPlayers is only the minimum to place, not a cap.
            int chipCount = Mathf.Max(8, needed, starts.Count == 0 ? 0 : starts.Max(s => s.StartingId));
            for (int id = 1; id <= chipCount; id++)
            {
                StartingSpawner spawner = starts.Find(s => s.StartingId == id);
                var chip = new Button(() =>
                {
                    if (spawner == null)
                        return;
                    Selection.activeGameObject = spawner.gameObject;
                    SceneView.lastActiveSceneView?.FrameSelected();
                }) { text = $"P{id}" };
                chip.AddToClassList("le-playerchip");
                chip.style.borderBottomColor = StartingSpawner.PlayerColour(id);
                chip.SetEnabled(spawner != null);
                if (spawner != null)
                    chip.AddToClassList("le-playerchip--set");
                chip.tooltip = spawner != null ? "Select and frame this spawner." : "Not placed yet.";
                chips.Add(chip);
            }

            m_Spawners.Add(chips);
            var startRow = Row();
            startRow.Add(BigAction("Place Player Starts", "Click in the Scene view; drag before releasing to aim (default faces the centre).",
                PropBrushTool.IsActive && State.mode == BrushMode.Spawner && !State.placeRespawnPoints, () =>
                {
                    State.placeRespawnPoints = false;
                    ActivateBrush(BrushMode.Spawner);
                }));
            startRow.Add(new Button(() => LevelEditorApi.LayOutSpawnersOnRing(needed)) { text = $"{needed} on a Ring", tooltip = "Replace the starts with evenly spaced spawners facing the centre." });
            m_Spawners.Add(startRow);

            m_Spawners.Add(Heading("Respawn points"));
            m_Spawners.Add(Label(respawns.Count == 0
                ? "Optional extra places ships return after dying. None yet; starting spawners are used too."
                : $"{respawns.Count} placed. Ships come back at these and at the player starts.", "le-note"));
            var respawnRow = Row();
            respawnRow.Add(BigAction("Place Respawn Points", "Click to place as many as you like; drag to aim.",
                PropBrushTool.IsActive && State.mode == BrushMode.Spawner && State.placeRespawnPoints, () =>
                {
                    State.placeRespawnPoints = true;
                    ActivateBrush(BrushMode.Spawner);
                }));
            m_Spawners.Add(respawnRow);
            m_Spawners.Add(Label("Esc leaves the brush. The dotted box in the Scene view is one player's screen.", "le-note"));
        }

        // ------------------------------------------------------------------ Objectives page

        private void BuildObjectives()
        {
            m_Objectives.Clear();
            LevelRoot root = LevelEditorApi.CurrentLevel;
            if (root == null)
            {
                m_Objectives.Add(NeedsLevel());
                return;
            }

            MapVariant variant = LevelEditorApi.FindMapVariant(SceneManager.GetActiveScene().path);
            var required = new HashSet<(LevelMarkerRole, int)>();
            if (variant != null)
            {
                foreach (GameModeDescription mode in LevelEditorApi.ModesUsing(variant))
                {
                    foreach (LevelMarkerRole role in mode.RequiredMarkerRoles)
                    {
                        if (role == LevelMarkerRole.FlagBase)
                        {
                            required.Add((role, (int)CQC.Game.Teams.TeamId.A));
                            required.Add((role, (int)CQC.Game.Teams.TeamId.B));
                        }
                        else
                        {
                            required.Add((role, 0));
                        }
                    }
                }
            }

            var all = new List<LevelMarker>();
            root.GetMarkers(all);

            m_Objectives.Add(Heading("Capture the Flag"));
            m_Objectives.Add(Label("Each team needs one base. Its flag spawns there at match start; the radius is the capture area.", "le-note"));
            m_Objectives.Add(ObjectiveCard("Flag Base A", "Blue team", LevelMarkerRole.FlagBase, CQC.Game.Teams.TeamId.A, all, required));
            m_Objectives.Add(ObjectiveCard("Flag Base B", "Red team", LevelMarkerRole.FlagBase, CQC.Game.Teams.TeamId.B, all, required));

            m_Objectives.Add(Heading("King of the Hill"));
            m_Objectives.Add(Label("Place two or more hills: Random selection moves the live hill between them, Fixed uses Hill 1. " +
                                   "The radius is the scoring area; keep hills apart and off spawners.", "le-note"));
            m_Objectives.Add(ObjectiveCard("Hill Zone", "Numbered in placing order", LevelMarkerRole.ObjectiveZone, CQC.Game.Teams.TeamId.None, all, required));
            foreach (LevelMarker hill in all.Where(m => m.Role == LevelMarkerRole.ObjectiveZone).OrderBy(m => m.Index))
                m_Objectives.Add(HillRow(hill));

            var size = new Slider("Radius", 1f, 40f) { value = State.markerRadius, showInputField = true, tooltip = "Size of the next marker you place. Shift+scroll in the Scene view also resizes." };
            size.RegisterValueChangedCallback(e => State.markerRadius = e.newValue);
            m_Objectives.Add(size);
            m_Objectives.Add(Label("Click in the Scene view to place · Shift+scroll resizes · Esc leaves the brush.", "le-note"));
        }

        private VisualElement ObjectiveCard(string title, string subtitle, LevelMarkerRole role, CQC.Game.Teams.TeamId team,
            List<LevelMarker> all, HashSet<(LevelMarkerRole, int)> required)
        {
            int index = role == LevelMarkerRole.FlagBase ? (int)team : -1;
            List<LevelMarker> placed = all.Where(m => m.Role == role && (index < 0 || m.Index == index)).ToList();
            bool needed = required.Contains((role, Mathf.Max(index, 0)));
            bool active = PropBrushTool.IsActive && State.mode == BrushMode.Marker && State.markerRole == role &&
                          (role != LevelMarkerRole.FlagBase || State.markerTeam == team);

            var card = new VisualElement();
            card.AddToClassList("le-objective");
            if (active)
                card.AddToClassList("le-objective--on");
            var bar = new VisualElement();
            bar.AddToClassList("le-objective-bar");
            bar.style.backgroundColor = LevelMarker.MarkerColour(role, Mathf.Max(index, 0));
            card.Add(bar);

            var body = new VisualElement();
            body.AddToClassList("le-grow");
            body.Add(Label(title, "le-objective-title"));
            body.Add(Label(subtitle, "le-note"));
            string status = placed.Count > 0 ? $"✓ {placed.Count} placed" : needed ? "• Needed by this map's modes" : "Not placed";
            body.Add(Label(status, placed.Count > 0 ? "le-status le-status--ok" : needed ? "le-status le-status--need" : "le-status"));
            card.Add(body);

            var buttons = new VisualElement();
            buttons.AddToClassList("le-objective-buttons");
            buttons.Add(new Button(() =>
            {
                State.markerRole = role;
                if (role == LevelMarkerRole.FlagBase)
                    State.markerTeam = team;
                ActivateBrush(BrushMode.Marker);
                QueueRefresh(Part.Objectives);
            }) { text = active ? "Placing…" : placed.Count > 0 ? "Place Another" : "Place" });
            if (placed.Count > 0)
            {
                buttons.Add(new Button(() =>
                {
                    Selection.objects = placed.Select(m => (UnityEngine.Object)m.gameObject).ToArray();
                    SceneView.lastActiveSceneView?.FrameSelected();
                }) { text = "Select" });
            }

            card.Add(buttons);
            return card;
        }

        private VisualElement HillRow(LevelMarker hill)
        {
            var row = Row();
            row.Add(Label($"{LevelMarker.MarkerLabel(hill.Role, hill.Index)} · radius {hill.Radius:0.#}", "le-grow"));
            row.Add(new Button(() =>
            {
                Selection.activeGameObject = hill.gameObject;
                SceneView.lastActiveSceneView?.FrameSelected();
            }) { text = "Select" });
            row.Add(new Button(() =>
            {
                if (hill != null)
                    Undo.DestroyObjectImmediate(hill.gameObject);
                QueueRefresh(Part.Objectives);
            }) { text = "Delete" });
            return row;
        }

        private static Button BigAction(string text, string tooltip, bool on, Action action)
        {
            var button = new Button(action) { text = on ? text + " (active)" : text, tooltip = tooltip };
            button.AddToClassList("le-action");
            if (on)
                button.AddToClassList("le-mode--on");
            return button;
        }

        private static VisualElement NeedsLevel()
        {
            var box = Row();
            box.Add(Label("This scene isn't a level yet.", "le-grow"));
            box.Add(new Button(() => Selection.activeGameObject = LevelEditorApi.EnsureLevelRoot().gameObject) { text = "Make Level" });
            return box;
        }

        private void AddFieldAtView()
        {
            if (State.selectedProp == null)
                return;
            AsteroidField field = LevelEditorApi.AddField(SceneViewCentre(), State.brushRadius * 2f, PropBrushTool.ScatterPool(State));
            field.MinSizeInShips = State.minShips;
            field.MaxSizeInShips = State.maxShips;
            field.Density = State.density;
            LevelEditorApi.BakeField(field);
            Selection.activeGameObject = field.gameObject;
        }

        // ------------------------------------------------------------------ Selection

        /// <summary>The level-editing bits of placed props (look, flip, key colour); the rest is the Inspector's job.</summary>
        private void BuildSelection()
        {
            m_Selection.Clear();
            LevelProp[] props = Selection.gameObjects.Select(g => g.GetComponent<LevelProp>()).Where(p => p != null && !PrefabUtility.IsPartOfPrefabAsset(p)).ToArray();
            m_Selection.style.display = props.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex;
            if (props.Length == 0)
                return;

            LevelProp first = props[0];
            LevelProp prefab = LevelEditorApi.PrefabOf(first);
            m_Selection.Add(Label(props.Length == 1 ? $"{first.name}{(prefab != null ? $" (prefab {prefab.name})" : string.Empty)}" : $"{props.Length} props", "le-grow"));

            var look = Row();
            look.Add(new Button(() => Array.ForEach(props, p => LevelEditorApi.ChangeLook(p, -1))) { text = "◀ Look" });
            if (prefab != null)
            {
                List<LevelProp> looks = LevelEditorApi.GetLooks(prefab);
                look.Add(Label($"{looks.IndexOf(prefab) + 1} / {looks.Count}", "le-note"));
            }

            look.Add(new Button(() => Array.ForEach(props, p => LevelEditorApi.ChangeLook(p, 1))) { text = "Look ▶" });
            var flip = new Toggle("Flip") { value = first.Flip };
            flip.AddToClassList("le-switch");
            flip.RegisterValueChangedCallback(e => Array.ForEach(props, p => LevelEditorApi.SetFlip(p, e.newValue)));
            look.Add(flip);
            m_Selection.Add(look);

            if (first.UsesKeyColour)
                m_Selection.Add(KeyColourRow(first.KeyColour, c => Array.ForEach(props, p => LevelEditorApi.SetKeyColour(p, c))));
            m_Selection.Add(Label("Anything else: change it in the Inspector. It becomes an override on this copy (Overrides ▸ Apply to send it to the prefab).", "le-note"));
        }

        // ------------------------------------------------------------------ Setup

        /// <summary>
        /// The steps a playable level needs, in order, each ticked off or with the one button that does it:
        /// level root, arena, a spawner per player, the markers its game modes need, and the map-select preview.
        /// </summary>
        private void BuildSetup()
        {
            m_Setup.Clear();
            m_Setup.Add(Heading("Arena & map preview"));
            LevelRoot root = LevelEditorApi.CurrentLevel;
            if (root == null)
            {
                m_Setup.Add(Step(false, "This scene isn't a level yet.",
                    ("Make Level", () => Selection.activeGameObject = LevelEditorApi.EnsureLevelRoot().gameObject)));
                return;
            }

            MapVariant variant = LevelEditorApi.FindMapVariant(SceneManager.GetActiveScene().path);

            ArenaBounds arena = root.Arena;
            if (arena != null)
            {
                m_Setup.Add(Step(true, $"Arena: {PropUnits.UnitsToShips(arena.Radius * 2f):0} ships across"));
                var radius = new FloatField("Arena radius")
                {
                    value = arena.Radius, isDelayed = true,
                    tooltip = "Size of the playable circle in world units (1 ship = 1.28). One player's screen is about 36 × 20.",
                };
                radius.AddToClassList("le-step-field");
                radius.RegisterValueChangedCallback(e => LevelEditorApi.EnsureArena(Mathf.Max(1f, e.newValue)));
                m_Setup.Add(radius);
            }
            else
            {
                m_Setup.Add(Step(false, "No arena: ships have no playable area.", ("Add Arena", () => LevelEditorApi.EnsureArena(40f))));
            }

            if (variant == null)
            {
                m_Setup.Add(Step(false, "No Map Variant points at this scene, so menus can't pick it and modes can't ask for markers."));
                return;
            }

            BuildPreviewArea(root, variant);
        }

        // The map-select picture: the capture area (fields + a Scene-view frame), a live render of it and Save.
        private void BuildPreviewArea(LevelRoot root, MapVariant variant)
        {
            bool saved = variant.Preview != null;
            m_Setup.Add(Step(saved, saved ? "Map preview" : "Map preview not saved yet"));

            var show = new Toggle("Show capture area")
            {
                value = State.showPreviewArea,
                tooltip = "Draw the area the picture shows in the Scene view. Drag its centre to move it, its corner to resize it.",
            };
            show.AddToClassList("le-step-field");
            show.RegisterValueChangedCallback(e =>
            {
                State.showPreviewArea = e.newValue;
                SceneView.RepaintAll();
            });
            m_Setup.Add(show);

            Rect area = root.PreviewArea;
            var centre = new Vector2Field("Centre") { value = area.center, tooltip = "Middle of the captured area, in world units." };
            var width = new FloatField("Width")
            {
                value = area.width, isDelayed = true,
                tooltip = "Width of the captured area in world units; the height is 9/16 of it. One player's screen is about 36 wide.",
            };
            centre.AddToClassList("le-step-field");
            width.AddToClassList("le-step-field");
            centre.RegisterValueChangedCallback(e => LevelEditorApi.SetPreviewArea(e.newValue, root.PreviewArea.width));
            width.RegisterValueChangedCallback(e => LevelEditorApi.SetPreviewArea(root.PreviewArea.center, Mathf.Max(1f, e.newValue)));
            m_Setup.Add(centre);
            m_Setup.Add(width);

            var row = Row();
            if (m_LivePreview == null)
                RenderLivePreview();
            var image = new Image { image = m_LivePreview, scaleMode = ScaleMode.ScaleToFit, tooltip = "Live: updates as the level changes." };
            image.style.width = 160f;
            image.style.height = 90f;
            image.style.marginRight = 6f;
            row.Add(image);
            var buttons = new VisualElement();
            buttons.Add(new Button(() => LevelEditorApi.GeneratePreview())
            {
                text = "Save Map Preview",
                tooltip = "Save this picture as the map-select preview and set it on the map variant.",
            });
            buttons.Add(new Button(() => LevelEditorApi.SetPreviewArea(Vector2.zero, 0f))
            {
                text = "Frame Arena",
                tooltip = "Reset the capture area to show the whole arena.",
            });
            row.Add(buttons);
            m_Setup.Add(row);
        }

        private void QueueLivePreview()
        {
            if (rootVisualElement == null)
                return;
            m_PendingLivePreview?.Pause();
            m_PendingLivePreview = rootVisualElement.schedule.Execute(RenderLivePreview).StartingIn(250);
        }

        // Re-renders the capture area into the window's preview texture; the Image shows it without a rebuild.
        private void RenderLivePreview()
        {
            LevelRoot root = LevelEditorApi.CurrentLevel;
            Color32[] pixels = root != null ? LevelPreviewRenderer.Render(root) : null;
            if (pixels == null)
                return;

            if (m_LivePreview == null)
            {
                m_LivePreview = new Texture2D(LevelPreviewRenderer.Width, LevelPreviewRenderer.Height, TextureFormat.RGBA32, false)
                {
                    hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point,
                };
            }

            m_LivePreview.SetPixels32(pixels);
            m_LivePreview.Apply(false);
            Repaint();
        }

        // The capture area in the Scene view: a frame, a centre handle to move it and a corner handle to resize it.
        private void OnSceneGUI(SceneView view)
        {
            LevelRoot root = LevelEditorApi.CurrentLevel;
            if (!State.showPreviewArea || root == null)
                return;

            Rect area = root.PreviewArea;
            Color colour = Superficial35Palette.Gold;
            Handles.DrawSolidRectangleWithOutline(area, new Color(colour.r, colour.g, colour.b, 0.04f), colour);
            Handles.Label(new Vector3(area.xMin, area.yMax), " Map preview");

            Handles.color = colour;
            Vector3 centre = area.center;
            Vector3 corner = new(area.xMax, area.yMin);
            EditorGUI.BeginChangeCheck();
            Vector3 movedCentre = Handles.FreeMoveHandle(centre, HandleUtility.GetHandleSize(centre) * 0.12f, Vector3.zero, Handles.RectangleHandleCap);
            Vector3 movedCorner = Handles.FreeMoveHandle(corner, HandleUtility.GetHandleSize(corner) * 0.08f, Vector3.zero, Handles.DotHandleCap);
            if (!EditorGUI.EndChangeCheck())
                return;

            if (movedCentre != centre)
            {
                LevelEditorApi.SetPreviewArea(movedCentre, area.width);
            }
            else
            {
                // Resize about the centre, keeping 16:9: whichever of width or height the corner pulls further wins.
                Vector2 offset = movedCorner - centre;
                float newWidth = Mathf.Max(Mathf.Abs(offset.x) * 2f, Mathf.Abs(offset.y) * 2f * area.width / area.height);
                LevelEditorApi.SetPreviewArea(area.center, Mathf.Max(1f, newWidth));
            }
        }

        private void ActivateBrush(BrushMode mode)
        {
            PropBrushTool.Activate(mode);
            SceneView.lastActiveSceneView?.Focus();
            QueueRefresh(Part.Brush);
        }

        private static VisualElement Step(bool done, string text, params (string label, Action action)[] actions)
        {
            var row = Row();
            row.AddToClassList("le-step");
            row.Add(Label(done ? "✓" : "•", done ? "le-step-icon le-step-icon--done" : "le-step-icon"));
            row.Add(Label(text, done ? "le-grow le-step-text--done" : "le-grow"));
            foreach ((string label, Action action) in actions)
                row.Add(new Button(action) { text = label });
            return row;
        }

        // ------------------------------------------------------------------ Level

        private void BuildLevel(LevelValidationReport report)
        {
            m_Level.Clear();
            BuildBackground();
            m_Level.Add(Heading("Checks"));
            var maintenance = Row();
            maintenance.Add(new Button(() => LevelEditorApi.BakeAllStale()) { text = "Bake Stale", tooltip = "Re-bake every prop prefab whose art or settings changed." });
            m_Level.Add(maintenance);

            if (report.Issues.Count == 0)
                m_Level.Add(Label("No problems found.", "le-empty"));
            foreach (LevelIssue issue in report.Issues.OrderByDescending(i => i.Severity))
                m_Level.Add(IssueRow(issue));
        }

        // Sky theme for this level: pick an existing one, make a new one (copy of the current), edit it inline.
        private void BuildBackground()
        {
            m_Level.Add(Heading("Background"));
            var current = LevelEditorApi.GetBackgroundTheme();
            var picker = new ObjectField("Theme") {
                objectType = typeof(CQC.Game.Background.SpaceBackgroundTheme),
                allowSceneObjects = false,
                value = current,
            };
            picker.RegisterValueChangedCallback(change =>
            {
                LevelEditorApi.SetBackgroundTheme(change.newValue as CQC.Game.Background.SpaceBackgroundTheme);
                QueueRefresh();
            });
            m_Level.Add(picker);

            var row = Row();
            var nameField = new TextField { value = "NewTheme" };
            nameField.AddToClassList("le-grow");
            row.Add(nameField);
            row.Add(new Button(() =>
            {
                var created = LevelEditorApi.CreateBackgroundTheme(nameField.value, LevelEditorApi.GetBackgroundTheme());
                LevelEditorApi.SetBackgroundTheme(created);
                EditorGUIUtility.PingObject(created);
                QueueRefresh();
            }) { text = "New Theme", tooltip = "Creates a theme asset (a copy of the current one) and assigns it to this level." });
            m_Level.Add(row);

            if (current == null)
                return;
            var inspector = new InspectorElement(current);
            m_Level.Add(inspector);
        }

        private static VisualElement IssueRow(LevelIssue issue)
        {
            var row = new VisualElement();
            row.AddToClassList("le-issue");
            string icon = issue.Severity switch
            {
                LevelIssueSeverity.Error => "console.erroricon.sml",
                LevelIssueSeverity.Warning => "console.warnicon.sml",
                _ => "console.infoicon.sml",
            };
            var image = new Image { image = EditorGUIUtility.IconContent(icon).image };
            image.AddToClassList("le-issue-icon");
            row.Add(image);
            row.Add(Label(issue.Message, "le-issue-text"));
            if (issue.Context != null)
                row.Add(new Button(() =>
                {
                    Selection.activeObject = issue.Context;
                    EditorGUIUtility.PingObject(issue.Context);
                }) { text = "Select" });
            return row;
        }

        // ------------------------------------------------------------------ Helpers

        private VisualElement Tab(string text, bool on, Action select)
        {
            var button = new Button(() =>
            {
                select();
                QueueRefresh();
            }) { text = text };
            button.AddToClassList("le-tab");
            if (on)
                button.AddToClassList("le-tab--on");
            return button;
        }

        private static VisualElement KeyColourRow(Color current, Action<Color> pick)
        {
            var row = Row();
            row.Add(Label("Key colour", "le-note"));
            foreach (Color colour in LevelEditorApi.KeyColours)
            {
                var swatch = new Button(() => pick(colour)) { style = { backgroundColor = colour } };
                swatch.AddToClassList("le-swatch");
                if (colour == current)
                    swatch.AddToClassList("le-swatch--on");
                row.Add(swatch);
            }

            return row;
        }

        private static Toggle BoundToggle(string text, bool value, Action<bool> set)
        {
            var toggle = new Toggle(text) { value = value };
            toggle.AddToClassList("le-switch");
            toggle.RegisterValueChangedCallback(e => set(e.newValue));
            return toggle;
        }

        /// <summary>Runs <paramref name="apply"/> once the slider has rested, so a drag bakes once, not every frame.</summary>
        private static void Debounce(Slider slider, Action apply)
        {
            IVisualElementScheduledItem pending = null;
            slider.RegisterValueChangedCallback(_ =>
            {
                pending?.Pause();
                pending = slider.schedule.Execute(apply).StartingIn(350);
            });
        }

        private static Vector2 SceneViewCentre()
        {
            SceneView view = SceneView.lastActiveSceneView;
            return view != null ? (Vector2)view.pivot : Vector2.zero;
        }

        private static VisualElement Row()
        {
            var row = new VisualElement();
            row.AddToClassList("le-row");
            return row;
        }

        private static Label Label(string text, string classes)
        {
            var label = new Label(text);
            foreach (string name in classes.Split(' '))
                label.AddToClassList(name);
            return label;
        }

        private static Label Chip(string text, string modifier) => Label(text, $"le-chip {modifier}");
    }
}
