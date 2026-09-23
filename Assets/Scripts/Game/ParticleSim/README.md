# CPU Particle Simulation

This is a CPU-simulated 2D particle system with pooled spawners. Particle movement, lifetime, size, rotation, and collision response run in a Burst `IJobParallelFor` over native particle data. Particles are not GameObjects. Rendering uses one instanced sprite submission per spawner and the `CPU Particle SRP Batcher` Shader Graph; it does not issue one `SpriteRenderer` draw per live particle.

The reference setup is in `Assets/Scenes/Devs/TestForParticles.unity` and uses:

- `Assets/Prefabs/ParticleSim/ParticleSpawner.prefab`
- `Assets/Prefabs/ParticleSim/SimulatedParticle.prefab`
- `Assets/Materials/ParticleSim/CPU Particle SRP.mat`
- `Assets/Shaders/ParticleSim/CPU Particle SRP Batcher.shadergraph`

## Setup

Only the spawner is pooled through the existing `PrefabPoolManager`. Particles are data in native arrays, so they have no pool.

1. Mark `ParticleSpawner.prefab` Addressable, and add it to the scene's `PrefabPoolManager` pool definitions.
2. On the spawner prefab, set **Particle Prefab** to the particle prefab (a direct reference, not Addressable), and assign the particle material.
3. The particle prefab must contain a `SpriteRenderer` with an assigned sprite. The spawner reads only that sprite. It never instantiates the particle prefab.
4. The simulation's native arrays start at **512** entries and grow when required.

The pool manager must finish `LoadBeforePlayAsync()` before synchronous access to the spawner pool.

## Shared global emitters (gameplay effects)

Use `GlobalParticleEmitter` for gameplay effects that can occur frequently or concurrently, such as impact sparks, shield hits, engine trails, or destruction debris. It checks out and keeps **one `Spawner` per spawner prefab/type** for the lifetime of the scene. Every event of that type contributes particles to the same simulation and render batch; it does not create or move a spawner object per event.

`GlobalParticleEmitter` creates its small manager GameObject automatically on first use. Do not add it to a scene or manually return the spawners it owns.

### Adding a particle type

1. Create a dedicated `Spawner` prefab for the visual type and configure its particle prefab, material, movement, lifetime, curves, and collision settings.
2. Mark the new spawner prefab as Addressable.
3. Add the spawner prefab to the `PrefabPoolManager` definitions. The particle prefab needs no pool.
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
        ParticlePrefab[Particle prefab SpriteRenderer, direct reference]
        PoolManager --> SpawnerPool
    end

    subgraph MainThread[Spawner main-thread orchestration]
        Spawner[Spawner instance]
        Emit[Update: burst and rate emission]
        Complete[LateUpdate: complete previous job and remove dead particles]
        Submit[Submit instanced sprite batch]
        Schedule[Schedule next simulation job]
        Spawner --> Emit
        Spawner --> Complete
        Complete --> Submit
        Submit --> Schedule
    end

    subgraph Data[Persistent reusable native data]
        States[Particle state array: position, size, motion]
        Curves[64-sample speed and size LUTs]
        RenderData[Object matrices and per-instance start colours]
    end

    subgraph Physics[Physics Core 2D world]
        World[PhysicsStepper2D.World]
        Readers[ParticleWorldReaders: complete jobs before the world is written]
    end

    subgraph WorkerThreads[Burst worker-thread simulation]
        Job[IJobParallelFor]
        Motion[Lifetime, speed, position, rotation, and size]
        Cast[World.CastGeometry circle cast]
        Response[Reflection, bounciness, and skin]
        Job --> Motion
        Motion --> Cast
        Cast --> Response
    end

    subgraph Rendering[URP 2D rendering]
        SpriteSource[Particle prefab SpriteRenderer supplies the sprite]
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
    ParticlePrefab --> SpriteSource
    Emit --> States
    Emit --> RenderData
    Schedule --> Job
    States --> Job
    Curves --> Job
    World -. read-only queries .-> Cast
    Readers -- complete --> Job
    Job --> States
    Job --> RenderData
    States -- expired --> Complete
    Complete -- emission stopped and no particles --> SpawnerPool
```

This is the full ownership/data flow: the Addressable spawner pool owns the spawner GameObjects, the particle prefab only supplies the sprite, the spawner owns its native particle data while checked out, Burst jobs update particle state and render matrices and query the Physics Core 2D world directly, and the Shader Graph consumes one instanced sprite submission per active spawner.

### Spawner lifecycle

```mermaid
flowchart TD
    A[Get spawner from PrefabPoolManager] --> B[Position and configure spawner]
    B --> C[Call Spawn or Play]
    C --> S{Render sprite resolved?}
    S -- No --> S1[Read the sprite from the particle prefab]
    S1 --> D
    S -- Yes --> D{Emission still active?}
    D -- Yes --> F[Append state and render data]
    F --> D
    D -- No --> G{Any live particles?}
    F --> H[Particle simulation cycle]
    H --> I{Lifetime expired?}
    I -- No --> H
    I -- Yes --> J[Swap-back remove particle data]
    J --> G
    G -- Yes --> H
    G -- No --> L[Release spawner to spawner pool]
```

A particle is only an entry in the native arrays. The spawner remains checked out until emission has stopped **and** every particle it owns has expired.

### Per-frame simulation, collision, and render cycle

```mermaid
flowchart TD
    U[Update] --> U1[Advance configured burst and rate emission]
    U1 --> U2[Append newly emitted particle data]

    P[Start of each fixed update: PhysicsStepper2D.ScheduleReads] --> P1[ParticleWorldReaders completes collision-enabled jobs]
    P1 --> P2[Scripts and the physics step write the world]

    L[LateUpdate] --> L1[Complete outstanding simulation job]
    L1 --> L2[Remove expired particles and compact arrays]
    L2 --> L3[Submit one instanced sprite batch]
    L3 --> L4[Schedule IJobParallelFor]
    L4 --> J[Parallel lifetime, motion, size, rotation, and world circle cast]
    J --> R[Write particle state and per-instance render matrices]
    R -. completed by next fixed update or LateUpdate .-> P1
    R -. completed by next LateUpdate .-> L1
```

Rendering intentionally precedes scheduling the next simulation step: `LateUpdate` first consumes the completed job's render data, submits that stable data, then schedules the following step without blocking the remainder of the main thread. The job only reads the physics world, so the world must not change while it runs; `ParticleWorldReaders` completes it before each physics step.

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

The inspector is optional. Emission, shape, direction, ranges, visual curves, colour, collision settings, pool references, and playback are exposed through public properties/methods. Important entry points are `Spawn()`, `Spawn(SpawnParams)`, `Spawn(SpawnParams, Color)`, `Emit(int, Color)`, `ConfigureVisuals`, `ConfigureCollisions`, `GetActiveParticles`, `Stop`, and `Return`.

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
- Expired particles are removed from the native arrays with swap-back compaction.
- Once emission has stopped and the final particle is dead, a pooled spawner releases itself automatically. Do not manually release it while particles remain unless intentionally calling `Return()`/`Stop(true)` to clear the effect.

## Over-lifetime rendering

Speed and size curves are sampled into 64-entry native lookup tables and read by the simulation job. Colour and alpha are baked into a 64-pixel LUT sampled by the Shader Graph. Normalized lifetime is supplied as instanced `_ParticleAge` data, so 2D particles remain on their emitter's depth plane rather than moving along world Z. A fresh burst applies its runtime start colour to the pooled spawner's existing runtime material, keeping the draw batched without a `MaterialPropertyBlock` or per-particle material clone.

All active particles owned by one spawner are submitted with `Graphics.RenderSpriteInstanced`. The individual pooled `SpriteRenderer` components remain available for prefab authoring and compatibility, but are disabled during simulation. Consequently, draw count scales primarily with active spawners/material variants, not active particles.

Use sorting layers/orders for 2D ordering. World Z is reserved for normalized particle lifetime by this implementation.

## Collision system

Enable **2D Collisions** (or set `EnableCollisions`) and choose a collision layer mask. Trigger shapes are ignored. Gravity is not applied.

### Queries in the job

Physics Core 2D lets jobs read the physics world, so there is no collision snapshot. Each collision-enabled spawner gives its Burst job the `PhysicsStepper2D.World` handle and a query filter.

For each moving particle, the job:

1. Casts a circle with radius `ParticleRadius` x current size from the previous position along this step's movement (`PhysicsWorld.CastGeometry`, closest hit).
2. On a hit, reflects the direction around the hit normal, applies `Bounciness`, and offsets the particle by `CollisionSkin` to avoid immediate re-contact.

The cast is continuous, so fast particles do not tunnel through thin walls. All Physics Core shapes are included: polygons, circles, capsules, segments, chains, and the areas that `DestructionObject` and `BreakableObject` rebuild.

### Rules

- The job only reads the world. `ParticleWorldReaders` completes every collision-enabled job at the start of each fixed update, before scripts and the physics step write the world.
- A changed shape (for example a new hole in a destructible object) affects the particles in the next job, with no refresh call.
- The collision mask is compared with the shape **categories**, not the GameObject layer. All shapes are in category 0 (the Default layer bit) unless their contact filter is changed. See `Assets/Scripts/Game/Physics/README.md`, section 8.
- `CollisionWorldRefreshInterval` is kept for serialized data but has no effect.

## Tests

PlayMode coverage lives in `Assets/Tests/PlayMode/ParticleSim/ParticleSimulationPlayModeTests.cs`. It verifies that particles keep no pooled GameObjects, lifetime/visual behavior, point/circle/box emission, collision with Physics Core polygon, circle, capsule, segment, concave contour, and script-created shapes, that queries see changed geometry with no refresh, and spawner auto-return after the final particle dies.
