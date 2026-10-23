#if UNITY_EDITOR

using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEngine;

namespace CQC.Game.UI.InputGlyphs.Editor
{
    public sealed class InputGlyphCatalogEditorWindow : EditorWindow
    {
        private const string SearchControlName = "GlyphCatalogSearch";

        private InputGlyphCatalog _catalog;

        private Vector2 _scroll;

        private string _search = string.Empty;
        private InputGlyphSet _filterSet = InputGlyphSet.None;

        private bool _issuesOnly;
        private bool _showBulkTools;

        private InputGlyphSet _newEntrySet =
            InputGlyphSet.KeyboardMouse;

        private Sprite _replaceFrom;
        private Sprite _replaceTo;

        private bool _replaceVisibleOnly;

        private readonly HashSet<int> _expandedTmpRows = new();

        private string _lastAction;

        [MenuItem("CQC/Tools/UI/Input Glyph Catalog", priority = 560)]
        public static void Open()
        {
            GetWindow<InputGlyphCatalogEditorWindow>(
                "Input Glyph Catalog"
            );
        }

        public static void Open(InputGlyphCatalog catalog)
        {
            var window =
                GetWindow<InputGlyphCatalogEditorWindow>(
                    "Input Glyph Catalog"
                );

            window._catalog = catalog;
            window.Show();
            window.Focus();
            window.Repaint();
        }

        [OnOpenAsset]
        private static bool OnOpenAsset(
            EntityId entityId,
            int line
        )
        {
            var assetPath = AssetDatabase.GetAssetPath(entityId);

            if (string.IsNullOrEmpty(assetPath))
                return false;

            var catalog =
                AssetDatabase.LoadAssetAtPath<InputGlyphCatalog>(
                    assetPath
                );

            if (catalog == null)
                return false;

            Open(catalog);
            return true;
        }

        private void OnEnable()
        {
            Undo.undoRedoPerformed += OnUndoRedo;
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= OnUndoRedo;
        }

        private void OnUndoRedo()
        {
            Repaint();
        }

        private void OnSelectionChange()
        {
            // Selecting sprites should not kick you out of the catalog.
            // Only switch when another catalog itself is selected.
            if (Selection.activeObject is InputGlyphCatalog catalog)
            {
                _catalog = catalog;
                Repaint();
            }
        }

        private void OnGUI()
        {
            HandleShortcuts();

            DrawCatalogPicker();

            if (_catalog == null)
            {
                DrawEmptyState();
                return;
            }

            var duplicateCounts = BuildDuplicateCounts();

            DrawToolbar();
            DrawStats(duplicateCounts);

            EditorGUILayout.Space(4);

            DrawAddArea();

            EditorGUILayout.Space(4);

            DrawBulkTools(duplicateCounts);

            EditorGUILayout.Space(4);

            DrawEntries(duplicateCounts);
        }

        private void HandleShortcuts()
        {
            var e = Event.current;

            if (e.type != EventType.KeyDown)
                return;

            if (e.keyCode == KeyCode.F &&
                (e.control || e.command))
            {
                EditorGUI.FocusTextInControl(
                    SearchControlName
                );

                e.Use();
            }
        }

        // ============================================================
        // Header
        // ============================================================

        private void DrawCatalogPicker()
        {
            EditorGUILayout.Space(6);

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(
                    "Glyph Catalog",
                    EditorStyles.boldLabel,
                    GUILayout.Width(90)
                );

                var next =
                    (InputGlyphCatalog)
                    EditorGUILayout.ObjectField(
                        _catalog,
                        typeof(InputGlyphCatalog),
                        false
                    );

                if (next != _catalog)
                {
                    _catalog = next;
                    _expandedTmpRows.Clear();
                    _lastAction = null;
                }
            }

            EditorGUILayout.Space(4);
        }

        private void DrawEmptyState()
        {
            EditorGUILayout.Space(16);

            EditorGUILayout.HelpBox(
                "Select an InputGlyphCatalog asset to begin editing.",
                MessageType.Info
            );

            if (Selection.activeObject
                is InputGlyphCatalog selectedCatalog)
            {
                if (GUILayout.Button(
                        "Use Selected Catalog",
                        GUILayout.Height(32)))
                {
                    _catalog = selectedCatalog;
                }
            }
        }

        // ============================================================
        // Search / filter
        // ============================================================

        private void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(
                       EditorStyles.toolbar))
            {
                GUI.SetNextControlName(SearchControlName);

                _search = GUILayout.TextField(
                    _search,
                    EditorStyles.toolbarSearchField,
                    GUILayout.MinWidth(160)
                );

                var filterText =
                    _filterSet == InputGlyphSet.None
                        ? "All Sets"
                        : _filterSet.ToString();

                if (GUILayout.Button(
                        filterText,
                        EditorStyles.toolbarDropDown,
                        GUILayout.Width(145)))
                {
                    ShowSetFilterMenu();
                }

                _issuesOnly = GUILayout.Toggle(
                    _issuesOnly,
                    "Issues",
                    EditorStyles.toolbarButton,
                    GUILayout.Width(55)
                );

                if (GUILayout.Button(
                        "Add",
                        EditorStyles.toolbarButton,
                        GUILayout.Width(45)))
                {
                    AddBlankEntry();
                }
            }
        }

        private void ShowSetFilterMenu()
        {
            var menu = new GenericMenu();

            menu.AddItem(
                new GUIContent("All Sets"),
                _filterSet == InputGlyphSet.None,
                () =>
                {
                    _filterSet = InputGlyphSet.None;
                    Repaint();
                }
            );

            menu.AddSeparator(string.Empty);

            foreach (InputGlyphSet set
                     in Enum.GetValues(typeof(InputGlyphSet)))
            {
                if (set == InputGlyphSet.None)
                    continue;

                var capturedSet = set;

                menu.AddItem(
                    new GUIContent(set.ToString()),
                    _filterSet == set,
                    () =>
                    {
                        _filterSet = capturedSet;
                        Repaint();
                    }
                );
            }

            menu.ShowAsContext();
        }

        private void DrawStats(
            Dictionary<string, int> duplicateCounts)
        {
            var visibleCount = 0;
            var issueCount = 0;

            for (var i = 0;
                 i < _catalog.Entries.Count;
                 i++)
            {
                var entry = _catalog.Entries[i];

                if (!string.IsNullOrEmpty(
                        GetIssueText(
                            entry,
                            duplicateCounts)))
                {
                    issueCount++;
                }

                if (MatchesCurrentFilter(
                        entry,
                        duplicateCounts))
                {
                    visibleCount++;
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(
                    $"{visibleCount} shown / {_catalog.Entries.Count} total",
                    EditorStyles.miniLabel
                );

                GUILayout.FlexibleSpace();

                if (issueCount == 0)
                {
                    GUILayout.Label(
                        "✓ No issues",
                        EditorStyles.miniLabel
                    );
                }
                else
                {
                    GUILayout.Label(
                        $"{issueCount} entries need attention",
                        EditorStyles.miniLabel
                    );
                }
            }
        }

        // ============================================================
        // Adding
        // ============================================================

        private void DrawAddArea()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(
                    "New entries:",
                    GUILayout.Width(75)
                );

                _newEntrySet =
                    (InputGlyphSet)
                    EditorGUILayout.EnumPopup(
                        _newEntrySet,
                        GUILayout.Width(150)
                    );

                GUILayout.FlexibleSpace();

                var selectedSprites =
                    Selection.objects
                        .OfType<Sprite>()
                        .ToArray();

                using (new EditorGUI.DisabledScope(
                           selectedSprites.Length == 0))
                {
                    if (GUILayout.Button(
                            $"Add Selected Sprites ({selectedSprites.Length})",
                            GUILayout.Width(190)))
                    {
                        AddSprites(selectedSprites);
                    }
                }
            }

            DrawSpriteDropZone();
        }

        private void DrawSpriteDropZone()
        {
            var rect = GUILayoutUtility.GetRect(
                0,
                46,
                GUILayout.ExpandWidth(true)
            );

            GUI.Box(
                rect,
                $"Drop Sprites Here  •  New Set: {GetNewEntrySet()}",
                EditorStyles.helpBox
            );

            var e = Event.current;

            if (!rect.Contains(e.mousePosition))
                return;

            if (e.type != EventType.DragUpdated &&
                e.type != EventType.DragPerform)
            {
                return;
            }

            var sprites =
                DragAndDrop.objectReferences
                    .OfType<Sprite>()
                    .ToArray();

            if (sprites.Length == 0)
                return;

            DragAndDrop.visualMode =
                DragAndDropVisualMode.Copy;

            if (e.type == EventType.DragPerform)
            {
                DragAndDrop.AcceptDrag();
                AddSprites(sprites);
            }

            e.Use();
        }

        private InputGlyphSet GetNewEntrySet()
        {
            if (_filterSet != InputGlyphSet.None)
                return _filterSet;

            if (_newEntrySet == InputGlyphSet.None)
                return InputGlyphSet.KeyboardMouse;

            return _newEntrySet;
        }

        private void AddBlankEntry()
        {
            var list = _catalog.Entries.ToList();

            list.Add(
                GlyphEntry.Create(
                    GetNewEntrySet(),
                    string.Empty,
                    null,
                    null,
                    string.Empty
                )
            );

            Commit(
                list,
                "Add Input Glyph"
            );
        }

        private void AddSprites(
            IEnumerable<Sprite> sprites)
        {
            var actualSprites =
                sprites
                    .Where(x => x != null)
                    .Distinct()
                    .ToArray();

            if (actualSprites.Length == 0)
                return;

            var list = _catalog.Entries.ToList();

            var set = GetNewEntrySet();

            foreach (var sprite in actualSprites)
            {
                list.Add(
                    GlyphEntry.Create(
                        set,
                        string.Empty,
                        sprite,
                        null,
                        string.Empty
                    )
                );
            }

            Commit(
                list,
                actualSprites.Length == 1
                    ? "Add Input Glyph"
                    : "Add Input Glyphs"
            );

            _lastAction =
                $"Added {actualSprites.Length} sprite(s).";
        }

        // ============================================================
        // Bulk tools
        // ============================================================

        private void DrawBulkTools(
            Dictionary<string, int> duplicateCounts)
        {
            _showBulkTools = EditorGUILayout.Foldout(
                _showBulkTools,
                "Bulk Tools",
                true
            );

            if (!_showBulkTools)
                return;

            using (new EditorGUILayout.VerticalScope(
                       EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(
                    "Replace Sprite References",
                    EditorStyles.boldLabel
                );

                _replaceFrom =
                    (Sprite)EditorGUILayout.ObjectField(
                        "Find",
                        _replaceFrom,
                        typeof(Sprite),
                        false
                    );

                _replaceTo =
                    (Sprite)EditorGUILayout.ObjectField(
                        "Replace With",
                        _replaceTo,
                        typeof(Sprite),
                        false
                    );

                _replaceVisibleOnly =
                    EditorGUILayout.ToggleLeft(
                        "Only replace entries currently visible",
                        _replaceVisibleOnly
                    );

                using (new EditorGUI.DisabledScope(
                           _replaceFrom == null ||
                           _replaceTo == null ||
                           _replaceFrom == _replaceTo))
                {
                    if (GUILayout.Button(
                            "Replace Matching Sprites",
                            GUILayout.Height(28)))
                    {
                        BulkReplaceSprites(
                            duplicateCounts
                        );
                    }
                }

                EditorGUILayout.Space(4);

                if (GUILayout.Button(
                        "Sort by Set → Control Path",
                        GUILayout.Height(24)))
                {
                    SortEntries();
                }

                if (!string.IsNullOrEmpty(_lastAction))
                {
                    EditorGUILayout.Space(3);

                    EditorGUILayout.HelpBox(
                        _lastAction,
                        MessageType.Info
                    );
                }
            }
        }

        private void BulkReplaceSprites(
            Dictionary<string, int> duplicateCounts)
        {
            var list = _catalog.Entries.ToList();

            var changed = 0;

            for (var i = 0; i < list.Count; i++)
            {
                var entry = list[i];

                if (entry.Glyph != _replaceFrom)
                    continue;

                if (_replaceVisibleOnly &&
                    !MatchesCurrentFilter(
                        entry,
                        duplicateCounts))
                {
                    continue;
                }

                list[i] = GlyphEntry.Create(
                    entry.GlyphSet,
                    entry.ControlPath,
                    _replaceTo,
                    entry.TmpSpriteAsset,
                    entry.TmpSpriteName
                );

                changed++;
            }

            if (changed == 0)
            {
                _lastAction =
                    "No matching sprite references found.";

                return;
            }

            Commit(
                list,
                $"Replace {changed} Input Glyph Sprites"
            );

            _lastAction =
                $"Replaced {changed} sprite reference(s).";
        }

        private void SortEntries()
        {
            var list =
                _catalog.Entries
                    .OrderBy(
                        x => (int)NormalizeSet(
                            x.GlyphSet))
                    .ThenBy(
                        x => x.ControlPath ??
                             string.Empty,
                        StringComparer
                            .OrdinalIgnoreCase
                    )
                    .ToList();

            Commit(
                list,
                "Sort Input Glyph Catalog"
            );

            _expandedTmpRows.Clear();
            _lastAction = "Catalog sorted.";
        }

        // ============================================================
        // Entry list
        // ============================================================

        private void DrawEntries(
            Dictionary<string, int> duplicateCounts)
        {
            _scroll = EditorGUILayout.BeginScrollView(
                _scroll
            );

            var anythingVisible = false;

            for (var i = 0;
                 i < _catalog.Entries.Count;
                 i++)
            {
                var entry = _catalog.Entries[i];

                if (!MatchesCurrentFilter(
                        entry,
                        duplicateCounts))
                {
                    continue;
                }

                anythingVisible = true;

                DrawEntry(
                    i,
                    entry,
                    duplicateCounts
                );

                EditorGUILayout.Space(3);
            }

            if (!anythingVisible)
            {
                EditorGUILayout.Space(12);

                EditorGUILayout.HelpBox(
                    "No glyphs match the current search/filter.",
                    MessageType.Info
                );
            }

            EditorGUILayout.EndScrollView();
        }

        private void DrawEntry(
            int index,
            GlyphEntry entry,
            Dictionary<string, int> duplicateCounts)
        {
            var issue =
                GetIssueText(
                    entry,
                    duplicateCounts
                );

            using (new EditorGUILayout.VerticalScope(
                       EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    DrawSpritePreview(entry.Glyph);

                    EditorGUILayout.Space(6);

                    using (new EditorGUILayout.VerticalScope())
                    {
                        EditorGUI.BeginChangeCheck();

                        var set =
                            (InputGlyphSet)
                            EditorGUILayout.EnumPopup(
                                "Set",
                                entry.GlyphSet
                            );

                        var path =
                            EditorGUILayout.TextField(
                                "Control Path",
                                entry.ControlPath ??
                                string.Empty
                            );

                        var glyph =
                            (Sprite)
                            EditorGUILayout.ObjectField(
                                "Glyph",
                                entry.Glyph,
                                typeof(Sprite),
                                false
                            );

                        var tmpExpanded =
                            _expandedTmpRows.Contains(
                                index
                            );

                        var tmpLabel =
                            HasCompleteTmpGlyph(entry)
                                ? "TMP Glyph ✓"
                                : "TMP Glyph";

                        var nextTmpExpanded =
                            EditorGUILayout.Foldout(
                                tmpExpanded,
                                tmpLabel,
                                true
                            );

                        if (nextTmpExpanded !=
                            tmpExpanded)
                        {
                            if (nextTmpExpanded)
                            {
                                _expandedTmpRows.Add(
                                    index
                                );
                            }
                            else
                            {
                                _expandedTmpRows.Remove(
                                    index
                                );
                            }
                        }

                        var tmpAsset =
                            entry.TmpSpriteAsset;

                        var tmpName =
                            entry.TmpSpriteName ??
                            string.Empty;

                        if (nextTmpExpanded)
                        {
                            EditorGUI.indentLevel++;

                            tmpAsset =
                                (TMP_SpriteAsset)
                                EditorGUILayout.ObjectField(
                                    "Sprite Asset",
                                    tmpAsset,
                                    typeof(
                                        TMP_SpriteAsset),
                                    false
                                );

                            tmpName =
                                EditorGUILayout.TextField(
                                    "Sprite Name",
                                    tmpName
                                );

                            EditorGUI.indentLevel--;
                        }

                        if (EditorGUI.EndChangeCheck())
                        {
                            ReplaceEntry(
                                index,
                                GlyphEntry.Create(
                                    set,
                                    path,
                                    glyph,
                                    tmpAsset,
                                    tmpName
                                )
                            );
                        }
                    }

                    EditorGUILayout.Space(5);

                    using (new EditorGUILayout.VerticalScope(
                               GUILayout.Width(78)))
                    {
                        if (GUILayout.Button(
                                "Duplicate",
                                GUILayout.Height(25)))
                        {
                            DuplicateEntry(index);
                            GUIUtility.ExitGUI();
                        }

                        if (GUILayout.Button(
                                "Remove",
                                GUILayout.Height(25)))
                        {
                            RemoveEntry(index);
                            GUIUtility.ExitGUI();
                        }
                    }
                }

                if (!string.IsNullOrEmpty(issue))
                {
                    EditorGUILayout.Space(2);

                    EditorGUILayout.HelpBox(
                        issue,
                        MessageType.Warning
                    );
                }
            }
        }

        private static void DrawSpritePreview(
            Sprite sprite)
        {
            var rect = GUILayoutUtility.GetRect(
                72,
                72,
                GUILayout.Width(72),
                GUILayout.Height(72)
            );

            GUI.Box(rect, GUIContent.none);

            if (sprite == null)
            {
                GUI.Label(
                    rect,
                    "No\nSprite",
                    CenteredMiniLabel()
                );

                return;
            }

            var preview =
                AssetPreview.GetAssetPreview(sprite);

            if (preview == null)
            {
                preview =
                    AssetPreview.GetMiniThumbnail(
                        sprite
                    );
            }

            if (preview != null)
            {
                GUI.DrawTexture(
                    rect,
                    preview,
                    ScaleMode.ScaleToFit,
                    true
                );
            }
        }

        private static GUIStyle CenteredMiniLabel()
        {
            var style =
                new GUIStyle(EditorStyles.miniLabel)
                {
                    alignment =
                        TextAnchor.MiddleCenter
                };

            return style;
        }

        // ============================================================
        // Filtering / validation
        // ============================================================

        private bool MatchesCurrentFilter(
            GlyphEntry entry,
            Dictionary<string, int> duplicateCounts)
        {
            if (_filterSet != InputGlyphSet.None &&
                entry.GlyphSet != _filterSet)
            {
                return false;
            }

            if (_issuesOnly &&
                string.IsNullOrEmpty(
                    GetIssueText(
                        entry,
                        duplicateCounts)))
            {
                return false;
            }

            if (string.IsNullOrWhiteSpace(_search))
                return true;

            var search = _search.Trim();

            return Contains(
                       entry.GlyphSet.ToString(),
                       search)
                   ||
                   Contains(
                       entry.ControlPath,
                       search)
                   ||
                   Contains(
                       entry.Glyph != null
                           ? entry.Glyph.name
                           : null,
                       search)
                   ||
                   Contains(
                       entry.TmpSpriteAsset != null
                           ? entry.TmpSpriteAsset.name
                           : null,
                       search)
                   ||
                   Contains(
                       entry.TmpSpriteName,
                       search);
        }

        private static bool Contains(
            string value,
            string search)
        {
            return !string.IsNullOrEmpty(value) &&
                   value.IndexOf(
                       search,
                       StringComparison
                           .OrdinalIgnoreCase
                   ) >= 0;
        }

        private Dictionary<string, int>
            BuildDuplicateCounts()
        {
            var result =
                new Dictionary<string, int>(
                    StringComparer.OrdinalIgnoreCase
                );

            foreach (var entry in _catalog.Entries)
            {
                var key =
                    GetRuntimeKey(entry);

                if (key == null)
                    continue;

                result.TryGetValue(
                    key,
                    out var count
                );

                result[key] = count + 1;
            }

            return result;
        }

        private static string GetIssueText(
            GlyphEntry entry,
            IReadOnlyDictionary<string, int>
                duplicateCounts)
        {
            var issues = new List<string>(4);

            if (!IsSingleSet(entry.GlyphSet))
            {
                issues.Add(
                    "Glyph Set must contain exactly one set."
                );
            }

            if (string.IsNullOrWhiteSpace(
                    entry.ControlPath))
            {
                issues.Add(
                    "Control Path is empty."
                );
            }

            var hasTmpAsset =
                entry.TmpSpriteAsset != null;

            var hasTmpName =
                !string.IsNullOrWhiteSpace(
                    entry.TmpSpriteName
                );

            if (hasTmpAsset != hasTmpName)
            {
                issues.Add(
                    "TMP glyph is incomplete: Sprite Asset and Sprite Name must both be set."
                );
            }

            if (entry.Glyph == null &&
                !(hasTmpAsset && hasTmpName))
            {
                issues.Add(
                    "Entry has neither a Sprite nor a complete TMP glyph."
                );
            }

            var runtimeKey =
                GetRuntimeKey(entry);

            if (runtimeKey != null &&
                duplicateCounts.TryGetValue(
                    runtimeKey,
                    out var count) &&
                count > 1)
            {
                issues.Add(
                    "Duplicate runtime key. Only one entry should exist for this Set + Control Path."
                );
            }

            return string.Join(
                "\n",
                issues
            );
        }

        private static string GetRuntimeKey(
            GlyphEntry entry)
        {
            if (string.IsNullOrWhiteSpace(
                    entry.ControlPath))
            {
                return null;
            }

            var normalizedSet =
                NormalizeSet(entry.GlyphSet);

            return
                $"{(int)normalizedSet}:{entry.ControlPath.Trim()}";
        }

        private static bool HasCompleteTmpGlyph(
            GlyphEntry entry)
        {
            return entry.TmpSpriteAsset != null &&
                   !string.IsNullOrWhiteSpace(
                       entry.TmpSpriteName
                   );
        }

        private static bool IsSingleSet(
            InputGlyphSet set)
        {
            var value = (int)set;

            return value != 0 &&
                   (value & (value - 1)) == 0;
        }

        private static InputGlyphSet NormalizeSet(
            InputGlyphSet set)
        {
            return set ==
                   InputGlyphSet.GenericGamepad
                ? InputGlyphSet.Xbox
                : set;
        }

        // ============================================================
        // Mutation helpers
        // ============================================================

        private void ReplaceEntry(
            int index,
            GlyphEntry replacement)
        {
            if (index < 0 ||
                index >= _catalog.Entries.Count)
            {
                return;
            }

            var list =
                _catalog.Entries.ToList();

            list[index] = replacement;

            Commit(
                list,
                "Edit Input Glyph"
            );
        }

        private void DuplicateEntry(int index)
        {
            if (index < 0 ||
                index >= _catalog.Entries.Count)
            {
                return;
            }

            var source =
                _catalog.Entries[index];

            var duplicate =
                GlyphEntry.Create(
                    source.GlyphSet,
                    source.ControlPath,
                    source.Glyph,
                    source.TmpSpriteAsset,
                    source.TmpSpriteName
                );

            var list =
                _catalog.Entries.ToList();

            list.Insert(
                index + 1,
                duplicate
            );

            Commit(
                list,
                "Duplicate Input Glyph"
            );
        }

        private void RemoveEntry(int index)
        {
            if (index < 0 ||
                index >= _catalog.Entries.Count)
            {
                return;
            }

            var list =
                _catalog.Entries.ToList();

            list.RemoveAt(index);

            Commit(
                list,
                "Remove Input Glyph"
            );

            _expandedTmpRows.Clear();
        }

        private void Commit(
            List<GlyphEntry> entries,
            string undoName)
        {
            Undo.RecordObject(
                _catalog,
                undoName
            );

            _catalog.ReplaceEntries(entries);

            EditorUtility.SetDirty(_catalog);

            Repaint();
        }
    }

    // ================================================================
    // Normal Inspector
    // ================================================================

    [CustomEditor(typeof(InputGlyphCatalog))]
    public sealed class InputGlyphCatalogInspector
        : UnityEditor.Editor
    {
        private bool _showRawData;

        public override void OnInspectorGUI()
        {
            var catalog =
                (InputGlyphCatalog)target;

            EditorGUILayout.Space(6);

            EditorGUILayout.LabelField(
                "Input Glyph Catalog",
                EditorStyles.boldLabel
            );

            EditorGUILayout.LabelField(
                $"{catalog.Entries.Count} glyph entries",
                EditorStyles.miniLabel
            );

            EditorGUILayout.Space(8);

            if (GUILayout.Button(
                    "Open Glyph Catalog Editor",
                    GUILayout.Height(36)))
            {
                InputGlyphCatalogEditorWindow
                    .Open(catalog);
            }

            EditorGUILayout.Space(4);

            EditorGUILayout.HelpBox(
                "Double-click this asset in the Project window to open the dedicated catalog editor.",
                MessageType.Info
            );

            EditorGUILayout.Space(8);

            _showRawData =
                EditorGUILayout.Foldout(
                    _showRawData,
                    "Raw Inspector",
                    true
                );

            if (_showRawData)
            {
                EditorGUILayout.Space(3);

                serializedObject.Update();

                var entries =
                    serializedObject.FindProperty(
                        "entries"
                    );

                EditorGUILayout.PropertyField(
                    entries,
                    true
                );

                serializedObject.ApplyModifiedProperties();
            }
        }
    }
}

#endif