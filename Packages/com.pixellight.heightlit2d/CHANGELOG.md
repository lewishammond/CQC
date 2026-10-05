# Changelog

## [Unreleased]
- `HeightShadowLights2D` now picks up Point/Global lights spawned at runtime on its own, so pooled lights need no component or `RefreshLights()` call.

## [1.0.0] - 2026-10-05
- First release: height-lit sprite shader graph, self-shadowing and cavity darkening for Point/Spot lights (16 per camera, split screen), Burst light gathering, and the Height Map Generator window with painter.
