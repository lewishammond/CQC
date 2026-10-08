using CQC.Game.Ship.Tuning;
using CQC.Game.UI.Palette;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CQC.Game.Ship.Playtest
{
    /// <summary>
    /// In-game tuning overlay: live speed/energy readout, scenario buttons, results, and feel sliders you can
    /// drive from the gamepad while flying (Select toggles, D-pad up/down picks a slider, left/right nudges it).
    /// In the Editor, slider changes write straight into the profile asset.
    /// </summary>
    public sealed partial class ShipPlaytestDriver
    {
        private const float k_MacroNudge = 0.05f;
        private const float k_PanelWidth = 340f;

        [Header("Overlay")]
        [SerializeField] private bool showOverlay = true;

        private int m_SelectedMacro;
        private Texture2D m_White;
        private GUIStyle m_Label;
        private GUIStyle m_Small;
        private Vector2 m_ResultsScroll;

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            Gamepad gamepad = Gamepad.current;

            if ((keyboard != null && keyboard.f1Key.wasPressedThisFrame) || (gamepad != null && gamepad.selectButton.wasPressedThisFrame))
                showOverlay = !showOverlay;

            if (!showOverlay || ship == null || ship.MovementProfile == null)
                return;

            int count = ShipFeelMacros.All.Count;
            if (Pressed(gamepad?.dpad.down, keyboard?.pageDownKey))
                m_SelectedMacro = (m_SelectedMacro + 1) % count;
            if (Pressed(gamepad?.dpad.up, keyboard?.pageUpKey))
                m_SelectedMacro = (m_SelectedMacro + count - 1) % count;
            if (Pressed(gamepad?.dpad.right, keyboard?.endKey))
                NudgeMacro(k_MacroNudge);
            if (Pressed(gamepad?.dpad.left, keyboard?.homeKey))
                NudgeMacro(-k_MacroNudge);
        }

        private static bool Pressed(UnityEngine.InputSystem.Controls.ButtonControl a, UnityEngine.InputSystem.Controls.ButtonControl b)
        {
            return (a != null && a.wasPressedThisFrame) || (b != null && b.wasPressedThisFrame);
        }

        private void NudgeMacro(float delta)
        {
            ShipMovementProfile profile = ship.MovementProfile;
            ShipFeelMacros.Macro macro = ShipFeelMacros.All[m_SelectedMacro];
            macro.Write(profile, macro.Read(profile) + delta);
#if UNITY_EDITOR
            UnityEditor.EditorUtility.SetDirty(profile);
#endif
        }

        private void OnGUI()
        {
            if (!showOverlay || ship == null || ship.MovementProfile == null || !Debug.isDebugBuild)
                return;

            EnsureStyles();
            ShipMovementProfile profile = ship.MovementProfile;

            float height = Screen.height - 20f;
            var panel = new Rect(10f, 10f, k_PanelWidth, height);
            Fill(panel, WithAlpha(Superficial35Palette.Ink, 0.88f));

            GUILayout.BeginArea(new Rect(panel.x + 10f, panel.y + 8f, panel.width - 20f, panel.height - 16f));
            GUILayout.Label($"<b>{profile.name}</b>   F1 / Select hides", m_Label);

            float speed = ship.Speed;
            Bar("Speed", speed / Mathf.Max(0.1f, profile.dashSpeed), $"{speed:0.0} u/s", ship.IsDashing ? Superficial35Palette.Terracotta : Superficial35Palette.Ocean);
            Bar("Energy", ship.Energy01, $"{ship.Energy01 * 100f:0}%", ship.IsBoosting ? Superficial35Palette.Terracotta : Superficial35Palette.Forest);
            string phase = ship.IsDashing ? "DASH" : ship.IsBoosting ? "BOOST" : "—";
            GUILayout.Label($"Flight assist: {(ship.FlightAssistOn ? "ON" : "OFF (drift)")}    {phase}", m_Small);

            GUILayout.Space(6f);
            GUILayout.Label("<b>Feel</b>  (D-pad / PgUp PgDn Home End)", m_Label);
            for (int i = 0; i < ShipFeelMacros.All.Count; i++)
            {
                ShipFeelMacros.Macro macro = ShipFeelMacros.All[i];
                float value = macro.Read(profile);
                Color colour = i == m_SelectedMacro ? Superficial35Palette.Wine : Superficial35Palette.Ocean;
                Bar((i == m_SelectedMacro ? "> " : "  ") + macro.Name, value, $"{value * 100f:0}%   {macro.Low} → {macro.High}", colour);
            }

            GUILayout.Space(6f);
            GUILayout.Label("<b>Scenarios</b>", m_Label);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(IsRunning ? $"Running {CurrentScenario}…" : "Run all"))
            {
                if (IsRunning)
                    CancelAll();
                else
                    RunAll();
            }

            GUILayout.EndHorizontal();

            int column = 0;
            GUILayout.BeginHorizontal();
            foreach (ShipFlightScenario scenario in ShipFlightScenarios.All)
            {
                if (GUILayout.Button(scenario.Name, GUILayout.Width((k_PanelWidth - 30f) / 3f)))
                    Enqueue(scenario);
                if (++column % 3 == 0)
                {
                    GUILayout.EndHorizontal();
                    GUILayout.BeginHorizontal();
                }
            }

            GUILayout.EndHorizontal();

            m_ResultsScroll = GUILayout.BeginScrollView(m_ResultsScroll);
            foreach (ShipPlaytestReport report in m_Reports)
            {
                Color tint = report.real.Passed ? Superficial35Palette.Green : Superficial35Palette.Red;
                GUILayout.Label($"<color=#{ColorUtility.ToHtmlStringRGB(tint)}><b>{report.scenario}</b></color>  sim Δ {report.maxPositionError:0.00}u", m_Small);
                foreach (ShipFlightMetric metric in report.real.metrics)
                {
                    Color metricTint = metric.Passed ? Superficial35Palette.Ice : Superficial35Palette.Red;
                    string target = metric.hasTarget ? $"  {(metric.higherIsBetter ? "≥" : "≤")}{metric.Format(metric.target)}" : string.Empty;
                    GUILayout.Label($"<color=#{ColorUtility.ToHtmlStringRGB(metricTint)}>   {metric.label}: {metric.Format(metric.value)}{target}</color>", m_Small);
                }
            }

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void Bar(string label, float value01, string valueText, Color colour)
        {
            Rect row = GUILayoutUtility.GetRect(k_PanelWidth - 20f, 18f);
            var labelRect = new Rect(row.x, row.y, 110f, row.height);
            var barRect = new Rect(row.x + 112f, row.y + 3f, row.width - 112f, row.height - 6f);
            GUI.Label(labelRect, label, m_Small);
            Fill(barRect, Superficial35Palette.Plum);
            Fill(new Rect(barRect.x, barRect.y, barRect.width * Mathf.Clamp01(value01), barRect.height), colour);
            GUI.Label(new Rect(barRect.x + 4f, row.y, barRect.width, row.height), valueText, m_Small);
        }

        private void Fill(Rect rect, Color colour)
        {
            Color previous = GUI.color;
            GUI.color = colour;
            GUI.DrawTexture(rect, m_White);
            GUI.color = previous;
        }

        private static Color WithAlpha(Color colour, float alpha)
        {
            colour.a = alpha;
            return colour;
        }

        private void EnsureStyles()
        {
            if (m_White == null)
                m_White = Texture2D.whiteTexture;

            if (m_Label != null)
                return;

            m_Label = new GUIStyle(GUI.skin.label) { richText = true, fontSize = 14 };
            m_Label.normal.textColor = Superficial35Palette.Ice;
            m_Small = new GUIStyle(m_Label) { fontSize = 12 };
        }
    }
}
