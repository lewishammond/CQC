using CQC.Game.Ship;
using Shapes;
using UnityEngine;

namespace CQC.Game.AI.Ship.Preview
{
    /// <summary>
    /// Dev-only: draws what the AI pilot is doing straight into the Game view: where its behaviour wants to go, the
    /// clean and humanised move sticks, where it thinks the target is, and both ships' recent paths. Colours are picked
    /// for contrast on a dark background, not from the game palette.
    /// </summary>
    public sealed class AIPreviewDebugDraw : ImmediateModeShapeDrawer
    {
        public static readonly Color MoveGoalColour = new(0.2f, 1f, 0.3f);
        public static readonly Color CleanStickColour = Color.white;
        public static readonly Color HumanStickColour = new(1f, 0.55f, 0f);
        public static readonly Color PerceivedColour = new(1f, 0.2f, 0.9f);
        public static readonly Color AiTrailColour = new(0.25f, 0.75f, 1f);
        public static readonly Color TargetTrailColour = new(1f, 0.3f, 0.3f);

        private const int k_TrailLength = 240;
        private const float k_TrailSpacing = 0.25f;
        private const float k_StickLength = 5f;
        // Line widths in metres (world units), so they scale with the zoom like the ships do.
        private const float k_StickThickness = 0.18f;
        private const float k_GuideThickness = 0.08f;
        private const float k_TrailThickness = 0.1f;

        [SerializeField] private AIPreviewDirector director;
        [SerializeField] private ShipMovement aiShip;
        [SerializeField] private ShipMovement targetShip;

        private readonly Trail m_AiTrail = new(k_TrailLength);
        private readonly Trail m_TargetTrail = new(k_TrailLength);

        /// <summary>A fixed-size list of recent positions, oldest overwritten first.</summary>
        private sealed class Trail
        {
            private readonly Vector2[] m_Points;
            private int m_Newest = -1;
            private int m_Count;

            public Trail(int length) => m_Points = new Vector2[length];

            public int Count => m_Count;

            /// <summary>Adds <paramref name="point"/> once it is far enough from the last one, so slow ships keep a long trail.</summary>
            public void Add(Vector2 point)
            {
                if (m_Count > 0 && Vector2.Distance(m_Points[m_Newest], point) < k_TrailSpacing)
                    return;
                m_Newest = (m_Newest + 1) % m_Points.Length;
                m_Points[m_Newest] = point;
                m_Count = Mathf.Min(m_Count + 1, m_Points.Length);
            }

            /// <summary>The <paramref name="age"/>-th newest point (0 = newest).</summary>
            public Vector2 Get(int age) => m_Points[(m_Newest - age + m_Points.Length) % m_Points.Length];

            public void Clear()
            {
                m_Newest = -1;
                m_Count = 0;
            }
        }

        public void ClearTrails()
        {
            m_AiTrail.Clear();
            m_TargetTrail.Clear();
        }

        private void FixedUpdate()
        {
            if (aiShip != null)
                m_AiTrail.Add(aiShip.Position);
            if (targetShip != null)
                m_TargetTrail.Add(targetShip.Position);
        }

        public override void DrawShapes(Camera cam)
        {
            // Shapes' instanced immediate mode only shows one line per batch here (URP 2D), so these debug lines are
            // drawn without instancing. The project setting is put back straight after.
            ShapesConfig config = ShapesConfig.Instance;
            bool instancing = config.useImmediateModeInstancing;
            config.useImmediateModeInstancing = false;
            try
            {
                DrawEverything(cam);
            }
            finally
            {
                config.useImmediateModeInstancing = instancing;
            }
        }

        private void DrawEverything(Camera cam)
        {
            using (Draw.Command(cam))
            {
                Draw.ResetAllDrawStates();
                Draw.ZTest = UnityEngine.Rendering.CompareFunction.Always;
                Draw.LineGeometry = LineGeometry.Flat2D;
                Draw.ThicknessSpace = ThicknessSpace.Meters;

                DrawTrail(m_AiTrail, AiTrailColour);
                DrawTrail(m_TargetTrail, TargetTrailColour);
                DrawPilot();
            }
        }

        private void DrawPilot()
        {
            ShipPilot pilot = director != null ? director.Pilot : null;
            if (pilot == null || aiShip == null)
                return;

            Vector2 self = aiShip.Position;

            MoveIntent move = pilot.Intent.Move;
            if (move.Mode == MoveMode.ToPoint)
            {
                Draw.Line(self, move.Point, k_GuideThickness, MoveGoalColour);
                Draw.Color = MoveGoalColour;
                Draw.Disc(move.Point, 0.3f);
                if (move.ArriveRadius > 0f)
                    Draw.Ring(move.Point, move.ArriveRadius, k_GuideThickness);
            }
            else if (move.Mode == MoveMode.AtVelocity)
            {
                Draw.Line(self, self + move.Velocity * 0.5f, k_GuideThickness, MoveGoalColour);
            }

            Draw.Line(self, self + pilot.Translated.Move * k_StickLength, k_StickThickness, CleanStickColour);
            Draw.Line(self, self + pilot.Controls.Move * k_StickLength, k_StickThickness, HumanStickColour);

            IPerceivedTarget target = pilot.GetTarget(ShipChannel.Move);
            if (target != null && target.Perceived.IsValid && target.Truth.IsValid)
            {
                Draw.Color = PerceivedColour;
                Draw.Ring(target.Perceived.Position, 1.2f, k_GuideThickness);
                Draw.Line(target.Truth.Position, target.Perceived.Position, k_GuideThickness, PerceivedColour);
            }
        }

        private static void DrawTrail(Trail trail, Color colour)
        {
            for (int age = 1; age < trail.Count; age++)
            {
                // Fade older segments out.
                float fade = 1f - (float)age / trail.Count;
                Color segment = colour;
                segment.a = fade * 0.8f;
                Draw.Line(trail.Get(age - 1), trail.Get(age), k_TrailThickness, segment);
            }
        }
    }
}
