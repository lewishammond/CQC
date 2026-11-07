using System.Collections.Generic;
using System.Linq;
using CQC.Game.Destruction;
using CQC.Game.Maps;
using CQC.Game.Props;
using CQC.Game.ShipSpawner;
using CQC.Game.UI.Palette;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEngine;

namespace CQC.Game.Levels.Editor
{
    /// <summary>
    /// The Level Editor's Scene-view brush. Place: click to stamp the selected prop (R rotates, F flips, [ and ] change
    /// the look, or the look of the prop under the cursor). Scatter: drag to fill with props. Erase: drag to delete.
    /// Esc returns to the previous tool.
    /// </summary>
    [EditorTool("Level Prop Brush")]
    [NoAutoStaticsCleanup]
    internal sealed class PropBrushTool : EditorTool
    {
        private static readonly List<Vector2> s_Shape = new();
        private static readonly List<Vector3> s_Line = new();
        private static readonly List<Vector2Int> s_Ranges = new();

        private Vector2 m_LastStamp;
        private bool m_Dragging;

        public override GUIContent toolbarIcon => EditorGUIUtility.IconContent("Grid.PaintTool");

        public static void Activate(BrushMode mode)
        {
            LevelEditorState.instance.mode = mode;
            ToolManager.SetActiveTool<PropBrushTool>();
            SceneView.RepaintAll();
        }

        public static bool IsActive => ToolManager.activeToolType == typeof(PropBrushTool);

        public override void OnToolGUI(EditorWindow window)
        {
            if (window is not SceneView sceneView)
                return;

            LevelEditorState state = LevelEditorState.instance;
            Event current = Event.current;
            int control = GUIUtility.GetControlID(FocusType.Passive);
            if (current.type == EventType.Layout)
                HandleUtility.AddDefaultControl(control);

            Vector2 point = MouseOnPlane(current.mousePosition);
            switch (state.mode)
            {
                case BrushMode.Place:
                    DoPlace(state, current, point);
                    break;
                case BrushMode.Scatter:
                    DoScatter(state, current, point);
                    break;
                case BrushMode.Erase:
                    DoErase(state, current, point);
                    break;
                case BrushMode.Spawner:
                    DoSpawner(current, point);
                    break;
                case BrushMode.Marker:
                    DoMarker(state, current, point);
                    break;
            }

            if (current.type == EventType.KeyDown && current.keyCode == KeyCode.Escape)
            {
                ToolManager.RestorePreviousTool();
                current.Use();
            }

            if (current.type == EventType.MouseUp && current.button == 0)
                m_Dragging = false;

            DrawHint(state);
            if (current.type == EventType.MouseMove || current.type == EventType.MouseDrag)
                sceneView.Repaint();
        }

        private static void DoPlace(LevelEditorState state, Event current, Vector2 point)
        {
            LevelProp selected = state.selectedProp;
            if (current.shift)
            {
                point = SnapToGrid(point);
                DrawGrid(point);
            }
            LevelRoot.DrawPlayerView(LevelEditorApi.CurrentLevel, point, 0.25f);
            if (selected == null)
                return;

            List<LevelProp> looks = LevelEditorApi.GetLooks(selected);
            LevelProp look = looks[((state.variant % looks.Count) + looks.Count) % looks.Count];
            DrawOutline(look, point, state.rotation, state.flip, Superficial35Palette.Mint);

            if (current.type == EventType.KeyDown)
            {
                LevelProp hovered = LevelEditorApi.PropAt(point);
                switch (current.keyCode)
                {
                    case KeyCode.R:
                        state.rotation += current.shift ? -45f : 45f;
                        current.Use();
                        break;
                    case KeyCode.F:
                        state.flip = !state.flip;
                        current.Use();
                        break;
                    case KeyCode.LeftBracket:
                    case KeyCode.RightBracket:
                        int step = current.keyCode == KeyCode.RightBracket ? 1 : -1;
                        if (hovered != null)
                            LevelEditorApi.ChangeLook(hovered, step);
                        else
                            state.variant = ((state.variant + step) % looks.Count + looks.Count) % looks.Count;
                        current.Use();
                        break;
                }
            }

            if (current.type == EventType.MouseDown && current.button == 0 && !current.alt)
            {
                LevelProp placed = LevelEditorApi.PlaceProp(selected, point, state.rotation, state.variant, state.flip,
                    look.UsesKeyColour ? state.keyColour : look.KeyColour);
                Selection.activeGameObject = placed.gameObject;
                state.RollPlacement();
                current.Use();
            }
        }

        /// <summary>Grid cell size (64 px) used when Shift is held while placing.</summary>
        private const float GridPixels = 64f;

        private static Vector2 SnapToGrid(Vector2 point)
        {
            const float cell = GridPixels / PropUnits.PixelsPerUnit;
            return new Vector2(Mathf.Round(point.x / cell) * cell, Mathf.Round(point.y / cell) * cell);
        }

        // Faint 64 px grid lines around the snapped point so the snap is visible.
        private static void DrawGrid(Vector2 snapped)
        {
            const float cell = GridPixels / PropUnits.PixelsPerUnit;
            const int range = 6;
            Handles.color = new Color(Superficial35Palette.Mist.r, Superficial35Palette.Mist.g, Superficial35Palette.Mist.b, 0.35f);
            for (int i = -range; i <= range; i++)
            {
                float offset = i * cell;
                Handles.DrawLine(new Vector3(snapped.x + offset, snapped.y - range * cell), new Vector3(snapped.x + offset, snapped.y + range * cell));
                Handles.DrawLine(new Vector3(snapped.x - range * cell, snapped.y + offset), new Vector3(snapped.x + range * cell, snapped.y + offset));
            }

            Handles.color = Superficial35Palette.Mint;
            Handles.DrawWireDisc(snapped, Vector3.forward, cell * 0.12f);
        }

        private void DoScatter(LevelEditorState state, Event current, Vector2 point)
        {
            DrawBrush(point, state.brushRadius, Superficial35Palette.Apricot);
            if (current.alt || current.button != 0)
                return;

            bool start = current.type == EventType.MouseDown;
            bool drag = current.type == EventType.MouseDrag && m_Dragging;
            if (!start && !drag)
                return;
            if (drag && (point - m_LastStamp).magnitude < state.brushRadius * 0.6f)
            {
                current.Use();
                return;
            }

            List<LevelProp> pool = ScatterPool(state);
            if (pool.Count > 0)
                LevelEditorApi.Scatter(pool, point, state.brushRadius, state.density, state.minShips, state.maxShips, Random.Range(1, int.MaxValue));
            m_LastStamp = point;
            m_Dragging = true;
            current.Use();
        }

        private void DoErase(LevelEditorState state, Event current, Vector2 point)
        {
            DrawBrush(point, state.brushRadius, Superficial35Palette.Red);
            if (current.alt || current.button != 0)
                return;
            if (current.type == EventType.MouseDown || (current.type == EventType.MouseDrag && m_Dragging))
            {
                LevelEditorApi.EraseProps(point, state.brushRadius);
                m_Dragging = true;
                current.Use();
            }
        }

        // Press to place, drag to aim (default: facing the arena centre), release to drop the spawner.
        // Starting spawners until every player has one (or when asked for), then respawn points.
        private void DoSpawner(Event current, Vector2 point)
        {
            LevelRoot root = LevelEditorApi.CurrentLevel;
            int nextId = NextSpawnerId(root);
            bool respawnPoint = LevelEditorState.instance.placeRespawnPoints || nextId == 0;
            Vector2 anchor = m_Dragging ? m_LastStamp : point;
            Vector2 centre = root != null && root.Arena != null ? root.Arena.Center : Vector2.zero;
            Vector2 facing = m_Dragging && (point - anchor).magnitude > 0.3f ? point - anchor : centre - anchor;

            LevelRoot.DrawPlayerView(root, anchor, 0.25f);
            ShipSpawner.ShipSpawner.DrawShipArrow(anchor, facing, respawnPoint ? Superficial35Palette.Mist : StartingSpawner.PlayerColour(nextId), 0.6f);
            if (m_Dragging)
            {
                Handles.color = Superficial35Palette.White;
                Handles.DrawDottedLine(anchor, point, 3f);
            }

            if (current.alt || current.button != 0)
                return;
            if (current.type == EventType.MouseDown)
            {
                m_LastStamp = point;
                m_Dragging = true;
                current.Use();
            }
            else if (current.type == EventType.MouseUp && m_Dragging)
            {
                Selection.activeGameObject = respawnPoint
                    ? LevelEditorApi.AddRespawnPoint(anchor, facing).gameObject
                    : LevelEditorApi.AddSpawner(anchor, facing, nextId).gameObject;
                m_Dragging = false;
                current.Use();
            }
        }

        private static void DoMarker(LevelEditorState state, Event current, Vector2 point)
        {
            bool flagBase = state.markerRole == LevelMarkerRole.FlagBase;
            Color colour = LevelMarker.MarkerColour(state.markerRole, flagBase ? (int)state.markerTeam : 0);
            DrawBrush(point, state.markerRadius, colour);
            if (current.type == EventType.ScrollWheel && current.shift)
            {
                state.markerRadius = Mathf.Clamp(state.markerRadius - current.delta.y * 0.25f, 1f, 40f);
                current.Use();
            }

            if (current.type == EventType.MouseDown && current.button == 0 && !current.alt)
            {
                LevelMarker marker = flagBase && state.markerTeam != CQC.Game.Teams.TeamId.None
                    ? LevelEditorApi.AddFlagBase(point, state.markerTeam, state.markerRadius)
                    : state.markerRole == LevelMarkerRole.ObjectiveZone
                        ? LevelEditorApi.AddHill(point, state.markerRadius)
                        : LevelEditorApi.AddMarker(state.markerRole, point, state.markerRadius);
                Selection.activeGameObject = marker.gameObject;
                current.Use();
            }
        }

        private static string MarkerHint(LevelEditorState state) => state.markerRole switch
        {
            LevelMarkerRole.FlagBase => LevelMarker.MarkerLabel(state.markerRole, (int)state.markerTeam),
            LevelMarkerRole.ObjectiveZone => LevelMarker.MarkerLabel(state.markerRole, LevelEditorApi.NextFreeHillIndex(LevelEditorApi.CurrentLevel)) + " (King of the Hill)",
            _ => ObjectNames.NicifyVariableName(state.markerRole.ToString()),
        };

        /// <summary>The lowest player id (1–8) without a spawner, or 0 when every player has one.</summary>
        private static int NextSpawnerId(LevelRoot root)
        {
            if (root == null)
                return 1;
            var spawners = new List<StartingSpawner>();
            root.GetSpawners(spawners);
            for (int id = 1; id <= 8; id++)
            {
                if (!spawners.Any(s => s.StartingId == id))
                    return id;
            }

            return 0;
        }

        /// <summary>The selected prop, or every prop in its category when Scatter Whole Category is on.</summary>
        public static List<LevelProp> ScatterPool(LevelEditorState state)
        {
            if (state.selectedProp == null)
                return new List<LevelProp>();
            if (!state.scatterWholeCategory)
                return new List<LevelProp> { state.selectedProp };
            return LevelEditorApi.GetProps(state.selectedProp.Category).Where(d => d.Behaviour.IsSolid == state.selectedProp.Behaviour.IsSolid).ToList();
        }

        private static Vector2 MouseOnPlane(Vector2 mousePosition)
        {
            Ray ray = HandleUtility.GUIPointToWorldRay(mousePosition);
            if (Mathf.Abs(ray.direction.z) < 1e-5f)
                return ray.origin;
            float distance = -ray.origin.z / ray.direction.z;
            return ray.origin + ray.direction * distance;
        }

        private static void DrawBrush(Vector2 point, float radius, Color colour)
        {
            Handles.color = colour;
            Handles.DrawWireDisc(point, Vector3.forward, radius, 2f);
            colour.a = 0.08f;
            Handles.color = colour;
            Handles.DrawSolidDisc(point, Vector3.forward, radius);
        }

        /// <summary>
        /// Draws a prop prefab's collider (or its sprite's physics shape when it has none) as it would be placed: the
        /// ghost of the next prop.
        /// </summary>
        public static void DrawOutline(LevelProp prefab, Vector2 position, float rotation, bool flip, Color colour)
        {
            if (prefab == null)
                return;

            Quaternion turn = Quaternion.Euler(0f, 0f, rotation);
            Handles.color = colour;
            if (prefab.TryGetComponent(out OutlineArea area) && area.PathCount > 0)
            {
                area.GetPaths(s_Shape, s_Ranges);
                foreach (Vector2Int range in s_Ranges)
                    DrawPath(s_Shape.GetRange(range.x, range.y), position, turn, flip);
                return;
            }

            Sprite sprite = prefab.Sprite;
            if (sprite == null)
                return;
            int shapes = sprite.GetPhysicsOutlineCount();
            for (int i = 0; i < shapes; i++)
            {
                sprite.GetPhysicsOutline(i, s_Shape);
                DrawPath(s_Shape, position, turn, flip);
            }
        }

        private static void DrawPath(List<Vector2> points, Vector2 position, Quaternion turn, bool flip)
        {
            s_Line.Clear();
            foreach (Vector2 local in points)
                s_Line.Add((Vector3)position + turn * new Vector3(flip ? -local.x : local.x, local.y));
            if (s_Line.Count > 0)
                s_Line.Add(s_Line[0]);
            Handles.DrawAAPolyLine(2.5f, s_Line.ToArray());
        }

        private static void DrawHint(LevelEditorState state)
        {
            string hint = state.mode switch
            {
                BrushMode.Place => state.selectedProp == null
                    ? "Pick a prop in the Level Editor"
                    : $"Place {state.selectedProp.name}: click · R rotate · F flip · [ ] look · Esc exit",
                BrushMode.Scatter => "Scatter: click or drag · Esc exit",
                BrushMode.Spawner => state.placeRespawnPoints || NextSpawnerId(LevelEditorApi.CurrentLevel) == 0
                    ? "Respawn point: click to place, drag to aim (default faces the centre) · Esc exit"
                    : $"Starting spawner P{NextSpawnerId(LevelEditorApi.CurrentLevel)}: click to place, drag to aim (default faces the centre) · Esc exit",
                BrushMode.Marker => $"{MarkerHint(state)}: click to place · Shift+scroll resizes · Esc exit",
                _ => "Erase: click or drag · Esc exit",
            };

            Handles.BeginGUI();
            GUI.Label(new Rect(10f, 10f, 520f, 22f), hint, EditorStyles.helpBox);
            Handles.EndGUI();
        }
    }
}
