foreach (var prefab in new[]
{
    "Assets/Prefabs/Menu/JoinUI/JoinUI-1.prefab",
    "Assets/Prefabs/Menu/JoinUI/JoinUI-2.prefab",
    "Assets/Prefabs/Menu/JoinUI/JoinUI-4.prefab",
    "Assets/Prefabs/Menu/JoinUI/JoinUI.prefab"
})
{
    var root = UnityEditor.PrefabUtility.LoadPrefabContents(prefab);
    var variants = prefab.EndsWith("/JoinUI.prefab")
        ? new[] { "JoinUI-1/", "JoinUI-2/", "JoinUI-4/" }
        : new[] { "" };

    foreach (var variant in variants)
    {
        var prefix = variant + "SafeArea/Main/";
        var prompts = root.transform.Find(prefix + "BottomCenter/ControlsBox");
        foreach (UnityEngine.Transform prompt in prompts)
        {
            var label = (UnityEngine.RectTransform)prompt.Find("Text (TMP)");
            var glyph = (UnityEngine.RectTransform)prompt.Find("Glyph");
            label.anchorMin = new UnityEngine.Vector2(0.04f, 0.06f);
            label.anchorMax = new UnityEngine.Vector2(0.67f, 0.94f);
            glyph.anchorMin = new UnityEngine.Vector2(0.65f, 0.02f);
            glyph.anchorMax = new UnityEngine.Vector2(0.93f, 0.98f);
            var glyphText = glyph.GetComponent<TMPro.TextMeshProUGUI>();
            glyphText.alignment = TMPro.TextAlignmentOptions.Center;
            glyphText.margin = UnityEngine.Vector4.zero;
        }

        var shipControls = root.transform.Find(prefix + "Center/ChangeShip");
        foreach (UnityEngine.Transform button in shipControls)
        {
            var label = (UnityEngine.RectTransform)button.Find("ShipName");
            var glyph = (UnityEngine.RectTransform)button.Find("Control");
            var leftGlyph = glyph.anchorMin.x < 0.5f;
            glyph.anchorMin = leftGlyph
                ? new UnityEngine.Vector2(0.04f, 0.04f)
                : new UnityEngine.Vector2(0.72f, 0.04f);
            glyph.anchorMax = leftGlyph
                ? new UnityEngine.Vector2(0.28f, 0.96f)
                : new UnityEngine.Vector2(0.96f, 0.96f);
            label.anchorMin = leftGlyph
                ? new UnityEngine.Vector2(0.29f, 0.06f)
                : new UnityEngine.Vector2(0.02f, 0.06f);
            label.anchorMax = leftGlyph
                ? new UnityEngine.Vector2(0.98f, 0.94f)
                : new UnityEngine.Vector2(0.71f, 0.94f);
            var glyphText = glyph.GetComponent<TMPro.TextMeshProUGUI>();
            glyphText.alignment = TMPro.TextAlignmentOptions.Center;
            glyphText.margin = UnityEngine.Vector4.zero;
        }
    }

    UnityEditor.PrefabUtility.SaveAsPrefabAsset(root, prefab);
    UnityEditor.PrefabUtility.UnloadPrefabContents(root);
}

var promptPath = "Assets/Prefabs/Menu/ButtonPrompt.prefab";
var promptRoot = UnityEditor.PrefabUtility.LoadPrefabContents(promptPath);
var promptLabel = (UnityEngine.RectTransform)promptRoot.transform.Find("Text (TMP)");
var promptGlyph = (UnityEngine.RectTransform)promptRoot.transform.Find("Glyph");
promptLabel.anchorMin = new UnityEngine.Vector2(0.04f, 0.06f);
promptLabel.anchorMax = new UnityEngine.Vector2(0.67f, 0.94f);
promptGlyph.anchorMin = new UnityEngine.Vector2(0.65f, 0.02f);
promptGlyph.anchorMax = new UnityEngine.Vector2(0.93f, 0.98f);
promptGlyph.GetComponent<TMPro.TextMeshProUGUI>().alignment = TMPro.TextAlignmentOptions.Center;
UnityEditor.PrefabUtility.SaveAsPrefabAsset(promptRoot, promptPath);
UnityEditor.PrefabUtility.UnloadPrefabContents(promptRoot);

return "Centered JoinUI glyphs within padded icon slots";
