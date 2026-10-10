using System;
using System.IO;
using CQC.Game.Background;
using CQC.Game.UI.Palette;
using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Builds the pixel-art space background: material, the four preset themes, and the
/// Background prefab wiring. Also renders preview captures of every theme for review.
/// </summary>
public static class SpaceBackgroundSetup
{
    const string ShaderPath = "Assets/Shaders/PixelSpaceBackground.shader";
    const string MaterialPath = "Assets/Materials/PixelSpaceBackground.mat";
    const string ThemeFolder = "Assets/Data/Backgrounds";
    const string PrefabPath = "Assets/Prefabs/Background.prefab";
    const string DefaultTheme = "VioletDrift";
    const string PreviewShipPath = "Assets/Sprites/Ships/Aries.aseprite";

    [CliCommand("setup_space_background", "Create the pixel space background material, preset themes and prefab wiring.", MainThreadRequired = true)]
    public static string Run()
    {
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
        if (shader == null) throw new InvalidOperationException("Missing " + ShaderPath);

        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null) {
            material = new Material(shader) { name = "PixelSpaceBackground" };
            AssetDatabase.CreateAsset(material, MaterialPath);
        } else material.shader = shader;
        EditorUtility.SetDirty(material);

        if (!AssetDatabase.IsValidFolder(ThemeFolder)) AssetDatabase.CreateFolder("Assets/Data", "Backgrounds");
        var violet = CreateOrUpdateTheme("VioletDrift", ConfigureVioletDrift);
        CreateOrUpdateTheme("DeepOcean", ConfigureDeepOcean);
        CreateOrUpdateTheme("Ember", ConfigureEmber);
        CreateOrUpdateTheme("Verdant", ConfigureVerdant);

        var root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try {
            var plane = root.transform.Find("Plane");
            if (plane == null) throw new InvalidOperationException("Background prefab has no Plane child.");
            plane.GetComponent<MeshRenderer>().sharedMaterial = material;
            var background = plane.GetComponent<SpaceBackground>();
            if (background == null) background = plane.gameObject.AddComponent<SpaceBackground>();
            background.Theme = violet;
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        } finally {
            PrefabUtility.UnloadPrefabContents(root);
        }

        AssetDatabase.SaveAssets();
        return MaterialPath + " | " + ThemeFolder + " | " + PrefabPath;
    }

    /// <summary>Batchmode entry: <c>-executeMethod SpaceBackgroundSetup.RunBatch</c>.</summary>
    public static void RunBatch()
    {
        Debug.Log(Run());
        Debug.Log(RenderPreviews());
    }

    /// <summary>Batchmode entry that only renders previews.</summary>
    public static void RenderPreviewsBatch()
    {
        Debug.Log(RenderPreviews());
    }

    [CliCommand("render_space_background_previews", "Render every space background theme to a preview folder (CQC_BG_PREVIEW_DIR, else Library/SpaceBackgroundPreviews).", MainThreadRequired = true)]
    public static string RenderPreviews()
    {
        // Not Temp/: Unity clears it on exit. Library/ is never imported or committed.
        var outDir = Environment.GetEnvironmentVariable("CQC_BG_PREVIEW_DIR");
        if (string.IsNullOrEmpty(outDir)) outDir = Path.GetFullPath("Library/SpaceBackgroundPreviews");
        Directory.CreateDirectory(outDir);
        // An isolated preview scene, so rendering never touches the scenes open in the Editor.
        var scene = EditorSceneManager.NewPreviewScene();
        try {
            return RenderPreviews(scene, outDir);
        } finally {
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    static string RenderPreviews(UnityEngine.SceneManagement.Scene scene, string outDir)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        var backgroundRoot = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        var background = backgroundRoot.GetComponentInChildren<SpaceBackground>();

        var ship = new GameObject("Preview Ship").AddComponent<SpriteRenderer>();
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(ship.gameObject, scene);
        foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(PreviewShipPath))
            if (asset is Sprite sprite) { ship.sprite = sprite; break; }

        var camera = new GameObject("Preview Camera").AddComponent<Camera>();
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(camera.gameObject, scene);
        camera.scene = scene;
        camera.orthographic = true;
        camera.orthographicSize = 10f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Superficial35Palette.Black;
        camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;

        var target = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
        var readback = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
        camera.targetTexture = target;

        int count = 0;
        Vector2[] spots = { new(0f, 0f), new(37f, -21f) };
        foreach (var guid in AssetDatabase.FindAssets("t:SpaceBackgroundTheme", new[] { ThemeFolder })) {
            var theme = AssetDatabase.LoadAssetAtPath<SpaceBackgroundTheme>(AssetDatabase.GUIDToAssetPath(guid));
            background.Theme = theme;
            for (int i = 0; i < spots.Length; i++) {
                camera.transform.position = new Vector3(spots[i].x, spots[i].y, -10f);
                ship.transform.position = new Vector3(spots[i].x, spots[i].y, 0f);
                camera.Render();
                RenderTexture.active = target;
                readback.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(outDir, theme.name + "_" + i + ".png"), readback.EncodeToPNG());
                count++;
            }
        }

        camera.targetTexture = null;
        UnityEngine.Object.DestroyImmediate(target);
        UnityEngine.Object.DestroyImmediate(readback);
        return count + " previews in " + outDir;
    }

    static SpaceBackgroundTheme CreateOrUpdateTheme(string name, Action<SpaceBackgroundTheme> configure)
    {
        var path = ThemeFolder + "/" + name + ".asset";
        var theme = AssetDatabase.LoadAssetAtPath<SpaceBackgroundTheme>(path);
        if (theme == null) {
            theme = ScriptableObject.CreateInstance<SpaceBackgroundTheme>();
            configure(theme);
            AssetDatabase.CreateAsset(theme, path);
        }
        return theme;
    }

    /// <summary>Gives the existing preset themes their mid-layer (dust layers, asteroids) settings.</summary>
    [CliCommand("apply_space_background_mid_presets", "Reset the preset themes' mid-layer (dust layers, asteroids) settings.", MainThreadRequired = true)]
    public static string ApplyMidLayerPresets()
    {
        var presets = new (string name, Action<SpaceBackgroundTheme> configure)[] {
            ("VioletDrift", ConfigureVioletDrift), ("DeepOcean", ConfigureDeepOcean),
            ("Ember", ConfigureEmber), ("Verdant", ConfigureVerdant),
        };
        foreach (var preset in presets) {
            var theme = AssetDatabase.LoadAssetAtPath<SpaceBackgroundTheme>(ThemeFolder + "/" + preset.name + ".asset");
            if (theme == null) continue;
            var fresh = ScriptableObject.CreateInstance<SpaceBackgroundTheme>();
            preset.configure(fresh);
            theme.midLayer = fresh.midLayer;
            UnityEngine.Object.DestroyImmediate(fresh);
            EditorUtility.SetDirty(theme);
        }
        AssetDatabase.SaveAssets();
        return "mid layer presets applied";
    }

    /// <summary>Dust far to near (colour, lit edge each) and the optional asteroid colours.</summary>
    static void ConfigureMidLayer(SpaceBackgroundTheme t,
        Superficial35Swatch far, Superficial35Swatch farEdge,
        Superficial35Swatch mid, Superficial35Swatch midEdge,
        Superficial35Swatch near, Superficial35Swatch nearEdge,
        Superficial35Swatch rockShadow, Superficial35Swatch rock, Superficial35Swatch rockLit)
    {
        var m = t.midLayer;
        m.far.color = far;
        m.far.litEdge = farEdge;
        m.mid.color = mid;
        m.mid.litEdge = midEdge;
        m.near.color = near;
        m.near.litEdge = nearEdge;
        m.asteroidShadow = rockShadow;
        m.asteroidBase = rock;
        m.asteroidLit = rockLit;
        t.midLayer = m;
    }

    static void ConfigureVioletDrift(SpaceBackgroundTheme t)
    {
        t.seed = 1;
    }

    static void ConfigureDeepOcean(SpaceBackgroundTheme t)
    {
        t.seed = 7;
        t.space.haze = Superficial35Swatch.Ink;
        t.nebula.ramp0 = Superficial35Swatch.Ink;
        t.nebula.ramp1 = Superficial35Swatch.Ocean;
        t.nebula.ramp2 = Superficial35Swatch.Blue;
        t.nebula.ramp3 = Superficial35Swatch.Cyan;
        t.nebula.accent0 = Superficial35Swatch.Teal;
        t.nebula.accent1 = Superficial35Swatch.Mint;
        t.band.core = Superficial35Swatch.Indigo;
        t.band.angle = -35f;
        t.galaxy.arms = Superficial35Swatch.Ocean;
        t.galaxy.inner = Superficial35Swatch.Cyan;
        t.galaxy.core = Superficial35Swatch.Ice;
        t.galaxy.position = new Vector2(160f, -60f);
        t.stars.tintA = Superficial35Swatch.Mint;
        t.stars.tintB = Superficial35Swatch.Pink;
        ConfigureMidLayer(t, Superficial35Swatch.Indigo, Superficial35Swatch.Ocean,
            Superficial35Swatch.Ink, Superficial35Swatch.Indigo, Superficial35Swatch.Black, Superficial35Swatch.Ink,
            Superficial35Swatch.Black, Superficial35Swatch.Ink, Superficial35Swatch.Mist);
    }

    static void ConfigureEmber(SpaceBackgroundTheme t)
    {
        t.seed = 13;
        t.space.haze = Superficial35Swatch.Plum;
        t.nebula.ramp0 = Superficial35Swatch.Plum;
        t.nebula.ramp1 = Superficial35Swatch.Wine;
        t.nebula.ramp2 = Superficial35Swatch.Red;
        t.nebula.ramp3 = Superficial35Swatch.Orange;
        t.nebula.accent0 = Superficial35Swatch.Terracotta;
        t.nebula.accent1 = Superficial35Swatch.Gold;
        t.band.glow = Superficial35Swatch.Plum;
        t.band.core = Superficial35Swatch.Umber;
        t.band.angle = 12f;
        t.galaxy.arms = Superficial35Swatch.Wine;
        t.galaxy.inner = Superficial35Swatch.Apricot;
        t.galaxy.core = Superficial35Swatch.Yellow;
        t.galaxy.position = new Vector2(-170f, -80f);
        t.stars.tintA = Superficial35Swatch.Gold;
        t.stars.tintB = Superficial35Swatch.Pink;
        ConfigureMidLayer(t, Superficial35Swatch.Umber, Superficial35Swatch.Clay,
            Superficial35Swatch.Plum, Superficial35Swatch.Wine, Superficial35Swatch.Black, Superficial35Swatch.Plum,
            Superficial35Swatch.Black, Superficial35Swatch.Umber, Superficial35Swatch.Clay);
    }

    static void ConfigureVerdant(SpaceBackgroundTheme t)
    {
        t.seed = 21;
        t.space.haze = Superficial35Swatch.Ink;
        t.nebula.ramp0 = Superficial35Swatch.Moss;
        t.nebula.ramp1 = Superficial35Swatch.Teal;
        t.nebula.ramp2 = Superficial35Swatch.Forest;
        t.nebula.ramp3 = Superficial35Swatch.Lime;
        t.nebula.accent0 = Superficial35Swatch.Olive;
        t.nebula.accent1 = Superficial35Swatch.Mint;
        t.band.glow = Superficial35Swatch.Ink;
        t.band.core = Superficial35Swatch.Moss;
        t.band.angle = 52f;
        t.galaxy.arms = Superficial35Swatch.Teal;
        t.galaxy.inner = Superficial35Swatch.Green;
        t.galaxy.core = Superficial35Swatch.Yellow;
        t.galaxy.position = new Vector2(140f, 90f);
        t.stars.tintA = Superficial35Swatch.Yellow;
        t.stars.tintB = Superficial35Swatch.Mint;
        ConfigureMidLayer(t, Superficial35Swatch.Moss, Superficial35Swatch.Teal,
            Superficial35Swatch.Ink, Superficial35Swatch.Moss, Superficial35Swatch.Black, Superficial35Swatch.Ink,
            Superficial35Swatch.Black, Superficial35Swatch.Moss, Superficial35Swatch.Charcoal);
    }
}
