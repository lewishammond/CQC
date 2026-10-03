using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CQC.Game.GameModes;
using CQC.Game.ShipDefinition;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;
using ReleaseFlags = CQC.Game.GameModes.IGameModeDescription.AllowInReleaseFlags;

namespace CQC.Editor.DemoBuild
{
    /// <summary>
    /// One place to browse and edit the Ship Database and Game Mode Database: a reorderable card list (sprite,
    /// stats, release badges, warnings) on the left, the selected entry's full inspector on the right.
    /// </summary>
    public sealed class ContentDatabaseWindow : EditorWindow
    {
        private const string ShipFolder = "Assets/Data/Ships";
        private const string GameModeFolder = "Assets/Data/GameModes";
        private const float CardHeight = 68f;

        private enum Tab { Ships, GameModes }

        private enum Filter { All, Demo, NotInDemo, Warnings }

        [SerializeField] private Tab tab;
        [SerializeField] private Filter filter;
        [SerializeField] private ShipDatabase shipDatabase;
        [SerializeField] private GameModeDatabase gameModeDatabase;
        [SerializeField] private ShipRoster roster;
        [SerializeField] private Object selected;
        [SerializeField] private string search = string.Empty;
        [SerializeField] private bool showUnlisted = true;

        private readonly List<Object> items = new();
        private readonly Dictionary<Filter, Button> filterChips = new();

        private Button shipsTab;
        private Button modesTab;
        private ObjectField databaseField;
        private ObjectField rosterField;
        private Button newButton;
        private ToolbarSearchField searchField;
        private ListView list;
        private Foldout unlisted;
        private Label countLabel;
        private Label reorderHint;
        private VisualElement detail;
        private VisualElement strippedBanner;
        private VisualElement leftPane;

        [MenuItem("CQC/Content Databases")]
        public static void Open()
        {
            var window = GetWindow<ContentDatabaseWindow>();
            window.titleContent = new GUIContent("Content Databases", EditorGUIUtility.IconContent("d_ScriptableObject Icon").image);
            window.minSize = new Vector2(760, 440);
        }

        public void CreateGUI()
        {
            var styleSheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(
                Path.ChangeExtension(AssetDatabase.GetAssetPath(MonoScript.FromScriptableObject(this)), "uss"));
            if (styleSheet != null)
                rootVisualElement.styleSheets.Add(styleSheet);
            rootVisualElement.AddToClassList("cdb");

            strippedBanner = new VisualElement();
            strippedBanner.AddToClassList("cdb-banner");
            strippedBanner.Add(new Label("Demo content is stripped — a Demo build is running or was interrupted."));
            strippedBanner.Add(new Button(() => { DemoContentStripper.Restore(); Refresh(); }) { text = "Restore" });
            rootVisualElement.Add(strippedBanner);

            rootVisualElement.Add(BuildToolbar());

            var split = new TwoPaneSplitView(0, 400, TwoPaneSplitViewOrientation.Horizontal);
            split.AddToClassList("cdb-split");
            split.Add(BuildLeftPane());

            detail = new ScrollView();
            detail.AddToClassList("cdb-detail");
            split.Add(detail);
            rootVisualElement.Add(split);

            FindDatabases();
            Refresh();
        }

        private void OnEnable() => Undo.undoRedoPerformed += Refresh;
        private void OnDisable() => Undo.undoRedoPerformed -= Refresh;

        private void OnProjectChange()
        {
            FindDatabases();
            Refresh();
        }

        // ================================================================ layout

        private VisualElement BuildToolbar()
        {
            var toolbar = new VisualElement();
            toolbar.AddToClassList("cdb-toolbar");

            var tabs = new VisualElement();
            tabs.AddToClassList("cdb-tabs");
            shipsTab = new Button(() => SetTab(Tab.Ships)) { text = "Ships" };
            modesTab = new Button(() => SetTab(Tab.GameModes)) { text = "Game Modes" };
            shipsTab.AddToClassList("cdb-tab");
            modesTab.AddToClassList("cdb-tab");
            tabs.Add(shipsTab);
            tabs.Add(modesTab);
            toolbar.Add(tabs);

            databaseField = new ObjectField { allowSceneObjects = false, tooltip = "Database being edited" };
            databaseField.AddToClassList("cdb-database");
            databaseField.RegisterValueChangedCallback(evt =>
            {
                if (tab == Tab.Ships)
                    shipDatabase = evt.newValue as ShipDatabase;
                else
                    gameModeDatabase = evt.newValue as GameModeDatabase;
                Refresh();
            });
            toolbar.Add(databaseField);

            rosterField = new ObjectField { allowSceneObjects = false, objectType = typeof(ShipRoster), tooltip = "Roster the ROSTER badge toggles membership of" };
            rosterField.AddToClassList("cdb-database");
            rosterField.RegisterValueChangedCallback(evt =>
            {
                roster = evt.newValue as ShipRoster;
                RebuildList();
            });
            toolbar.Add(rosterField);

            searchField = new ToolbarSearchField { tooltip = "Filter by name (Ctrl+F)" };
            searchField.AddToClassList("cdb-search");
            searchField.RegisterValueChangedCallback(evt =>
            {
                search = evt.newValue ?? string.Empty;
                RebuildList();
            });
            toolbar.Add(searchField);

            newButton = new Button(CreateEntry) { tooltip = "Create a new asset and add it to the database (Ctrl+N)" };
            newButton.AddToClassList("cdb-primary");
            toolbar.Add(newButton);

            rootVisualElement.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (!evt.actionKey)
                    return;

                if (evt.keyCode == KeyCode.F)
                    searchField.Q<TextField>()?.Focus();
                else if (evt.keyCode == KeyCode.N && CurrentDatabase != null)
                    CreateEntry();
                else
                    return;

                evt.StopPropagation();
            }, TrickleDown.TrickleDown);

            return toolbar;
        }

        private VisualElement BuildLeftPane()
        {
            leftPane = new VisualElement();
            leftPane.AddToClassList("cdb-left");

            var chips = new VisualElement();
            chips.AddToClassList("cdb-chips");
            AddChip(chips, Filter.All, "All");
            AddChip(chips, Filter.Demo, "In Demo");
            AddChip(chips, Filter.NotInDemo, "Not in Demo");
            AddChip(chips, Filter.Warnings, "⚠ Warnings");
            reorderHint = new Label("Drag to reorder");
            reorderHint.AddToClassList("cdb-reorder-hint");
            chips.Add(reorderHint);
            leftPane.Add(chips);

            list = new ListView(items, CardHeight, () => new VisualElement(), BindCard)
            {
                selectionType = SelectionType.Single,
                reorderable = true,
                reorderMode = ListViewReorderMode.Animated,
                showBorder = false,
            };
            list.AddToClassList("cdb-list");
            list.selectionChanged += selection =>
            {
                var entry = selection.FirstOrDefault() as Object;
                if (entry != selected)
                {
                    selected = entry;
                    RebuildDetail();
                }
            };
            list.itemsChosen += chosen =>
            {
                if (chosen.FirstOrDefault() is Object entry)
                    EditorGUIUtility.PingObject(entry);
            };
            list.itemIndexChanged += (from, to) => ApplyOrder();
            list.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (selected == null)
                    return;

                if (evt.keyCode is KeyCode.Delete or KeyCode.Backspace)
                    RemoveFromDatabase(selected);
                else if (evt.actionKey && evt.keyCode == KeyCode.D)
                    Duplicate(selected);
                else
                    return;

                evt.StopPropagation();
            });
            leftPane.Add(list);

            unlisted = new Foldout { value = showUnlisted };
            unlisted.AddToClassList("cdb-unlisted");
            unlisted.RegisterValueChangedCallback(evt =>
            {
                if (evt.target == unlisted)
                    showUnlisted = evt.newValue;
            });
            leftPane.Add(unlisted);

            var footer = new VisualElement();
            footer.AddToClassList("cdb-footer");
            countLabel = new Label();
            countLabel.AddToClassList("cdb-count");
            footer.Add(countLabel);
            var dropHint = new Label("Drop assets here to add them");
            dropHint.AddToClassList("cdb-subtitle");
            footer.Add(dropHint);
            leftPane.Add(footer);

            // Drag assets from the Project window onto the list to add them.
            leftPane.RegisterCallback<DragUpdatedEvent>(_ =>
            {
                if (DraggedEntries().Any())
                {
                    DragAndDrop.visualMode = DragAndDropVisualMode.Link;
                    leftPane.AddToClassList("cdb-left--drop");
                }
            });
            leftPane.RegisterCallback<DragLeaveEvent>(_ => leftPane.RemoveFromClassList("cdb-left--drop"));
            leftPane.RegisterCallback<DragExitedEvent>(_ => leftPane.RemoveFromClassList("cdb-left--drop"));
            leftPane.RegisterCallback<DragPerformEvent>(_ =>
            {
                DragAndDrop.AcceptDrag();
                foreach (var entry in DraggedEntries())
                    AddToDatabase(entry);
                leftPane.RemoveFromClassList("cdb-left--drop");
            });

            return leftPane;
        }

        private void AddChip(VisualElement parent, Filter value, string text)
        {
            var chip = new Button(() =>
            {
                filter = value;
                RebuildList();
            }) { text = text };
            chip.AddToClassList("cdb-chip");
            filterChips[value] = chip;
            parent.Add(chip);
        }

        private void SetTab(Tab newTab)
        {
            if (tab == newTab)
                return;

            tab = newTab;
            selected = null;
            Refresh();
        }

        private void Refresh()
        {
            if (list == null)
                return;

            strippedBanner.style.display = DemoContentStripper.IsStripped ? DisplayStyle.Flex : DisplayStyle.None;
            shipsTab.EnableInClassList("cdb-tab--active", tab == Tab.Ships);
            modesTab.EnableInClassList("cdb-tab--active", tab == Tab.GameModes);

            var isShips = tab == Tab.Ships;
            databaseField.objectType = isShips ? typeof(ShipDatabase) : typeof(GameModeDatabase);
            databaseField.SetValueWithoutNotify(isShips ? shipDatabase : gameModeDatabase);
            rosterField.SetValueWithoutNotify(roster);
            rosterField.style.display = isShips ? DisplayStyle.Flex : DisplayStyle.None;
            newButton.text = isShips ? "+  New Ship" : "+  New Game Mode";
            newButton.SetEnabled(CurrentDatabase != null);
            searchField.SetValueWithoutNotify(search);

            RebuildList();
            RebuildDetail();
        }

        // ================================================================ list

        private ScriptableObject CurrentDatabase => tab == Tab.Ships ? shipDatabase : gameModeDatabase;
        private string ListProperty => tab == Tab.Ships ? "ships" : "gameModes";
        private Type EntryType => tab == Tab.Ships ? typeof(ShipDefinition) : typeof(GameModeDescription);
        private bool IsFiltered => filter != Filter.All || !string.IsNullOrWhiteSpace(search);

        private void RebuildList()
        {
            if (list == null)
                return;

            foreach (var (value, chip) in filterChips)
                chip.EnableInClassList("cdb-chip--active", value == filter);

            items.Clear();
            var total = 0;
            if (CurrentDatabase != null)
            {
                var entries = new SerializedObject(CurrentDatabase).FindProperty(ListProperty);
                total = entries.arraySize;
                for (var i = 0; i < entries.arraySize; i++)
                {
                    var entry = entries.GetArrayElementAtIndex(i).objectReferenceValue;
                    if (entry != null && MatchesSearch(entry) && MatchesFilter(entry))
                        items.Add(entry);
                }
            }

            // Reordering a filtered view would scramble the hidden entries, so only allow it on the full list.
            list.reorderable = !IsFiltered;
            reorderHint.style.display = !IsFiltered && items.Count > 1 ? DisplayStyle.Flex : DisplayStyle.None;
            list.Rebuild();

            var index = items.IndexOf(selected);
            if (index >= 0)
                list.SetSelectionWithoutNotify(new[] { index });
            else
                list.ClearSelection();

            list.style.display = CurrentDatabase != null ? DisplayStyle.Flex : DisplayStyle.None;
            leftPane.Q(className: "cdb-empty")?.RemoveFromHierarchy();
            if (CurrentDatabase == null)
                leftPane.Insert(1, BuildEmptyState());

            var noun = tab == Tab.Ships ? "ship" : "mode";
            countLabel.text = IsFiltered ? $"{items.Count} of {total} {noun}s" : $"{total} {noun}{(total == 1 ? "" : "s")}";

            RebuildUnlisted();
        }

        private bool MatchesSearch(Object entry)
        {
            if (string.IsNullOrWhiteSpace(search))
                return true;

            var text = entry is ShipDefinition ship ? ship.DisplayName : ((GameModeDescription)entry).Name;
            return text.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0
                   || entry.name.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private bool MatchesFilter(Object entry) => filter switch
        {
            Filter.Demo => InDemo(entry),
            Filter.NotInDemo => !InDemo(entry),
            Filter.Warnings => Warnings(entry).Count > 0,
            _ => true
        };

        private static bool InDemo(Object entry) => entry is ShipDefinition ship
            ? ship.IncludeInDemo
            : (((GameModeDescription)entry).InRelease & ReleaseFlags.Demo) != 0;

        private void BindCard(VisualElement container, int index)
        {
            container.Clear();
            var entry = items[index];
            container.Add(entry is ShipDefinition ship ? BuildShipCard(ship) : BuildModeCard((GameModeDescription)entry));
        }

        private VisualElement BuildShipCard(ShipDefinition ship)
        {
            var card = Card(ship);
            card.Add(Thumbnail(PreviewSprite(ship), null));

            var body = new VisualElement();
            body.AddToClassList("cdb-card-body");

            var header = new VisualElement();
            header.AddToClassList("cdb-card-header");
            header.Add(Title(ship.DisplayName));
            header.Add(WarningIcon(ship));

            if (roster != null)
            {
                var inRoster = roster.AllShips().Contains(ship);
                var rosterBadge = Badge("ROSTER", inRoster, $"{(inRoster ? "In" : "Not in")} {roster.name}. Click to toggle.");
                rosterBadge.RegisterCallback<ClickEvent>(evt =>
                {
                    evt.StopPropagation();
                    ToggleRoster(ship);
                });
                header.Add(rosterBadge);
            }

            var demo = Badge("DEMO", ship.IncludeInDemo, "Included in Demo builds. Click to toggle.");
            demo.RegisterCallback<ClickEvent>(evt =>
            {
                evt.StopPropagation();
                var so = new SerializedObject(ship);
                var prop = so.FindProperty("includeInDemo");
                prop.boolValue = !prop.boolValue;
                so.ApplyModifiedProperties();
                RebuildList();
            });
            header.Add(demo);
            header.Add(RemoveButton(ship));
            body.Add(header);

            var stats = new VisualElement();
            stats.AddToClassList("cdb-stats");
            var s = ship.Stats;
            stats.Add(Stat("SPD", s.speed));
            stats.Add(Stat("AGI", s.agility));
            stats.Add(Stat("DMG", s.damage));
            stats.Add(Stat("ROF", s.fireRate));
            stats.Add(Stat("HP", s.hp));
            body.Add(stats);

            card.Add(body);
            return card;
        }

        private VisualElement BuildModeCard(GameModeDescription mode)
        {
            var card = Card(mode);
            card.Add(Thumbnail(null, string.IsNullOrEmpty(mode.ShortName) ? "?" : mode.ShortName));

            var body = new VisualElement();
            body.AddToClassList("cdb-card-body");

            var header = new VisualElement();
            header.AddToClassList("cdb-card-header");
            header.Add(Title(mode.Name));
            header.Add(WarningIcon(mode));
            foreach (var flag in new[] { ReleaseFlags.Development, ReleaseFlags.Demo, ReleaseFlags.FullGame })
            {
                var label = flag switch
                {
                    ReleaseFlags.Development => "DEV",
                    ReleaseFlags.Demo => "DEMO",
                    _ => "FULL"
                };
                var badge = Badge(label, (mode.InRelease & flag) != 0, $"Available in {flag} builds. Click to toggle.");
                badge.RegisterCallback<ClickEvent>(evt =>
                {
                    evt.StopPropagation();
                    var so = new SerializedObject(mode);
                    var prop = so.FindProperty("<InRelease>k__BackingField");
                    prop.intValue ^= (int)flag;
                    so.ApplyModifiedProperties();
                    RebuildList();
                });
                header.Add(badge);
            }
            header.Add(RemoveButton(mode));
            body.Add(header);

            var maps = mode.GetSupportedMapVariants().Count;
            var info = new Label($"{mode.MinPlayers}–{mode.MaxPlayers} players  ·  {maps} map variant{(maps == 1 ? "" : "s")}");
            info.AddToClassList("cdb-subtitle");
            body.Add(info);

            card.Add(body);
            return card;
        }

        private VisualElement Card(Object entry)
        {
            var card = new VisualElement();
            card.AddToClassList("cdb-card");
            card.AddManipulator(new ContextualMenuManipulator(evt =>
            {
                evt.menu.AppendAction("Ping", _ => EditorGUIUtility.PingObject(entry));
                evt.menu.AppendAction("Select in Project", _ => Selection.activeObject = entry);
                evt.menu.AppendAction("Duplicate  (Ctrl+D)", _ => Duplicate(entry));
                if (entry is ShipDefinition ship && roster != null)
                    evt.menu.AppendAction("In Roster", _ => ToggleRoster(ship),
                        roster.AllShips().Contains(ship) ? DropdownMenuAction.Status.Checked : DropdownMenuAction.Status.Normal);
                evt.menu.AppendSeparator();
                evt.menu.AppendAction("Move to Top", _ => Move(entry, 0), IsFiltered ? DropdownMenuAction.Status.Disabled : DropdownMenuAction.Status.Normal);
                evt.menu.AppendAction("Move to Bottom", _ => Move(entry, int.MaxValue), IsFiltered ? DropdownMenuAction.Status.Disabled : DropdownMenuAction.Status.Normal);
                evt.menu.AppendSeparator();
                evt.menu.AppendAction("Remove from Database  (Del)", _ => RemoveFromDatabase(entry));
            }));
            return card;
        }

        private void RebuildUnlisted()
        {
            unlisted.Clear();
            if (CurrentDatabase == null)
            {
                unlisted.style.display = DisplayStyle.None;
                return;
            }

            var listed = new HashSet<Object>(new SerializedObject(CurrentDatabase).FindProperty(ListProperty).ArrayObjects());
            var missing = AssetDatabase.FindAssets($"t:{EntryType.Name}")
                .Select(guid => AssetDatabase.LoadAssetAtPath(AssetDatabase.GUIDToAssetPath(guid), EntryType))
                .Where(asset => asset != null && !listed.Contains(asset))
                .ToList();

            unlisted.style.display = missing.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            unlisted.text = $"Not in database ({missing.Count})";

            foreach (var asset in missing)
            {
                var row = new VisualElement();
                row.AddToClassList("cdb-unlisted-row");
                var name = new Label(asset is ShipDefinition ship ? ship.DisplayName : ((GameModeDescription)asset).Name)
                    { tooltip = AssetDatabase.GetAssetPath(asset) };
                name.AddToClassList("cdb-unlisted-name");
                name.RegisterCallback<ClickEvent>(_ => EditorGUIUtility.PingObject(asset));
                row.Add(name);
                var add = new Button(() => AddToDatabase(asset)) { text = "Add" };
                add.AddToClassList("cdb-small");
                row.Add(add);
                unlisted.Add(row);
            }
        }

        private VisualElement BuildEmptyState()
        {
            var empty = new VisualElement();
            empty.AddToClassList("cdb-empty");
            var type = tab == Tab.Ships ? "Ship Database" : "Game Mode Database";
            empty.Add(new Label($"No {type} assigned.") { name = "title" });
            var create = new Button(() =>
            {
                if (tab == Tab.Ships)
                    shipDatabase = CreateAsset<ShipDatabase>(ShipFolder, "ShipDB");
                else
                    gameModeDatabase = CreateAsset<GameModeDatabase>(GameModeFolder, "GameModeDB");
                Refresh();
            }) { text = $"Create {type}" };
            create.AddToClassList("cdb-primary");
            empty.Add(create);
            return empty;
        }

        // ================================================================ detail

        private void RebuildDetail()
        {
            detail.Clear();

            if (selected == null)
            {
                var hint = Hint(CurrentDatabase == null
                    ? "Assign or create a database to get started."
                    : "Select an entry to edit it.\n\nCtrl+N  new   ·   Ctrl+D  duplicate   ·   Del  remove   ·   Ctrl+F  search");
                detail.Add(hint);
                return;
            }

            var header = new VisualElement();
            header.AddToClassList("cdb-detail-header");

            if (selected is ShipDefinition ship)
            {
                var preview = new VisualElement();
                preview.AddToClassList("cdb-preview");
                var sprite = PreviewSprite(ship);
                if (sprite != null)
                    preview.style.backgroundImage = new StyleBackground(sprite);
                header.Add(preview);
            }

            var titles = new VisualElement();
            titles.AddToClassList("cdb-detail-titles");
            var title = new Label(selected is ShipDefinition s ? s.DisplayName : ((GameModeDescription)selected).Name);
            title.AddToClassList("cdb-detail-title");
            titles.Add(title);
            var path = new Label(AssetDatabase.GetAssetPath(selected));
            path.AddToClassList("cdb-subtitle");
            titles.Add(path);

            var actions = new VisualElement();
            actions.AddToClassList("cdb-actions");
            var target = selected;
            actions.Add(new Button(() => EditorGUIUtility.PingObject(target)) { text = "Ping" });
            actions.Add(new Button(() => Selection.activeObject = target) { text = "Select" });
            actions.Add(new Button(() => Duplicate(target)) { text = "Duplicate" });
            if (target is ShipDefinition { ShipGameObject: { } prefabRef } && prefabRef.editorAsset != null)
                actions.Add(new Button(() => AssetDatabase.OpenAsset(prefabRef.editorAsset)) { text = "Open Prefab" });
            titles.Add(actions);
            header.Add(titles);
            detail.Add(header);

            foreach (var warning in Warnings(selected))
            {
                var box = new HelpBox(warning, HelpBoxMessageType.Warning);
                box.AddToClassList("cdb-warning-box");
                detail.Add(box);
            }

            var serialized = new SerializedObject(selected);
            var inspector = new InspectorElement(serialized);
            inspector.AddToClassList("cdb-inspector");
            // Keep the cards (name, sprite, stats, badges, warnings) in sync with edits made here.
            inspector.TrackSerializedObjectValue(serialized, _ => RebuildList());
            detail.Add(inspector);
        }

        // ================================================================ validation

        private List<string> Warnings(Object entry)
        {
            var warnings = new List<string>();
            var settings = AddressableAssetSettingsDefaultObject.Settings;

            if (entry is ShipDefinition ship)
            {
                if (ship.PreviewSprite == null || string.IsNullOrEmpty(ship.PreviewSprite.AssetGUID))
                    warnings.Add("No preview sprite.");
                else if (settings != null && settings.FindAssetEntry(ship.PreviewSprite.AssetGUID, true) == null)
                    warnings.Add("Preview sprite isn't Addressable.");

                if (ship.ShipGameObject == null || string.IsNullOrEmpty(ship.ShipGameObject.AssetGUID))
                    warnings.Add("No ship prefab.");
                else if (settings != null && settings.FindAssetEntry(ship.ShipGameObject.AssetGUID, true) == null)
                    warnings.Add("Ship prefab isn't Addressable.");

                if (string.IsNullOrWhiteSpace(new SerializedObject(ship).FindProperty("displayName").stringValue))
                    warnings.Add("No display name (the asset name is used).");
            }
            else if (entry is GameModeDescription mode)
            {
                if (mode.Implementation == null)
                    warnings.Add("No game mode implementation.");
                if (mode.GetSupportedMapVariants().Count == 0)
                    warnings.Add("No maps selected.");
                if (mode.InRelease == 0)
                    warnings.Add("Not available in any release.");
            }

            return warnings;
        }

        private VisualElement WarningIcon(Object entry)
        {
            var warnings = Warnings(entry);
            var icon = new Label("⚠") { tooltip = string.Join("\n", warnings) };
            icon.AddToClassList("cdb-warning");
            icon.style.display = warnings.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            return icon;
        }

        // ================================================================ actions

        private void CreateEntry()
        {
            Object created = tab == Tab.Ships
                ? CreateAsset<ShipDefinition>(ShipFolder, "Ship-New")
                : CreateAsset<GameModeDescription>(GameModeFolder, "New Game Mode");
            if (created == null)
                return;

            AddToDatabase(created);
            Select(created);
        }

        private void Duplicate(Object entry)
        {
            var source = AssetDatabase.GetAssetPath(entry);
            var path = AssetDatabase.GenerateUniqueAssetPath(source);
            if (!AssetDatabase.CopyAsset(source, path))
                return;

            var copy = AssetDatabase.LoadAssetAtPath(path, entry.GetType());
            AddToDatabase(copy, InsertIndex(entry) + 1);
            Select(copy);
        }

        private void AddToDatabase(Object entry, int index = int.MaxValue)
        {
            if (CurrentDatabase == null || !EntryType.IsInstanceOfType(entry))
                return;

            var so = new SerializedObject(CurrentDatabase);
            var entries = so.FindProperty(ListProperty);
            if (entries.ArrayObjects().Contains(entry))
                return;

            index = Mathf.Clamp(index, 0, entries.arraySize);
            entries.InsertArrayElementAtIndex(index);
            entries.GetArrayElementAtIndex(index).objectReferenceValue = entry;
            so.ApplyModifiedProperties();
            RebuildList();
        }

        private void RemoveFromDatabase(Object entry)
        {
            if (CurrentDatabase == null)
                return;

            var so = new SerializedObject(CurrentDatabase);
            var entries = so.FindProperty(ListProperty);
            for (var i = entries.arraySize - 1; i >= 0; i--)
            {
                if (entries.GetArrayElementAtIndex(i).objectReferenceValue != entry)
                    continue;

                entries.GetArrayElementAtIndex(i).objectReferenceValue = null;
                entries.DeleteArrayElementAtIndex(i);
            }

            so.ApplyModifiedProperties();
            if (selected == entry)
                selected = null;
            Refresh();
        }

        private void Move(Object entry, int index)
        {
            var so = new SerializedObject(CurrentDatabase);
            var entries = so.FindProperty(ListProperty);
            var from = InsertIndex(entry);
            if (from < 0)
                return;

            entries.MoveArrayElement(from, Mathf.Clamp(index, 0, entries.arraySize - 1));
            so.ApplyModifiedProperties();
            RebuildList();
        }

        /// <summary>Writes the list view's order back to the database after a drag (only possible unfiltered).</summary>
        private void ApplyOrder()
        {
            var so = new SerializedObject(CurrentDatabase);
            var entries = so.FindProperty(ListProperty);
            entries.arraySize = items.Count;
            for (var i = 0; i < items.Count; i++)
                entries.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            so.ApplyModifiedProperties();
            RebuildList();
        }

        private void ToggleRoster(ShipDefinition ship)
        {
            var so = new SerializedObject(roster);
            var ships = so.FindProperty("ships");
            var index = Array.IndexOf(ships.ArrayObjects().ToArray(), ship);
            if (index >= 0)
            {
                ships.GetArrayElementAtIndex(index).objectReferenceValue = null;
                ships.DeleteArrayElementAtIndex(index);
            }
            else
            {
                ships.InsertArrayElementAtIndex(ships.arraySize);
                ships.GetArrayElementAtIndex(ships.arraySize - 1).objectReferenceValue = ship;
            }

            so.ApplyModifiedProperties();
            RebuildList();
        }

        private int InsertIndex(Object entry) =>
            Array.IndexOf(new SerializedObject(CurrentDatabase).FindProperty(ListProperty).ArrayObjects().ToArray(), entry);

        private IEnumerable<Object> DraggedEntries() =>
            CurrentDatabase == null
                ? Enumerable.Empty<Object>()
                : DragAndDrop.objectReferences.Where(obj => obj != null && EntryType.IsInstanceOfType(obj));

        private void Select(Object entry)
        {
            selected = entry;
            RebuildList();
            RebuildDetail();
            var index = items.IndexOf(entry);
            if (index >= 0)
                list.ScrollToItem(index);
        }

        // ================================================================ helpers

        private Button RemoveButton(Object entry)
        {
            var button = new Button(() => RemoveFromDatabase(entry)) { text = "✕", tooltip = "Remove from database (the asset is kept)" };
            button.AddToClassList("cdb-remove");
            return button;
        }

        private static VisualElement Thumbnail(Sprite sprite, string text)
        {
            var thumb = new VisualElement();
            thumb.AddToClassList("cdb-thumb");
            if (sprite != null)
            {
                thumb.style.backgroundImage = new StyleBackground(sprite);
            }
            else
            {
                var label = new Label(text ?? "?");
                label.AddToClassList(text != null ? "cdb-thumb-text" : "cdb-thumb-missing");
                thumb.Add(label);
            }

            return thumb;
        }

        private static Label Title(string text)
        {
            var label = new Label(text);
            label.AddToClassList("cdb-title");
            return label;
        }

        private static Label Badge(string text, bool on, string tooltip)
        {
            var badge = new Label(text) { tooltip = tooltip };
            badge.AddToClassList("cdb-badge");
            badge.EnableInClassList("cdb-badge--on", on);
            return badge;
        }

        private static VisualElement Stat(string name, int value)
        {
            var stat = new VisualElement { tooltip = $"{name} {value}/{ShipDisplayStats.MaxValue}" };
            stat.AddToClassList("cdb-stat");

            var label = new Label(name);
            label.AddToClassList("cdb-stat-label");
            stat.Add(label);

            var track = new VisualElement();
            track.AddToClassList("cdb-stat-track");
            var fill = new VisualElement();
            fill.AddToClassList("cdb-stat-fill");
            fill.style.width = Length.Percent(100f * Mathf.Clamp01(value / (float)ShipDisplayStats.MaxValue));
            track.Add(fill);
            stat.Add(track);
            return stat;
        }

        private static Label Hint(string text)
        {
            var hint = new Label(text);
            hint.AddToClassList("cdb-hint");
            return hint;
        }

        /// <summary>The ship's preview sprite, resolving a sprite picked as a sub-object (sprite sheet or Aseprite).</summary>
        private static Sprite PreviewSprite(ShipDefinition ship)
        {
            var reference = ship.PreviewSprite;
            if (reference == null || string.IsNullOrEmpty(reference.AssetGUID))
                return null;

            var path = AssetDatabase.GUIDToAssetPath(reference.AssetGUID);
            if (string.IsNullOrEmpty(path))
                return null;

            var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToArray();
            return sprites.FirstOrDefault(sprite => sprite.name == reference.SubObjectName) ?? sprites.FirstOrDefault();
        }

        private void FindDatabases()
        {
            if (shipDatabase == null)
                shipDatabase = FindFirst<ShipDatabase>();
            if (gameModeDatabase == null)
                gameModeDatabase = FindFirst<GameModeDatabase>();
            if (roster == null)
                roster = FindFirst<ShipRoster>();
        }

        private static T CreateAsset<T>(string folder, string defaultName) where T : ScriptableObject
        {
            Directory.CreateDirectory(folder);
            var path = EditorUtility.SaveFilePanelInProject($"New {ObjectNames.NicifyVariableName(typeof(T).Name)}",
                defaultName, "asset", "", folder);
            if (string.IsNullOrEmpty(path))
                return null;

            var asset = CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssets();
            Undo.RegisterCreatedObjectUndo(asset, $"Create {typeof(T).Name}");
            return asset;
        }

        private static T FindFirst<T>() where T : Object =>
            AssetDatabase.FindAssets($"t:{typeof(T).Name}")
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<T>)
                .FirstOrDefault(asset => asset != null);
    }

    internal static class ContentDatabaseExtensions
    {
        public static IEnumerable<Object> ArrayObjects(this SerializedProperty array)
        {
            for (var i = 0; i < array.arraySize; i++)
                yield return array.GetArrayElementAtIndex(i).objectReferenceValue;
        }

        /// <summary>Every ship in the roster, regardless of the current release (the editor edits all of them).</summary>
        public static IEnumerable<ShipDefinition> AllShips(this ShipRoster roster) =>
            new SerializedObject(roster).FindProperty("ships").ArrayObjects().OfType<ShipDefinition>();
    }
}
