# CPU Particle Simulation

This is a pooled, CPU-simulated 2D particle system. Particle movement, lifetime, size, rotation, and collision response run in a Burst `IJobParallelForTransform`. Rendering uses one instanced sprite submission per spawner and the `CPU Particle SRP Batcher` Shader Graph; it does not issue one `SpriteRenderer` draw per live particle.

The reference setup is in `Assets/Scenes/Devs/TestForParticles.unity` and uses:

- `Assets/Prefabs/ParticleSim/ParticleSpawner.prefab`
- `Assets/Prefabs/ParticleSim/SimulatedParticle.prefab`
- `Assets/Materials/ParticleSim/CPU Particle SRP.mat`
- `Assets/Shaders/ParticleSim/CPU Particle SRP Batcher.shadergraph`

## Pool setup

Both the spawner and its particles are pooled through the existing `PrefabPoolManager`.

1. Mark `ParticleSpawner.prefab` and `SimulatedParticle.prefab` Addressable.
2. Add both prefabs to the scene's `PrefabPoolManager` pool definitions.
3. Give the particle pool enough initial/max capacity for the expected concurrent particle count. The simulation's native arrays and managed lists start at **512** entries and grow when required; this is separate from the `PrefabPoolManager` pool sizes.
4. Assign the particle Addressable reference and particle material on the spawner prefab.
5. The particle prefab must contain `SimulatedParticle`, `SpriteRenderer`, and an assigned sprite. Its renderer supplies sprite/material authoring data; the component is disabled while active particles are submitted as an instanced sprite batch.

The pool manager must finish `LoadBeforePlayAsync()` before synchronous pool access. A pooled spawner automatically resolves its particle pool from its configured Addressable reference.

## Shared global emitters (gameplay effects)

Use `GlobalParticleEmitter` for gameplay effects that can occur frequently or concurrently, such as impact sparks, shield hits, engine trails, or destruction debris. It checks out and keeps **one `Spawner` per spawner prefab/type** for the lifetime of the scene. Every event of that type contributes particles to the same simulation and render batch; it does not create or move a spawner object per event.

`GlobalParticleEmitter` creates its small manager GameObject automatically on first use. Do not add it to a scene or manually return the spawners it owns.

### Adding a particle type

1. Create a dedicated `Spawner` prefab for the visual type and configure its particle prefab, material, movement, lifetime, curves, and collision settings.
2. Mark both the new spawner prefab and its particle prefab as Addressable.
3. Add both Addressable prefabs to `PrefabPoolManager` definitions. Size the particle pool for the **total simultaneous particles of that type**, not for a single event.
4. Store the spawner Addressable reference in the settings/data object for the game system that emits it. Reusing the same spawner prefab reference means reusing its one global emitter; a different reference creates a separate global emitter.
5. Submit point bursts from gameplay code:

```csharp
var bursts = new List<Spawner.PointBurst>
{
    new()
    {
        Count = 20,
        Position = hitPosition,
        StartColour = hitColour,
        WorldDirectionAngle = hitNormalAngle
    }
};

GlobalParticleEmitter.Instance.EmitPointBursts(
    impactSpawnerPrefab,
    bursts,
    useUnmodulatedStartColour: true);
```

`PointBurst.Position`, `StartColour`, and `WorldDirectionAngle` are per burst, so callers can batch unrelated hits in one call. Set `useUnmodulatedStartColour` to `true` when sampled/gameplay colour should replace the prefab's authored RGB gradient (destruction does this); otherwise the prefab's normal colour treatment is retained.

The global emitter releases its checked-out spawners when its scene unloads. It reports one warning per emitter prefab if its pool is missing, not loaded, or contains no `Spawner` component.

## Whole-system internal diagrams

### Whole-system architecture

```mermaid
flowchart TB
    subgraph Control[Authoring and public control]
        Inspector[Spawner custom editor]
        ScriptAPI[Public Spawner API]
        Launcher[PooledSpawnerLauncher example]
        Params[Serialized settings or SpawnParams]
        Inspector --> Params
        ScriptAPI --> Params
        Launcher --> ScriptAPI
    end

    subgraph Pooling[Existing prefab pooling architecture]
        PoolManager[PrefabPoolManager]
        SpawnerPool[Addressable spawner GameObjectPool]
        ParticlePool[Addressable particle GameObjectPool]
        PoolManager --> SpawnerPool
        PoolManager --> ParticlePool
    end

    subgraph MainThread[Spawner main-thread orchestration]
        Spawner[Spawner instance]
        Emit[Update: burst and rate emission]
        PhysicsTick[FixedUpdate: collider discovery and snapshot refresh]
        Complete[LateUpdate: complete previous job and remove dead particles]
        Submit[Submit instanced sprite batch]
        Schedule[Schedule next transform job]
        Spawner --> Emit
        Spawner --> PhysicsTick
        Spawner --> Complete
        Complete --> Submit
        Submit --> Schedule
    end

    subgraph Data[Persistent reusable native data]
        States[Particle state array]
        Transforms[TransformAccessArray]
        Curves[64-sample speed and size LUTs]
        CollisionData[Collision shapes, vertices, and AABBs]
        RenderData[Object matrices and per-instance start colours]
    end

    subgraph CollisionWorld[Unity 2D collision world]
        Colliders[All enabled non-trigger Collider2D types]
        ShapeGroup[PhysicsShapeGroup2D extraction]
        Colliders --> ShapeGroup
        ShapeGroup --> CollisionData
    end

    subgraph WorkerThreads[Burst worker-thread simulation]
        Job[IJobParallelForTransform]
        Motion[Lifetime, speed, position, rotation, and size]
        Broadphase[Swept AABB broadphase]
        Narrowphase[Circle, capsule, edge, and polygon sweeps]
        Response[Earliest hit, reflection, bounciness, and skin]
        Job --> Motion
        Motion --> Broadphase
        Broadphase --> Narrowphase
        Narrowphase --> Response
    end

    subgraph Rendering[URP 2D rendering]
        SpriteSource[Particle prefab SpriteRenderer supplies sprite and material]
        ShaderGraph[CPU Particle SRP Batcher Shader Graph]
        ColourLUT[Colour and alpha over-life texture LUT]
        Instanced[Graphics.RenderSpriteInstanced]
        URP[URP 2D renderer]
        SpriteSource --> Instanced
        RenderData --> Instanced
        ColourLUT --> ShaderGraph
        ShaderGraph --> Instanced
        Instanced --> URP
    end

    Params --> Spawner
    SpawnerPool -- Get --> Spawner
    Emit -- Get --> ParticlePool
    ParticlePool --> SpriteSource
    Emit --> States
    Emit --> Transforms
    Emit --> RenderData
    PhysicsTick --> ShapeGroup
    Schedule --> Job
    States --> Job
    Transforms --> Job
    Curves --> Job
    CollisionData --> Job
    Job --> States
    Job --> Transforms
    Job --> RenderData
    States -- expired --> Complete
    Complete -- Release particles --> ParticlePool
    Complete -- emission stopped and no particles --> SpawnerPool
```

This is the full ownership/data flow: the existing Addressable pools own GameObjects, the spawner owns reusable simulation data while checked out, Burst jobs update particle state and transforms, the main thread snapshots Unity physics geometry, and the Shader Graph consumes one instanced sprite submission per active spawner.

### Spawner and particle pool lifecycle

```mermaid
flowchart TD
    A[Get spawner from PrefabPoolManager] --> B[Position and configure spawner]
    B --> C[Call Spawn or Play]
    C --> D{Emission still active?}
    D -- Yes --> E[Get SimulatedParticle from particle pool]
    E --> F[Append transform, state, and render data]
    F --> D
    D -- No --> G{Any live particles?}
    F --> H[Particle simulation cycle]
    H --> I{Lifetime expired?}
    I -- No --> H
    I -- Yes --> J[Swap-back remove particle]
    J --> K[Release particle to particle pool]
    K --> G
    G -- Yes --> H
    G -- No --> L[Release spawner to spawner pool]
```

The two pools are independent. A particle returns as soon as its own lifetime expires; the spawner remains checked out until emission has stopped **and** every particle it owns has returned.

### Per-frame simulation, collision, and render cycle

```mermaid
flowchart TD
    U[Update] --> U1[Advance configured burst and rate emission]
    U1 --> U2[Acquire and initialize newly emitted particles]

    F[First collision-enabled Spawner.FixedUpdate] --> F1[Complete active particle jobs]
    F1 --> F2[Shared world checks collider transform and shape hashes]
    F2 --> F3{Geometry changed?}
    F3 -- Yes --> F4[Extract PhysicsShapeGroup2D geometry once]
    F4 --> F5[Rebuild shared native shapes, vertices, and AABBs]
    F3 -- No --> S[Reuse shared collision snapshot]
    F5 --> S

    L[LateUpdate] --> L1[Complete outstanding transform job]
    L1 --> L2[Release expired particles and compact arrays]
    L2 --> L3[Submit one instanced sprite batch]
    L3 --> L4[Schedule IJobParallelForTransform]
    S -. read-only snapshot .-> L4
    L4 --> J[Parallel lifetime, motion, size, rotation, and swept collision]
    J --> R[Write transforms and per-instance render matrices]
    R -. completed by next FixedUpdate or LateUpdate .-> F1
    R -. completed by next LateUpdate .-> L1
```

Rendering intentionally precedes scheduling the next simulation step: `LateUpdate` first consumes the completed job's transforms, submits that stable data, then schedules the following step without blocking the remainder of the main thread.

## Spawning from code

After the game's startup flow has already loaded `PrefabPoolManager`, acquire, place, and start a configured pooled spawner synchronously:

```csharp
var spawnerObject = PrefabPoolManager.Instance
    .GetPool(destructionSpawnerPrefab)
    .Pool.Get();

spawnerObject.transform.SetPositionAndRotation(hitPosition, hitRotation);
var spawner = spawnerObject.GetComponent<Spawner>();
spawner.StartColour = hullColour;
spawner.Spawn();
```

`StartColour` is stored per particle in the instanced render data, so it is safe to change for every spawn without cloning a material or adding draw calls. `Spawn()` uses the spawner prefab's configured burst/rate emission. After it has stopped emitting and every emitted particle has died, it returns itself to the pool automatically.

For a fully scripted burst, use `SpawnParams`. The overload taking a `Color` stores that start colour per particle in the instanced render data, so changing colour per destruction event does not clone a material or split the particle batch:

```csharp
var settings = new Spawner.SpawnParams
{
    Count = 64,
    CenterPos = hitPosition,
    Shape = Spawner.SpawnShape.Circle,
    Radius = 0.35f,
    FromEdge = false,
    Direction = Spawner.DirectionShape.Cone,
    DirectionAngle = hitAngleDegrees,
    ConeAngle = 50f,
    MinMaxSpeed = new Vector2(2f, 8f),
    MinMaxLifetime = new Vector2(0.25f, 0.8f),
    MinMaxSize = new Vector2(0.05f, 0.2f),
    MinMaxRotation = new Vector2(0f, 360f),
    MinMaxAngularVelocity = new Vector2(-180f, 180f)
};

spawner.Spawn(settings, hullColour);
```

The inspector is optional. Emission, shape, direction, ranges, visual curves, colour, collision settings, pool references, and playback are exposed through public properties/methods. Important entry points are `Spawn()`, `Spawn(SpawnParams)`, `Spawn(SpawnParams, Color)`, `Emit(int, Color)`, `ConfigureVisuals`, `ConfigureCollisions`, `RefreshCollisionWorld`, `Stop`, and `Return`.

### Intended one-line game API (documentation only)

For gameplay code, place the acquisition snippet in the game's own cached effects facade so call sites can eventually read:

```csharp
await DestructionParticles.SpawnAsync(hitPosition, hitRotation, hullColour);
```

That facade should cache the spawner `AssetReferenceGameObject`, await pool readiness, acquire the spawner, set its transform/start colour, and call `Spawn()`. It is intentionally **not implemented by this particle package**; naming, effect selection, cancellation, and error policy belong to the game-facing effects layer.

## Emission and lifetime

- Spawn areas are point, filled/edge circle, and filled/edge box.
- Direction modes are full/partial circle, cone, and line.
- Speed, lifetime, size, starting rotation, and angular velocity are randomized from min/max ranges.
- `Play()`/parameterless `Spawn()` uses the prefab's burst and rate settings. `Spawn(SpawnParams, ...)` emits an immediate scripted burst.
- Expired particles are removed with swap-back compaction and released to their particle pool.
- Once emission has stopped and the final particle is dead, a pooled spawner releases itself automatically. Do not manually release it while particles remain unless intentionally calling `Return()`/`Stop(true)` to clear the effect.

## Over-lifetime rendering

Speed and size curves are sampled into 64-entry native lookup tables and read by the simulation job. Colour and alpha are baked into a 64-pixel LUT sampled by the Shader Graph. Normalized lifetime is supplied as instanced `_ParticleAge` data, so 2D particles remain on their emitter's depth plane rather than moving along world Z. A fresh burst applies its runtime start colour to the pooled spawner's existing runtime material, keeping the draw batched without a `MaterialPropertyBlock` or per-particle material clone.

All active particles owned by one spawner are submitted with `Graphics.RenderSpriteInstanced`. The individual pooled `SpriteRenderer` components remain available for prefab authoring and compatibility, but are disabled during simulation. Consequently, draw count scales primarily with active spawners/material variants, not active particles.

Use sorting layers/orders for 2D ordering. World Z is reserved for normalized particle lifetime by this implementation.

## Collision system

Enable **2D Collisions** (or set `EnableCollisions`) and choose a collision layer mask. Trigger colliders and colliders outside the mask are ignored. Gravity is not applied.

### Snapshot on the main thread

Unity physics objects cannot be safely queried from Burst jobs. `ParticleCollisionWorld2D` therefore creates one immutable collision snapshot on the main thread and every collision-enabled spawner reads it from its own Burst job. Collision-enabled spawners share the same collision mask; the central snapshot is pre-filtered by that mask, so the hot particle loop has no per-shape layer-mask branch.

1. Collider discovery is amortized by `CollisionWorldRefreshInterval` (default 0.5 seconds). It finds enabled, non-trigger `Collider2D` components without sorting the result.
2. Every `FixedUpdate`, any outstanding simulation job is completed and each tracked collider's transform matrix and `GetShapeHash()` are checked. Position, rotation, scale, offset, size, path, tile, composite, and custom-shape changes therefore rebuild the snapshot on the physics tick where Unity exposes them.
3. Adding/removing/enabling colliders is picked up on the next discovery interval. Call `RefreshCollisionWorld()` after such a change when it must affect particles immediately.
4. Each collider is extracted through `Collider2D.GetShapes(PhysicsShapeGroup2D)`. Composite source colliders are skipped and only the resulting `CompositeCollider2D` geometry is recorded, avoiding duplicate collision surfaces.
5. Unity-owned shape metadata and local vertices are copied into persistent native arrays on the main thread. A shared Burst `IJobParallelFor` then transforms vertices into world space and builds each shape's AABB; particle transform jobs depend on this build. Arrays grow geometrically and are reused; there is no per-particle allocation.

`Collider2D` discovery, `GetShapes`, `GetShapeVertex`, and `GetShapeHash` remain on the main thread because Unity does not expose those physics APIs to jobs. The pure vertex transform and bounds work is parallelized.

`PhysicsShapeGroup2D` is the common geometry contract for all Unity 2D colliders. The implementation handles its four shape families:

- Circle: continuous swept circle against circle.
- Capsule: continuous swept point/circle against the capsule spine and radius.
- Edges: continuous tests against every edge-chain segment.
- Polygon: continuous tests against every closed edge plus inside-polygon recovery.

This covers `BoxCollider2D`, `CircleCollider2D`, `CapsuleCollider2D`, `EdgeCollider2D`, simple and concave `PolygonCollider2D`, `CompositeCollider2D`, `TilemapCollider2D`, and `CustomCollider2D`. Concave, composite, and tilemap geometry may be decomposed by Unity into multiple physics shapes; each piece is preserved in the snapshot. `CustomCollider2D` supplies world-space `PhysicsShape2D` vertices, matching Unity's API.

### Collision in the job

For each moving particle, the Burst job:

1. Builds a swept particle AABB from the previous and next position.
2. Rejects collision shapes whose cached AABB cannot intersect it.
3. Runs continuous swept narrow-phase tests only on remaining shapes, preventing fast particles from tunnelling through thin walls.
4. Chooses the earliest hit, reflects velocity around the hit normal, applies `Bounciness`, and offsets by `CollisionSkin` to avoid immediate re-contact.

`ParticleRadius` is multiplied by the particle's current over-lifetime size. With non-uniform collider scale, collider radii use the largest world axis so the approximation remains conservative. The system is intentionally 2D and does not use Rigidbody gravity or `Physics2D.CircleCast`; collision cost is proportional to active particles times broadphase candidates and remains jobified.

## Tests

PlayMode coverage lives in `Assets/Tests/PlayMode/ParticleSim/ParticleSimulationPlayModeTests.cs`. It verifies pool return, lifetime/visual behavior, point/circle/box emission, box collision, circle/capsule/edge physics shapes, concave polygons, custom shapes, composites, tilemaps, fixed-tick transform/geometry refresh, and spawner auto-return after the final particle dies.
