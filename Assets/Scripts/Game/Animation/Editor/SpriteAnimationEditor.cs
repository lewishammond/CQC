using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace CQC.Game.Animation.Editor
{
    [CustomEditor(typeof(SpriteAnimation))]
    internal sealed class SpriteAnimationEditor : UnityEditor.Editor
    {
        private Texture2D m_Sheet;
        private int m_CellWidth = 128;
        private int m_CellHeight = 40;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Fill Frames From Sprite Sheet", EditorStyles.boldLabel);
            m_Sheet = (Texture2D)EditorGUILayout.ObjectField("Sheet", m_Sheet, typeof(Texture2D), false);
            m_CellWidth = EditorGUILayout.IntField("Cell Width", m_CellWidth);
            m_CellHeight = EditorGUILayout.IntField("Cell Height", m_CellHeight);
            using (new EditorGUI.DisabledScope(m_Sheet == null || m_CellWidth < 1 || m_CellHeight < 1)) {
                if (GUILayout.Button("Slice Sheet Into Grid And Fill")) {
                    var path = AssetDatabase.GetAssetPath(m_Sheet);
                    SpriteAnimationUtility.SliceGrid(path, m_CellWidth, m_CellHeight);
                    SpriteAnimationUtility.FillFromSheet((SpriteAnimation)target, path);
                }
                if (GUILayout.Button("Fill From Already Sliced Sheet"))
                    SpriteAnimationUtility.FillFromSheet((SpriteAnimation)target, AssetDatabase.GetAssetPath(m_Sheet));
            }
        }
    }

    public static class SpriteAnimationUtility
    {
        /// <summary>
        /// Slices a sheet into a grid of cells, row-major from the top-left, named "&lt;file name&gt;_NN". Trailing fully
        /// transparent cells are skipped. Existing sprites keep their IDs, so references to them survive a re-slice.
        /// </summary>
        public static bool SliceGrid(string sheetPath, int cellWidth, int cellHeight)
        {
            var importer = AssetImporter.GetAtPath(sheetPath) as TextureImporter;
            if (importer == null)
                return false;

            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try {
                if (!texture.LoadImage(File.ReadAllBytes(sheetPath)))
                    return false;

                var columns = texture.width / cellWidth;
                var rows = texture.height / cellHeight;
                var pixels = texture.GetPixels32();

                var cells = new List<Rect>();
                var lastFilled = -1;
                for (var row = 0; row < rows; row++) {
                    for (var column = 0; column < columns; column++) {
                        var cell = new Rect(column * cellWidth, texture.height - (row + 1) * cellHeight, cellWidth, cellHeight);
                        if (!IsEmpty(pixels, texture.width, cell))
                            lastFilled = cells.Count;
                        cells.Add(cell);
                    }
                }
                if (lastFilled < 0)
                    return false;
                cells.RemoveRange(lastFilled + 1, cells.Count - lastFilled - 1);

                if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Multiple) {
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Multiple;
                    importer.SaveAndReimport();
                }

                var factories = new SpriteDataProviderFactories();
                factories.Init();
                var provider = factories.GetSpriteEditorDataProviderFromObject(importer);
                provider.InitSpriteEditorDataProvider();

                var existing = provider.GetSpriteRects().ToDictionary(r => r.name, r => r.spriteID);
                var baseName = Path.GetFileNameWithoutExtension(sheetPath);
                var rects = new SpriteRect[cells.Count];
                for (var i = 0; i < cells.Count; i++) {
                    var name = $"{baseName}_{i:00}";
                    rects[i] = new SpriteRect {
                        name = name,
                        rect = cells[i],
                        alignment = SpriteAlignment.Center,
                        pivot = new Vector2(0.5f, 0.5f),
                        spriteID = existing.TryGetValue(name, out var id) ? id : GUID.Generate()
                    };
                }
                provider.SetSpriteRects(rects);

                var names = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
                names.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)).ToList());

                provider.Apply();
                importer.SaveAndReimport();
                return true;
            } finally {
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        /// <summary>Replaces the animation's frames with the sprites of a sliced sheet, ordered by name.</summary>
        public static bool FillFromSheet(SpriteAnimation animation, string sheetPath)
        {
            var sprites = AssetDatabase.LoadAllAssetsAtPath(sheetPath)
                .OfType<Sprite>()
                .OrderBy(s => s.name, StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (sprites.Count == 0)
                return false;

            var serialized = new SerializedObject(animation);
            var frames = serialized.FindProperty("frames");
            frames.arraySize = sprites.Count;
            for (var i = 0; i < sprites.Count; i++)
                frames.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(animation);
            return true;
        }

        private static bool IsEmpty(Color32[] pixels, int width, Rect cell)
        {
            for (var y = (int)cell.y; y < (int)(cell.y + cell.height); y++)
                for (var x = (int)cell.x; x < (int)(cell.x + cell.width); x++)
                    if (pixels[y * width + x].a != 0)
                        return false;
            return true;
        }
    }
}
