using Shapes;

namespace CQC.Game.Loading {
    public sealed class LoadingImmediateModeCanvas : ImmediateModeCanvas {
        public override void DrawCanvasShapes(ImCanvasContext context) {
            DrawPanels();
        }
    }
}
