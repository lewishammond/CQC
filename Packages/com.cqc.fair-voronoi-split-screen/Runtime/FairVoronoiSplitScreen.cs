using System.Collections.Generic;
using UnityEngine;

namespace CQC.FairVoronoiSplitScreen
{
    /// <summary>
    /// Optional compositor for local multiplayer. Cameras render to private full-screen
    /// textures and the textures are clipped by the equal-area Voronoi polygons.
    /// Player targets and cameras must be supplied in the same order.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FairVoronoiSplitScreen : MonoBehaviour
    {
        [SerializeField, Range(1, 4)] private int playerCount = 1;
        [SerializeField] private Transform[] playerTargets = new Transform[4];
        [SerializeField] private Camera[] playerCameras = new Camera[4];
        [SerializeField] private FairVoronoiSolverSettings solverSettings = default;
        [SerializeField] private bool updateEveryFrame = true;

        private readonly List<FairVoronoiCell> cells = new List<FairVoronoiCell>(4);
        private readonly List<FairVoronoiCellGraphic> graphics = new List<FairVoronoiCellGraphic>(4);
        private readonly List<RenderTexture> textures = new List<RenderTexture>(4);
        private Canvas canvas;
        private RectTransform canvasTransform;
        private int lastWidth;
        private int lastHeight;

        public IReadOnlyList<FairVoronoiCell> Cells => cells;
        public int PlayerCount { get => playerCount; set { playerCount = Mathf.Clamp(value, 1, 4); Rebuild(); } }

        private void OnEnable()
        {
            EnsureCanvas();
            Rebuild();
        }

        private void LateUpdate()
        {
            if (updateEveryFrame || lastWidth != Screen.width || lastHeight != Screen.height)
                Rebuild();
        }

        private void OnDisable()
        {
            for (var i = 0; i < playerCameras.Length; i++)
                if (playerCameras[i] != null && playerCameras[i].targetTexture != null && textures.Contains(playerCameras[i].targetTexture))
                    playerCameras[i].targetTexture = null;
            foreach (var texture in textures)
                if (texture != null) { texture.Release(); Destroy(texture); }
            textures.Clear();
            if (canvas != null) Destroy(canvas.gameObject);
        }

        public void Rebuild()
        {
            if (!isActiveAndEnabled)
                return;
            EnsureCanvas();
            lastWidth = Screen.width;
            lastHeight = Screen.height;

            var sites = new List<Vector2>(playerCount);
            for (var i = 0; i < playerCount; i++)
            {
                var target = i < playerTargets.Length ? playerTargets[i] : null;
                var viewportPoint = target != null && Camera.main != null
                    ? (Vector2)Camera.main.WorldToViewportPoint(target.position)
                    : new Vector2((i + 1f) / (playerCount + 1f), 0.5f);
                sites.Add(new Vector2(Mathf.Clamp01(viewportPoint.x), Mathf.Clamp01(viewportPoint.y)));
            }

            FairVoronoiSolver.Solve(sites, cells, solverSettings);
            EnsureResources();
            for (var i = 0; i < playerCount; i++)
            {
                var camera = i < playerCameras.Length ? playerCameras[i] : null;
                if (camera != null)
                {
                    camera.rect = new Rect(0f, 0f, 1f, 1f);
                    camera.targetTexture = textures[i];
                }
                graphics[i].SetCell(cells[i].polygon, textures[i]);
                graphics[i].gameObject.SetActive(true);
            }
            for (var i = playerCount; i < graphics.Count; i++)
                graphics[i].gameObject.SetActive(false);
        }

        private void EnsureCanvas()
        {
            if (canvas != null)
                return;
            var canvasObject = new GameObject("Fair Voronoi Split Screen Canvas", typeof(RectTransform), typeof(Canvas));
            canvasObject.transform.SetParent(transform, false);
            canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;
            canvasTransform = canvasObject.GetComponent<RectTransform>();
            canvasTransform.anchorMin = Vector2.zero;
            canvasTransform.anchorMax = Vector2.one;
            canvasTransform.offsetMin = Vector2.zero;
            canvasTransform.offsetMax = Vector2.zero;
        }

        private void EnsureResources()
        {
            var width = Mathf.Max(1, Screen.width);
            var height = Mathf.Max(1, Screen.height);
            if (textures.Count > 0 && (textures[0].width != width || textures[0].height != height))
            {
                for (var i = 0; i < playerCameras.Length; i++)
                    if (playerCameras[i] != null && textures.Contains(playerCameras[i].targetTexture))
                        playerCameras[i].targetTexture = null;
                foreach (var oldTexture in textures)
                    if (oldTexture != null) { oldTexture.Release(); Destroy(oldTexture); }
                textures.Clear();
            }
            while (textures.Count < playerCount)
            {
                var texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
                { name = "Fair Voronoi Player", filterMode = FilterMode.Bilinear, useMipMap = false };
                texture.Create();
                textures.Add(texture);
            }
            while (graphics.Count < playerCount)
            {
                var graphicObject = new GameObject("Fair Voronoi Player Cell", typeof(RectTransform), typeof(FairVoronoiCellGraphic));
                graphicObject.transform.SetParent(canvasTransform, false);
                var rect = graphicObject.GetComponent<RectTransform>();
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.pivot = Vector2.zero;
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;
                var graphic = graphicObject.GetComponent<FairVoronoiCellGraphic>();
                graphic.raycastTarget = false;
                graphics.Add(graphic);
            }
        }
    }
}
