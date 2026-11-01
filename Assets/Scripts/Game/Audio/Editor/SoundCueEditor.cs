using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace CQC.Game.Audio.Editor
{
    /// <summary>
    /// Sound Cue inspector: preview the cue (with a slider for loops, e.g. throttle) and find
    /// every prefab, scene and asset that uses it.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    [CustomEditor(typeof(SoundCue))]
    public sealed class SoundCueEditor : UnityEditor.Editor
    {
        // Editor-only preview source; HideAndDontSave, recreated on demand after reloads.
        private static AudioSource s_Preview;
        private float m_PreviewInput = 1f;
        private bool m_PreviewLooping;
        private List<string> m_UsedBy;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var cue = (SoundCue)target;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Preview", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUI.enabled = cue.HasClips;
                if (GUILayout.Button("▶ Play once"))
                    PlayOnce(cue);
                if (GUILayout.Button(m_PreviewLooping ? "■ Stop loop" : "▶ Play as loop"))
                    ToggleLoop(cue);
                GUI.enabled = true;
                if (GUILayout.Button("Stop", GUILayout.Width(50)))
                    StopPreview();
            }

            m_PreviewInput = EditorGUILayout.Slider(new GUIContent("Loop input (e.g. throttle)"), m_PreviewInput, 0f, 1f);
            if (m_PreviewLooping && s_Preview != null)
            {
                s_Preview.volume = cue.LoopLoudness(m_PreviewInput);
                s_Preview.pitch = cue.LoopPitch(m_PreviewInput);
                Repaint();
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Used by", EditorStyles.boldLabel);
            if (GUILayout.Button("Find everything that uses this cue"))
                m_UsedBy = FindUsers(cue);
            if (m_UsedBy != null)
            {
                if (m_UsedBy.Count == 0)
                    EditorGUILayout.HelpBox("Nothing references this cue yet.", MessageType.Warning);
                foreach (var path in m_UsedBy)
                {
                    if (GUILayout.Button(path, EditorStyles.linkLabel))
                        EditorGUIUtility.PingObject(AssetDatabase.LoadMainAssetAtPath(path));
                }
            }
        }

        private void OnDisable()
        {
            if (m_PreviewLooping)
                StopPreview();
        }

        private static AudioSource PreviewSource()
        {
            if (s_Preview != null)
                return s_Preview;
            var go = EditorUtility.CreateGameObjectWithHideFlags("SoundCuePreview", HideFlags.HideAndDontSave, typeof(AudioSource));
            s_Preview = go.GetComponent<AudioSource>();
            s_Preview.playOnAwake = false;
            s_Preview.spatialBlend = 0f;
            return s_Preview;
        }

        private void PlayOnce(SoundCue cue)
        {
            m_PreviewLooping = false;
            var source = PreviewSource();
            source.Stop();
            source.loop = false;
            source.resource = cue.PickEditorClip();
            source.outputAudioMixerGroup = cue.MixerGroup;
            source.volume = cue.PickLoudness(1f);
            source.pitch = cue.PickPitch(1f);
            source.Play();
        }

        private void ToggleLoop(SoundCue cue)
        {
            if (m_PreviewLooping)
            {
                StopPreview();
                return;
            }

            var source = PreviewSource();
            source.Stop();
            source.loop = true;
            source.resource = cue.PickEditorClip();
            source.outputAudioMixerGroup = cue.MixerGroup;
            source.volume = cue.LoopLoudness(m_PreviewInput);
            source.pitch = cue.LoopPitch(m_PreviewInput);
            source.Play();
            m_PreviewLooping = true;
        }

        private void StopPreview()
        {
            m_PreviewLooping = false;
            if (s_Preview != null)
                s_Preview.Stop();
        }

        private static List<string> FindUsers(SoundCue cue)
        {
            var cuePath = AssetDatabase.GetAssetPath(cue);
            var users = new List<string>();
            var guids = AssetDatabase.FindAssets("t:Prefab t:Scene t:ScriptableObject", new[] { "Assets" });
            for (var index = 0; index < guids.Length; index++)
            {
                var path = AssetDatabase.GUIDToAssetPath(guids[index]);
                if (path == cuePath || path.StartsWith("Assets/3rdParty"))
                    continue;
                if (index % 50 == 0 && EditorUtility.DisplayCancelableProgressBar("Finding users", path, index / (float)guids.Length))
                    break;
                foreach (var dependency in AssetDatabase.GetDependencies(path, false))
                {
                    if (dependency == cuePath)
                    {
                        users.Add(path);
                        break;
                    }
                }
            }

            EditorUtility.ClearProgressBar();
            return users;
        }

        /// <summary>Right-click one or more audio clips → Create → CQC → Audio → Sound Cue From Clips.</summary>
        [MenuItem("Assets/Create/CQC/Audio/Sound Cue From Clips", priority = 0)]
        private static void CreateFromClips()
        {
            var clips = new List<AudioResource>();
            foreach (var selected in Selection.objects)
            {
                if (selected is AudioResource resource)
                    clips.Add(resource);
            }

            var first = clips[0];
            var folder = "Assets/Audio/Cues";
            System.IO.Directory.CreateDirectory(folder);
            var path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{first.name}.asset");
            var cue = CreateInstance<SoundCue>();
            AssetDatabase.CreateAsset(cue, path);
            var serialized = new SerializedObject(cue);
            var list = serialized.FindProperty("clipReferences");
            list.arraySize = clips.Count;
            for (var index = 0; index < clips.Count; index++)
            {
                var guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(clips[index]));
                list.GetArrayElementAtIndex(index).FindPropertyRelative("m_AssetGUID").stringValue = guid;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssetIfDirty(cue);
            SoundAddressablesSync.Sync(cue);
            Selection.activeObject = cue;
            EditorGUIUtility.PingObject(cue);
        }

        [MenuItem("Assets/Create/CQC/Audio/Sound Cue From Clips", validate = true)]
        private static bool CanCreateFromClips()
        {
            foreach (var selected in Selection.objects)
            {
                if (selected is AudioResource)
                    return true;
            }

            return false;
        }
    }
}
