using UnityEngine;
using UnityEngine.InputSystem;

namespace CQC.Game.UI.InputGlyphs
{
    public sealed class PlayerInputGlyphImage : GlyphImageBase
    {
        [SerializeField] private PlayerInput playerInput;
        [SerializeField] private InputActionReference action;

        private void OnEnable()
        {
            ControlGlyphs.ControlsChanged += Refresh;
            Refresh();
        }

        private void OnDisable() => ControlGlyphs.ControlsChanged -= Refresh;

        public void Refresh()
        {
            if (PlayerInputGlyphResolver.TryResolve(playerInput, catalog, action, out GlyphRequest request)) Show(request.Set, request.Path);
        }
    }
}