using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace PixelLight.HeightLit2D
{
    public class HeightMapGeneratorWindow : EditorWindow
    {
        const string PrefsPrefix = "PixelLight.HeightMapGenerator.";

        enum BrushMode { Lighter, Darker }

        [Serializable]
        class PaintLayer
        {
            public int Width;
            public int Height;
            public float[] Offsets;
        }

        [SerializeField] Texture2D albedo;
        [SerializeField] Material material;
        [SerializeField] HeightMapSettings settings = new HeightMapSettings();
        [SerializeField] PaintLayer paint = new PaintLayer();
        [SerializeField] BrushMode brushMode;
        [SerializeField] float brushRadius = 1.5f;
        [SerializeField] float brushStrength = 0.1f;
        [SerializeField] float lightAngle = 135f;
        [SerializeField] float lightElevation = 35f;

        Color32[] albedoPixels;
        int width;
        int height;
        float[] heights;
        string error;
        Texture2D heightPreview;
        Texture2D litPreview;
        Vector2 scroll;

        [MenuItem("Tools/Pixel Light/Height Map Generator")]
        public static void Open() => GetWindow<HeightMapGeneratorWindow>("Height Map Generator");

        void OnEnable()
        {
            wantsMouseMove = true;
            LoadPrefs();
            Undo.undoRedoPerformed += OnUndoRedo;
            ReloadAlbedo();
        }

        void OnDisable()
        {
            Undo.undoRedoPerformed -= OnUndoRedo;
            SavePrefs();
            DestroyPreviews();
        }

        // Picks up edits made to the albedo PNG outside the window.
        void OnFocus() => ReloadAlbedo();

        void OnUndoRedo()
        {
            Rebuild();
            Repaint();
        }

        void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);

            var newAlbedo = (Texture2D)EditorGUILayout.ObjectField("Albedo", albedo, typeof(Texture2D), false);
            if (newAlbedo != albedo)
            {
                SavePrefs();
                albedo = newAlbedo;
                LoadPaint();
                ReloadAlbedo();
            }
            material = (Material)EditorGUILayout.ObjectField("Target Material", material, typeof(Material), false);
            if (albedo != null)
                EditorGUILayout.LabelField("Output", OutputPath(), EditorStyles.miniLabel);
            DrawSetupWarnings();

            EditorGUI.BeginChangeCheck();
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Shape", EditorStyles.boldLabel);
            settings.Roundness = EditorGUILayout.Slider(new GUIContent("Roundness", "0 = pointed, 0.5 = sphere, 1 = flat top"), settings.Roundness, 0f, 1f);
            settings.DomeRadius = EditorGUILayout.Slider(new GUIContent("Dome Radius (px)", "0 = auto, the deepest point of the silhouette"), settings.DomeRadius, 0f, 64f);
            settings.EdgeHeight = EditorGUILayout.Slider("Edge Height", settings.EdgeHeight, 0f, 1f);
            settings.DomeSmoothing = EditorGUILayout.Slider(new GUIContent("Dome Smoothing (px)", "Rounds off creases along the middle of irregular shapes"), settings.DomeSmoothing, 0f, 4f);
            settings.AlphaThreshold = EditorGUILayout.Slider("Alpha Threshold", settings.AlphaThreshold, 0f, 0.99f);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Albedo Bumps", EditorStyles.boldLabel);
            settings.BumpStrength = EditorGUILayout.Slider(new GUIContent("Strength", "Light albedo pixels rise, dark pixels sink"), settings.BumpStrength, 0f, 1f);
            settings.InvertBumps = EditorGUILayout.Toggle(new GUIContent("Invert", "Dark pixels rise instead"), settings.InvertBumps);
            settings.BumpSoftness = EditorGUILayout.Slider(new GUIContent("Softness (px)", "Blurs the albedo relief: higher = broad lumps and craters, lower = per-pixel detail"), settings.BumpSoftness, 0f, 4f);
            if (EditorGUI.EndChangeCheck())
                Rebuild();
            if (GUILayout.Button("Reset to Defaults"))
            {
                Undo.RecordObject(this, "Reset Height Map Settings");
                settings = new HeightMapSettings();
                Rebuild();
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Height Painter", EditorStyles.boldLabel);
            brushMode = (BrushMode)GUILayout.Toolbar((int)brushMode, new[] { "Lighter (raise)", "Darker (lower)" });
            brushRadius = EditorGUILayout.Slider("Brush Radius (px)", brushRadius, 0.5f, 8f);
            brushStrength = EditorGUILayout.Slider("Brush Strength", brushStrength, 0.01f, 0.5f);
            EditorGUILayout.HelpBox("Paint on the Height preview. Hold Shift or use the right mouse button for the opposite mode. Ctrl+Z undoes strokes.", MessageType.None);
            if (GUILayout.Button("Clear Paint") && paint.Offsets != null)
            {
                Undo.RecordObject(this, "Clear Height Paint");
                Array.Clear(paint.Offsets, 0, paint.Offsets.Length);
                Rebuild();
            }

            if (material != null && material.HasProperty("_HeightStrength") && material.HasProperty("_LightBands"))
            {
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Material Lighting", EditorStyles.boldLabel);
                EditorGUI.BeginChangeCheck();
                var strength = EditorGUILayout.Slider(new GUIContent("Height Strength", "Lower = softer, less per-pixel contrast"), material.GetFloat("_HeightStrength"), 0f, 10f);
                var bands = EditorGUILayout.IntSlider(new GUIContent("Light Bands", "Higher = smoother light steps"), Mathf.RoundToInt(material.GetFloat("_LightBands")), 1, 32);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(material, "Edit Lighting");
                    material.SetFloat("_HeightStrength", strength);
                    material.SetFloat("_LightBands", bands);
                    EditorUtility.SetDirty(material);
                    UpdateLitPreview();
                }
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Preview Light", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            lightAngle = EditorGUILayout.Slider(new GUIContent("Angle", "Or drag on the Lit preview"), lightAngle, 0f, 360f);
            lightElevation = EditorGUILayout.Slider("Elevation", lightElevation, 5f, 90f);
            if (EditorGUI.EndChangeCheck())
                UpdateLitPreview();

            if (!string.IsNullOrEmpty(error))
                EditorGUILayout.HelpBox(error, MessageType.Error);
            else
                DrawPreviews();

            EditorGUILayout.Space();
            using (new EditorGUI.DisabledScope(heights == null))
            {
                if (GUILayout.Button(material != null ? "Generate & Assign" : "Generate", GUILayout.Height(28)))
                    Generate();
            }

            EditorGUILayout.EndScrollView();
        }

        // The shader lights one height texel per art pixel, so mismatched sizes or soft albedo filtering show as stray lines.
        void DrawSetupWarnings()
        {
            if (albedo == null)
                return;

            if (material != null && material.HasProperty("_HeightMap"))
            {
                var assigned = material.GetTexture("_HeightMap");
                if (assigned != null && (assigned.width != albedo.width || assigned.height != albedo.height))
                    EditorGUILayout.HelpBox(
                        $"The material's height map is {assigned.width}x{assigned.height} but the albedo is {albedo.width}x{albedo.height}. " +
                        "Lighting will step out of line with the art. Click Generate & Assign to fix.", MessageType.Warning);
            }

            if (AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(albedo)) is TextureImporter importer &&
                (importer.filterMode != FilterMode.Point || importer.textureCompression != TextureImporterCompression.Uncompressed))
            {
                EditorGUILayout.HelpBox("The albedo is filtered or compressed, which blurs or blocks pixel art.", MessageType.Warning);
                if (GUILayout.Button("Set Albedo to Point, Uncompressed"))
                {
                    importer.filterMode = FilterMode.Point;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.SaveAndReimport();
                }
            }
        }

        void DrawPreviews()
        {
            if (heights == null)
                return;

            var size = Mathf.Clamp((position.width - 30f) / 2f, 64f, 320f);
            EditorGUILayout.Space();
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUILayout.VerticalScope())
                {
                    GUILayout.Label("Height (paint here)", EditorStyles.miniBoldLabel);
                    var rect = GUILayoutUtility.GetRect(size, size, GUILayout.ExpandWidth(false));
                    DrawTexture(rect, heightPreview);
                    HandlePainting(rect);
                }
                using (new EditorGUILayout.VerticalScope())
                {
                    GUILayout.Label("Lit (drag to move light)", EditorStyles.miniBoldLabel);
                    var rect = GUILayoutUtility.GetRect(size, size, GUILayout.ExpandWidth(false));
                    DrawTexture(rect, litPreview);
                    HandleLightDrag(rect);
                }
            }
        }

        static void DrawTexture(Rect rect, Texture texture)
        {
            EditorGUI.DrawRect(rect, new Color(0.12f, 0.12f, 0.14f));
            if (texture != null)
                GUI.DrawTexture(rect, texture, ScaleMode.ScaleToFit, true);
        }

        void HandlePainting(Rect rect)
        {
            var e = Event.current;
            var id = GUIUtility.GetControlID(FocusType.Passive);
            EditorGUIUtility.AddCursorRect(rect, MouseCursor.ArrowPlus);

            if (e.type == EventType.Repaint && rect.Contains(e.mousePosition))
            {
                var pixelSize = rect.width / width;
                var r = brushRadius * pixelSize;
                Handles.color = new Color(1f, 0.8f, 0.2f, 0.9f);
                Handles.DrawWireDisc(e.mousePosition, Vector3.forward, r);
            }
            if (e.type == EventType.MouseMove && rect.Contains(e.mousePosition))
                Repaint();

            switch (e.GetTypeForControl(id))
            {
                case EventType.MouseDown when rect.Contains(e.mousePosition) && (e.button == 0 || e.button == 1):
                    GUIUtility.hotControl = id;
                    Undo.RegisterCompleteObjectUndo(this, "Paint Height");
                    PaintAt(rect, e.mousePosition, IsRaising(e));
                    e.Use();
                    break;
                case EventType.MouseDrag when GUIUtility.hotControl == id:
                    PaintAt(rect, e.mousePosition, IsRaising(e));
                    e.Use();
                    break;
                case EventType.MouseUp when GUIUtility.hotControl == id:
                    GUIUtility.hotControl = 0;
                    SavePrefs();
                    e.Use();
                    break;
            }
        }

        bool IsRaising(Event e)
        {
            var raise = brushMode == BrushMode.Lighter;
            if (e.shift || e.button == 1)
                raise = !raise;
            return raise;
        }

        void PaintAt(Rect rect, Vector2 mouse, bool raise)
        {
            var px = (mouse.x - rect.x) / rect.width * width - 0.5f;
            var py = (1f - (mouse.y - rect.y) / rect.height) * height - 0.5f;
            var sign = raise ? 1f : -1f;
            var reach = Mathf.CeilToInt(brushRadius);

            for (var y = Mathf.FloorToInt(py) - reach; y <= Mathf.CeilToInt(py) + reach; y++)
            {
                for (var x = Mathf.FloorToInt(px) - reach; x <= Mathf.CeilToInt(px) + reach; x++)
                {
                    if (x < 0 || y < 0 || x >= width || y >= height)
                        continue;
                    var distance = Vector2.Distance(new Vector2(x, y), new Vector2(px, py));
                    if (distance > brushRadius)
                        continue;
                    var falloff = 1f - distance / (brushRadius + 0.5f);
                    var i = y * width + x;
                    paint.Offsets[i] = Mathf.Clamp(paint.Offsets[i] + sign * brushStrength * falloff, -1f, 1f);
                }
            }
            Rebuild();
            Repaint();
        }

        void HandleLightDrag(Rect rect)
        {
            var e = Event.current;
            var id = GUIUtility.GetControlID(FocusType.Passive);
            switch (e.GetTypeForControl(id))
            {
                case EventType.MouseDown when rect.Contains(e.mousePosition) && e.button == 0:
                    GUIUtility.hotControl = id;
                    SetLightFromMouse(rect, e.mousePosition);
                    e.Use();
                    break;
                case EventType.MouseDrag when GUIUtility.hotControl == id:
                    SetLightFromMouse(rect, e.mousePosition);
                    e.Use();
                    break;
                case EventType.MouseUp when GUIUtility.hotControl == id:
                    GUIUtility.hotControl = 0;
                    e.Use();
                    break;
            }
        }

        void SetLightFromMouse(Rect rect, Vector2 mouse)
        {
            var offset = mouse - rect.center;
            lightAngle = Mathf.Repeat(Mathf.Atan2(-offset.y, offset.x) * Mathf.Rad2Deg, 360f);
            UpdateLitPreview();
            Repaint();
        }

        void ReloadAlbedo()
        {
            albedoPixels = null;
            heights = null;
            error = null;
            if (albedo == null)
            {
                error = "Assign an albedo texture.";
                DestroyPreviews();
                return;
            }
            if (!HeightMapBuilder.TryReadPixels(albedo, out albedoPixels, out width, out height, out error))
            {
                DestroyPreviews();
                return;
            }

            if (paint.Offsets == null || paint.Width != width || paint.Height != height)
                paint = new PaintLayer { Width = width, Height = height, Offsets = new float[width * height] };

            DestroyPreviews();
            heightPreview = NewPreview();
            litPreview = NewPreview();
            Rebuild();
        }

        Texture2D NewPreview() => new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };

        void DestroyPreviews()
        {
            if (heightPreview != null) DestroyImmediate(heightPreview);
            if (litPreview != null) DestroyImmediate(litPreview);
            heightPreview = litPreview = null;
        }

        void Rebuild()
        {
            if (albedoPixels == null)
                return;

            heights = HeightMapBuilder.Build(albedoPixels, width, height, settings);
            for (var i = 0; i < heights.Length; i++)
            {
                if (HeightMapBuilder.IsInside(albedoPixels[i], settings))
                    heights[i] = Mathf.Clamp01(heights[i] + paint.Offsets[i]);
            }

            if (heightPreview == null)
                return;
            var pixels = new Color32[heights.Length];
            for (var i = 0; i < heights.Length; i++)
            {
                var h = (byte)Mathf.RoundToInt(heights[i] * 255f);
                pixels[i] = new Color32(h, h, h, 255);
            }
            heightPreview.SetPixels32(pixels);
            heightPreview.Apply();
            UpdateLitPreview();
        }

        // Mirrors PixelHeightNormalTS and the banding in PixelHeightLighting.hlsl, with a directional light.
        void UpdateLitPreview()
        {
            if (heights == null || litPreview == null)
                return;

            var strength = MaterialFloat("_HeightStrength", 4f);
            var bands = Mathf.Max(MaterialFloat("_LightBands", 8f), 1f);
            var azimuth = lightAngle * Mathf.Deg2Rad;
            var elevation = lightElevation * Mathf.Deg2Rad;
            var lightDir = new Vector3(Mathf.Cos(azimuth) * Mathf.Cos(elevation), Mathf.Sin(azimuth) * Mathf.Cos(elevation), Mathf.Sin(elevation));

            var pixels = new Color32[heights.Length];
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var i = y * width + x;
                    var left = HeightAt(x - 1, y);
                    var right = HeightAt(x + 1, y);
                    var down = HeightAt(x, y - 1);
                    var up = HeightAt(x, y + 1);
                    var normal = new Vector3((left - right) * strength, (down - up) * strength, 1f).normalized;

                    var brightness = Mathf.Max(0f, Vector3.Dot(normal, lightDir)) * ShadowVisibility(x, y, lightDir, strength) * Cavity(x, y, strength);
                    var banded = Mathf.Max(Mathf.Floor(brightness * bands + 0.5f) / bands, Mathf.Min(brightness, 1f / bands));

                    var c = albedoPixels[i];
                    pixels[i] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(c.r * banded), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(c.g * banded), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(c.b * banded), 0, 255),
                        c.a);
                }
            }
            litPreview.SetPixels32(pixels);
            litPreview.Apply();
        }

        // Mirrors MarchHeightShadow in PixelHeightLighting.hlsl with HeightShadowLights2D's default penumbra and strength.
        float ShadowVisibility(int x, int y, Vector3 lightDir, float strength)
        {
            const int MaxSteps = 32;
            const float Penumbra = 1f;
            const float ShadowStrength = 0.9f;

            var horizontal = new Vector2(lightDir.x, lightDir.y).magnitude;
            if (horizontal < 1e-4f)
                return 1f;
            var dir = new Vector2(lightDir.x, lightDir.y) / horizontal;
            var slope = lightDir.z / horizontal;
            var peak = 2f * strength;
            var surface = heights[y * width + x] * peak;
            var occlusion = 0f;
            for (var s = 1; s <= MaxSteps; s++)
            {
                var sx = Mathf.FloorToInt(x + 0.5f + dir.x * s);
                var sy = Mathf.FloorToInt(y + 0.5f + dir.y * s);
                if (sx < 0 || sy < 0 || sx >= width || sy >= height)
                    break;
                var ray = surface + slope * s;
                if (ray > peak)
                    break;
                occlusion = Mathf.Max(occlusion, heights[sy * width + sx] * peak - ray);
            }
            return Mathf.Lerp(1f, 1f - Mathf.Clamp01(occlusion / Penumbra), ShadowStrength);
        }

        // Mirrors HeightCavity in PixelHeightLighting.hlsl with HeightShadowLights2D's default cavity settings.
        float Cavity(int x, int y, float strength)
        {
            const int Radius = 3;
            const float Depth = 1.5f;
            var sum = 0f;
            for (var oy = -1; oy <= 1; oy++)
            {
                for (var ox = -1; ox <= 1; ox++)
                {
                    if (ox != 0 || oy != 0)
                        sum += HeightAt(x + ox * Radius, y + oy * Radius);
                }
            }
            var depth = (sum / 8f - HeightAt(x, y)) * 2f * strength;
            return 1f - Mathf.Clamp01(depth / Depth);
        }

        // Clamp addressing, matching the height map's import settings.
        float HeightAt(int x, int y) => heights[Mathf.Clamp(y, 0, height - 1) * width + Mathf.Clamp(x, 0, width - 1)];

        float MaterialFloat(string property, float fallback) =>
            material != null && material.HasProperty(property) ? material.GetFloat(property) : fallback;

        string OutputPath()
        {
            var path = AssetDatabase.GetAssetPath(albedo);
            return Path.Combine(Path.GetDirectoryName(path), Path.GetFileNameWithoutExtension(path) + "_Height.png").Replace('\\', '/');
        }

        void Generate()
        {
            var path = OutputPath();
            HeightMapBuilder.Save(heights, width, height, path);

            if (material != null)
            {
                Undo.RecordObject(material, "Assign Height Map");
                material.SetTexture("_HeightMap", AssetDatabase.LoadAssetAtPath<Texture2D>(path));
                EditorUtility.SetDirty(material);
                AssetDatabase.SaveAssets();
            }
            SavePrefs();
            Debug.Log($"Height map written to {path}");
        }

        void LoadPrefs()
        {
            var json = EditorPrefs.GetString(PrefsPrefix + "Settings", null);
            if (!string.IsNullOrEmpty(json))
                JsonUtility.FromJsonOverwrite(json, settings);

            albedo = LoadByGuid<Texture2D>(EditorPrefs.GetString(PrefsPrefix + "Albedo", null));
            material = LoadByGuid<Material>(EditorPrefs.GetString(PrefsPrefix + "Material", null));
            LoadPaint();
        }

        void LoadPaint()
        {
            var paintJson = albedo != null ? EditorPrefs.GetString(PaintKey(), null) : null;
            paint = !string.IsNullOrEmpty(paintJson) ? JsonUtility.FromJson<PaintLayer>(paintJson) : new PaintLayer();
        }

        void SavePrefs()
        {
            EditorPrefs.SetString(PrefsPrefix + "Settings", JsonUtility.ToJson(settings));
            EditorPrefs.SetString(PrefsPrefix + "Albedo", albedo != null ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(albedo)) : "");
            EditorPrefs.SetString(PrefsPrefix + "Material", material != null ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(material)) : "");
            if (albedo != null && paint.Offsets != null)
                EditorPrefs.SetString(PaintKey(), JsonUtility.ToJson(paint));
        }

        // Paint is stored per albedo, so switching textures does not smear strokes across them.
        string PaintKey() => PrefsPrefix + "Paint." + AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(albedo));

        static T LoadByGuid<T>(string guid) where T : UnityEngine.Object =>
            string.IsNullOrEmpty(guid) ? null : AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
    }
}
