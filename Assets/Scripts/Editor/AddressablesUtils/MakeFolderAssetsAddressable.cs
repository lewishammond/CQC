#if UNITY_EDITOR

using System.IO;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;

public class MakeFolderAssetsAddressableWindow : EditorWindow
{
    private AddressableAssetGroup targetGroup;

    [MenuItem("CQC/Tools/Addressables/Make All Folder Assets Addressable", priority = 510)]
    public static void ShowWindow()
    {
        var window = GetWindow<MakeFolderAssetsAddressableWindow>(
            true,
            "Make Folder Addressable"
        );

        window.minSize = new Vector2(400, 120);
    }

    private void OnEnable()
    {
        var settings = AddressableAssetSettingsDefaultObject.Settings;

        if (settings != null && targetGroup == null)
            targetGroup = settings.DefaultGroup;
    }

    private void OnGUI()
    {
        EditorGUILayout.Space();

        EditorGUILayout.LabelField(
            "Make Folder Assets Addressable",
            EditorStyles.boldLabel
        );

        EditorGUILayout.Space();

        targetGroup = (AddressableAssetGroup)EditorGUILayout.ObjectField(
            "Target Group",
            targetGroup,
            typeof(AddressableAssetGroup),
            false
        );

        EditorGUILayout.Space();

        using (new EditorGUI.DisabledScope(targetGroup == null))
        {
            if (GUILayout.Button("Select Folder and Make Addressable", GUILayout.Height(30)))
            {
                ProcessFolder();
            }
        }
    }

    private void ProcessFolder()
    {
        AddressableAssetSettings settings =
            AddressableAssetSettingsDefaultObject.Settings;

        if (settings == null)
        {
            EditorUtility.DisplayDialog(
                "Addressables Not Configured",
                "Addressables settings could not be found.",
                "OK"
            );

            return;
        }

        if (targetGroup == null)
        {
            EditorUtility.DisplayDialog(
                "No Group Selected",
                "Please select an Addressables group.",
                "OK"
            );

            return;
        }

        string absoluteFolderPath = EditorUtility.OpenFolderPanel(
            "Select Folder",
            Application.dataPath,
            string.Empty
        );

        if (string.IsNullOrEmpty(absoluteFolderPath))
            return;

        string projectPath = Directory
            .GetParent(Application.dataPath)!
            .FullName
            .Replace("\\", "/");

        absoluteFolderPath = absoluteFolderPath.Replace("\\", "/");

        if (!absoluteFolderPath.StartsWith(projectPath))
        {
            EditorUtility.DisplayDialog(
                "Invalid Folder",
                "Please select a folder inside this Unity project.",
                "OK"
            );

            return;
        }

        string assetFolderPath = absoluteFolderPath
            .Substring(projectPath.Length + 1)
            .Replace("\\", "/");

        if (!assetFolderPath.StartsWith("Assets"))
        {
            EditorUtility.DisplayDialog(
                "Invalid Folder",
                "Please select a folder inside the Assets folder.",
                "OK"
            );

            return;
        }

        string[] guids = AssetDatabase.FindAssets(
            string.Empty,
            new[] { assetFolderPath }
        );

        int addedCount = 0;
        int skippedCount = 0;

        try
        {
            AssetDatabase.StartAssetEditing();

            for (int i = 0; i < guids.Length; i++)
            {
                string guid = guids[i];
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);

                EditorUtility.DisplayProgressBar(
                    "Making Assets Addressable",
                    assetPath,
                    guids.Length > 0
                        ? (float)i / guids.Length
                        : 0f
                );

                // Skip folders.
                if (AssetDatabase.IsValidFolder(assetPath))
                {
                    skippedCount++;
                    continue;
                }

                // Skip scripts.
                if (assetPath.EndsWith(".cs"))
                {
                    skippedCount++;
                    continue;
                }

                AddressableAssetEntry entry =
                    settings.CreateOrMoveEntry(
                        guid,
                        targetGroup,
                        false,
                        false
                    );

                if (entry == null)
                {
                    skippedCount++;
                    continue;
                }

                // Use the full asset path as the address.
                entry.SetAddress(Path.GetFileNameWithoutExtension(assetPath), false);

                addedCount++;
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
            EditorUtility.ClearProgressBar();
        }

        EditorUtility.SetDirty(settings);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log(
            $"Made {addedCount} assets Addressable in group " +
            $"'{targetGroup.Name}'. " +
            $"Skipped {skippedCount} assets."
        );

        EditorUtility.DisplayDialog(
            "Addressables Complete",
            $"Group: {targetGroup.Name}\n" +
            $"Addressable assets: {addedCount}\n" +
            $"Skipped: {skippedCount}",
            "OK"
        );
    }
}

#endif