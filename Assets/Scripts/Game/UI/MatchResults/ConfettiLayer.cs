using CQC.Game.UI.Palette;
using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.UI.MatchResults
{
    /// <summary>
    /// Confetti for the playlist champion: pixel-square chips in a few palette colours that fire up from the bottom
    /// corners, flip as they tumble and drift down, then a light drizzle from the top while the screen holds. Every
    /// chip is built up front and reused, so a running layer allocates nothing. It has its own canvas so the moving
    /// chips don't rebuild the rest of the screen.
    /// </summary>
    internal sealed class ConfettiLayer : MonoBehaviour
    {
        private const float ReferenceHeight = 1080f;

        private struct Piece
        {
            public Vector2 Position;
            public Vector2 Velocity;
            public float Angle;
            public float Spin;
            public float FlipPhase;
            public float FlipSpeed;
            public float FlutterPhase;
            public float Life;
            public float MaxLife;
            public bool Alive;
        }

        private MatchResultsJuice m_Juice;
        private Image[] m_Images;
        private Piece[] m_Pieces;
        private readonly Color[] m_Colors = new Color[3];
        private float m_ScreenWidth;
        private bool m_Drizzle;
        private float m_DrizzleDebt;
        private float m_Fade = 1f;
        private float m_FadeSpeed;
        private int m_Next;

        public void Build(MatchResultsJuice juice, float screenWidth)
        {
            m_Juice = juice;
            m_ScreenWidth = screenWidth;
            var rt = (RectTransform)transform;
            UiBuild.Stretch(rt);
            gameObject.AddComponent<Canvas>();

            int count = Mathf.Max(1, juice.confettiMax);
            m_Images = new Image[count];
            m_Pieces = new Piece[count];
            for (int i = 0; i < count; i++)
            {
                var image = UiBuild.Image("Chip", rt, Superficial35Palette.White, 0f);
                image.enabled = false;
                m_Images[i] = image;
            }
            m_Colors[0] = m_Colors[1] = m_Colors[2] = Superficial35Palette.White;
        }

        /// <summary>Both corner cannons fire, in <paramref name="main"/>, <paramref name="light"/> and white.</summary>
        public void Burst(Color main, Color light)
        {
            m_Colors[0] = main;
            m_Colors[1] = light;
            m_Colors[2] = Superficial35Palette.White;
            m_Fade = 1f;
            m_FadeSpeed = 0f;
            var j = m_Juice;
            // Just past the corners, so chips fly in from off screen rather than appearing at the edge.
            float bottom = -ReferenceHeight * 0.5f - 30f;
            float edge = m_ScreenWidth * 0.5f + 30f;
            for (int i = 0; i < j.confettiBurst; i++)
            {
                Launch(new Vector2(-edge, bottom), 90f - j.confettiAngle);
                Launch(new Vector2(edge, bottom), 90f + j.confettiAngle);
            }
        }

        public void SetDrizzle(bool on) => m_Drizzle = on;

        /// <summary>Stops new chips and fades the ones still falling over <paramref name="duration"/> seconds.</summary>
        public void FadeOut(float duration)
        {
            m_Drizzle = false;
            m_FadeSpeed = 1f / Mathf.Max(0.01f, duration);
        }

        // A chip fired from a corner at about angleDegrees (0 = right, 90 = up), with some spread and speed variety.
        private void Launch(Vector2 from, float angleDegrees)
        {
            var j = m_Juice;
            float angle = (angleDegrees + Random.Range(-j.confettiSpread, j.confettiSpread)) * Mathf.Deg2Rad;
            float speed = Random.Range(j.confettiSpeed.x, j.confettiSpeed.y);
            Spawn(from, new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed);
        }

        private void Spawn(Vector2 position, Vector2 velocity)
        {
            var j = m_Juice;
            int index = m_Next;
            m_Next = (m_Next + 1) % m_Pieces.Length;

            // Sizes stay on a 2px grid so the chips read as pixels.
            float size = Mathf.Round(Random.Range(j.confettiSize.x, j.confettiSize.y) * 0.5f) * 2f;
            var image = m_Images[index];
            image.rectTransform.sizeDelta = new Vector2(size, size * Random.Range(0.6f, 1.4f));
            image.color = m_Colors[Random.Range(0, m_Colors.Length)];
            image.enabled = true;

            m_Pieces[index] = new Piece
            {
                Position = position,
                Velocity = velocity,
                Angle = Random.Range(0f, 360f),
                Spin = Random.Range(-360f, 360f),
                FlipPhase = Random.Range(0f, Mathf.PI * 2f),
                FlipSpeed = Random.Range(6f, 14f),
                FlutterPhase = Random.Range(0f, Mathf.PI * 2f),
                MaxLife = j.confettiLife * Random.Range(0.8f, 1.2f),
                Alive = true,
            };
        }

        private void Update()
        {
            if (m_Pieces == null)
                return;

            var j = m_Juice;
            float dt = Time.unscaledDeltaTime;
            float top = ReferenceHeight * 0.5f;
            float bottom = -top;
            if (m_Drizzle)
            {
                m_DrizzleDebt += j.confettiDrizzle * dt;
                while (m_DrizzleDebt >= 1f)
                {
                    m_DrizzleDebt -= 1f;
                    float x = Random.Range(-m_ScreenWidth * 0.5f, m_ScreenWidth * 0.5f);
                    Spawn(new Vector2(x, top + 20f), new Vector2(Random.Range(-40f, 40f), Random.Range(-120f, -40f)));
                }
            }
            if (m_FadeSpeed > 0f)
                m_Fade = Mathf.Max(0f, m_Fade - m_FadeSpeed * dt);

            float drag = Mathf.Clamp01(1f - j.confettiDrag * dt);
            for (int i = 0; i < m_Pieces.Length; i++)
            {
                ref var piece = ref m_Pieces[i];
                if (!piece.Alive)
                    continue;

                piece.Life += dt;
                piece.Velocity.y -= j.confettiGravity * dt;
                piece.Velocity *= drag;
                // Once falling, chips sway side to side like paper.
                float sway = Mathf.Sin(piece.Life * 3f + piece.FlutterPhase) * j.confettiFlutter;
                piece.Position += (piece.Velocity + new Vector2(sway, 0f)) * dt;
                piece.Angle += piece.Spin * dt;
                piece.FlipPhase += piece.FlipSpeed * dt;

                var image = m_Images[i];
                if (piece.Life >= piece.MaxLife || (piece.Position.y < bottom - 40f && piece.Velocity.y < 0f) || m_Fade <= 0f)
                {
                    piece.Alive = false;
                    image.enabled = false;
                    continue;
                }

                var rt = image.rectTransform;
                rt.anchoredPosition = piece.Position;
                rt.localEulerAngles = new Vector3(0f, 0f, piece.Angle);
                // Flipping over: the chip narrows to an edge and back.
                rt.localScale = new Vector3(Mathf.Cos(piece.FlipPhase), 1f, 1f);
                float ageFade = Mathf.Clamp01((piece.MaxLife - piece.Life) / 0.5f);
                var color = image.color;
                color.a = ageFade * m_Fade;
                image.color = color;
            }
        }
    }
}
