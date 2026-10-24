using CQC.Game.AI.Utility.Difficulty;
using CQC.Game.Ship;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CQC.Game.AI.Ship.Preview
{
    /// <summary>
    /// The preview's control panel (IMGUI, debug only, so it is styled for readability, not the game's look).
    /// F1 shows/hides it, F5 resets the ships. Pause and step keys live on <see cref="PreviewTimeControls"/>.
    /// </summary>
    public sealed partial class AIPreviewDirector
    {
        private const float k_PanelWidth = 380f;

        private readonly string[] m_ModeNames = { "Forced behaviour", "Brain decides" };
        private readonly string[] m_PatternNames = System.Enum.GetNames(typeof(TargetPattern));
        private readonly float[] m_TimeScales = { 0.1f, 0.25f, 0.5f, 1f, 2f };
        private readonly string[] m_TimeScaleNames = { "0.1x", "0.25x", "0.5x", "1x", "2x" };

        [Header("Overlay")]
        [SerializeField] private bool showOverlay = true;

        private Vector2 m_Scroll;
        private string[] m_MoveNames;
        private GUIStyle m_Heading;
        private GUIStyle m_Text;
        private GUIStyle m_Readout;
        private Texture2D m_Backing;

        private void HandleKeys()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
                return;

            if (keyboard.f1Key.wasPressedThisFrame)
                showOverlay = !showOverlay;
            if (keyboard.f5Key.wasPressedThisFrame)
                ResetAll();
        }

        private void OnGUI()
        {
            if (!showOverlay || !Debug.isDebugBuild)
                return;

            EnsureStyles();

            var panel = new Rect(10f, 10f, k_PanelWidth, Screen.height - 20f);
            GUI.DrawTexture(panel, m_Backing);

            GUILayout.BeginArea(new Rect(panel.x + 10f, panel.y + 8f, panel.width - 20f, panel.height - 16f));
            m_Scroll = GUILayout.BeginScrollView(m_Scroll);

            GUILayout.Label("AI Behaviour Preview", m_Heading);
            GUILayout.Label("F1 hide · F2 pause · F3 step · F5 reset", m_Text);
            if (!m_Ready)
                GUILayout.Label("Loading…", m_Text);

            DrawReadout();
            DrawBehaviourSection();
            DrawDifficultySection();
            DrawHumaniserSection();
            DrawPerceptionSection();
            DrawTargetSection();
            DrawTimeSection();
            DrawLegend();

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void DrawReadout()
        {
            Section("Now");
            ShipPilot running = Pilot;
            if (running == null)
            {
                GUILayout.Label("No pilot running.", m_Readout);
                return;
            }

            ShipBehaviour active = running.GetActiveBehaviour(ShipChannel.Move);
            MoveIntent move = running.Intent.Move;
            Vector2 clean = running.Translated.Move;
            Vector2 humanised = running.Controls.Move;
            float stickError = Vector2.Distance(clean, humanised);

            GUILayout.Label($"Move behaviour: {(active != null ? active.name : "none")}", m_Readout);
            GUILayout.Label($"Intent: {move.Mode}   urgency {move.Urgency:0.00}", m_Readout);
            GUILayout.Label($"Skill: {CurrentSkill:0.00}{(m_SkillOverride.HasValue ? " (override)" : "")}", m_Readout);
            if (aiShip != null)
                GUILayout.Label($"Speed: {aiShip.Speed:0.0} m/s", m_Readout);
            if (aiShip != null && target != null && target.Ship != null)
                GUILayout.Label($"Distance to target: {Vector2.Distance(aiShip.Position, target.Ship.Position):0.0} m", m_Readout);
            GUILayout.Label($"Stick: clean {clean.magnitude:0.00} → humanised {humanised.magnitude:0.00}   (off by {stickError:0.00})", m_Readout);
        }

        private void DrawBehaviourSection()
        {
            Section("Movement");
            int newMode = GUILayout.Toolbar((int)mode, m_ModeNames);
            if (newMode != (int)mode)
                SetMode((Mode)newMode);

            if (mode != Mode.Forced)
            {
                GUILayout.Label("The UtilityAgent's brains pick the behaviour, as in a match.", m_Text);
                return;
            }

            if (moveBehaviours.Length == 0)
            {
                GUILayout.Label("No Move behaviours assigned on the director.", m_Text);
                return;
            }

            m_MoveNames ??= NamesOf(moveBehaviours);
            int picked = GUILayout.SelectionGrid(forcedMoveIndex, m_MoveNames, 2);
            if (picked != forcedMoveIndex)
                SetForcedMove(picked);

            SelectAssetButton("Edit this behaviour", ForcedMove);
        }

        private void DrawDifficultySection()
        {
            Section("Difficulty");
            UtilityDifficulty current = agent != null ? agent.Difficulty : null;

            GUILayout.BeginHorizontal();
            if (GUILayout.Toggle(current == null, "Default", GUI.skin.button) && current != null)
                SetDifficulty(null);
            foreach (UtilityDifficulty difficulty in difficulties)
            {
                if (difficulty == null)
                    continue;
                string label = $"{difficulty.name} ({difficulty.Skill:0.##})";
                if (GUILayout.Toggle(current == difficulty, label, GUI.skin.button) && current != difficulty)
                    SetDifficulty(difficulty);
            }
            GUILayout.EndHorizontal();

            bool overriding = GUILayout.Toggle(m_SkillOverride.HasValue, " Override skill");
            if (overriding)
            {
                float skill = m_SkillOverride ?? CurrentSkill;
                GUILayout.BeginHorizontal();
                skill = GUILayout.HorizontalSlider(skill, 0f, 1f);
                GUILayout.Label(skill.ToString("0.00"), m_Text, GUILayout.Width(40f));
                GUILayout.EndHorizontal();
                SetSkillOverride(skill);
            }
            else if (m_SkillOverride.HasValue)
            {
                SetSkillOverride(null);
            }
        }

        private void DrawHumaniserSection()
        {
            Section("Humanisers (move stick)");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("All on (humanised)"))
                SetAllHumanisers(true);
            if (GUILayout.Button("All off (clean)"))
                SetAllHumanisers(false);
            GUILayout.EndHorizontal();

            for (int i = 0; i < humanisers.Length; i++)
            {
                if (humanisers[i] == null)
                    continue;
                GUILayout.BeginHorizontal();
                bool on = GUILayout.Toggle(m_HumaniserOn[i], " " + humanisers[i].name);
                if (on != m_HumaniserOn[i])
                    SetHumaniser(i, on);
                SelectAssetButton("Edit", humanisers[i], GUILayout.Width(50f));
                GUILayout.EndHorizontal();
            }

            ShipIntentTranslator[] translators = baseProfile != null ? baseProfile.Translators : null;
            if (translators != null)
            {
                foreach (ShipIntentTranslator translator in translators)
                {
                    if (translator != null)
                        SelectAssetButton("Edit " + translator.name, translator);
                }
            }
        }

        private void DrawPerceptionSection()
        {
            Section("Perception");
            bool sensors = GUILayout.Toggle(useSensors, " Pilot uses sensors (off = always knows where the target is)");
            if (sensors != useSensors)
                SetUseSensors(sensors);

            for (int i = 0; i < perceptionFilters.Length; i++)
            {
                if (perceptionFilters[i] == null)
                    continue;
                GUILayout.BeginHorizontal();
                bool on = GUILayout.Toggle(m_FilterOn[i], " " + perceptionFilters[i].name);
                if (on != m_FilterOn[i])
                    SetFilter(i, on);
                SelectAssetButton("Edit", perceptionFilters[i], GUILayout.Width(50f));
                GUILayout.EndHorizontal();
            }
        }

        private void DrawTargetSection()
        {
            Section("Target ship");
            if (target == null)
            {
                GUILayout.Label("No target driver assigned.", m_Text);
                return;
            }

            bool flying = GUILayout.Toggle(target.PlayerControlled, " Fly it yourself (keyboard / gamepad)");
            if (flying != target.PlayerControlled)
                target.PlayerControlled = flying;

            if (target.PlayerControlled)
                return;

            int pattern = GUILayout.SelectionGrid((int)target.Pattern, m_PatternNames, 3);
            if (pattern != (int)target.Pattern)
                target.Pattern = (TargetPattern)pattern;

            target.PatternSize = Slider("Size", target.PatternSize, 3f, 40f, "0 m");
            target.LapSeconds = Slider("Lap time", target.LapSeconds, 2f, 30f, "0 s");
            target.Throttle = Slider("Throttle", target.Throttle, 0f, 1f, "0.00");
        }

        private void DrawTimeSection()
        {
            Section("Time");
            GUILayout.BeginHorizontal();
            if (timeControls != null)
            {
                int current = System.Array.IndexOf(m_TimeScales, timeControls.Scale);
                int picked = GUILayout.Toolbar(current, m_TimeScaleNames);
                if (picked != current && picked >= 0)
                    timeControls.SetScale(m_TimeScales[picked]);
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                if (GUILayout.Button(timeControls.Paused ? "Resume (F2)" : "Pause (F2)"))
                    timeControls.SetPaused(!timeControls.Paused);
                GUI.enabled = timeControls.Paused;
                if (GUILayout.Button("Step (F3)"))
                    timeControls.StepOnce();
                GUI.enabled = true;
            }
            if (GUILayout.Button("Reset (F5)"))
                ResetAll();
            GUILayout.EndHorizontal();
        }

        private void DrawLegend()
        {
            Section("What the lines mean");
            Legend(AIPreviewDebugDraw.MoveGoalColour, "Where the behaviour wants to go (ring = arrive radius)");
            Legend(AIPreviewDebugDraw.CleanStickColour, "Clean move stick (translator)");
            Legend(AIPreviewDebugDraw.HumanStickColour, "Humanised move stick (what actually flies)");
            Legend(AIPreviewDebugDraw.PerceivedColour, "Where the AI thinks the target is");
            Legend(AIPreviewDebugDraw.AiTrailColour, "AI ship path");
            Legend(AIPreviewDebugDraw.TargetTrailColour, "Target ship path");
        }

        // ---- Small layout helpers ----

        private void Section(string title)
        {
            GUILayout.Space(10f);
            GUILayout.Label(title, m_Heading);
        }

        private float Slider(string label, float value, float min, float max, string format)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, m_Text, GUILayout.Width(80f));
            value = GUILayout.HorizontalSlider(value, min, max);
            GUILayout.Label(value.ToString(format), m_Text, GUILayout.Width(50f));
            GUILayout.EndHorizontal();
            return value;
        }

        private void Legend(Color colour, string meaning)
        {
            GUILayout.BeginHorizontal();
            Color previous = GUI.color;
            GUI.color = colour;
            GUILayout.Label("■", m_Text, GUILayout.Width(18f));
            GUI.color = previous;
            GUILayout.Label(meaning, m_Text);
            GUILayout.EndHorizontal();
        }

        /// <summary>In the Editor, selects the asset so it opens in the Inspector for live tweaking.</summary>
        private static void SelectAssetButton(string label, Object asset, params GUILayoutOption[] options)
        {
#if UNITY_EDITOR
            GUI.enabled = asset != null;
            if (GUILayout.Button(label, options))
                UnityEditor.Selection.activeObject = asset;
            GUI.enabled = true;
#endif
        }

        private static string[] NamesOf(Object[] assets)
        {
            var names = new string[assets.Length];
            for (int i = 0; i < assets.Length; i++)
                names[i] = assets[i] != null ? assets[i].name : "(missing)";
            return names;
        }

        private void EnsureStyles()
        {
            if (m_Backing != null)
                return;

            m_Backing = new Texture2D(1, 1);
            m_Backing.SetPixel(0, 0, new Color(0.05f, 0.05f, 0.08f, 0.9f));
            m_Backing.Apply();

            m_Heading = new GUIStyle(GUI.skin.label) { fontSize = 17, fontStyle = FontStyle.Bold, richText = true };
            m_Heading.normal.textColor = new Color(1f, 0.85f, 0.3f);
            m_Text = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true };
            m_Text.normal.textColor = Color.white;
            m_Readout = new GUIStyle(m_Text) { fontSize = 15 };
            m_Readout.normal.textColor = new Color(0.6f, 1f, 0.75f);
        }
    }
}
