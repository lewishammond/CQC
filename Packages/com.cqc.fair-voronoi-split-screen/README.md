# Fair Voronoi Split-Screen

This embedded package provides an equal-area weighted Voronoi split-screen for 1–4 local players.

## Quick start

1. Add `FairVoronoiSplitScreen` to a persistent GameObject.
2. Set `Player Count` to 1–4.
3. Assign one target `Transform` and one `Camera` for each player, in matching order.
4. Let the component update every frame, or call `Rebuild()` when player positions change.

Each camera renders to a private `RenderTexture`; an overlay mesh clips that texture to the player's convex cell. The cells are normalized screen-space polygons, so they can also be consumed directly through `FairVoronoiSolver` for a custom renderer.

The solver follows the fair split-screen formulation from Tobias Lenz, *Fair Voronoi Split-Screen for N-Player Games* (EuroCG 2018): it computes a power diagram inside the unit rectangle and iteratively adjusts power weights so every active cell has area `1 / playerCount`. Equal area is guaranteed up to the configured convergence tolerance; arbitrary player positions can still force a cell to be less square or elongated.

```csharp
var sites = new[] { new Vector2(.25f, .5f), new Vector2(.75f, .5f) };
var cells = new List<FairVoronoiCell>();
FairVoronoiSolver.Solve(sites, cells);
```
