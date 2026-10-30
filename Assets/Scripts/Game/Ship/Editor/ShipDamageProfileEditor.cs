using System.Collections.Generic;
using CQC.Game.Physics;
using CQC.Game.Ship.Tuning;
using CQC.Game.UI.Palette;
using UnityEditor;
using UnityEngine;
using Unity.Scripting.LifecycleManagement;

namespace CQC.Game.Ship.Editor
{
    /// <summary>
    /// Designer-facing inspector for <see cref="ShipDamageProfile"/>: plain-language sliders, at-a-glance numbers worked
    /// out against a reference ship's top speed, and damage/recovery graphs from the same maths as <see cref="ShipHealth"/>.
    /// Pin a ghost to A/B a change. In Play Mode, live health bars show every ship using this profile.
    /// </summary>
    [CustomEditor(typeof(ShipDamageProfile))]
    [NoAutoStaticsCleanup]
    internal sealed class ShipDamageProfileEditor : UnityEditor.Editor
    {
        private const float k_GraphHeight = 170f;
        private const float k_HitTime = 0.5f;
        private const string k_RawKey = "CQC.ShipHealth.RawOpen";
        private const string k_ReferenceKey = "CQC.ShipHealth.Reference.";
        private const string k_Folder = "Assets/Data/Ships/ShipsHealth";

        private ShipDamageProfile m_Ghost;
        private string m_GhostLabel;
        private ShipMovementProfile m_Reference;
        private GUIStyle m_ChipValue;
        private GUIStyle m_ChipLabel;
        private GUIStyle m_LowStyle;
        private GUIStyle m_HighStyle;

        private ShipDamageProfile Profile => (ShipDamageProfile)target;
        private float TopSpeed => m_Reference != null ? m_Reference.topSpeed : 12f;

        public override bool RequiresConstantRepaint() => EditorApplication.isPlaying;

        private void OnEnable()
        {
            m_Reference = LoadReference();
        }

        private void OnDisable()
        {
            ClearGhost();
        }

        public override void OnInspectorGUI()
        {
            EnsureStyles();

            DrawLiveShips();
            DrawToolbar();
            EditorGUILayout.Space(4f);
            DrawReference();
            EditorGUILayout.Space(4f);
            DrawFeelSliders();
            EditorGUILayout.Space(6f);
            DrawChips();
            EditorGUILayout.Space(6f);
            DrawGraphs();
            EditorGUILayout.Space(6f);
            DrawRawStats();
        }

        // ---- Header -------------------------------------------------------------------------------------

        private void DrawLiveShips()
        {
            if (!EditorApplication.isPlaying)
                return;

            EditorGUILayout.HelpBox("Live tuning: changes apply to ships in play instantly and are kept after Play Mode.", MessageType.Info);
            foreach (ShipHealth ship in FindObjectsByType<ShipHealth>(FindObjectsInactive.Exclude))
            {
                if (ship.Profile != Profile)
                    continue;

                Rect row = EditorGUILayout.GetControlRect(false, 18f);
                Rect bar = new(row.x + EditorGUIUtility.labelWidth, row.y + 2f, row.width - EditorGUIUtility.labelWidth, 14f);
                EditorGUI.LabelField(row, ship.transform.root.name);
                EditorGUI.DrawRect(bar, Superficial35Palette.Ink);
                Color fill = ship.IsDead ? Superficial35Palette.Charcoal : ship.Normalized > 0.3f ? Superficial35Palette.Green : Superficial35Palette.Red;
                EditorGUI.DrawRect(new Rect(bar.x, bar.y, bar.width * ship.Normalized, bar.height), fill);
                GUI.Label(bar, ship.IsDead ? "destroyed" : $"{ship.Current:0} / {ship.Max:0}   shield {ShieldLabel(ship.Shield)}", m_ChipLabel);
            }
        }

        private static string ShieldLabel(ShipShield shield) =>
            shield.Max <= 0f ? "none" : shield.IsOnline ? $"{shield.Charge:0} / {shield.Max:0}" : $"rebooting {shield.Charge01:P0}";

        private void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (m_Ghost == null)
                {
                    if (GUILayout.Button(new GUIContent("Pin ghost", "Freeze the current numbers as a faded ghost to compare your next changes against."), EditorStyles.miniButtonLeft))
                        PinGhost("pinned");
                }
                else if (GUILayout.Button($"Clear ghost ({m_GhostLabel})", EditorStyles.miniButtonLeft))
                {
                    ClearGhost();
                }

                if (EditorGUILayout.DropdownButton(new GUIContent("Copy from ship"), FocusType.Passive, EditorStyles.miniButtonMid))
                    ShowCopyMenu();
                if (GUILayout.Button(new GUIContent("Duplicate as new ship…", "Save a copy of this profile as the starting point for another ship."), EditorStyles.miniButtonRight))
                {
                    string path = EditorUtility.SaveFilePanelInProject("New ship health profile", Profile.name + " Copy", "asset", "", k_Folder);
                    if (!string.IsNullOrEmpty(path))
                    {
                        ShipDamageProfile copy = Instantiate(Profile);
                        AssetDatabase.CreateAsset(copy, AssetDatabase.GenerateUniqueAssetPath(path));
                        AssetDatabase.SaveAssets();
                        Selection.activeObject = copy;
                    }
                }
            }
        }

        private void ShowCopyMenu()
        {
            var menu = new GenericMenu();
            foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(ShipDamageProfile)))
            {
                var other = AssetDatabase.LoadAssetAtPath<ShipDamageProfile>(AssetDatabase.GUIDToAssetPath(guid));
                if (other == null || other == Profile)
                    continue;
                ShipDamageProfile captured = other;
                menu.AddItem(new GUIContent(other.name), false, () =>
                {
                    PinGhost("before " + captured.name);
                    Undo.RecordObject(Profile, "Copy health from " + captured.name);
                    EditorJsonUtility.FromJsonOverwrite(EditorJsonUtility.ToJson(captured), Profile);
                    EditorUtility.SetDirty(Profile);
                });
            }

            if (menu.GetItemCount() == 0)
                menu.AddDisabledItem(new GUIContent("No other health profiles"));
            menu.ShowAsContext();
        }

        private void PinGhost(string label)
        {
            ClearGhost();
            m_Ghost = Instantiate(Profile);
            m_Ghost.hideFlags = HideFlags.HideAndDontSave;
            m_GhostLabel = label;
        }

        private void ClearGhost()
        {
            if (m_Ghost != null)
                DestroyImmediate(m_Ghost);
            m_Ghost = null;
        }

        // ---- Reference ship -----------------------------------------------------------------------------

        private void DrawReference()
        {
            EditorGUI.BeginChangeCheck();
            var picked = (ShipMovementProfile)EditorGUILayout.ObjectField(
                new GUIContent("Reference ship", "Movement profile whose top speed the numbers and graphs below are worked out against."),
                m_Reference, typeof(ShipMovementProfile), false);
            if (EditorGUI.EndChangeCheck())
            {
                m_Reference = picked;
                EditorPrefs.SetString(ReferenceKey, picked != null ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(picked)) : string.Empty);
            }

            if (m_Reference == null)
                EditorGUILayout.LabelField($"No reference ship: assuming a top speed of {TopSpeed:0.#} u/s.", EditorStyles.wordWrappedMiniLabel);
        }

        private string ReferenceKey => k_ReferenceKey + AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(target));

        // Remembered pick first, else the movement profile sharing this one's ship name (e.g. "Aries").
        private ShipMovementProfile LoadReference()
        {
            string guid = EditorPrefs.GetString(ReferenceKey, string.Empty);
            if (!string.IsNullOrEmpty(guid))
            {
                var remembered = AssetDatabase.LoadAssetAtPath<ShipMovementProfile>(AssetDatabase.GUIDToAssetPath(guid));
                if (remembered != null)
                    return remembered;
            }

            ShipMovementProfile first = null;
            foreach (ShipMovementProfile movement in ShipTuningSession.AllProfiles())
            {
                first ??= movement;
                string ship = movement.name.Split(' ')[0];
                if (ship.Length > 0 && target.name.StartsWith(ship, System.StringComparison.OrdinalIgnoreCase))
                    return movement;
            }

            return first;
        }

        // ---- Feel sliders -------------------------------------------------------------------------------

        private void DrawFeelSliders()
        {
            EditorGUILayout.LabelField("Feel", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Each slider moves several stats at once. Fine-tune exact numbers under Raw Stats.", EditorStyles.wordWrappedMiniLabel);

            foreach (ShipDamageMacros.Macro macro in ShipDamageMacros.All)
            {
                float value = macro.Read(Profile);
                Rect row = EditorGUILayout.GetControlRect(false, 30f);
                var labelRect = new Rect(row.x, row.y, EditorGUIUtility.labelWidth, 18f);
                var sliderRect = new Rect(row.x + EditorGUIUtility.labelWidth, row.y, row.width - EditorGUIUtility.labelWidth, 18f);
                var lowRect = new Rect(sliderRect.x, row.y + 15f, sliderRect.width * 0.5f, 14f);
                var highRect = new Rect(sliderRect.x + sliderRect.width * 0.5f, row.y + 15f, sliderRect.width * 0.5f - 52f, 14f);

                EditorGUI.LabelField(labelRect, new GUIContent(macro.Name, macro.Tooltip));
                EditorGUI.BeginChangeCheck();
                float next = GUI.HorizontalSlider(new Rect(sliderRect.x, sliderRect.y + 2f, sliderRect.width - 52f, 14f), value, 0f, 1f);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(Profile, "Feel: " + macro.Name);
                    macro.Write(Profile, next);
                    EditorUtility.SetDirty(Profile);
                    serializedObject.Update();
                }

                GUI.Label(new Rect(sliderRect.xMax - 46f, sliderRect.y, 46f, 18f), Mathf.RoundToInt(value * 100f) + "%", EditorStyles.miniLabel);
                GUI.Label(lowRect, macro.Low, m_LowStyle);
                GUI.Label(highRect, macro.High, m_HighStyle);
            }
        }

        // ---- Chips --------------------------------------------------------------------------------------

        private readonly struct Chip
        {
            public readonly string Label;
            public readonly string Tooltip;
            public readonly string Unit;
            public readonly System.Func<ShipDamageProfile, float, float> Value;

            public Chip(string label, string tooltip, string unit, System.Func<ShipDamageProfile, float, float> value)
            {
                Label = label;
                Tooltip = tooltip;
                Unit = unit;
                Value = value;
            }
        }

        private static readonly Chip[] s_Chips =
        {
            new("Effective health", "Raw damage the ship soaks from full health, counting resistance.", "",
                (p, _) => ShipDamageModel.EffectiveHealth(p)),
            new("Safe speed", "Hits slower than this deal no damage.", " u/s",
                (p, _) => p.safeImpactSpeed),
            new("Top-speed crash", "Damage taken hitting a wall head-on at the reference ship's top speed.", "",
                (p, top) => TopSpeedCrashTaken(p, top)),
            new("Crashes to die", "Head-on top-speed wall crashes from full health until the ship explodes.", "",
                (p, top) => CrashesToDie(p, top)),
            new("Explodes at", "Impact speed at which one wall hit explodes the ship outright.", " u/s",
                (p, _) => p.criticalWallDamage > 0f ? ShipDamageModel.SpeedForDamage(p, p.criticalWallDamage) : float.PositiveInfinity),
            new("Ram at top speed", "Damage taken ramming another ship at the reference ship's top speed (closing speed, so a head-on ram between two can be double).", "",
                (p, top) => ShipDamageModel.Resist(p, ShipDamageModel.ImpactDamage(p, top, ImpactSource.Ship))),
            new("Refill from half", "Seconds from a hit at half health until health is full again.", "s",
                (p, _) => ShipDamageModel.TimeToFullRegen(p, p.startingHealth * 0.5f)),
            new("Crash grace", "Seconds after a crash when further wall and ram damage is ignored. Bullets always land.", "s",
                (p, _) => p.hitInvulnerability),
            new("Shield", "Bullet and explosion damage soaked before the hull takes any.", "",
                (p, _) => p.shieldCapacity),
            new("Shield refill", "Seconds from the last hit until an empty-but-online shield is full again.", "s",
                (p, _) => p.shieldCapacity > 0f ? ShipDamageModel.ShieldRefillTime(p) : 0f),
            new("Shield reboot", "Seconds a broken shield stays down before it comes back online at full charge.", "s",
                (p, _) => p.shieldCapacity > 0f ? p.shieldRebootTime : 0f)
        };

        private static float TopSpeedCrashTaken(ShipDamageProfile profile, float topSpeed)
        {
            float raw = ShipDamageModel.ImpactDamage(profile, topSpeed, ImpactSource.Wall);
            return ShipDamageModel.IsCritical(profile, raw) ? profile.startingHealth : ShipDamageModel.Resist(profile, raw);
        }

        private static float CrashesToDie(ShipDamageProfile profile, float topSpeed)
        {
            float taken = TopSpeedCrashTaken(profile, topSpeed);
            return taken > 0f ? Mathf.Ceil(profile.startingHealth / taken - 0.0001f) : float.PositiveInfinity;
        }

        private void DrawChips()
        {
            EditorGUILayout.LabelField($"At a glance (top speed {TopSpeed:0.#} u/s)", EditorStyles.boldLabel);
            const int columns = 4;
            for (int i = 0; i < s_Chips.Length; i += columns)
            {
                Rect row = EditorGUILayout.GetControlRect(false, 38f);
                float width = row.width / columns;
                for (int c = 0; c < columns && i + c < s_Chips.Length; c++)
                    DrawChip(new Rect(row.x + c * width + 1f, row.y, width - 2f, row.height), s_Chips[i + c]);
            }
        }

        private void DrawChip(Rect rect, Chip chip)
        {
            float value = chip.Value(Profile, TopSpeed);
            EditorGUI.DrawRect(rect, Superficial35Palette.Charcoal);
            EditorGUI.DrawRect(new Rect(rect.x + 1f, rect.y + 1f, rect.width - 2f, rect.height - 2f), Superficial35Palette.Ink);

            string text = Format(value, chip.Unit);
            if (m_Ghost != null)
            {
                float ghost = chip.Value(m_Ghost, TopSpeed);
                float d = value - ghost;
                if (!float.IsInfinity(value) && !float.IsInfinity(ghost) && Mathf.Abs(d) > 0.0005f)
                    text += (d > 0f ? " +" : " ") + d.ToString("0.##");
                else if (float.IsInfinity(value) != float.IsInfinity(ghost))
                    text += $" (was {Format(ghost, chip.Unit)})";
            }

            GUI.Label(new Rect(rect.x + 6f, rect.y + 2f, rect.width - 8f, 14f), new GUIContent(chip.Label, chip.Tooltip), m_ChipLabel);
            GUI.Label(new Rect(rect.x + 6f, rect.y + 15f, rect.width - 8f, 20f), new GUIContent(text, chip.Tooltip), m_ChipValue);
        }

        private static string Format(float value, string unit) => float.IsInfinity(value) ? "never" : value.ToString("0.#") + unit;

        // ---- Graphs -------------------------------------------------------------------------------------

        private void DrawGraphs()
        {
            EditorGUILayout.LabelField("Response", EditorStyles.boldLabel);
            DrawDamageGraph();
            DrawRecoveryGraph();
            EditorGUILayout.LabelField("Line = this profile · faded = pinned ghost · hover for values", EditorStyles.centeredGreyMiniLabel);
        }

        private static float CritSpeed(ShipDamageProfile profile, ImpactSource source) =>
            profile.criticalWallDamage > 0f ? ShipDamageModel.SpeedForDamage(profile, profile.criticalWallDamage, source) : float.PositiveInfinity;

        private void DrawDamageGraph()
        {
            float wallCrit = CritSpeed(Profile, ImpactSource.Wall);
            float maxSpeed = Mathf.Max(TopSpeed * 2f, Profile.safeImpactSpeed + 1f);
            if (!float.IsInfinity(wallCrit))
                maxSpeed = Mathf.Max(maxSpeed, wallCrit * 1.25f);

            var series = new List<GraphSeries>(3);
            if (m_Ghost != null)
                series.Add(new GraphSeries("ghost", DamageCurve(m_Ghost, ImpactSource.Wall, maxSpeed), Superficial35Palette.Mauve, 1.5f));
            series.Add(new GraphSeries("wall", DamageCurve(Profile, ImpactSource.Wall, maxSpeed), Superficial35Palette.Cyan, 2.5f));
            series.Add(new GraphSeries("ram", DamageCurve(Profile, ImpactSource.Ship, maxSpeed), Superficial35Palette.Gold, 1.5f));

            var bands = new List<GraphBand>(2) { new("no damage", 0f, Profile.safeImpactSpeed, Superficial35Palette.Green) };
            if (!float.IsInfinity(wallCrit))
                bands.Add(new GraphBand("wall hit explodes ship", wallCrit, maxSpeed, Superficial35Palette.Red));

            var markers = new List<GraphMarker>(3)
            {
                new("top speed", TopSpeed, true, Superficial35Palette.Ice),
                new("2 hits to die", 50f, false, Superficial35Palette.Charcoal),
                new("3 hits to die", 100f / 3f, false, Superficial35Palette.Charcoal)
            };

            Rect rect = GUILayoutUtility.GetRect(10f, k_GraphHeight, GUILayout.ExpandWidth(true));
            ShipFlightGraph.Draw(rect, "Damage per crash, by impact speed", "u/s", "%", new Rect(0f, 0f, maxSpeed, 105f), series, markers, bands: bands);
            EditorGUILayout.Space(4f);
        }

        // Share of health one hit takes; the line stops where a hit becomes an instant explosion.
        private static List<Vector2> DamageCurve(ShipDamageProfile profile, ImpactSource source, float maxSpeed)
        {
            const int steps = 80;
            float end = Mathf.Min(maxSpeed, CritSpeed(profile, source));
            var points = new List<Vector2>(steps + 1);
            for (int i = 0; i <= steps; i++)
            {
                float speed = end * i / steps;
                float taken = ShipDamageModel.Resist(profile, ShipDamageModel.ImpactDamage(profile, speed, source));
                points.Add(new Vector2(speed, Mathf.Min(100f, taken / profile.startingHealth * 100f)));
            }

            return points;
        }

        private void DrawRecoveryGraph()
        {
            if (Profile.regenPerSecond <= 0f && (m_Ghost == null || m_Ghost.regenPerSecond <= 0f))
            {
                EditorGUILayout.HelpBox("No regeneration: damage stays until the ship respawns. Raise Recovery to add it.", MessageType.None);
                return;
            }

            float span = RecoverySpan(Profile);
            if (m_Ghost != null)
                span = Mathf.Max(span, RecoverySpan(m_Ghost));

            var series = new List<GraphSeries>(2);
            if (m_Ghost != null)
                series.Add(new GraphSeries("ghost", RecoveryCurve(m_Ghost, span), Superficial35Palette.Mauve, 1.5f));
            series.Add(new GraphSeries("health", RecoveryCurve(Profile, span), Superficial35Palette.Cyan, 2.5f));

            float regenStart = k_HitTime + Profile.regenDelay;
            float full = k_HitTime + ShipDamageModel.TimeToFullRegen(Profile, Profile.startingHealth * 0.5f);
            var bands = new List<GraphBand>(3)
            {
                new("crash grace", k_HitTime, k_HitTime + Profile.hitInvulnerability, Superficial35Palette.Green),
                new("waiting", k_HitTime + Profile.hitInvulnerability, regenStart, Superficial35Palette.Charcoal),
                new("regenerating", regenStart, Mathf.Min(full, span), Superficial35Palette.Cyan)
            };
            var markers = new[] { new GraphMarker("hit", k_HitTime, true, Superficial35Palette.Red) };

            Rect rect = GUILayoutUtility.GetRect(10f, k_GraphHeight, GUILayout.ExpandWidth(true));
            ShipFlightGraph.Draw(rect, "Knocked to half health, then left alone", "s", "%", new Rect(0f, 0f, span, 105f), series, markers, bands: bands);
            EditorGUILayout.Space(4f);
        }

        private static float RecoverySpan(ShipDamageProfile profile)
        {
            float refill = ShipDamageModel.TimeToFullRegen(profile, profile.startingHealth * 0.5f);
            return k_HitTime + (float.IsInfinity(refill) ? profile.regenDelay + 2f : refill + 1f);
        }

        // Health as a share of full.
        private static List<Vector2> RecoveryCurve(ShipDamageProfile profile, float span)
        {
            const int steps = 80;
            var points = new List<Vector2>(steps + 2) { new(0f, 100f), new(k_HitTime, 100f) };
            float perSecond = profile.regenPerSecond / profile.startingHealth * 100f;
            for (int i = 0; i <= steps; i++)
            {
                float t = Mathf.Lerp(k_HitTime, span, (float)i / steps);
                float regenTime = Mathf.Max(0f, t - k_HitTime - profile.regenDelay);
                points.Add(new Vector2(t, Mathf.Min(100f, 50f + regenTime * perSecond)));
            }

            return points;
        }

        // ---- Raw stats ----------------------------------------------------------------------------------

        private void DrawRawStats()
        {
            bool open = SessionState.GetBool(k_RawKey, true);
            open = EditorGUILayout.BeginFoldoutHeaderGroup(open, "Raw Stats");
            SessionState.SetBool(k_RawKey, open);
            if (open)
            {
                serializedObject.Update();
                DrawPropertiesExcluding(serializedObject, "m_Script");
                serializedObject.ApplyModifiedProperties();
            }

            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        private void EnsureStyles()
        {
            if (m_ChipValue != null)
                return;
            m_ChipLabel = new GUIStyle(EditorStyles.miniLabel) { normal = { textColor = Superficial35Palette.Mist } };
            m_ChipValue = new GUIStyle(EditorStyles.boldLabel) { fontSize = 13, normal = { textColor = Superficial35Palette.Ice } };
            m_LowStyle = new GUIStyle(EditorStyles.centeredGreyMiniLabel) { alignment = TextAnchor.MiddleLeft };
            m_HighStyle = new GUIStyle(EditorStyles.centeredGreyMiniLabel) { alignment = TextAnchor.MiddleRight };
        }
    }
}
