namespace CQC.Game.UI.MatchIntro
{
    /// <summary>
    /// Letters roll into place left to right like the join menu's letter drum: each one counts up through the
    /// alphabet and settles on its target, a few frames after the letter before it. Every frame is built up front,
    /// so sampling it each frame allocates nothing.
    /// </summary>
    public sealed class TextRoll
    {
        private const string Letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
        private const string Digits = "0123456789";
        private const int RollLength = 6;
        private const int LetterLag = 2;

        private readonly string[] m_Frames;

        public string Target { get; }
        public int FrameCount => m_Frames.Length;

        public TextRoll(string target)
        {
            Target = target ?? string.Empty;
            int count = Target.Length == 0 ? 1 : (Target.Length - 1) * LetterLag + RollLength + 1;
            m_Frames = new string[count];

            var buffer = new char[Target.Length];
            for (int frame = 0; frame < count; frame++)
            {
                for (int i = 0; i < buffer.Length; i++)
                {
                    char letter = Target[i];
                    string drum = char.IsDigit(letter) ? Digits : Letters;
                    int drumIndex = drum.IndexOf(char.ToUpperInvariant(letter));
                    int settlesAt = i * LetterLag + RollLength;
                    int behind = settlesAt - frame;

                    if (drumIndex < 0 || behind <= 0)
                        buffer[i] = letter; // Settled, or not on the drum (spaces, punctuation, accents).
                    else if (behind > RollLength)
                        buffer[i] = ' '; // Not started rolling yet.
                    else
                        buffer[i] = drum[(drumIndex - behind % drum.Length + drum.Length) % drum.Length];
                }
                m_Frames[frame] = new string(buffer);
            }
            m_Frames[count - 1] = Target;
        }

        /// <summary>The text at <paramref name="progress"/> (0 = nothing shown yet, 1 = settled).</summary>
        public string Evaluate(float progress)
        {
            if (progress >= 1f)
                return Target;
            if (progress <= 0f)
                return m_Frames[0];
            return m_Frames[(int)(progress * (m_Frames.Length - 1))];
        }
    }
}
