using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;

namespace CQC.Editor.SfxBrowser {
    /// <summary>
    /// Browses the curated SFX list (JSON Lines) from the asset dump, grouped by category,
    /// with preview playback and one-click import into Assets/Audio/SFX/&lt;Category&gt;.
    /// An optional 8-bit mode crushes preview and import to a low sample rate / bit depth.
    /// </summary>
    public class SfxBrowserWindow : EditorWindow {
        const string ListPrefKey = "CQC.SfxBrowser.ListPath";
        const string DefaultListPath = @"G:\Asset Dump\space_sfx_matches.jsonl";
        const string ImportRoot = "Assets/Audio/SFX";
        const string BitSuffix = "_8bit";

        static readonly int[] BitDepths = { 4, 6, 8 };
        static readonly int[] SampleRates = { 8000, 11025, 16000 };

        [Serializable]
        class Entry {
            public string path;
            public string category;
            public string[] tags;
            public int relevance;
        }

        readonly List<Entry> entries = new List<Entry>();
        readonly Dictionary<string, bool> foldouts = new Dictionary<string, bool>();
        readonly Dictionary<string, AudioClip> clipCache = new Dictionary<string, AudioClip>();

        string listPath;
        string search = "";
        int minRelevance = 2;
        bool retro;
        int retroBits = 8;
        int retroRate = 11025;
        Vector2 scroll;
        AudioSource previewSource;
        string playingPath;
        string status;

        [MenuItem("CQC/Tools/Audio/SFX Browser", priority = 530)]
        static void Open() {
            var window = GetWindow<SfxBrowserWindow>();
            window.titleContent = new GUIContent("SFX Browser");
            window.minSize = new Vector2(560, 320);
        }

        void OnEnable() {
            listPath = EditorPrefs.GetString(ListPrefKey, DefaultListPath);
            LoadList();
        }

        void OnDisable() {
            StopPreview();
            if (previewSource != null) {
                DestroyImmediate(previewSource.gameObject);
            }
            ClearCache();
        }

        void Update() {
            if (playingPath != null && (previewSource == null || !previewSource.isPlaying)) {
                playingPath = null;
                Repaint();
            }
        }

        void ClearCache() {
            foreach (var clip in clipCache.Values) {
                if (clip != null) {
                    DestroyImmediate(clip);
                }
            }
            clipCache.Clear();
        }

        void LoadList() {
            entries.Clear();
            if (!File.Exists(listPath)) {
                status = $"List not found: {listPath}";
                return;
            }
            foreach (var line in File.ReadLines(listPath)) {
                if (string.IsNullOrWhiteSpace(line)) {
                    continue;
                }
                var entry = JsonUtility.FromJson<Entry>(line);
                if (entry != null && !string.IsNullOrEmpty(entry.path)) {
                    entries.Add(entry);
                }
            }
            status = $"{entries.Count} sounds loaded";
        }

        void OnGUI() {
            DrawToolbar();
            var visible = entries.Where(Matches).ToList();
            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (var group in visible.GroupBy(e => e.category).OrderBy(g => g.Key)) {
                foldouts.TryGetValue(group.Key, out bool open);
                open = EditorGUILayout.Foldout(open, $"{group.Key} ({group.Count()})", true, EditorStyles.foldoutHeader);
                foldouts[group.Key] = open;
                if (!open) {
                    continue;
                }
                foreach (var entry in group.OrderByDescending(e => e.relevance).ThenBy(e => Path.GetFileName(e.path))) {
                    DrawRow(entry);
                }
            }
            EditorGUILayout.EndScrollView();
            EditorGUILayout.LabelField($"{visible.Count} shown - {status}", EditorStyles.miniLabel);
        }

        void DrawToolbar() {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar)) {
                search = GUILayout.TextField(search, EditorStyles.toolbarSearchField, GUILayout.MinWidth(120));
                GUILayout.Label("Min rel", EditorStyles.miniLabel, GUILayout.Width(44));
                minRelevance = EditorGUILayout.IntPopup(minRelevance, new[] { "2", "3" }, new[] { 2, 3 },
                    EditorStyles.toolbarPopup, GUILayout.Width(36));

                EditorGUI.BeginChangeCheck();
                retro = GUILayout.Toggle(retro, "8-bit", EditorStyles.toolbarButton, GUILayout.Width(44));
                using (new EditorGUI.DisabledScope(!retro)) {
                    retroBits = EditorGUILayout.IntPopup(retroBits, BitDepths.Select(b => $"{b} bit").ToArray(), BitDepths,
                        EditorStyles.toolbarPopup, GUILayout.Width(52));
                    retroRate = EditorGUILayout.IntPopup(retroRate, SampleRates.Select(r => $"{r / 1000f:0.#} kHz").ToArray(), SampleRates,
                        EditorStyles.toolbarPopup, GUILayout.Width(62));
                }
                if (EditorGUI.EndChangeCheck()) {
                    StopPreview();
                }

                if (GUILayout.Button("Expand", EditorStyles.toolbarButton, GUILayout.Width(55))) {
                    SetAllFoldouts(true);
                }
                if (GUILayout.Button("Collapse", EditorStyles.toolbarButton, GUILayout.Width(60))) {
                    SetAllFoldouts(false);
                }
                if (GUILayout.Button("Reload", EditorStyles.toolbarButton, GUILayout.Width(50))) {
                    LoadList();
                }
                if (GUILayout.Button("List...", EditorStyles.toolbarButton, GUILayout.Width(50))) {
                    string picked = EditorUtility.OpenFilePanel("SFX list (.jsonl)", Path.GetDirectoryName(listPath), "jsonl");
                    if (!string.IsNullOrEmpty(picked)) {
                        listPath = picked;
                        EditorPrefs.SetString(ListPrefKey, listPath);
                        LoadList();
                    }
                }
            }
        }

        void SetAllFoldouts(bool open) {
            foreach (var category in entries.Select(e => e.category).Distinct()) {
                foldouts[category] = open;
            }
        }

        bool Matches(Entry entry) {
            if (entry.relevance < minRelevance) {
                return false;
            }
            if (string.IsNullOrWhiteSpace(search)) {
                return true;
            }
            string haystack = entry.path + " " + (entry.tags == null ? "" : string.Join(" ", entry.tags));
            return search.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .All(term => haystack.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        void DrawRow(Entry entry) {
            string key = ClipKey(entry.path);
            bool playing = playingPath == key;
            string dest = DestinationPath(entry);
            bool imported = File.Exists(dest);
            using (new EditorGUILayout.HorizontalScope()) {
                if (GUILayout.Button(playing ? "■" : "▶", GUILayout.Width(26))) {
                    if (playing) {
                        StopPreview();
                    } else {
                        Play(entry);
                    }
                }
                GUILayout.Label(new GUIContent(Path.GetFileName(entry.path), entry.path + "\n" + string.Join(", ", entry.tags ?? Array.Empty<string>())),
                    GUILayout.ExpandWidth(true));
                GUILayout.Label(new string('★', entry.relevance), GUILayout.Width(36));
                using (new EditorGUI.DisabledScope(imported)) {
                    if (GUILayout.Button(imported ? "Imported" : "Import", GUILayout.Width(66))) {
                        Import(entry, dest);
                    }
                }
            }
        }

        string ClipKey(string path) => retro ? $"{path}|{retroBits}|{retroRate}" : path;

        string DestinationPath(Entry entry) {
            string category = char.ToUpperInvariant(entry.category[0]) + entry.category.Substring(1);
            string name = Path.GetFileNameWithoutExtension(entry.path);
            return retro
                ? $"{ImportRoot}/{category}/{name}{BitSuffix}.wav"
                : $"{ImportRoot}/{category}/{Path.GetFileName(entry.path)}";
        }

        void Import(Entry entry, string dest) {
            if (!File.Exists(entry.path)) {
                status = $"Missing source: {entry.path}";
                return;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(dest));
            if (retro) {
                var source = LoadSource(entry.path);
                if (source == null) {
                    return;
                }
                var crushed = Crush(source, retroBits, retroRate, out float[] samples);
                File.WriteAllBytes(dest, EncodeWav16(samples, crushed.frequency));
                DestroyImmediate(crushed);
            } else {
                File.Copy(entry.path, dest, false);
            }
            AssetDatabase.ImportAsset(dest);
            status = $"Imported {dest}";
            var asset = AssetDatabase.LoadAssetAtPath<AudioClip>(dest);
            if (asset != null) {
                EditorGUIUtility.PingObject(asset);
            }
        }

        void Play(Entry entry) {
            var clip = GetPreviewClip(entry.path);
            if (clip == null) {
                return;
            }
            if (previewSource == null) {
                var go = EditorUtility.CreateGameObjectWithHideFlags("SfxPreview", HideFlags.HideAndDontSave, typeof(AudioSource));
                previewSource = go.GetComponent<AudioSource>();
                previewSource.playOnAwake = false;
            }
            previewSource.Stop();
            previewSource.clip = clip;
            previewSource.Play();
            playingPath = ClipKey(entry.path);
        }

        void StopPreview() {
            if (previewSource != null) {
                previewSource.Stop();
            }
            playingPath = null;
        }

        AudioClip GetPreviewClip(string path) {
            string key = ClipKey(path);
            if (clipCache.TryGetValue(key, out var cached) && cached != null) {
                return cached;
            }
            var source = LoadSource(path);
            if (source == null) {
                return null;
            }
            var clip = retro ? Crush(source, retroBits, retroRate, out _) : source;
            if (retro) {
                DestroyImmediate(source);
            }
            clip.hideFlags = HideFlags.HideAndDontSave;
            clipCache[key] = clip;
            return clip;
        }

        AudioClip LoadSource(string path) {
            if (!File.Exists(path)) {
                status = $"Missing source: {path}";
                return null;
            }
            using (var request = UnityWebRequestMultimedia.GetAudioClip(new Uri(path).AbsoluteUri, AudioTypeFor(path))) {
                var op = request.SendWebRequest();
                while (!op.isDone) {
                }
                if (request.result != UnityWebRequest.Result.Success) {
                    status = $"Load failed: {request.error}";
                    return null;
                }
                return DownloadHandlerAudioClip.GetContent(request);
            }
        }

        /// <summary>Mono mix, sample-and-hold downsample to targetRate, quantise to the given bit depth.</summary>
        static AudioClip Crush(AudioClip source, int bits, int targetRate, out float[] output) {
            int channels = source.channels;
            var data = new float[source.samples * channels];
            source.GetData(data, 0);

            int rate = Mathf.Min(targetRate, source.frequency);
            int outFrames = Mathf.Max(1, (int)((long)source.samples * rate / source.frequency));
            float step = Mathf.Pow(2f, bits - 1);
            output = new float[outFrames];
            for (int i = 0; i < outFrames; i++) {
                int frame = Mathf.Min(source.samples - 1, (int)((long)i * source.frequency / rate));
                float sum = 0f;
                for (int c = 0; c < channels; c++) {
                    sum += data[frame * channels + c];
                }
                output[i] = Mathf.Round(Mathf.Clamp(sum / channels, -1f, 1f) * step) / step;
            }
            var clip = AudioClip.Create(source.name + BitSuffix, outFrames, 1, rate, false);
            clip.SetData(output, 0);
            return clip;
        }

        static byte[] EncodeWav16(float[] samples, int sampleRate) {
            int dataSize = samples.Length * 2;
            using (var ms = new MemoryStream(44 + dataSize))
            using (var w = new BinaryWriter(ms)) {
                w.Write(new[] { 'R', 'I', 'F', 'F' });
                w.Write(36 + dataSize);
                w.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
                w.Write(16);
                w.Write((short)1);
                w.Write((short)1);
                w.Write(sampleRate);
                w.Write(sampleRate * 2);
                w.Write((short)2);
                w.Write((short)16);
                w.Write(new[] { 'd', 'a', 't', 'a' });
                w.Write(dataSize);
                foreach (float s in samples) {
                    w.Write((short)Mathf.Clamp(Mathf.RoundToInt(s * 32767f), -32768, 32767));
                }
                return ms.ToArray();
            }
        }

        static AudioType AudioTypeFor(string path) {
            switch (Path.GetExtension(path).ToLowerInvariant()) {
                case ".wav": return AudioType.WAV;
                case ".mp3": return AudioType.MPEG;
                case ".ogg": return AudioType.OGGVORBIS;
                case ".aif":
                case ".aiff": return AudioType.AIFF;
                default: return AudioType.UNKNOWN;
            }
        }
    }
}
