using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Pipeline.Commands;

public static class SpaceBackgroundSetup
{
    const string GraphPath = "Assets/3rdParty/Stars Material/Material/Shaders/CustomStars.shadergraph";
    const string MaterialPath = "Assets/3rdParty/Stars Material/Material/Custom.mat";
    const string SourceGraphPath = "Assets/3rdParty/Stars Material/Material/Shaders/Univers.shadergraph";

    [CliCommand("setup_space_background", "Build the procedural, texture-free star background Shader Graph and scene quad.", MainThreadRequired = true)]
    public static string Run()
    {
        try { RestoreAndTweakCustomStars(); }
        catch (Exception ex) { Debug.LogException(ex); throw; }
        AssetDatabase.ImportAsset(GraphPath, ImportAssetOptions.ForceUpdate);
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(GraphPath);
        if (shader == null) throw new InvalidOperationException("Could not load the StarBackground Shader Graph.");

        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null)
        {
            material = new Material(shader) { name = "StarBackground" };
            AssetDatabase.CreateAsset(material, MaterialPath);
        }
        else material.shader = shader;
        SetColor(material, "_BaseColor", Color.white);
        SetColor(material, "_Color", Color.white);
        EditorUtility.SetDirty(material);

        var background = GameObject.Find("Space Background");
        if (background == null) background = GameObject.CreatePrimitive(PrimitiveType.Quad);
        background.name = "Space Background";
        background.transform.position = new Vector3(0f, 0f, 20f);
        background.transform.localScale = new Vector3(100f, 100f, 1f);
        background.GetComponent<MeshRenderer>().sharedMaterial = material;
        var collider = background.GetComponent<MeshCollider>();
        if (collider != null) UnityEngine.Object.DestroyImmediate(collider);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return GraphPath + " | " + MaterialPath + " | procedural stars only";
    }

    static void BuildGraph()
    {
        var graphType = typeof(UnityEditor.ShaderGraph.Drawing.HlslSourceType).Assembly.GetType("UnityEditor.ShaderGraph.GraphData");
        var fileUtilities = graphType.Assembly.GetType("UnityEditor.ShaderGraph.FileUtilities");
        var read = fileUtilities.GetMethod("TryReadGraphDataFromDisk", BindingFlags.Static | BindingFlags.NonPublic);
        var args = new object[] { SourceGraphPath, null };
        if (!(bool)read.Invoke(null, args)) throw new InvalidOperationException("Could not read " + SourceGraphPath);
        var graph = args[1];
        graphType.GetProperty("assetGuid").SetValue(graph, AssetDatabase.AssetPathToGUID(GraphPath));

        var nodeType = graphType.Assembly.GetType("UnityEditor.ShaderGraph.AbstractMaterialNode");
        var blockType = graphType.Assembly.GetType("UnityEditor.ShaderGraph.BlockNode");
        var getNodes = graphType.GetMethod("GetNodes").MakeGenericMethod(nodeType);
        var existing = new List<object>();
        foreach (var node in (IEnumerable)getNodes.Invoke(graph, null))
            if (!blockType.IsInstanceOfType(node)) existing.Add(node);
        var removeNode = graphType.GetMethod("RemoveNode");
        foreach (var node in existing) removeNode.Invoke(graph, new[] { node });

        var slotType = Enum.Parse(graphType.Assembly.GetType("UnityEditor.Graphing.SlotType"), "Input");
        var outputSlotType = Enum.Parse(graphType.Assembly.GetType("UnityEditor.Graphing.SlotType"), "Output");
        var stage = Enum.Parse(graphType.Assembly.GetType("UnityEditor.ShaderGraph.ShaderStageCapability"), "All");
        var uv = NewNode(graphType, graph, "UnityEditor.ShaderGraph.UVNode");
        var noiseA = NewNode(graphType, graph, "UnityEditor.ShaderGraph.VoronoiNode");
        var noiseB = NewNode(graphType, graph, "UnityEditor.ShaderGraph.VoronoiNode");
        var stepA = NewNode(graphType, graph, "UnityEditor.ShaderGraph.SmoothstepNode");
        var stepB = NewNode(graphType, graph, "UnityEditor.ShaderGraph.SmoothstepNode");
        var invertA = NewNode(graphType, graph, "UnityEditor.ShaderGraph.OneMinusNode");
        var invertB = NewNode(graphType, graph, "UnityEditor.ShaderGraph.OneMinusNode");
        var add = NewNode(graphType, graph, "UnityEditor.ShaderGraph.AddNode");
        var lerp = NewNode(graphType, graph, "UnityEditor.ShaderGraph.LerpNode");
        var nebulaNoise = NewNode(graphType, graph, "UnityEditor.ShaderGraph.NoiseNode");
        var nebulaLerp = NewNode(graphType, graph, "UnityEditor.ShaderGraph.LerpNode");
        var camera = NewNode(graphType, graph, "UnityEditor.ShaderGraph.CameraNode");
        var cameraSplit = NewNode(graphType, graph, "UnityEditor.ShaderGraph.SplitNode");
        var cameraCombine = NewNode(graphType, graph, "UnityEditor.ShaderGraph.CombineNode");
        var starOffsetScale = NewNode(graphType, graph, "UnityEditor.ShaderGraph.MultiplyNode");
        var nebulaOffsetScale = NewNode(graphType, graph, "UnityEditor.ShaderGraph.MultiplyNode");
        var starUV = NewNode(graphType, graph, "UnityEditor.ShaderGraph.TilingAndOffsetNode");
        var nebulaUV = NewNode(graphType, graph, "UnityEditor.ShaderGraph.TilingAndOffsetNode");
        var backgroundColor = NewNode(graphType, graph, "UnityEditor.ShaderGraph.ColorNode");
        var nebulaColor = NewNode(graphType, graph, "UnityEditor.ShaderGraph.ColorNode");
        var starColor = NewNode(graphType, graph, "UnityEditor.ShaderGraph.ColorNode");
        var outputSplit = NewNode(graphType, graph, "UnityEditor.ShaderGraph.SplitNode");
        var outputCombine = NewNode(graphType, graph, "UnityEditor.ShaderGraph.CombineNode");
        var sphereCenter = NewNode(graphType, graph, "UnityEditor.ShaderGraph.Vector2Node");
        var sphereDistance = NewNode(graphType, graph, "UnityEditor.ShaderGraph.DistanceNode");
        var sphereFalloff = NewNode(graphType, graph, "UnityEditor.ShaderGraph.SmoothstepNode");
        var sphereInvert = NewNode(graphType, graph, "UnityEditor.ShaderGraph.OneMinusNode");
        var starMask = NewNode(graphType, graph, "UnityEditor.ShaderGraph.MultiplyNode");
        SetSlotValue(noiseA, 2, 90f);
        SetSlotValue(noiseB, 2, 35f);
        SetSlotValue(nebulaNoise, 1, 3.2f);
        SetSlotValue(starOffsetScale, 1, 0.00003f);
        SetSlotValue(nebulaOffsetScale, 1, 0.00001f);
        SetSlotValue(stepA, 0, 0.012f);
        SetSlotValue(stepA, 1, 0.105f);
        SetSlotValue(stepB, 0, 0.020f);
        SetSlotValue(stepB, 1, 0.145f);
        SetColorNode(backgroundColor, new Color(0.01f, 0.016f, 0.065f, 1f));
        SetColorNode(nebulaColor, new Color(0.045f, 0.035f, 0.20f, 1f));
        SetColorNode(starColor, new Color(1.0f, 0.92f, 0.75f, 1f));
        SetVector2Node(sphereCenter, new Vector2(0.5f, 0.5f));
        SetSlotValue(sphereFalloff, 0, 0.38f);
        SetSlotValue(sphereFalloff, 1, 0.49f);

        var getSlotReference = nodeType.GetMethod("GetSlotReference");
        var connect = graphType.GetMethod("Connect");
        connect.Invoke(graph, new[] { getSlotReference.Invoke(uv, new object[] { 0 }), getSlotReference.Invoke(starUV, new object[] { 0 }) });
        connect.Invoke(graph, new[] { getSlotReference.Invoke(uv, new object[] { 0 }), getSlotReference.Invoke(nebulaUV, new object[] { 0 }) });
        connect.Invoke(graph, new[] { getSlotReference.Invoke(camera, new object[] { 0 }), getSlotReference.Invoke(cameraSplit, new object[] { 0 }) });
        connect.Invoke(graph, new[] { getSlotReference.Invoke(cameraSplit, new object[] { 1 }), getSlotReference.Invoke(cameraCombine, new object[] { 0 }) });
        connect.Invoke(graph, new[] { getSlotReference.Invoke(cameraSplit, new object[] { 2 }), getSlotReference.Invoke(cameraCombine, new object[] { 1 }) });
        connect.Invoke(graph, new[] { getSlotReference.Invoke(cameraCombine, new object[] { 6 }), getSlotReference.Invoke(starOffsetScale, new object[] { 0 }) });
        connect.Invoke(graph, new[] { getSlotReference.Invoke(cameraCombine, new object[] { 6 }), getSlotReference.Invoke(nebulaOffsetScale, new object[] { 0 }) });
        connect.Invoke(graph, new[] { getSlotReference.Invoke(starOffsetScale, new object[] { 2 }), getSlotReference.Invoke(starUV, new object[] { 2 }) });
        connect.Invoke(graph, new[] { getSlotReference.Invoke(nebulaOffsetScale, new object[] { 2 }), getSlotReference.Invoke(nebulaUV, new object[] { 2 }) });
        connect.Invoke(graph, new[] { getSlotReference.Invoke(starUV, new object[] { 3 }), getSlotReference.Invoke(noiseA, new object[] { 0 }) });
        connect.Invoke(graph, new[] { getSlotReference.Invoke(starUV, new object[] { 3 }), getSlotReference.Invoke(noiseB, new object[] { 0 }) });
        connect.Invoke(graph, new[] { getSlotReference.Invoke(noiseA, new object[] { 3 }), getSlotReference.Invoke(stepA, new object[] { 2 }) });
        connect.Invoke(graph, new[] { getSlotReference.Invoke(noiseB, new object[] { 3 }), getSlotReference.Invoke(stepB, new object[] { 2 }) });
        connect.Invoke(graph, new[] { getSlotReference.Invoke(stepA, new object[] { 3 }), getSlotReference.Invoke(invertA, new object[] { 0 }) });
        connect.Invoke(graph, new[] { getSlotReference.Invoke(stepB, new object[] { 3 }), getSlotReference.Invoke(invertB, new object[] { 0 }) });
        connect.Invoke(graph, new[] { getSlotReference.Invoke(invertA, new object[] { 1 }), getSlotReference.Invoke(add, new object[] { 0 }) });
        connect.Invoke(graph, new[] { getSlotReference.Invoke(invertB, new object[] { 1 }), getSlotReference.Invoke(add, new object[] { 1 }) });
        connect.Invoke(graph, new[] { getSlotReference.Invoke(backgroundColor, new object[] { 0 }), getSlotReference.Invoke(lerp, new object[] { 0 }) });
        connect.Invoke(graph, new[] { getSlotReference.Invoke(backgroundColor, new object[] { 0 }), getSlotReference.Invoke(nebulaLerp, new object[] { 0 }) });
        connect.Invoke(graph, new[] { getSlotReference.Invoke(nebulaColor, new object[] { 0 }), getSlotReference.Invoke(nebulaLerp, new object[] { 1 }) });
        connect.Invoke(graph, new[] { getSlotReference.Invoke(nebulaUV, new object[] { 3 }), getSlotReference.Invoke(nebulaNoise, new object[] { 0 }) });
        connect.Invoke(graph, new[] { getSlotReference.Invoke(nebulaNoise, new object[] { 2 }), getSlotReference.Invoke(nebulaLerp, new object[] { 2 }) });
        connect.Invoke(graph, new[] { getSlotReference.Invoke(nebulaLerp, new object[] { 3 }), getSlotReference.Invoke(lerp, new object[] { 0 }) });
        connect.Invoke(graph, new[] { getSlotReference.Invoke(starColor, new object[] { 0 }), getSlotReference.Invoke(lerp, new object[] { 1 }) });
        connect.Invoke(graph, new[] { getSlotReference.Invoke(add, new object[] { 2 }), getSlotReference.Invoke(lerp, new object[] { 2 }) });
        var baseColor = FindBlock(graph, "SurfaceDescription.BaseColor");
        connect.Invoke(graph, new[] { getSlotReference.Invoke(uv, new object[] { 0 }), getSlotReference.Invoke(sphereDistance, new object[] { 0 }) });
        connect.Invoke(graph, new[] { getSlotReference.Invoke(sphereCenter, new object[] { 0 }), getSlotReference.Invoke(sphereDistance, new object[] { 1 }) });
        connect.Invoke(graph, new[] { getSlotReference.Invoke(sphereDistance, new object[] { 2 }), getSlotReference.Invoke(sphereFalloff, new object[] { 2 }) });
        connect.Invoke(graph, new[] { getSlotReference.Invoke(sphereFalloff, new object[] { 3 }), getSlotReference.Invoke(sphereInvert, new object[] { 0 }) });
        connect.Invoke(graph, new[] { getSlotReference.Invoke(add, new object[] { 2 }), getSlotReference.Invoke(starMask, new object[] { 0 }) });
        connect.Invoke(graph, new[] { getSlotReference.Invoke(sphereInvert, new object[] { 1 }), getSlotReference.Invoke(starMask, new object[] { 1 }) });
        connect.Invoke(graph, new[] { getSlotReference.Invoke(starMask, new object[] { 2 }), getSlotReference.Invoke(lerp, new object[] { 2 }) });
        // Feed the Lerp result directly to the surface; the old split/combine
        // path used the wrong output slot and produced a black material.
        connect.Invoke(graph, new[] { getSlotReference.Invoke(lerp, new object[] { 3 }), getSlotReference.Invoke(baseColor, new object[] { 0 }) });
        var emission = FindBlock(graph, "SurfaceDescription.Emission");
        connect.Invoke(graph, new[] { getSlotReference.Invoke(lerp, new object[] { 3 }), getSlotReference.Invoke(emission, new object[] { 0 }) });

        graphType.GetMethod("ValidateGraph").Invoke(graph, null);
        var write = fileUtilities.GetMethod("WriteShaderGraphToDisk", BindingFlags.Static | BindingFlags.Public) ?? fileUtilities.GetMethod("WriteShaderGraphToDisk", BindingFlags.Static | BindingFlags.NonPublic);
        write.Invoke(null, new[] { GraphPath, graph });
    }

    static void RestoreAndTweakCustomStars()
    {
        var graphType = typeof(UnityEditor.ShaderGraph.Drawing.HlslSourceType).Assembly.GetType("UnityEditor.ShaderGraph.GraphData");
        var fileUtilities = graphType.Assembly.GetType("UnityEditor.ShaderGraph.FileUtilities");
        var read = fileUtilities.GetMethod("TryReadGraphDataFromDisk", BindingFlags.Static | BindingFlags.NonPublic);
        var args = new object[] { SourceGraphPath, null };
        if (!(bool)read.Invoke(null, args)) throw new InvalidOperationException("Could not read " + SourceGraphPath);
        var graph = args[1];
        graphType.GetProperty("assetGuid").SetValue(graph, AssetDatabase.AssetPathToGUID(GraphPath));

        var gradientType = graphType.Assembly.GetType("UnityEditor.ShaderGraph.GradientNoiseNode");
        var getNodes = graphType.GetMethod("GetNodes").MakeGenericMethod(gradientType);
        var gradients = new List<object>();
        foreach (var node in (IEnumerable)getNodes.Invoke(graph, null)) gradients.Add(node);
        for (var i = 0; i < gradients.Count; i++) SetSlotValue(gradients[i], 1, i == 0 ? 160f : 90f);

        var powerType = graphType.Assembly.GetType("UnityEditor.ShaderGraph.PowerNode");
        var powerNodes = graphType.GetMethod("GetNodes").MakeGenericMethod(powerType);
        // Keep the source graph's two star layers, but tighten their existing
        // power inputs so the noise becomes isolated pinpoints instead of blobs.
        foreach (var node in (IEnumerable)powerNodes.Invoke(graph, null)) SetSlotValue(node, 1, 48f);

        graphType.GetMethod("ValidateGraph").Invoke(graph, null);
        var write = fileUtilities.GetMethod("WriteShaderGraphToDisk", BindingFlags.Static | BindingFlags.Public) ?? fileUtilities.GetMethod("WriteShaderGraphToDisk", BindingFlags.Static | BindingFlags.NonPublic);
        write.Invoke(null, new[] { GraphPath, graph });
    }

    static object AddSlot(object node, string typeName, object[] args)
    {
        var type = node.GetType().Assembly.GetType(typeName);
        var slot = Activator.CreateInstance(type, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, args, null);
        node.GetType().GetMethod("AddSlot").Invoke(node, new object[] { slot, true, true });
        return slot;
    }

    static object NewNode(Type graphType, object graph, string typeName)
    {
        var node = Activator.CreateInstance(graphType.Assembly.GetType(typeName));
        graphType.GetMethod("AddNode").Invoke(graph, new object[] { node, true });
        return node;
    }

    static void SetSlotValue(object node, int slotId, float value)
    {
        var slot = node.GetType().GetMethod("FindSlot").MakeGenericMethod(node.GetType().Assembly.GetType("UnityEditor.ShaderGraph.MaterialSlot")).Invoke(node, new object[] { slotId });
        var property = slot.GetType().GetProperty("value");
        if (property == null) return;
        if (property.PropertyType == typeof(Vector4)) property.SetValue(slot, new Vector4(value, value, value, value));
        else if (property.PropertyType == typeof(Matrix4x4)) property.SetValue(slot, Matrix4x4.Scale(new Vector3(value, value, value)));
        else property.SetValue(slot, value);
    }

    static void SetColorNode(object node, Color value)
    {
        var colorType = node.GetType().GetProperty("color").PropertyType;
        var modeType = colorType.GetField("mode")?.FieldType;
        var mode = Enum.Parse(modeType, "Default");
        var colorValue = Activator.CreateInstance(colorType, new object[] { value, mode });
        node.GetType().GetProperty("color").SetValue(node, colorValue);
    }

    static void SetVector2Node(object node, Vector2 value)
    {
        var property = node.GetType().GetProperty("value");
        if (property != null) property.SetValue(node, value);
    }

    static object FindBlock(object graph, string name)
    {
        var graphType = graph.GetType();
        var blockType = graphType.Assembly.GetType("UnityEditor.ShaderGraph.BlockNode");
        var getNodes = graphType.GetMethod("GetNodes").MakeGenericMethod(blockType);
        foreach (var node in (IEnumerable)getNodes.Invoke(graph, null))
            if ((string)node.GetType().GetProperty("name").GetValue(node) == name) return node;
        throw new InvalidOperationException("Missing graph block " + name);
    }

    static void SetColor(Material material, string property, Color value) { if (material.HasProperty(property)) material.SetColor(property, value); }
}
