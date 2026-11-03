using UnityEditor;
using UnityEngine;

namespace CQC.Game.Audio.Editor
{
    /// <summary>
    /// CQC → Windows → Sound Monitor. While playing, lists every sound that is playing now and
    /// the most recent plays, with who played them. Click a cue to select it, click the
    /// source to find the hook in the Hierarchy, and mute or solo cues to find what you hear.
    /// </summary>
    public sealed class SoundMonitorWindow : EditorWindow
    {
        private Vector2 m_Scroll;
        private bool m_ShowDropped = true;
        private string m_Filter = "";

        [MenuItem("CQC/Windows/Sound Monitor")]
        private static void Open() => GetWindow<SoundMonitorWindow>("Sound Monitor");

        private void OnEnable() => EditorApplication.update += Repaint;
        private void OnDisable() => EditorApplication.update -= Repaint;

        private void OnGUI()
        {
            var player = SoundPlayer.Current;
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                m_Filter = EditorGUILayout.TextField(m_Filter, EditorStyles.toolbarSearchField);
                m_ShowDropped = GUILayout.Toggle(m_ShowDropped, "Show dropped", EditorStyles.toolbarButton, GUILayout.Width(100));
                if (player != null && player.Solo != null && GUILayout.Button("Clear solo", EditorStyles.toolbarButton, GUILayout.Width(80)))
                    player.Solo = null;
                if (player != null && GUILayout.Button("Clear history", EditorStyles.toolbarButton, GUILayout.Width(90)))
                    player.ClearHistory();
            }

            if (player == null)
            {
                EditorGUILayout.HelpBox("Enter Play Mode to see sounds as they play.", MessageType.Info);
                return;
            }

            m_Scroll = EditorGUILayout.BeginScrollView(m_Scroll);

            EditorGUILayout.LabelField("Playing now", EditorStyles.boldLabel);
            var playing = 0;
            foreach (var voice in player.Voices)
            {
                if (!voice.IsPlaying || !Matches(voice.PlayingCue))
                    continue;
                playing++;
                using (new EditorGUILayout.HorizontalScope())
                {
                    CueButton(voice.PlayingCue);
                    GUILayout.Label(voice.ClipName, GUILayout.Width(170));
                    GUILayout.Label(voice.IsLooping ? $"loop  input {voice.LoopInput:0.00}" : "one-shot", GUILayout.Width(110));
                    GUILayout.Label($"vol {voice.CurrentLoudness:0.00}", GUILayout.Width(60));
                    SourceButton(voice.PlayedBy);
                    MuteSolo(player, voice.PlayingCue);
                }
            }
            if (playing == 0)
                GUILayout.Label("  (silence)");

            EditorGUILayout.Space();
            EditorGUILayout.LabelField($"Recent plays (newest first, last {SoundPlayer.HistoryLength})", EditorStyles.boldLabel);
            var now = Time.unscaledTime;
            for (var index = 0; index < player.HistoryCount; index++)
            {
                var record = player.GetHistory(index);
                if ((record.Dropped && !m_ShowDropped) || !Matches(record.Cue))
                    continue;
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label($"{now - record.Time:0.0}s ago", GUILayout.Width(70));
                    CueButton(record.Cue);
                    GUILayout.Label(DropLabel(record), GUILayout.Width(170));
                    SourceButton(record.PlayedBy);
                    MuteSolo(player, record.Cue);
                }
            }

            EditorGUILayout.EndScrollView();
        }

        private bool Matches(SoundCue cue) =>
            string.IsNullOrEmpty(m_Filter) || (cue != null && cue.name.IndexOf(m_Filter, System.StringComparison.OrdinalIgnoreCase) >= 0);

        private static string DropLabel(SoundPlayer.PlayRecord record) => record.Reason switch
        {
            SoundPlayer.DropReason.None => "",
            SoundPlayer.DropReason.NoClips => "dropped: cue has no clips",
            SoundPlayer.DropReason.NotLoaded => "dropped: not loaded yet",
            SoundPlayer.DropReason.TooSoon => "dropped: too soon (min gap)",
            _ => "dropped: out of voices",
        };

        private static void CueButton(SoundCue cue)
        {
            if (GUILayout.Button(cue != null ? cue.name : "(none)", EditorStyles.linkLabel, GUILayout.Width(200)) && cue != null)
            {
                Selection.activeObject = cue;
                EditorGUIUtility.PingObject(cue);
            }
        }

        private static void SourceButton(Object source)
        {
            var label = source == null ? "(unknown)" : source is Component c ? $"{c.gameObject.name} · {c.GetType().Name}" : source.name;
            if (GUILayout.Button(label, EditorStyles.linkLabel, GUILayout.MinWidth(150)) && source != null)
            {
                var target = source is Component component ? component.gameObject : source;
                Selection.activeObject = target;
                EditorGUIUtility.PingObject(target);
            }
        }

        private static void MuteSolo(SoundPlayer player, SoundCue cue)
        {
            if (cue == null)
                return;
            var muted = player.IsMutedByUser(cue);
            if (GUILayout.Button(muted ? "Unmute" : "Mute", EditorStyles.miniButtonLeft, GUILayout.Width(55)))
                player.SetMuted(cue, !muted);
            var solo = player.Solo == cue;
            if (GUILayout.Button(solo ? "Unsolo" : "Solo", EditorStyles.miniButtonRight, GUILayout.Width(55)))
                player.Solo = solo ? null : cue;
        }
    }
}
