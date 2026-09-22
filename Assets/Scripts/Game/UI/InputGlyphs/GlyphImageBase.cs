using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.UI.InputGlyphs
{
    public abstract class GlyphImageBase : MonoBehaviour
    {
        [SerializeField] protected Image image;
        [SerializeField] protected InputGlyphCatalog catalog;

        protected void Show(InputGlyphSet set, string path)
        {
            if (!catalog.TryGetGlyph(set, path, out Sprite glyph) &&
                !(set != InputGlyphSet.GenericGamepad && catalog.TryGetGlyph(InputGlyphSet.GenericGamepad, path, out glyph)))
            {
                image.enabled = false;
                return;
            }

            image.enabled = true;
            image.sprite = glyph;
            image.color = ControlGlyphs.GetColor(set);
        }
    }
}