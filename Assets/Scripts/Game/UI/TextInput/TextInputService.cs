using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace CQC.Game.UI.TextInput
{
    public readonly struct TextInputRequest
    {
        public TextInputRequest(string title, string initialText, int maxLength)
        {
            Title = title ?? string.Empty;
            InitialText = initialText ?? string.Empty;
            MaxLength = Math.Max(1, maxLength);
        }

        /// <summary>Prompt shown above the field, e.g. "Name Playlist".</summary>
        public string Title { get; }
        public string InitialText { get; }
        public int MaxLength { get; }
    }

    public readonly struct TextInputResult
    {
        public static readonly TextInputResult Cancelled = new(false, null);

        public TextInputResult(bool submitted, string text)
        {
            Submitted = submitted;
            Text = text;
        }

        /// <summary>False when the player backed out.</summary>
        public bool Submitted { get; }
        public string Text { get; }
    }

    /// <summary>One way of asking the player for text: a platform keyboard overlay, an in-game keyboard, etc.</summary>
    public interface ITextInputProvider
    {
        /// <summary>Whether this provider can be tried right now (e.g. Steam is in Big Picture or on Steam Deck).</summary>
        bool IsAvailable { get; }

        /// <summary>
        /// Shows the input and completes once the player submits or cancels. Completes with null when the input
        /// couldn't be shown after all, so the next provider is tried.
        /// </summary>
        Task<TextInputResult?> RequestAsync(TextInputRequest request, CancellationToken cancellationToken);
    }

    /// <summary>
    /// Picks how to ask for text. Providers are tried by descending priority: platform overlays (Steam's gamepad
    /// keyboard) first, then the in-game on-screen keyboard, which also takes typing on a physical keyboard.
    /// </summary>
    public static class TextInputService
    {
        public const int PlatformPriority = 100;
        public const int InGamePriority = 0;

        private static readonly List<(ITextInputProvider provider, int priority)> s_Providers = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => s_Providers.Clear();

        /// <summary>True while a request is showing.</summary>
        public static bool IsBusy { get; private set; }

        public static void Register(ITextInputProvider provider, int priority)
        {
            if (provider == null)
                throw new ArgumentNullException(nameof(provider));
            Unregister(provider);
            int index = 0;
            while (index < s_Providers.Count && s_Providers[index].priority >= priority)
                index++;
            s_Providers.Insert(index, (provider, priority));
        }

        public static void Unregister(ITextInputProvider provider)
            => s_Providers.RemoveAll(entry => ReferenceEquals(entry.provider, provider));

        /// <summary>Whether any provider can currently be shown.</summary>
        public static bool HasAvailableProvider {
            get {
                foreach (var (provider, _) in s_Providers) {
                    if (provider.IsAvailable)
                        return true;
                }
                return false;
            }
        }

        /// <exception cref="InvalidOperationException">Another request is already showing.</exception>
        /// <returns><see cref="TextInputResult.Cancelled"/> when no provider could be shown.</returns>
        public static async Task<TextInputResult> RequestAsync(TextInputRequest request, CancellationToken cancellationToken = default)
        {
            if (IsBusy)
                throw new InvalidOperationException("A text input request is already showing.");

            IsBusy = true;
            try {
                // Copied: providers may (un)register while one is showing.
                var providers = s_Providers.ToArray();
                foreach (var (provider, _) in providers) {
                    if (!provider.IsAvailable)
                        continue;
                    var result = await provider.RequestAsync(request, cancellationToken);
                    if (result.HasValue)
                        return Clamp(result.Value, request.MaxLength);
                }
                Debug.LogWarning("[TextInput] No text input could be shown.");
                return TextInputResult.Cancelled;
            } finally {
                IsBusy = false;
            }
        }

        private static TextInputResult Clamp(TextInputResult result, int maxLength)
        {
            if (!result.Submitted || result.Text == null)
                return result;
            string text = result.Text.Trim();
            return new TextInputResult(true, text.Length > maxLength ? text.Substring(0, maxLength) : text);
        }
    }
}
