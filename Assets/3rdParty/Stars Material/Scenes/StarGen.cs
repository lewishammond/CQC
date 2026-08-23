using UnityEngine;
using UnityEditor;
using System;
using System.Text;
using System.Collections.Generic;
using System.IO;
using System.Globalization;

public static class StarGen
{
    internal const string OutputPath = "Assets/3rdParty/Stars Material/Material/Shaders/CustomForStars.shadergraph";

    [MenuItem("Tools/Star Generator/Generate Shader Graph")]
    private static void GenerateMenuItem()
    {
        Generate();
        AssetDatabase.Refresh();
        Debug.Log("StarGen: wrote shader graph to " + OutputPath);
    }

    private static StringBuilder objs;
    private static StringBuilder edges;
    private static List<string> nodeGuids;
    private static List<string> propGuids;
    private static bool firstEdge;
    private static CultureInfo ci = CultureInfo.InvariantCulture;

    private static string F(float v) => v.ToString("0.0######", ci);
    private static string G() => Guid.NewGuid().ToString("N");
    private static void O(string body) { objs.Append(body.Trim()); objs.Append("\n\n"); }
    
    private static void Edge(string fromG, int fromS, string toG, int toS)
    {
        if (!firstEdge) edges.Append(",\n");
        firstEdge = false;
        edges.Append("        {\n");
        edges.Append("            \"m_OutputSlot\": { \"m_Node\": { \"m_Id\": \"" + fromG + "\" }, \"m_SlotId\": " + fromS + " },\n");
        edges.Append("            \"m_InputSlot\": { \"m_Node\": { \"m_Id\": \"" + toG + "\" }, \"m_SlotId\": " + toS + " }\n");
        edges.Append("        }");
    }

    private static string Head(string g, string type, string name, int sgVer, string slots, string extra)
    {
        return "{ \"m_SGVersion\": " + sgVer + ", \"m_Type\": \"" + type + "\", \"m_ObjectId\": \"" + g + "\", \"m_Group\": { \"m_Id\": \"\" }, \"m_Name\": \"" + name + "\", \"m_DrawState\": { \"m_Expanded\": true, \"m_Position\": { \"serializedVersion\": \"2\", \"x\": 0.0, \"y\": 0.0, \"width\": 100.0, \"height\": 100.0 } }, \"m_Slots\": [ " + slots + " ], \"synonyms\": [], \"m_Precision\": 0, \"m_PreviewExpanded\": true, \"m_DismissedVersion\": 0, \"m_PreviewMode\": 0, \"m_CustomColors\": { \"m_SerializableColors\": [] }" + extra + " }";
    }

    private static string SL(params string[] ids)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < ids.Length; i++) { if (i > 0) sb.Append(", "); sb.Append("{ \"m_Id\": \"" + ids[i] + "\" }"); }
        return sb.ToString();
    }

    private static string BlockNode(string desc, string slotG) {
        string g=G();
        O(Head(g, "UnityEditor.ShaderGraph.BlockNode", desc, 0, SL(slotG), ", \"m_SerializedDescriptor\": \"" + desc + "\""));
        nodeGuids.Add(g); return g;
    }

    private static string Node_Voronoi(float angle) {
        string g=G(), s0=G(), s1=G(), s2=G(), s3=G(), s4=G();
        O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.UVMaterialSlot\", \"m_ObjectId\": \""+s0+"\", \"m_Id\": 0, \"m_DisplayName\": \"UV\", \"m_SlotType\": 0, \"m_Hidden\": false, \"m_ShaderOutputName\": \"UV\", \"m_StageCapability\": 3, \"m_Value\": { \"x\": 0.0, \"y\": 0.0 }, \"m_DefaultValue\": { \"x\": 0.0, \"y\": 0.0 }, \"m_Labels\": [], \"m_Channel\": 0 }");
        O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.Vector1MaterialSlot\", \"m_ObjectId\": \""+s1+"\", \"m_Id\": 1, \"m_DisplayName\": \"AngleOffset\", \"m_SlotType\": 0, \"m_Hidden\": false, \"m_ShaderOutputName\": \"AngleOffset\", \"m_StageCapability\": 3, \"m_Value\": "+F(angle)+", \"m_DefaultValue\": 0.0, \"m_Labels\": [] }");
        O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.Vector1MaterialSlot\", \"m_ObjectId\": \""+s2+"\", \"m_Id\": 2, \"m_DisplayName\": \"CellDensity\", \"m_SlotType\": 0, \"m_Hidden\": false, \"m_ShaderOutputName\": \"CellDensity\", \"m_StageCapability\": 3, \"m_Value\": 5.0, \"m_DefaultValue\": 0.0, \"m_Labels\": [] }");
        O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.Vector1MaterialSlot\", \"m_ObjectId\": \""+s3+"\", \"m_Id\": 3, \"m_DisplayName\": \"Out\", \"m_SlotType\": 1, \"m_Hidden\": false, \"m_ShaderOutputName\": \"Out\", \"m_StageCapability\": 3, \"m_Value\": 0.0, \"m_DefaultValue\": 0.0, \"m_Labels\": [] }");
        O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.Vector1MaterialSlot\", \"m_ObjectId\": \""+s4+"\", \"m_Id\": 4, \"m_DisplayName\": \"Cells\", \"m_SlotType\": 1, \"m_Hidden\": false, \"m_ShaderOutputName\": \"Cells\", \"m_StageCapability\": 3, \"m_Value\": 0.0, \"m_DefaultValue\": 0.0, \"m_Labels\": [] }");
        O(Head(g, "UnityEditor.ShaderGraph.VoronoiNode", "Voronoi", 1, SL(s0, s1, s2, s3, s4), ", \"m_HashType\": 0"));
        nodeGuids.Add(g); return g;
    }

    private static string Node_Dyn1(string type, string name) {
        string g=G(), a=G(), o=G();
        O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.DynamicVectorMaterialSlot\", \"m_ObjectId\": \""+a+"\", \"m_Id\": 0, \"m_DisplayName\": \"In\", \"m_SlotType\": 0, \"m_Hidden\": false, \"m_ShaderOutputName\": \"In\", \"m_StageCapability\": 3, \"m_Value\": { \"x\": 0.0, \"y\": 0.0, \"z\": 0.0, \"w\": 0.0 }, \"m_DefaultValue\": { \"x\": 0.0, \"y\": 0.0, \"z\": 0.0, \"w\": 0.0 } }");
        O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.DynamicVectorMaterialSlot\", \"m_ObjectId\": \""+o+"\", \"m_Id\": 1, \"m_DisplayName\": \"Out\", \"m_SlotType\": 1, \"m_Hidden\": false, \"m_ShaderOutputName\": \"Out\", \"m_StageCapability\": 3, \"m_Value\": { \"x\": 0.0, \"y\": 0.0, \"z\": 0.0, \"w\": 0.0 }, \"m_DefaultValue\": { \"x\": 0.0, \"y\": 0.0, \"z\": 0.0, \"w\": 0.0 } }");
        O(Head(g, type, name, 0, SL(a, o), ""));
        nodeGuids.Add(g); return g;
    }

    private static string Node_Math2(string type, string name, float bVal) {
        string g=G(), a=G(), b=G(), o=G();
        O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.DynamicVectorMaterialSlot\", \"m_ObjectId\": \""+a+"\", \"m_Id\": 0, \"m_DisplayName\": \"A\", \"m_SlotType\": 0, \"m_Hidden\": false, \"m_ShaderOutputName\": \"A\", \"m_StageCapability\": 3, \"m_Value\": { \"x\": 0.0, \"y\": 0.0, \"z\": 0.0, \"w\": 0.0 }, \"m_DefaultValue\": { \"x\": 0.0, \"y\": 0.0, \"z\": 0.0, \"w\": 0.0 } }");
        O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.DynamicVectorMaterialSlot\", \"m_ObjectId\": \""+b+"\", \"m_Id\": 1, \"m_DisplayName\": \"B\", \"m_SlotType\": 0, \"m_Hidden\": false, \"m_ShaderOutputName\": \"B\", \"m_StageCapability\": 3, \"m_Value\": { \"x\": "+F(bVal)+", \"y\": "+F(bVal)+", \"z\": "+F(bVal)+", \"w\": "+F(bVal)+" }, \"m_DefaultValue\": { \"x\": 0.0, \"y\": 0.0, \"z\": 0.0, \"w\": 0.0 } }");
        O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.DynamicVectorMaterialSlot\", \"m_ObjectId\": \""+o+"\", \"m_Id\": 2, \"m_DisplayName\": \"Out\", \"m_SlotType\": 1, \"m_Hidden\": false, \"m_ShaderOutputName\": \"Out\", \"m_StageCapability\": 3, \"m_Value\": { \"x\": 0.0, \"y\": 0.0, \"z\": 0.0, \"w\": 0.0 }, \"m_DefaultValue\": { \"x\": 0.0, \"y\": 0.0, \"z\": 0.0, \"w\": 0.0 } }");
        O(Head(g, type, name, 0, SL(a, b, o), type.Contains("Multiply")?", \"m_MinDimension\": 0":""));
        nodeGuids.Add(g); return g;
    }

    private static string Node_Math3(string type, string name) {
        string g=G(), a=G(), b=G(), t=G(), o=G();
        O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.DynamicVectorMaterialSlot\", \"m_ObjectId\": \""+a+"\", \"m_Id\": 0, \"m_DisplayName\": \"A\", \"m_SlotType\": 0, \"m_Hidden\": false, \"m_ShaderOutputName\": \"A\", \"m_StageCapability\": 3, \"m_Value\": { \"x\": 0.0, \"y\": 0.0, \"z\": 0.0, \"w\": 0.0 }, \"m_DefaultValue\": { \"x\": 0.0, \"y\": 0.0, \"z\": 0.0, \"w\": 0.0 } }");
        O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.DynamicVectorMaterialSlot\", \"m_ObjectId\": \""+b+"\", \"m_Id\": 1, \"m_DisplayName\": \"B\", \"m_SlotType\": 0, \"m_Hidden\": false, \"m_ShaderOutputName\": \"B\", \"m_StageCapability\": 3, \"m_Value\": { \"x\": 1.0, \"y\": 1.0, \"z\": 1.0, \"w\": 1.0 }, \"m_DefaultValue\": { \"x\": 0.0, \"y\": 0.0, \"z\": 0.0, \"w\": 0.0 } }");
        O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.DynamicVectorMaterialSlot\", \"m_ObjectId\": \""+t+"\", \"m_Id\": 2, \"m_DisplayName\": \"T\", \"m_SlotType\": 0, \"m_Hidden\": false, \"m_ShaderOutputName\": \"T\", \"m_StageCapability\": 3, \"m_Value\": { \"x\": 0.0, \"y\": 0.0, \"z\": 0.0, \"w\": 0.0 }, \"m_DefaultValue\": { \"x\": 0.0, \"y\": 0.0, \"z\": 0.0, \"w\": 0.0 } }");
        O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.DynamicVectorMaterialSlot\", \"m_ObjectId\": \""+o+"\", \"m_Id\": 3, \"m_DisplayName\": \"Out\", \"m_SlotType\": 1, \"m_Hidden\": false, \"m_ShaderOutputName\": \"Out\", \"m_StageCapability\": 3, \"m_Value\": { \"x\": 0.0, \"y\": 0.0, \"z\": 0.0, \"w\": 0.0 }, \"m_DefaultValue\": { \"x\": 0.0, \"y\": 0.0, \"z\": 0.0, \"w\": 0.0 } }");
        O(Head(g, type, name, 0, SL(a, b, t, o), ""));
        nodeGuids.Add(g); return g;
    }

    private static string Node_Step() {
        string g=G(), a=G(), b=G(), o=G();
        O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.DynamicVectorMaterialSlot\", \"m_ObjectId\": \""+a+"\", \"m_Id\": 0, \"m_DisplayName\": \"Edge\", \"m_SlotType\": 0, \"m_Hidden\": false, \"m_ShaderOutputName\": \"Edge\", \"m_StageCapability\": 3, \"m_Value\": { \"x\": 0.5, \"y\": 0.5, \"z\": 0.5, \"w\": 0.5 }, \"m_DefaultValue\": { \"x\": 0.0, \"y\": 0.0, \"z\": 0.0, \"w\": 0.0 } }");
        O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.DynamicVectorMaterialSlot\", \"m_ObjectId\": \""+b+"\", \"m_Id\": 1, \"m_DisplayName\": \"In\", \"m_SlotType\": 0, \"m_Hidden\": false, \"m_ShaderOutputName\": \"In\", \"m_StageCapability\": 3, \"m_Value\": { \"x\": 0.0, \"y\": 0.0, \"z\": 0.0, \"w\": 0.0 }, \"m_DefaultValue\": { \"x\": 0.0, \"y\": 0.0, \"z\": 0.0, \"w\": 0.0 } }");
        O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.DynamicVectorMaterialSlot\", \"m_ObjectId\": \""+o+"\", \"m_Id\": 2, \"m_DisplayName\": \"Out\", \"m_SlotType\": 1, \"m_Hidden\": false, \"m_ShaderOutputName\": \"Out\", \"m_StageCapability\": 3, \"m_Value\": { \"x\": 0.0, \"y\": 0.0, \"z\": 0.0, \"w\": 0.0 }, \"m_DefaultValue\": { \"x\": 0.0, \"y\": 0.0, \"z\": 0.0, \"w\": 0.0 } }");
        O(Head(g, "UnityEditor.ShaderGraph.StepNode", "Step", 0, SL(a, b, o), ""));
        nodeGuids.Add(g); return g;
    }

    private static string Node_UV() {
        string g=G(), o=G();
        O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.UVMaterialSlot\", \"m_ObjectId\": \""+o+"\", \"m_Id\": 0, \"m_DisplayName\": \"UV\", \"m_SlotType\": 1, \"m_Hidden\": false, \"m_ShaderOutputName\": \"Out\", \"m_StageCapability\": 3, \"m_Value\": { \"x\": 0.0, \"y\": 0.0 }, \"m_DefaultValue\": { \"x\": 0.0, \"y\": 0.0 }, \"m_Labels\": [], \"m_Channel\": 0 }");
        O(Head(g, "UnityEditor.ShaderGraph.UVNode", "UV", 0, SL(o), ", \"m_Channel\": 0"));
        nodeGuids.Add(g); return g;
    }

    private static string Node_Vector2(float yDefault = 0f) {
        string g=G(), x=G(), y=G(), o=G();
        O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.Vector1MaterialSlot\", \"m_ObjectId\": \""+x+"\", \"m_Id\": 1, \"m_DisplayName\": \"X\", \"m_SlotType\": 0, \"m_Hidden\": false, \"m_ShaderOutputName\": \"X\", \"m_StageCapability\": 3, \"m_Value\": 0.0, \"m_DefaultValue\": 0.0, \"m_Labels\": [] }");
        O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.Vector1MaterialSlot\", \"m_ObjectId\": \""+y+"\", \"m_Id\": 2, \"m_DisplayName\": \"Y\", \"m_SlotType\": 0, \"m_Hidden\": false, \"m_ShaderOutputName\": \"Y\", \"m_StageCapability\": 3, \"m_Value\": "+F(yDefault)+", \"m_DefaultValue\": 0.0, \"m_Labels\": [\"Y\"] }");
        O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.Vector2MaterialSlot\", \"m_ObjectId\": \""+o+"\", \"m_Id\": 0, \"m_DisplayName\": \"Out\", \"m_SlotType\": 1, \"m_Hidden\": false, \"m_ShaderOutputName\": \"Out\", \"m_StageCapability\": 3, \"m_Value\": { \"x\": 0.0, \"y\": 0.0 }, \"m_DefaultValue\": { \"x\": 0.0, \"y\": 0.0 }, \"m_Labels\": [] }");
        O(Head(g, "UnityEditor.ShaderGraph.Vector2Node", "Vector 2", 0, SL(x, y, o), ", \"m_Value\": { \"x\": 0.0, \"y\": "+F(yDefault)+" }"));
        nodeGuids.Add(g); return g;
    }

    private static string Node_Gradient(string name, string colorKeys, string alphaKeys) {
        string g = G(), o = G();
        O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.GradientMaterialSlot\", \"m_ObjectId\": \""+o+"\", \"m_Id\": 0, \"m_DisplayName\": \"Out\", \"m_SlotType\": 1, \"m_Hidden\": false, \"m_ShaderOutputName\": \"Out\", \"m_StageCapability\": 3 }");
        O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.GradientNode\", \"m_ObjectId\": \""+g+"\", \"m_Group\": { \"m_Id\": \"\" }, \"m_Name\": \""+name+"\", \"m_DrawState\": { \"m_Expanded\": true, \"m_Position\": { \"serializedVersion\": \"2\", \"x\": 0.0, \"y\": 0.0, \"width\": 208.0, \"height\": 104.0 } }, \"m_Slots\": [ { \"m_Id\": \""+o+"\" } ], \"synonyms\": [\"ramp\"], \"m_Precision\": 0, \"m_PreviewExpanded\": true, \"m_DismissedVersion\": 0, \"m_PreviewMode\": 0, \"m_CustomColors\": { \"m_SerializableColors\": [] }, \"m_Value\": 0.0, \"m_SerializableColorKeys\": ["+colorKeys+"], \"m_SerializableAlphaKeys\": ["+alphaKeys+"], \"m_SerializableMode\": 0 }");
        nodeGuids.Add(g); return g;
    }

    private static string Node_SampleGradient(string gradientG, string timeG, int timeSlot) {
        string g=G(), gradient=G(), time=G(), output=G();
        O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.GradientInputMaterialSlot\", \"m_ObjectId\": \""+gradient+"\", \"m_Id\": 0, \"m_DisplayName\": \"Gradient\", \"m_SlotType\": 0, \"m_Hidden\": false, \"m_ShaderOutputName\": \"Gradient\", \"m_StageCapability\": 3 }");
        O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.Vector1MaterialSlot\", \"m_ObjectId\": \""+time+"\", \"m_Id\": 1, \"m_DisplayName\": \"Time\", \"m_SlotType\": 0, \"m_Hidden\": false, \"m_ShaderOutputName\": \"Time\", \"m_StageCapability\": 3, \"m_Value\": 0.0, \"m_DefaultValue\": 0.0, \"m_Labels\": [] }");
        O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.Vector4MaterialSlot\", \"m_ObjectId\": \""+output+"\", \"m_Id\": 2, \"m_DisplayName\": \"Out\", \"m_SlotType\": 1, \"m_Hidden\": false, \"m_ShaderOutputName\": \"Out\", \"m_StageCapability\": 3, \"m_Value\": { \"x\": 0.0, \"y\": 0.0, \"z\": 0.0, \"w\": 0.0 }, \"m_DefaultValue\": { \"x\": 0.0, \"y\": 0.0, \"z\": 0.0, \"w\": 0.0 }, \"m_Labels\": [] }");
        O(Head(g, "UnityEditor.ShaderGraph.SampleGradient", "Sample Gradient", 1, SL(gradient, time, output), ""));
        nodeGuids.Add(g); Edge(gradientG, 0, g, 0); Edge(timeG, timeSlot, g, 1); return g;
    }

    // Samples a 1D-style colour LUT texture (property from Prop_Tex2D) using a scalar
    // value as the horizontal coordinate; V is pinned to 0.5 so any texture height works.
    // The value is saturated first so out-of-range inputs (e.g. the nebula sum, which can
    // exceed 1.0) clamp to the end colour instead of depending on the texture's own wrap
    // mode (Sample Texture 2D's Sampler input is left unconnected, so wrap would otherwise
    // fall back to Shader Graph's default inline sampler, not the asset's import setting).
    // Returns the Sample Texture 2D node's guid; its RGBA output is slot id 0.
    private static string Node_SampleLUT(string texPropG, string valueG, int valueSlot) {
        string sat = Node_Dyn1("UnityEditor.ShaderGraph.SaturateNode", "Saturate");
        Edge(valueG, valueSlot, sat, 0);
        string uv = Node_Vector2(0.5f);
        Edge(sat, 1, uv, 1); // drive UV.X with the saturated scalar
        string tex = Node_SampleTex2D();
        Edge(texPropG, 0, tex, 1); // Texture2D property Out -> Sample Texture 2D "Texture"
        Edge(uv, 0, tex, 2);       // Vector2 Out -> Sample Texture 2D "UV"
        return tex;
    }

    private static string Node_SampleTex2D() {
        string g=G(), rgba=G(), r=G(), gg=G(), b=G(), a=G(), tex=G(), uv=G(), sam=G();
        O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.Vector4MaterialSlot\", \"m_ObjectId\": \""+rgba+"\", \"m_Id\": 0, \"m_DisplayName\": \"RGBA\", \"m_SlotType\": 1, \"m_Hidden\": false, \"m_ShaderOutputName\": \"RGBA\", \"m_StageCapability\": 2, \"m_Value\": { \"x\": 0.0, \"y\": 0.0, \"z\": 0.0, \"w\": 0.0 }, \"m_DefaultValue\": { \"x\": 0.0, \"y\": 0.0, \"z\": 0.0, \"w\": 0.0 }, \"m_Labels\": [] }");
        O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.Vector1MaterialSlot\", \"m_ObjectId\": \""+r+"\", \"m_Id\": 4, \"m_DisplayName\": \"R\", \"m_SlotType\": 1, \"m_Hidden\": false, \"m_ShaderOutputName\": \"R\", \"m_StageCapability\": 2, \"m_Value\": 0.0, \"m_DefaultValue\": 0.0, \"m_Labels\": [] }");
        O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.Vector1MaterialSlot\", \"m_ObjectId\": \""+gg+"\", \"m_Id\": 5, \"m_DisplayName\": \"G\", \"m_SlotType\": 1, \"m_Hidden\": false, \"m_ShaderOutputName\": \"G\", \"m_StageCapability\": 2, \"m_Value\": 0.0, \"m_DefaultValue\": 0.0, \"m_Labels\": [] }");
        O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.Vector1MaterialSlot\", \"m_ObjectId\": \""+b+"\", \"m_Id\": 6, \"m_DisplayName\": \"B\", \"m_SlotType\": 1, \"m_Hidden\": false, \"m_ShaderOutputName\": \"B\", \"m_StageCapability\": 2, \"m_Value\": 0.0, \"m_DefaultValue\": 0.0, \"m_Labels\": [] }");
        O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.Vector1MaterialSlot\", \"m_ObjectId\": \""+a+"\", \"m_Id\": 7, \"m_DisplayName\": \"A\", \"m_SlotType\": 1, \"m_Hidden\": false, \"m_ShaderOutputName\": \"A\", \"m_StageCapability\": 2, \"m_Value\": 0.0, \"m_DefaultValue\": 0.0, \"m_Labels\": [] }");
        O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.Texture2DInputMaterialSlot\", \"m_ObjectId\": \""+tex+"\", \"m_Id\": 1, \"m_DisplayName\": \"Texture\", \"m_SlotType\": 0, \"m_Hidden\": false, \"m_ShaderOutputName\": \"Texture\", \"m_StageCapability\": 3, \"m_BareResource\": false, \"m_Texture\": { \"m_SerializedTexture\": \"{\\\"texture\\\":{\\\"instanceID\\\":0}}\", \"m_Guid\": \"\" }, \"m_DefaultType\": 0 }");
        O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.UVMaterialSlot\", \"m_ObjectId\": \""+uv+"\", \"m_Id\": 2, \"m_DisplayName\": \"UV\", \"m_SlotType\": 0, \"m_Hidden\": false, \"m_ShaderOutputName\": \"UV\", \"m_StageCapability\": 3, \"m_Value\": { \"x\": 0.0, \"y\": 0.0 }, \"m_DefaultValue\": { \"x\": 0.0, \"y\": 0.0 }, \"m_Labels\": [], \"m_Channel\": 0 }");
        O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.SamplerStateMaterialSlot\", \"m_ObjectId\": \""+sam+"\", \"m_Id\": 3, \"m_DisplayName\": \"Sampler\", \"m_SlotType\": 0, \"m_Hidden\": false, \"m_ShaderOutputName\": \"Sampler\", \"m_StageCapability\": 3, \"m_BareResource\": false }");
        O(Head(g, "UnityEditor.ShaderGraph.SampleTexture2DNode", "Sample Texture 2D", 0, SL(rgba, r, gg, b, a, tex, uv, sam), ", \"m_TextureType\": 0, \"m_NormalMapSpace\": 0, \"m_EnableGlobalMipBias\": true, \"m_MipSamplingMode\": 0"));
        nodeGuids.Add(g); return g;
    }

    private static string Node_Time() {
        string g=G(), s0=G(), s1=G(), s2=G(), s3=G(), s4=G();
        O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.Vector1MaterialSlot\", \"m_ObjectId\": \""+s0+"\", \"m_Id\": 0, \"m_DisplayName\": \"Time\", \"m_SlotType\": 1, \"m_Hidden\": false, \"m_ShaderOutputName\": \"Time\", \"m_StageCapability\": 3, \"m_Value\": 0.0, \"m_DefaultValue\": 0.0, \"m_Labels\": [] }");
        O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.Vector1MaterialSlot\", \"m_ObjectId\": \""+s1+"\", \"m_Id\": 1, \"m_DisplayName\": \"Sine Time\", \"m_SlotType\": 1, \"m_Hidden\": false, \"m_ShaderOutputName\": \"Sine Time\", \"m_StageCapability\": 3, \"m_Value\": 0.0, \"m_DefaultValue\": 0.0, \"m_Labels\": [] }");
        O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.Vector1MaterialSlot\", \"m_ObjectId\": \""+s2+"\", \"m_Id\": 2, \"m_DisplayName\": \"Cosine Time\", \"m_SlotType\": 1, \"m_Hidden\": false, \"m_ShaderOutputName\": \"Cosine Time\", \"m_StageCapability\": 3, \"m_Value\": 0.0, \"m_DefaultValue\": 0.0, \"m_Labels\": [] }");
        O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.Vector1MaterialSlot\", \"m_ObjectId\": \""+s3+"\", \"m_Id\": 3, \"m_DisplayName\": \"Delta Time\", \"m_SlotType\": 1, \"m_Hidden\": false, \"m_ShaderOutputName\": \"Delta Time\", \"m_StageCapability\": 3, \"m_Value\": 0.0, \"m_DefaultValue\": 0.0, \"m_Labels\": [] }");
        O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.Vector1MaterialSlot\", \"m_ObjectId\": \""+s4+"\", \"m_Id\": 4, \"m_DisplayName\": \"Smooth Delta\", \"m_SlotType\": 1, \"m_Hidden\": false, \"m_ShaderOutputName\": \"Smooth Delta\", \"m_StageCapability\": 3, \"m_Value\": 0.0, \"m_DefaultValue\": 0.0, \"m_Labels\": [] }");
        O(Head(g, "UnityEditor.ShaderGraph.TimeNode", "Time", 0, SL(s0, s1, s2, s3, s4), ""));
        nodeGuids.Add(g); return g;
    }

    private static string Prop_Float(string name, string refName, float val, float rmin, float rmax, bool slider) {
        string p=G(); string ftype=slider ? "1" : "0";
        O("{ \"m_SGVersion\": 1, \"m_Type\": \"UnityEditor.ShaderGraph.Internal.Vector1ShaderProperty\", \"m_ObjectId\": \""+p+"\", \"m_Guid\": { \"m_GuidSerialized\": \""+Guid.NewGuid()+"\" }, \"m_Name\": \""+name+"\", \"m_DefaultRefNameVersion\": 1, \"m_RefNameGeneratedByDisplayName\": \""+name+"\", \"m_DefaultReferenceName\": \""+refName+"\", \"m_OverrideReferenceName\": \"\", \"m_GeneratePropertyBlock\": true, \"m_UseCustomSlotLabel\": false, \"m_CustomSlotLabel\": \"\", \"m_DismissedVersion\": 0, \"m_Precision\": 0, \"overrideHLSLDeclaration\": false, \"hlslDeclarationOverride\": 0, \"m_Hidden\": false, \"m_Value\": "+F(val)+", \"m_FloatType\": "+ftype+", \"m_RangeValues\": { \"x\": "+F(rmin)+", \"y\": "+F(rmax)+" } }");
        propGuids.Add(p); string n=G(), s=G();
        O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.Vector1MaterialSlot\", \"m_ObjectId\": \""+s+"\", \"m_Id\": 0, \"m_DisplayName\": \""+name+"\", \"m_SlotType\": 1, \"m_Hidden\": false, \"m_ShaderOutputName\": \"Out\", \"m_StageCapability\": 3, \"m_Value\": 0.0, \"m_DefaultValue\": 0.0, \"m_Labels\": [] }");
        O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.PropertyNode\", \"m_ObjectId\": \""+n+"\", \"m_Group\": { \"m_Id\": \"\" }, \"m_Name\": \"Property\", \"m_DrawState\": { \"m_Expanded\": true, \"m_Position\": { \"serializedVersion\": \"2\", \"x\": 0.0, \"y\": 0.0, \"width\": 100.0, \"height\": 34.0 } }, \"m_Slots\": [ { \"m_Id\": \""+s+"\" } ], \"synonyms\": [], \"m_Precision\": 0, \"m_PreviewExpanded\": true, \"m_DismissedVersion\": 0, \"m_PreviewMode\": 0, \"m_CustomColors\": { \"m_SerializableColors\": [] }, \"m_Property\": { \"m_Id\": \""+p+"\" } }");
        nodeGuids.Add(n); return n;
    }

    private static string Prop_Tex2D(string name, string refName) {
        string p=G();
        O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.Internal.Texture2DShaderProperty\", \"m_ObjectId\": \""+p+"\", \"m_Guid\": { \"m_GuidSerialized\": \""+Guid.NewGuid()+"\" }, \"m_Name\": \""+name+"\", \"m_DefaultRefNameVersion\": 1, \"m_RefNameGeneratedByDisplayName\": \""+name+"\", \"m_DefaultReferenceName\": \""+refName+"\", \"m_OverrideReferenceName\": \"\", \"m_GeneratePropertyBlock\": true, \"m_UseCustomSlotLabel\": false, \"m_CustomSlotLabel\": \"\", \"m_DismissedVersion\": 0, \"m_Precision\": 0, \"overrideHLSLDeclaration\": false, \"hlslDeclarationOverride\": 0, \"m_Hidden\": false, \"m_PerRendererData\": false, \"m_customAttributes\": [], \"m_Value\": { \"m_SerializedTexture\": \"\", \"m_Guid\": \"\" }, \"isMainTexture\": false, \"useTilingAndOffset\": false, \"useTexelSize\": false, \"m_Modifiable\": true, \"m_DefaultType\": 0 }");
        propGuids.Add(p); string n=G(), s=G();
        O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.Texture2DInputMaterialSlot\", \"m_ObjectId\": \""+s+"\", \"m_Id\": 0, \"m_DisplayName\": \""+name+"\", \"m_SlotType\": 1, \"m_Hidden\": false, \"m_ShaderOutputName\": \"Out\", \"m_StageCapability\": 3, \"m_BareResource\": false, \"m_Texture\": { \"m_SerializedTexture\": \"{\\\"texture\\\":{\\\"instanceID\\\":0}}\", \"m_Guid\": \"\" }, \"m_DefaultType\": 0 }");
        O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.PropertyNode\", \"m_ObjectId\": \""+n+"\", \"m_Group\": { \"m_Id\": \"\" }, \"m_Name\": \"Property\", \"m_DrawState\": { \"m_Expanded\": true, \"m_Position\": { \"serializedVersion\": \"2\", \"x\": 0.0, \"y\": 0.0, \"width\": 100.0, \"height\": 34.0 } }, \"m_Slots\": [ { \"m_Id\": \""+s+"\" } ], \"synonyms\": [], \"m_Precision\": 0, \"m_PreviewExpanded\": true, \"m_DismissedVersion\": 0, \"m_PreviewMode\": 0, \"m_CustomColors\": { \"m_SerializableColors\": [] }, \"m_Property\": { \"m_Id\": \""+p+"\" } }");
        nodeGuids.Add(n); return n;
    }

    private static string StarLayer(string uvNode, string densG, string powG, string edgeG, float layerI,
        string paletteLUT, string tScaled, string tAmt, string tBase, int layerIdx)
    {
        float angle = 3.14159f * layerIdx;
        string v = Node_Voronoi(angle); Edge(uvNode, 0, v, 0); Edge(densG, 0, v, 2);
        string inv = Node_Dyn1("UnityEditor.ShaderGraph.OneMinusNode", "One Minus"); Edge(v, 3, inv, 0);
        string sharp = Node_Math2("UnityEditor.ShaderGraph.PowerNode", "Power", 1.0f); Edge(inv, 1, sharp, 0); Edge(powG, 0, sharp, 1);
        string mask = Node_Step(); Edge(edgeG, 0, mask, 0); Edge(v, 4, mask, 1); // gate whole cells via the per-cell hash, not the continuous distance
        string core = Node_Math2("UnityEditor.ShaderGraph.MultiplyNode", "Multiply", 1.0f); Edge(sharp, 2, core, 0); Edge(mask, 2, core, 1);
        
        string s1 = Node_Dyn1("UnityEditor.ShaderGraph.SineNode", "Sine"); Edge(v, 4, s1, 0);
        string s2 = Node_Dyn1("UnityEditor.ShaderGraph.AbsoluteNode", "Absolute"); Edge(s1, 1, s2, 0);
        string samp = Node_SampleLUT(paletteLUT, s2, 1);
        
        string phase = Node_Math2("UnityEditor.ShaderGraph.MultiplyNode", "Multiply", 28.0f); Edge(v, 4, phase, 0);
        string phaseT = Node_Math2("UnityEditor.ShaderGraph.AddNode", "Add", 0.0f); Edge(phase, 2, phaseT, 0); Edge(tScaled, 2, phaseT, 1);
        string sinV = Node_Dyn1("UnityEditor.ShaderGraph.SineNode", "Sine"); Edge(phaseT, 1, sinV, 0);
        string sinH = Node_Math2("UnityEditor.ShaderGraph.MultiplyNode", "Multiply", 0.5f); Edge(sinV, 1, sinH, 0);
        string sin01 = Node_Math2("UnityEditor.ShaderGraph.AddNode", "Add", 0.5f); Edge(sinH, 2, sin01, 0);
        string tSc = Node_Math2("UnityEditor.ShaderGraph.MultiplyNode", "Multiply", 1.0f); Edge(sin01, 2, tSc, 0); Edge(tAmt, 0, tSc, 1);
        string factor = Node_Math2("UnityEditor.ShaderGraph.AddNode", "Add", 0.0f); Edge(tSc, 2, factor, 0); Edge(tBase, 1, factor, 1);
        
        string finalS = Node_Math2("UnityEditor.ShaderGraph.MultiplyNode", "Multiply", 1.0f); Edge(core, 2, finalS, 0); Edge(factor, 2, finalS, 1);
        string colored = Node_Math2("UnityEditor.ShaderGraph.MultiplyNode", "Multiply", 1.0f); Edge(finalS, 2, colored, 0); Edge(samp, 0, colored, 1);
        string layer = Node_Math2("UnityEditor.ShaderGraph.MultiplyNode", "Multiply", layerI); Edge(colored, 2, layer, 0);
        return layer;
    }

    private static string PowerC(float val) {
        return Node_Math2("UnityEditor.ShaderGraph.PowerNode", "Power", val);
    }

    public static void Generate()
    {
        objs = new StringBuilder();
        edges = new StringBuilder();
        nodeGuids = new List<string>();
        propGuids = new List<string>();
        firstEdge = true;

        string graphId = G(), targetId = G(), subId = G(), catId = G();

        string svp=G(); O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.PositionMaterialSlot\", \"m_ObjectId\": \""+svp+"\", \"m_Id\": 0, \"m_DisplayName\": \"Position\", \"m_SlotType\": 0, \"m_Hidden\": false, \"m_ShaderOutputName\": \"Position\", \"m_StageCapability\": 1, \"m_Value\": { \"x\": 0.0, \"y\": 0.0, \"z\": 0.0 }, \"m_DefaultValue\": { \"x\": 0.0, \"y\": 0.0, \"z\": 0.0 }, \"m_Labels\": [], \"m_Space\": 0 }"); string bVP = BlockNode("VertexDescription.Position", svp);
        string svn=G(); O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.NormalMaterialSlot\", \"m_ObjectId\": \""+svn+"\", \"m_Id\": 0, \"m_DisplayName\": \"Normal\", \"m_SlotType\": 0, \"m_Hidden\": false, \"m_ShaderOutputName\": \"Normal\", \"m_StageCapability\": 1, \"m_Value\": { \"x\": 0.0, \"y\": 0.0, \"z\": 0.0 }, \"m_DefaultValue\": { \"x\": 0.0, \"y\": 0.0, \"z\": 0.0 }, \"m_Labels\": [], \"m_Space\": 0 }"); string bVN = BlockNode("VertexDescription.Normal", svn);
        string svt=G(); O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.TangentMaterialSlot\", \"m_ObjectId\": \""+svt+"\", \"m_Id\": 0, \"m_DisplayName\": \"Tangent\", \"m_SlotType\": 0, \"m_Hidden\": false, \"m_ShaderOutputName\": \"Tangent\", \"m_StageCapability\": 1, \"m_Value\": { \"x\": 0.0, \"y\": 0.0, \"z\": 0.0 }, \"m_DefaultValue\": { \"x\": 0.0, \"y\": 0.0, \"z\": 0.0 }, \"m_Labels\": [], \"m_Space\": 0 }"); string bVT = BlockNode("VertexDescription.Tangent", svt);
        string sbc=G(); O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.ColorRGBMaterialSlot\", \"m_ObjectId\": \""+sbc+"\", \"m_Id\": 0, \"m_DisplayName\": \"Base Color\", \"m_SlotType\": 0, \"m_Hidden\": false, \"m_ShaderOutputName\": \"BaseColor\", \"m_StageCapability\": 2, \"m_Value\": { \"x\": 0.0, \"y\": 0.0, \"z\": 0.0 }, \"m_DefaultValue\": { \"x\": 0.0, \"y\": 0.0, \"z\": 0.0 }, \"m_Labels\": [], \"m_ColorMode\": 0 }"); string bBC = BlockNode("SurfaceDescription.BaseColor", sbc);
        string sem=G(); O("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.ColorRGBMaterialSlot\", \"m_ObjectId\": \""+sem+"\", \"m_Id\": 0, \"m_DisplayName\": \"Emission\", \"m_SlotType\": 0, \"m_Hidden\": false, \"m_ShaderOutputName\": \"Emission\", \"m_StageCapability\": 2, \"m_Value\": { \"x\": 0.0, \"y\": 0.0, \"z\": 0.0 }, \"m_DefaultValue\": { \"x\": 0.0, \"y\": 0.0, \"z\": 0.0 }, \"m_Labels\": [], \"m_ColorMode\": 1 }"); string bEM = BlockNode("SurfaceDescription.Emission", sem);

        string pB = Prop_Float("Star Brightness", "_StarBrightness", 12f, 0, 30, true);
        string pSD = Prop_Float("Small Density", "_SmallDensity", 60f, 1, 300, true);
        string pMD = Prop_Float("Med Density", "_MediumDensity", 30f, 1, 300, true);
        string pLD = Prop_Float("Large Density", "_LargeDensity", 15f, 1, 300, true);
        string pCov = Prop_Float("Star Coverage", "_Coverage", 0.35f, 0, 1, true);
        string pSh = Prop_Float("Star Sharpness", "_StarSharpness", 200f, 4, 600, true);
        string pTS = Prop_Float("Twinkle Speed", "_TwinkleSpeed", 2f, 0, 10, true);
        string pTA = Prop_Float("Twinkle Amount", "_TwinkleAmount", 0.7f, 0, 1, true);
        string pNI = Prop_Float("Nebula Intensity", "_NebulaIntensity", 0.4f, 0, 5, true);
        string pNS = Prop_Float("Nebula Scale", "_NebulaScale", 4f, 1, 20, true);
        string starLUT = Prop_Tex2D("Star Colour LUT", "_StarColourLUT");
        string nebulaLUT = Prop_Tex2D("Nebula Colour LUT", "_NebulaColourLUT");

        string uvN = Node_UV();
        string time = Node_Time(); string tSc = Node_Math2("UnityEditor.ShaderGraph.MultiplyNode", "Multiply", 1.0f); Edge(time, 0, tSc, 0); Edge(pTS, 0, tSc, 1);
        string tBa = Node_Dyn1("UnityEditor.ShaderGraph.OneMinusNode", "One Minus"); Edge(pTA, 0, tBa, 0);

        string psS = Node_Math2("UnityEditor.ShaderGraph.MultiplyNode", "Multiply", 0.5f); Edge(pSh, 0, psS, 0);
        string pmS = Node_Math2("UnityEditor.ShaderGraph.MultiplyNode", "Multiply", 0.9f); Edge(pSh, 0, pmS, 0);
        string plS = Node_Math2("UnityEditor.ShaderGraph.MultiplyNode", "Multiply", 1.5f); Edge(pSh, 0, plS, 0);
        string covI = Node_Dyn1("UnityEditor.ShaderGraph.OneMinusNode", "One Minus"); Edge(pCov, 0, covI, 0);
        string eS = Node_Math2("UnityEditor.ShaderGraph.MultiplyNode", "Multiply", 0.95f); Edge(covI, 1, eS, 0);
        string eM = Node_Math2("UnityEditor.ShaderGraph.MultiplyNode", "Multiply", 1.1f); Edge(covI, 1, eM, 0);
        string eL = Node_Math2("UnityEditor.ShaderGraph.MultiplyNode", "Multiply", 1.3f); Edge(covI, 1, eL, 0);

        string L1 = StarLayer(uvN, pSD, psS, eS, 1.5f, starLUT, tSc, pTA, tBa, 0);
        string L2 = StarLayer(uvN, pMD, pmS, eM, 3.0f, starLUT, tSc, pTA, tBa, 1);
        string L3 = StarLayer(uvN, pLD, plS, eL, 5.0f, starLUT, tSc, pTA, tBa, 2);
        string ad1 = Node_Math2("UnityEditor.ShaderGraph.AddNode", "Add", 0.0f); Edge(L1, 2, ad1, 0); Edge(L2, 2, ad1, 1);
        string ad2 = Node_Math2("UnityEditor.ShaderGraph.AddNode", "Add", 0.0f); Edge(ad1, 2, ad2, 0); Edge(L3, 2, ad2, 1);
        string sBright = Node_Math2("UnityEditor.ShaderGraph.MultiplyNode", "Multiply", 1.0f); Edge(ad2, 2, sBright, 0); Edge(pB, 0, sBright, 1);

        string nva = Node_Voronoi(1.0f); Edge(uvN, 0, nva, 0); Edge(pNS, 0, nva, 2);
        string nia = Node_Dyn1("UnityEditor.ShaderGraph.OneMinusNode", "One Minus"); Edge(nva, 3, nia, 0);
        string npa = PowerC(2.2f); Edge(nia, 1, npa, 0);
        string nvb = Node_Voronoi(5.0f); Edge(uvN, 0, nvb, 0); Edge(pNS, 0, nvb, 2);
        string nib = Node_Dyn1("UnityEditor.ShaderGraph.OneMinusNode", "One Minus"); Edge(nvb, 3, nib, 0);
        string npb = PowerC(2.2f); Edge(nib, 1, npb, 0);
        string nsm = Node_Math2("UnityEditor.ShaderGraph.AddNode", "Add", 0.0f); Edge(npa, 2, nsm, 0); Edge(npb, 2, nsm, 1);
        string nsmp = Node_SampleLUT(nebulaLUT, nsm, 2);
        string nFinal = Node_Math2("UnityEditor.ShaderGraph.MultiplyNode", "Multiply", 1.0f); Edge(nsmp, 0, nFinal, 0); Edge(pNI, 0, nFinal, 1);

        string emission = Node_Math2("UnityEditor.ShaderGraph.AddNode", "Add", 0.0f); Edge(sBright, 2, emission, 0); Edge(nFinal, 2, emission, 1);
        // BaseColor is intentionally left unconnected: its slot default is (0,0,0), which keeps
        // the sphere black under scene lighting. Only Emission should carry the star/nebula colour.
        Edge(emission, 2, bEM, 0);

        StringBuilder graph = new StringBuilder();
        graph.Append("{\n    \"m_SGVersion\": 3,\n    \"m_Type\": \"UnityEditor.ShaderGraph.GraphData\",\n");
        graph.Append("    \"m_ObjectId\": \"" + graphId + "\",\n    \"m_Properties\": [\n");
        for (int i = 0; i < propGuids.Count; i++) { graph.Append("        { \"m_Id\": \"" + propGuids[i] + "\" }" + (i < propGuids.Count - 1 ? ",\n" : "\n")); }
        graph.Append("    ],\n    \"m_Keywords\": [],\n    \"m_Dropdowns\": [],\n");
        graph.Append("    \"m_CategoryData\": [ { \"m_Id\": \"" + catId + "\" } ],\n    \"m_Nodes\": [\n");
        for (int i = 0; i < nodeGuids.Count; i++) { graph.Append("        { \"m_Id\": \"" + nodeGuids[i] + "\" }" + (i < nodeGuids.Count - 1 ? ",\n" : "\n")); }
        graph.Append("    ],\n    \"m_GroupDatas\": [],\n    \"m_StickyNoteDatas\": [],\n    \"m_Edges\": [\n");
        graph.Append(edges.ToString());
        graph.Append("\n    ],\n");
        graph.Append("    \"m_VertexContext\": { \"m_Position\": { \"x\": 0.0, \"y\": 0.0 }, \"m_Blocks\": [ { \"m_Id\": \"" + bVP + "\" }, { \"m_Id\": \"" + bVN + "\" }, { \"m_Id\": \"" + bVT + "\" } ] },\n");
        graph.Append("    \"m_FragmentContext\": { \"m_Position\": { \"x\": 0.0, \"y\": 200.0 }, \"m_Blocks\": [ { \"m_Id\": \"" + bBC + "\" }, { \"m_Id\": \"" + bEM + "\" } ] },\n");
        graph.Append("    \"m_PreviewData\": { \"serializedMesh\": { \"m_SerializedMesh\": \"{\\\"mesh\\\":{\\\"instanceID\\\":0}}\", \"m_Guid\": \"\" }, \"preventRotation\": false },\n");
        graph.Append("    \"m_Path\": \"Shader Graphs\",\n    \"m_GraphPrecision\": 1,\n    \"m_PreviewMode\": 2,\n    \"m_OutputNode\": { \"m_Id\": \"\" },\n    \"m_SubDatas\": [],\n    \"m_ActiveTargets\": [ { \"m_Id\": \"" + targetId + "\" } ]\n}\n\n");
        graph.Append("{ \"m_SGVersion\": 2, \"m_Type\": \"UnityEditor.Rendering.Universal.ShaderGraph.UniversalTarget\", \"m_ObjectId\": \"" + targetId + "\", \"m_Datas\": [], \"m_ActiveSubTarget\": { \"m_Id\": \"" + subId + "\" }, \"m_AllowMaterialOverride\": false, \"m_SurfaceType\": 0, \"m_ZTestMode\": 4, \"m_ZWriteControl\": 0, \"m_AlphaMode\": 0, \"m_RenderFace\": 2, \"m_AlphaClip\": false, \"m_CastShadows\": true, \"m_ReceiveShadows\": true, \"m_SupportsLODCrossFade\": false, \"m_CustomEditorGUI\": \"\", \"m_SupportVFX\": false }\n\n");
        graph.Append("{ \"m_SGVersion\": 2, \"m_Type\": \"UnityEditor.Rendering.Universal.ShaderGraph.UniversalLitSubTarget\", \"m_ObjectId\": \"" + subId + "\", \"m_WorkflowMode\": 1, \"m_NormalDropOffSpace\": 0, \"m_ClearCoat\": false, \"m_BlendModePreserveSpecular\": true }\n\n");
        graph.Append("{ \"m_SGVersion\": 0, \"m_Type\": \"UnityEditor.ShaderGraph.CategoryData\", \"m_ObjectId\": \"" + catId + "\", \"m_Name\": \"Universe Settings\", \"m_ChildObjectList\": [ ");
        for (int i = 0; i < propGuids.Count; i++) { graph.Append("{ \"m_Id\": \"" + propGuids[i] + "\" }" + (i < propGuids.Count - 1 ? ", " : "")); }
        graph.Append(" ] }\n\n");
        graph.Append(objs.ToString());

        Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));
        File.WriteAllText(OutputPath, graph.ToString());
        // The editor's normal asset refresh imports the graph after generation. Avoid forcing a
        // synchronous import here: large generated graphs can exceed the Pipeline command timeout.
    }
}
