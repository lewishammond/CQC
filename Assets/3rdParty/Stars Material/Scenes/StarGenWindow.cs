using UnityEngine;
using UnityEditor;

// Editor window that wraps StarGen.Generate() with a live, animated preview of the
// resulting material so you can see star/nebula changes without leaving the window.
public class StarGenWindow : EditorWindow
{
    private enum PreviewShape { Quad, Sphere }

    private PreviewRenderUtility previewUtil;
    private Material previewMaterial;
    private Mesh quadMesh;
    private Mesh sphereMesh;
    private PreviewShape shape = PreviewShape.Quad;

    private Vector2 orbit = new Vector2(0f, 0f);
    private float distance = 2.5f;
    private float exposure = 0.15f;
    private float baseStarBrightness = 1f;
    private float baseNebulaIntensity = 1f;
    private string status = "";

    [MenuItem("Tools/Star Generator/Open Window")]
    private static void Open()
    {
        var window = GetWindow<StarGenWindow>("Star Generator");
        window.minSize = new Vector2(340, 460);
        window.Show();
    }

    private void OnEnable()
    {
        previewUtil = new PreviewRenderUtility();
        previewUtil.camera.fieldOfView = 30f;
        previewUtil.camera.nearClipPlane = 0.05f;
        previewUtil.camera.farClipPlane = 100f;
        previewUtil.camera.clearFlags = CameraClearFlags.SolidColor;
        previewUtil.camera.backgroundColor = Color.black;
        previewUtil.ambientColor = Color.black;

        quadMesh = BuildPrimitiveMesh(PrimitiveType.Quad);
        sphereMesh = BuildPrimitiveMesh(PrimitiveType.Sphere);

        RefreshMaterial();

        // Drives the animated preview (twinkle, drifting nebula) at editor frame rate.
        EditorApplication.update += Repaint;
    }

    private void OnDisable()
    {
        EditorApplication.update -= Repaint;
        previewUtil?.Cleanup();
        previewUtil = null;
        if (previewMaterial != null) DestroyImmediate(previewMaterial);
    }

    private static Mesh BuildPrimitiveMesh(PrimitiveType type)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        Mesh mesh = go.GetComponent<MeshFilter>().sharedMesh;
        DestroyImmediate(go);
        return mesh;
    }

    private void RefreshMaterial()
    {
        Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(StarGen.OutputPath);
        if (previewMaterial != null) DestroyImmediate(previewMaterial);

        if (shader == null)
        {
            previewMaterial = null;
            status = "No compiled shader found yet at:\n" + StarGen.OutputPath;
            return;
        }

        previewMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        status = shader.isSupported ? "" : "Shader compiled with errors — check the Console.";

        baseStarBrightness = previewMaterial.HasProperty("_StarBrightness") ? previewMaterial.GetFloat("_StarBrightness") : 1f;
        baseNebulaIntensity = previewMaterial.HasProperty("_NebulaIntensity") ? previewMaterial.GetFloat("_NebulaIntensity") : 1f;
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(6);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Generate Shader Graph", GUILayout.Height(28)))
            {
                StarGen.Generate();
                AssetDatabase.Refresh();
                RefreshMaterial();
            }
            if (GUILayout.Button("Refresh Preview", GUILayout.Height(28), GUILayout.Width(110)))
            {
                RefreshMaterial();
            }
        }

        shape = (PreviewShape)EditorGUILayout.EnumPopup("Preview Shape", shape);
        exposure = EditorGUILayout.Slider(new GUIContent("Preview Exposure",
            "Scales _StarBrightness / _NebulaIntensity for THIS preview only — the graph's real defaults are untouched. " +
            "The preview has no tonemapping, so raw HDR values above 1.0 just clip to white; turn this down to actually see color."),
            exposure, 0.01f, 1f);

        EditorGUILayout.Space(6);

        Rect rect = GUILayoutUtility.GetRect(position.width, Mathf.Max(200f, position.height - 110f));
        HandleInput(rect);

        if (previewMaterial == null)
        {
            EditorGUI.HelpBox(rect, status + "\n\nClick Generate above to build it.", MessageType.Info);
        }
        else
        {
            DrawPreview(rect);
            if (status != "") EditorGUILayout.HelpBox(status, MessageType.Warning);
        }

        EditorGUILayout.HelpBox("Drag to orbit, scroll to zoom. The preview repaints continuously so time-based effects (twinkle, nebula drift) animate live.", MessageType.None);
    }

    private void HandleInput(Rect rect)
    {
        Event e = Event.current;
        if (!rect.Contains(e.mousePosition)) return;

        if (e.type == EventType.MouseDrag)
        {
            orbit.x += e.delta.x;
            orbit.y = Mathf.Clamp(orbit.y + e.delta.y, -89f, 89f);
            e.Use();
        }
        else if (e.type == EventType.ScrollWheel)
        {
            distance = Mathf.Clamp(distance + e.delta.y * 0.15f, 0.8f, 8f);
            e.Use();
        }
    }

    private void DrawPreview(Rect rect)
    {
        if (previewMaterial.HasProperty("_StarBrightness"))
            previewMaterial.SetFloat("_StarBrightness", baseStarBrightness * exposure);
        if (previewMaterial.HasProperty("_NebulaIntensity"))
            previewMaterial.SetFloat("_NebulaIntensity", baseNebulaIntensity * exposure);

        previewUtil.BeginPreview(rect, GUIStyle.none);

        Quaternion camRot = Quaternion.Euler(orbit.y, orbit.x, 0f);
        previewUtil.camera.transform.position = camRot * new Vector3(0f, 0f, -distance);
        previewUtil.camera.transform.rotation = camRot;

        Mesh mesh = shape == PreviewShape.Quad ? quadMesh : sphereMesh;
        Quaternion meshRot = shape == PreviewShape.Quad ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f);
        previewUtil.DrawMesh(mesh, Matrix4x4.TRS(Vector3.zero, meshRot, Vector3.one), previewMaterial, 0);

        previewUtil.camera.Render();
        Texture result = previewUtil.EndPreview();
        GUI.DrawTexture(rect, result, ScaleMode.StretchToFill, false);
    }
}
