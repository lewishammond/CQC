# How to use 2D physics in CQC (Physics Core 2D)

CQC uses **2D Physics Core** (`Unity.U2D.Physics`, Box2D v3) for all game physics. The built-in 2D physics (`Rigidbody2D`, `Collider2D`, `Physics2D`) stays installed only for the third-party demos in `Assets/3rdParty` and `Assets/Samples`. Do not use the built-in 2D physics in game code, prefabs, or scenes.

For a step-by-step example, read `HowTo-PushableObjects.md`: objects that ships push, with collision and trigger events.

This guide starts from the built-in 2D physics that you know. Each section shows the built-in method first, then the Physics Core method that replaces it.

- Engine module: `com.unity.modules.physicscore2d`
- Components package: `com.unity.2d.physics` 1.0.0 (bundled with the 6000.7 editor)
- Project code: `Assets/Scripts/Game/Physics` (assembly `CQC.Game.Physics`)
- Settings asset: `Assets/Settings/PhysicsCoreSettings2D.asset` (**Edit > Project Settings > Physics Core 2D**)

## 1. What replaces what

| Built-in 2D physics | Physics Core 2D | Notes |
|---|---|---|
| `Rigidbody2D` | `PhysicsPose` component | The Pose owns one `PhysicsBody`. Get it with `pose.body`. |
| A collider without a `Rigidbody2D` | `PhysicsPose` with **Body Type** Static, plus an Area | Physics Core has no "static collider without a body". Every shape needs a Pose. |
| `BoxCollider2D` | `PhysicsAreaPolygon` (box geometry) | |
| `CircleCollider2D` | `PhysicsAreaCircle` | |
| `CapsuleCollider2D` | `PhysicsAreaCapsule` | |
| `PolygonCollider2D` (concave or many points) | `OutlineArea` (CQC) or `PhysicsAreaContour` | A Box2D polygon is convex and has 8 vertices maximum. These areas split the outline into convex parts. |
| `EdgeCollider2D` (2 points) | `PhysicsAreaSegment` | Use `PhysicsAreaPath` for more points. |
| `CompositeCollider2D` | `PhysicsAreaComposite` | Not used in CQC now. |
| `PhysicsMaterial2D` | **Surface Material** in the Area **Definition** | Friction and bounciness are per shape. |
| `OnCollisionEnter2D` / `Stay2D` / `Exit2D` | Area callbacks, world event lists, hit events, `GetContacts` | See section 5. |
| `OnTriggerEnter2D` / `Exit2D` | `PhysicsAreaCallbacks.ITriggerCallback` | See section 6. |
| `Physics2D.IgnoreCollision` | Contact groups (`PhysicsContactGroups`) | See section 7. |
| Layer Collision Matrix | Contact filter masks | **The GameObject layer has no effect.** See section 8. |
| `Physics2D.Raycast`, `OverlapCircle`, ... | `PhysicsWorld.CastRay`, `OverlapGeometry`, ... | See section 9. |
| `Physics2D.Simulate` | `PhysicsStepper2D.Step` | See section 2. |
| `Physics2D.gravity` | **Gravity** in the settings asset | CQC uses (0, 0). |

## 2. How one physics step runs

In built-in 2D physics, Unity steps the world after all `FixedUpdate` calls. In CQC, the world has **Simulation Type = Script**. `PhysicsStepper2D` steps it one time for each fixed update, in this order:

1. `PhysicsStepper2D.ScheduleReads` event. This is the first code in the fixed update. Complete the jobs that read the world here, before scripts write to it.
2. All game `FixedUpdate` methods. For example, `ShipController` queues ship input here.
3. `PhysicsStepper2D.BeforeSimulate` event. This is the last code in the fixed update. Apply the forces and velocities that you calculated here.
4. `PhysicsWorld.Simulate(Time.fixedDeltaTime)`. The world writes the body poses to the Transforms, and then it sends the contact and trigger callbacks.
5. `PhysicsStepper2D.AfterSimulate` event. Schedule new read jobs here. They run on worker threads until the next fixed update.

The stepper creates itself at play start. Do not add it to a scene.

In an EditMode test, there is no fixed update. Step the world yourself:

```csharp
PhysicsStepper2D.Step(Time.fixedDeltaTime);
```

This call is the equivalent of `Physics2D.Simulate(Time.fixedDeltaTime)` with `SimulationMode2D.Script`.

## 3. Add physics to a GameObject

### In the Editor

1. Select the GameObject.
2. Select **Add Component > Physics 2D (Core) > Physics Pose**.
3. Set **Body Type**: Dynamic, Kinematic, or Static. The default is **Static**, which is different from `Rigidbody2D`.
4. Select **Add Component > Physics 2D (Core)** and add one or more Area components.
5. Edit the shape in the Scene view, or type the geometry in the Inspector.

An Area can be on the same GameObject as the Pose or on a child GameObject. The Area uses the nearest Pose in its parents.

### Pose settings that match Rigidbody2D settings

| Rigidbody2D | Physics Pose | Default of the new Pose |
|---|---|---|
| Body Type | Body Type | **Static** (Rigidbody2D: Dynamic) |
| Simulated | Enabled | On |
| Mass (Use Auto Mass off) | Mass Override: Mass, and Mass Configuration > Mass | Mass from the shapes |
| Linear Damping | Linear Damping | 0 |
| Angular Damping | Angular Damping | **0** (Rigidbody2D: 0.05) |
| Gravity Scale | Gravity Scale | 1 |
| Collision Detection: Continuous | Fast Collisions Allowed | Off |
| Sleeping Mode | Sleeping Allowed and Awake | On |
| Interpolate: None / Interpolate / Extrapolate | Transform Write Mode: Current / Interpolate / Extrapolate | **Interpolate** (Rigidbody2D: None) |
| Constraints | Body Constraints | None |

Physics Core always does continuous collision against static bodies. **Fast Collisions Allowed** adds continuous collision against moving bodies, the same as Continuous mode on a bullet.

### From a script

Add the Pose before the Area. The Pose creates its body in `OnEnable`, so `pose.body` is valid immediately after `AddComponent`.

```csharp
PhysicsPose pose = gameObject.AddComponent<PhysicsPose>();
pose.definition = PhysicsDefaults2D.DynamicBodyDefinition;
pose.ApplyDefinition();

var area = gameObject.AddComponent<PhysicsAreaCircle>();
area.definition = PhysicsDefaults2D.ShapeDefinition;
area.ApplyDefinition();
area.geometry = CircleGeometry.Create(0.5f);
area.ApplyGeometry();
```

`PhysicsDefaults2D` gives a body and a shape definition with the defaults of `Rigidbody2D` and `Collider2D` (friction 0.4, angular damping 0.05, no interpolation, contact events on). Use it when a new object must behave like the built-in 2D physics.

The built-in components apply changes immediately, but Physics Core does not:

- After you change `pose.definition`, call `pose.ApplyDefinition()`.
- After you change `area.definition`, call `area.ApplyDefinition()`.
- After you change the geometry of an Area, call `area.ApplyGeometry()`.

**`ApplyGeometry()` does not apply the definition** on Polygon, Circle, Capsule, and Segment areas. It only changes the geometry of the existing shapes. If you change both, call both methods.

## 4. Move a body from a script

Get the body from the Pose. `PhysicsBody` is a small handle (a struct), so you can keep a copy in a local variable and set its properties.

```csharp
PhysicsBody body = pose.body;
if (!body.isValid)
    return;

body.linearVelocity = Vector2.right * 5f;
```

| Rigidbody2D | PhysicsBody | Notes |
|---|---|---|
| `rb.linearVelocity` | `body.linearVelocity` | Same units (m/s). |
| `rb.angularVelocity` | `body.angularVelocity` | Same units (degrees/s). |
| `rb.position` | `body.position` | |
| `rb.rotation` (degrees) | `body.rotation.degrees` | `rotation` is a `PhysicsRotate`. Set it with `PhysicsRotate.FromDegrees(angle)`. |
| `rb.MovePosition` / `MoveRotation` | `body.transform = new PhysicsTransform(position, rotation)` | Or `body.SetTransformTarget(transform, deltaTime)` to move a kinematic body with velocity. |
| `rb.AddForce(f)` | `body.ApplyForceToCenter(f)` | |
| `rb.AddForce(f, ForceMode2D.Impulse)` | `body.ApplyLinearImpulseToCenter(f)` | |
| `rb.AddForceAtPosition(f, p)` | `body.ApplyForce(f, p)` | |
| `rb.AddTorque(t)` | `body.ApplyTorque(t)` | |
| `rb.AddTorque(t, ForceMode2D.Impulse)` | `body.ApplyAngularImpulse(t)` | |
| `rb.mass` | `body.mass` | |
| `rb.inertia` | `body.rotationalInertia` | |
| `rb.centerOfMass` | `body.localCenterOfMass` | |
| `rb.simulated = false` | `definition.enabled = false`, then `ApplyDefinition()` | See the warning below. |
| `rb.bodyType` | `body.type` | |

**Warning: do not disable a Physics Core component to stop its physics.** When you disable a `PhysicsPose`, it **destroys** its body. When you disable an Area, it destroys its shapes. After that, `pose.body.isValid` is false, and all reads log an error. This is different from `Rigidbody2D.simulated = false`, which keeps the body. To stop a body and keep it, do this:

```csharp
PhysicsBodyDefinition definition = pose.definition;
definition.enabled = false;
pose.definition = definition;
pose.ApplyDefinition();
```

`ShipActivation` and `BreakableObject.ReplaceOriginal` use this method.

### Apply forces to many bodies

If many objects apply forces in each step, use one batch call, not one call per body. `ShipPhysicsSystem` shows the method:

1. Each ship queues its input in `FixedUpdate`.
2. In `BeforeSimulate`, a Burst job reads all ship bodies in parallel and calculates the forces.
3. The main thread writes the results with `PhysicsBody.SetBatchVelocity` and `PhysicsBody.SetBatchForce`.

`BreakableObject` uses `PhysicsBody.SetBatchImpulse` in the same way for the fragment impulses.

## 5. Collision events (replaces OnCollisionEnter2D, Stay2D, and Exit2D)

In built-in 2D physics, Unity calls `OnCollisionEnter2D` on every script on the GameObject. Physics Core gives you four methods to get collision data. Select one method for each object.

| You want | Built-in 2D physics | Use in Physics Core | Section |
|---|---|---|---|
| A call on your script when a collision starts or ends | `OnCollisionEnter2D` / `OnCollisionExit2D` | Area callback (`IContactCallback`) | 5.2 |
| A call that you connect in the Inspector, with no code interface | (no equivalent) | Area **Events** mode (UnityEvent) | 5.3 |
| All collisions of the step in one list, for example for a manager or a job | (no equivalent) | `world.contactBeginEvents` / `contactEndEvents` | 5.4 |
| The impact speed of a collision | `collision.relativeVelocity` | Hit events (`world.contactHitEvents`) | 5.5 |
| All objects that touch now | `OnCollisionStay2D`, `GetContacts` | `area.shape.GetContacts` / `body.GetContacts` | 5.6 |

### 5.1 Turn on the events

Physics Core makes no collision events unless you ask for them. This saves time in the simulation.

| Setting | Where | Effect |
|---|---|---|
| **Contact Events** | Area > **Definition** | Begin and end events. At least one of the two shapes must have this setting on. |
| **Hit Events** | Area > **Definition** | Hit events with the impact speed (section 5.5). |
| `body.SetContactEvents(true)` | Script | Turns on Contact Events for all shapes of a body. |
| `body.SetHitEvents(true)` | Script | Turns on Hit Events for all shapes of a body. |

`PhysicsDefaults2D.ShapeDefinition` and the conversion tool turn on **Contact Events**. From a script, apply the change on the Area:

```csharp
PhysicsShapeDefinition definition = area.definition;
definition.contactEvents = true;
definition.hitEvents = true;
area.definition = definition;
area.ApplyDefinition();
```

### 5.2 Area callbacks

The Area sends the events to **one target** that you select.

1. On the Area, turn on **Contact Events** (section 5.1).
2. Set **Callback Source** to **Area**.
3. Set **Callback Target** to your script. The script must implement `PhysicsAreaCallbacks.IContactCallback`.

From a script:

```csharp
area.callbackSource = PhysicsArea.CallbackSourceType.Area;
area.callbackTarget = this;
area.ApplyDefinition();
```

The callback:

```csharp
public class Crate : MonoBehaviour, PhysicsAreaCallbacks.IContactCallback
{
    [SerializeField] private PhysicsArea area;

    public void OnContactBegin2D(PhysicsAreaCallbacks.ContactBeginEvent beginEvent)
    {
        PhysicsArea other = beginEvent.areaA == area ? beginEvent.areaB : beginEvent.areaA;

        if (PhysicsContacts2D.TryGetFirstPoint(beginEvent.beginEvent, out Vector2 point, out Vector2 normalAToB))
        {
            // The same direction as Collision2D.GetContact(0).normal on this object.
            Vector2 normal = beginEvent.areaA == area ? -normalAToB : normalAToB;
        }
    }

    public void OnContactEnd2D(PhysicsAreaCallbacks.ContactEndEvent endEvent)
    {
        PhysicsArea other = endEvent.areaA == area ? endEvent.areaB : endEvent.areaA;
    }
}
```

| Collision2D | Physics Core | Notes |
|---|---|---|
| `collision.gameObject` | `other.gameObject` | `other` is the Area of the other object. |
| `collision.collider` | `other` | |
| `collision.rigidbody` | `other.resolvedPose` | The body is `other.resolvedPose.body`. |
| `collision.GetContact(0).point` | `PhysicsContacts2D.TryGetFirstPoint` | |
| `collision.GetContact(0).normal` | The manifold normal points from shape A to shape B. | Flip it as the example shows. |
| `collision.contactCount` | `beginEvent.beginEvent.contactId.contact.manifold.pointCount` | 0, 1, or 2 points. |
| `collision.relativeVelocity` | Hit events | See section 5.5. The begin event has no speed. |
| One call for each collider pair | One call for each **Area** pair | An Area with many shapes (for example `OutlineArea`) sends one begin event, not one for each shape. |

The other **Callback Source** values:

- **Off**: the Area sends no callbacks. The events are still in the world lists (section 5.4).
- **Shapes**: the target implements `PhysicsCallbacks.IContactCallback` and gets one raw call for each **shape** pair, with `PhysicsEvents.ContactBeginEvent`. Use this only if you need each shape.
- **Events**: see section 5.3.

### 5.3 Inspector events (UnityEvent)

1. Set **Callback Source** to **Events**.
2. In the **Event settings** of the Area, add a listener to **On Contact Begin** or **On Contact End**, as you do for a `Button.onClick`.
3. The method must have one parameter of type `PhysicsAreaCallbacks.ContactBeginEvent` or `PhysicsAreaCallbacks.ContactEndEvent`.

Use this for simple reactions, such as a sound or a particle burst, that a designer connects. Use section 5.2 for game logic, because a code interface is easier to find and to test.

### 5.4 Read all collisions of the step from the world

After each step, the world keeps the events of that step. You can read them with no callback and no target:

```csharp
PhysicsStepper2D.AfterSimulate += ReadContacts;

private static void ReadContacts()
{
    PhysicsWorld world = PhysicsStepper2D.World;

    foreach (PhysicsEvents.ContactBeginEvent beginEvent in world.contactBeginEvents)
    {
        PhysicsShape shapeA = beginEvent.shapeA;
        PhysicsShape shapeB = beginEvent.shapeB;
        Transform transformA = shapeA.body.transformObject;
    }

    foreach (PhysicsEvents.ContactEndEvent endEvent in world.contactEndEvents)
    {
    }
}
```

- The lists contain the events of the **last** step only. Read them in `AfterSimulate`. The next step replaces them.
- The lists are `ReadOnlySpan`s. Do not keep them. Copy the data that you need.
- Only shapes with **Contact Events** on make events (section 5.1).
- Use this method for one system that handles many objects, for example a damage manager. It is faster than one callback for each object, and you can give the copied data to a job.

### 5.5 Hit events (impact speed)

A hit event tells you how fast two shapes approached each other when they touched. Use it for damage, sounds, and camera shake. It replaces `collision.relativeVelocity`.

1. Turn on **Hit Events** on at least one of the two shapes (section 5.1).
2. Read `world.contactHitEvents` in `AfterSimulate`:

```csharp
foreach (PhysicsEvents.ContactHitEvent hit in PhysicsStepper2D.World.contactHitEvents)
{
    float speed = hit.approachSpeed;
    Vector2 point = hit.point;
    Vector2 normal = hit.normal;
    PhysicsShape shapeA = hit.shapeA;
    PhysicsShape shapeB = hit.shapeB;
}
```

- The world makes a hit event only if the approach speed is more than **Contact Hit Event Threshold** (1 m/s by default, in the settings asset). A slow push makes no hit event.
- Hit events have no Area callback. Read them from the world.

### 5.6 Objects that touch now (replaces OnCollisionStay2D)

Physics Core has no "stay" callback. Ask for the contacts when you need them:

```csharp
NativeArray<PhysicsShape.Contact> contacts = area.shape.GetContacts(Allocator.Temp);
foreach (PhysicsShape.Contact contact in contacts)
{
    if (contact.manifold.pointCount == 0)
        continue;

    PhysicsShape other = contact.shapeA == area.shape ? contact.shapeB : contact.shapeA;
}
contacts.Dispose();
```

- A contact with `manifold.pointCount == 0` is near but not touching. Skip it.
- `body.GetContacts` gives the contacts of all shapes of a body.
- `GetContacts` does not need **Contact Events** on.
- If you need a list that stays correct between steps, add the other object in `OnContactBegin2D` and remove it in `OnContactEnd2D`.

### 5.7 Rules for all collision events

- The contact data is valid only during the callback or the step. Do not keep a `ContactId` for later.
- **Do not disable an object or return it to a pool inside a callback.** The world still sends events, and disabling destroys the body and shapes (see section 4). Record the request and do it after the step. `Bullet` gives the request to `BulletPhysicsSystem.ReturnAfterCallbacks`, which returns the bullet in `AfterSimulate`.
- Triggers do not make contact events. Use section 6.
- Shapes in the same negative contact group make no contacts, so they also make no events (section 7).

## 6. Trigger callbacks (replaces OnTriggerEnter2D)

1. On the trigger Area, turn on **Is Trigger** and **Trigger Events**.
2. On the other Area, also turn on **Trigger Events**. Physics Core sends trigger events only if both shapes have this setting on.
3. Set **Callback Source** and **Callback Target** as in section 5.2.
4. Implement `PhysicsAreaCallbacks.ITriggerCallback`:

```csharp
public void OnTriggerBegin2D(PhysicsAreaCallbacks.TriggerBeginEvent beginEvent)
{
    PhysicsArea visitor = beginEvent.visitorArea;
}

public void OnTriggerEnd2D(PhysicsAreaCallbacks.TriggerEndEvent endEvent)
{
}
```

There is no equivalent of `OnTriggerStay2D`. Keep a set of the visitors between the begin event and the end event.

## 7. Stop two objects from colliding (replaces Physics2D.IgnoreCollision)

Physics Core has no call that ignores one pair of colliders. Use a **negative contact group**: shapes that have the same negative `groupIndex` never produce contacts with each other.

```csharp
int group = PhysicsContactGroups.CreateNoContactGroup();
PhysicsContactGroups.SetGroup(areaA, group);
PhysicsContactGroups.SetGroup(areaB, group);
```

Rules:

- A shape can be in one group only. A new group replaces the old group.
- Group 0 means "no group". Set the group to 0 to collide again.
- The project uses **Contact Filter Group Mode = Group** in the settings asset. Do not change it, because the groups then work differently.

Examples in the project:

- `BreakableObject` puts all fragments of one break in one group when **Enable Fragment Collisions** is off.
- `BulletWeapon` gives each ship one group. A new bullet joins its ship's group. `BulletPhysicsSystem` checks in a Burst job when the bullet no longer touches its ship, and then it sets the bullet group to 0. After that, a bullet can hit the ship that fired it, the same as the old `IgnoreCollision` code.

## 8. Layers and collision filtering (replaces the Layer Collision Matrix)

**Physics Core 2D does not use the GameObject layer, and it does not use the Physics 2D Layer Collision Matrix.** A new shape has these defaults on any layer:

- `categories` = bit 0 (the shape belongs to category 0)
- `contacts` = all bits (the shape collides with all categories)

This is why all CQC physics objects collide with each other now. They were all on the Default layer before, so the behaviour did not change. But if you put a physics object on another layer, it still collides as category 0.

To filter collisions, set the contact filter on the Area: **Definition > Contact Filter > Categories** and **Contacts**. Two shapes collide only if each shape's **Contacts** includes the other shape's **Categories** (Contact Filter Mode = Both).

```csharp
PhysicsShapeDefinition definition = area.definition;
definition.contactFilter = new PhysicsShape.ContactFilter(
    categories: new PhysicsMask(3),
    contacts: PhysicsMask.All);
area.definition = definition;
area.ApplyDefinition();
```

To give the 64 categories names, turn on **Use Physics Layers** in the settings asset and type the names in its **Layers** list.

## 9. Queries (replaces Physics2D.Raycast, OverlapCircle, ...)

Queries are methods on the world. They return a `NativeArray`. Dispose it after use.

| Built-in 2D physics | Physics Core 2D |
|---|---|
| `Physics2D.Raycast` | `world.CastRay(new PhysicsQuery.CastRayInput { origin = o, translation = direction * distance }, filter)` |
| `Physics2D.CircleCast` | `world.CastGeometry(new CircleGeometry { center = o, radius = r }, direction * distance, filter)` |
| `Physics2D.OverlapPoint` | `world.OverlapPoint(point, filter)` |
| `Physics2D.OverlapCircle` | `world.OverlapGeometry(new CircleGeometry { center = c, radius = r }, filter)` |
| `Physics2D.OverlapBox` | `world.OverlapGeometry(PolygonGeometry.CreateBox(size, 0f, new PhysicsTransform(center)), filter)` |
| A check with no result list | `world.TestOverlapPoint(point, filter)` (returns `bool`, no array) |

```csharp
PhysicsWorld world = PhysicsStepper2D.World;
var input = new PhysicsQuery.CastRayInput { origin = start, translation = direction * 10f };
NativeArray<PhysicsQuery.WorldCastResult> hits = world.CastRay(input, PhysicsQuery.QueryFilter.defaultFilter);

if (hits.Length > 0)
{
    PhysicsQuery.WorldCastResult hit = hits[0];
    Vector2 point = hit.point;
    Vector2 normal = hit.normal;
    float distance = hit.fraction * 10f;
    PhysicsShape shape = hit.shape;
}

if (hits.IsCreated)
    hits.Dispose();
```

- `WorldCastMode.Closest` (the default) returns the nearest hit only. Use `All` or `AllSorted` to get all hits.
- `hit.fraction` is from 0 to 1 along `translation`. It is not a distance.
- The query filter is the equivalent of the layer mask: `new PhysicsQuery.QueryFilter(PhysicsMask.All, hitCategories, PhysicsWorld.IgnoreFilter.IgnoreTriggerShapes)`. `hitCategories` compares with the shape **categories** from section 8, not with the GameObject layer.
- To get the GameObject from a result, use `hit.shape.body.transformObject`.

## 10. Use physics in jobs

The biggest advantage of Physics Core is that jobs can read the world. The world has a lock that lets many threads read at the same time but only one thread write.

Rules:

- **Read in jobs.** Queries, `body.position`, `body.linearVelocity`, `shape.Distance`, and all other reads are safe in `IJob` and `IJobParallelFor`. Burst can compile them.
- **Write on the main thread.** Apply forces, set velocities, and create or destroy bodies and shapes on the main thread. Collect the results of a job and write them in one batch call (section 4).
- **Never** call `PhysicsWorld.Create`, `Destroy`, or `Reset` in a job.
- Put the `PhysicsWorld` or `PhysicsBody` handle in a `[ReadOnly]` job field.

### The read-job pattern

Schedule in `AfterSimulate`, and complete in `ScheduleReads`. The job then runs in parallel with rendering and `Update`, between two physics steps.

```csharp
PhysicsStepper2D.AfterSimulate += () => handle = new MyQueryJob { World = PhysicsStepper2D.World, ... }.Schedule(count, 16);
PhysicsStepper2D.ScheduleReads += () => { handle.Complete(); /* use the results */ };
```

Jobs in the project:

| Job | Where | What it does |
|---|---|---|
| `ShipFlightJob` | `Ship/ShipPhysicsSystem.cs` | Reads each ship body and calculates the thrust, rotation torque, and flight assist. |
| `OwnerOverlapJob` | `Weapons/Bullets/BulletPhysicsSystem.cs` | Checks which bullets still touch the ship that fired them. |
| `ParticleTransformJob` | `ParticleSim/Spawner.cs` | Casts a circle through the world for each particle. `ParticleWorldReaders` completes it before the world changes. |

## 11. Custom and changing shapes (OutlineArea)

`OutlineArea` is a CQC Area (`Destruction/OutlineArea.cs`) that is made from closed outline paths, like `PolygonCollider2D`. A path inside another path is a hole. The area adds a 0.01 skin around each polygon, which is the same as the built-in default contact offset. The skin is in world units, so the Transform scale does not change it.

If you make your own Area, add a skin **after** `PolygonGeometry.Transform`. The transform multiplies the radius by the object scale, so a skin that you add before it grows with the object. `OutlineAreaTests` checks this.

```csharp
outlineArea.ClearPaths();
outlineArea.AddPath(points);
outlineArea.ApplyGeometry();
```

`DestructionObject` calls `SetPaths` with the output of `PixelColliderPathJob`, and then `ApplyGeometry`, after each hole.

To make your own Area type, make a subclass of `PhysicsArea` and override `GenerateShapes`. Use `OutlineArea` as the example.

## 12. Static fields and Enter Play Mode Options

The project has **Enter Play Mode Options: Disable Domain Reload**. Static fields keep their values between play sessions.

- Put `[AutoStaticsCleanup]` on each class with static fields, and make the class `partial`. Unity then resets the fields to their initial values at each play start.
- Do not write your own reset methods with `RuntimeInitializeOnLoadMethod(SubsystemRegistration)`.
- Put `[NoAutoStaticsCleanup]` on a `NativeArray` or `JobHandle` field. A reset to `default` loses the only reference to the memory. Dispose it in an `[OnExitingPlayMode]` method. `BulletPhysicsSystem` shows the method.
- Unity events, such as `Application.quitting`, are not reset. Remove your handler before you add it again.
- Do not create objects with `HideFlags.HideAndDontSave` in play mode. They stay after play mode stops.

## 13. Convert content from built-in 2D physics

Use **Tools > CQC > Physics Core 2D > Convert Project Content**. The tool looks in `Assets/Prefabs` and `Assets/Scenes`. It does these steps:

1. It replaces each `Rigidbody2D` with a `PhysicsPose` and copies the settings from the table in section 3. If **Use Auto Mass** is off, it also copies the inertia and the center of mass, so the object turns the same as before.
2. It adds a Static Pose to each collider that has no `Rigidbody2D`.
3. It replaces Box, Circle, Capsule, Polygon, and 2-point Edge colliders with Areas. A polygon that is thinner than 0.01 becomes a capsule, because Box2D cannot make it.
4. It copies Is Trigger, density, friction, and bounciness.
5. It changes the references in scripts from the old components to the new components, and it sets the contact callback target.
6. It keeps prefab instance overrides of the body settings in scenes.

The tool does not convert these types: `EdgeCollider2D` with more than 2 points, `CompositeCollider2D`, `TilemapCollider2D`, `CustomCollider2D`, joints, and effectors. It logs a warning for each one.

## 14. Differences to remember

- **Mass and inertia.** Box2D v3 splits and rounds polygons differently, so automatic mass and inertia can be different from the built-in values. Set **Mass Override** when a value must stay the same.
- **Thin polygons.** Box2D v3 cannot make a polygon thinner than about 0.01 (2 x `PhysicsWorld.linearSlop`). Use a capsule.
- **Default values.** A new Pose is Static and interpolates. A new Area has friction 0.6. Use `PhysicsDefaults2D` for built-in values.
- **Rotation type.** `body.rotation` is a `PhysicsRotate`, not a float. Use `.degrees` or `.radians`.
- **Components apply late.** Call `ApplyDefinition()` after a definition change and `ApplyGeometry()` after a geometry change (section 3).
- **No events by default.** Turn on **Contact Events** or **Hit Events** (section 5.1).
- **Disable destroys.** See section 4.
- **Layers.** See section 8.

## 15. Tests

- `Assets/Tests/EditMode/PhysicsParity`: these tests replay the ship flight and bullet hits that were recorded with built-in 2D physics on 6000.6 (`physics-baseline.json`). They fail if the flight behaviour changes. Run them after you change `ShipFlightModel`, the ship prefab, or the settings asset.
- `Assets/Tests/EditMode/ShipMovementTests.cs`: unit tests for the flight model.
- `Assets/Tests/PlayMode/ParticleSim` and `PlayMode/Fracture`: particle collision and fracture with Physics Core areas.
