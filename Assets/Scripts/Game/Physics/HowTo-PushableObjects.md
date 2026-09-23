# How to add objects that the ship can push, and detect their collisions

This guide shows how to make an object that ships can push around the arena (a crate, a rock, a ball), and how to get events when it collides or enters a zone. For the general Physics Core 2D rules, read `README.md` in this folder.

In built-in 2D physics you would add a `Rigidbody2D`, a `BoxCollider2D`, and `OnCollisionEnter2D`. The Physics Core 2D steps are almost the same, but the settings are in different places, and some defaults are different.

## 1. Make the pushable object

### 1.1 Components

1. Create a GameObject with a `SpriteRenderer` and your sprite.
2. Select **Add Component > Physics 2D (Core) > Physics Pose**.
3. Add one Area for the shape:
   - **Physics Area Sprite** makes the shape from the sprite outline. Use it for irregular sprites.
   - **Physics Area Polygon**, **Circle**, or **Capsule** is faster and is easier to predict. Use it for simple shapes.
4. Keep the object on the **Default** layer. Physics Core does not use the GameObject layer (see `README.md`, section 8).

### 1.2 Physics Pose settings

| Setting | Value | Why |
|---|---|---|
| Body Type | **Dynamic** | The default is Static. A Static body never moves. |
| Gravity Scale | 0 | The arena has no gravity. Set it to 0 so that the object does not fall if the world gravity changes. |
| Linear Damping | 1 to 3 | There is no friction in space. With 0, a pushed object slides until it hits a wall. A larger value stops it sooner. |
| Angular Damping | 1 to 3 | The same, for rotation. |
| Mass Override | **Mass** | Set the mass yourself. The mass from the shape depends on its size and density, and is hard to tune. |
| Mass Configuration > Mass | see 1.3 | |
| Transform Write Mode | **Interpolate** | Smooth movement between physics steps. |
| Fast Collisions Allowed | On, only for objects smaller than about 0.2 | A small, fast object can pass through a moving ship without it. |

### 1.3 Select the mass

The ship has a mass of **2000**. Its thrust and flight assist act on that mass, so the mass ratio controls how the push feels:

| Object mass | Feel |
|---|---|
| 20 to 100 | Very light. The ship pushes it at full speed and hardly slows. A bullet (mass 1) pushes it a little. |
| 200 to 500 | Medium. The ship slows a little and the object moves with it. |
| 1000 to 2000 | Heavy. The ship slows much. Two ships can push against each other. |
| more than 4000 | Almost fixed. Use a Static body if it must never move. |

In the test for this guide, the ship flew at 8 m/s into a crate with mass 100 and Linear Damping 1. After 0.8 s, the crate moved at the same speed as the ship (7.4 m/s).

### 1.4 Physics Area settings

Open **Definition** on the Area:

| Setting | Value | Why |
|---|---|---|
| Contact Events | On | Begin and end events when the object touches something (section 2). |
| Hit Events | On, if you need the impact speed | For damage, sounds, or camera shake (section 3). |
| Trigger Events | On | Trigger zones can detect the object only if the object also has this on (section 4). |
| Surface Material > Friction | 0.4 | The built-in default. Friction is between the two surfaces, so it changes how the ship "grips" the object. |
| Surface Material > Bounciness | 0 to 0.5 | 0 is a dead push. A higher value makes the object bounce away from the ship. |

### 1.5 From a script

```csharp
PhysicsPose pose = gameObject.AddComponent<PhysicsPose>();
PhysicsBodyDefinition body = PhysicsDefaults2D.DynamicBodyDefinition;
body.gravityScale = 0f;
body.linearDamping = 1f;
body.angularDamping = 1f;
PhysicsBody.MassConfiguration mass = body.massConfiguration;
mass.mass = 100f;
body.massConfiguration = mass;
body.transformWriteMode = PhysicsBody.TransformWriteMode.Interpolate;
pose.definition = body;
pose.ApplyDefinition();

var area = gameObject.AddComponent<PhysicsAreaPolygon>();
PhysicsShapeDefinition shape = PhysicsDefaults2D.ShapeDefinition;
shape.hitEvents = true;
shape.triggerEvents = true;
area.definition = shape;
area.ApplyDefinition();
area.geometry = PolygonGeometry.CreateBox(Vector2.one, 0f);
area.ApplyGeometry();
```

Call both `ApplyDefinition()` and `ApplyGeometry()`. `ApplyGeometry()` alone does not apply the definition, so the shape then has no events.

### 1.6 What the object also does, with no more work

- **Bullets** hit it and explode. A bullet also pushes it a little.
- **Particles** bounce off it, because the particle simulation queries the physics world.
- **Other pushable objects** collide with it.
- To make it **pixel destructible**, add `DestructionObject`. It adds its own `OutlineArea` after the first hit and receives the contact callbacks.

## 2. Detect collisions on the object

Use an Area callback. This replaces `OnCollisionEnter2D` and `OnCollisionExit2D`.

1. On the Area, set **Callback Source** to **Area**.
2. Set **Callback Target** to the script below.

```csharp
using CQC.Game.Ship;
using Unity.U2D.Physics;
using UnityEngine;
using UnityEngine.Events;

public class PushableObject : MonoBehaviour, PhysicsAreaCallbacks.IContactCallback
{
    [SerializeField] private PhysicsArea area;
    [SerializeField] private UnityEvent<ShipMovement> onShipTouched = new();

    public void OnContactBegin2D(PhysicsAreaCallbacks.ContactBeginEvent beginEvent)
    {
        PhysicsArea other = beginEvent.areaA == area ? beginEvent.areaB : beginEvent.areaA;
        if (other == null)
            return;

        // The ship Area is on a child GameObject. ShipMovement is on the ship root.
        ShipMovement ship = other.GetComponentInParent<ShipMovement>();
        if (ship != null)
            onShipTouched.Invoke(ship);
    }

    public void OnContactEnd2D(PhysicsAreaCallbacks.ContactEndEvent endEvent)
    {
    }
}
```

- To find a bullet, use `other.GetComponentInParent<Bullet>()`.
- To get the contact point and normal, use `PhysicsContacts2D.TryGetFirstPoint` (see `README.md`, section 5.2).
- A ship that keeps on pushing makes many begin events. When the object slows because of its damping, it separates from the ship for a short time, and the next touch is a new contact. In the test, 4 seconds of pushing made 11 begin events. If you need "the ship started to push", keep a flag that you set in `OnContactBegin2D` and clear in `OnContactEnd2D`, or ignore begin events that come less than about 0.2 s after the last one.
- **Do not disable or destroy the object in the callback.** Record the request and do it after the step (see `README.md`, section 5.7).

## 3. Get the impact speed

Area callbacks do not give a speed. Read the hit events of the world after each step. This replaces `collision.relativeVelocity`.

```csharp
private PhysicsPose pose;

private void OnEnable()
{
    pose = GetComponent<PhysicsPose>();
    PhysicsStepper2D.AfterSimulate += ReadHits;
}

private void OnDisable()
{
    PhysicsStepper2D.AfterSimulate -= ReadHits;
}

private void ReadHits()
{
    PhysicsBody body = pose.body;
    foreach (PhysicsEvents.ContactHitEvent hit in PhysicsStepper2D.World.contactHitEvents)
    {
        if (hit.shapeA.body != body && hit.shapeB.body != body)
            continue;

        float speed = hit.approachSpeed;
        // For example: play a sound with a volume from the speed.
    }
}
```

- Turn on **Hit Events** on the Area (section 1.4).
- The world makes a hit event only above **Contact Hit Event Threshold** (1 m/s, in `Assets/Settings/PhysicsCoreSettings2D.asset`).
- In the test, a ship at 8 m/s made a hit event with `approachSpeed` = 8.00.
- This code reads all hits of the world for each object. For more than about 50 pushable objects, use one manager that reads the list one time and gives each hit to its object.

## 4. Detect when an object enters a zone (trigger)

For example: a goal that counts the crates that ships push into it.

### 4.1 Make the zone

1. Create a GameObject for the zone.
2. Add **Physics Pose**, and keep **Body Type = Static**.
3. Add an Area (for example **Physics Area Polygon**) with the zone shape.
4. In the Area **Definition**, turn on **Is Trigger** and **Trigger Events**.
5. Set **Callback Source** to **Area**, and **Callback Target** to the script below.

### 4.2 The zone script

```csharp
using System.Collections.Generic;
using Unity.U2D.Physics;
using UnityEngine;
using UnityEngine.Events;

public class PushGoal : MonoBehaviour, PhysicsAreaCallbacks.ITriggerCallback
{
    [SerializeField] private UnityEvent<PushableObject> onEntered = new();
    [SerializeField] private UnityEvent<PushableObject> onExited = new();

    private readonly HashSet<PushableObject> m_Inside = new();

    public int Count => m_Inside.Count;

    public void OnTriggerBegin2D(PhysicsAreaCallbacks.TriggerBeginEvent beginEvent)
    {
        PushableObject pushable = Find(beginEvent.visitorArea);
        if (pushable != null && m_Inside.Add(pushable))
            onEntered.Invoke(pushable);
    }

    public void OnTriggerEnd2D(PhysicsAreaCallbacks.TriggerEndEvent endEvent)
    {
        PushableObject pushable = Find(endEvent.visitorArea);
        if (pushable != null && m_Inside.Remove(pushable))
            onExited.Invoke(pushable);
    }

    private static PushableObject Find(PhysicsArea area)
    {
        return area != null ? area.GetComponentInParent<PushableObject>() : null;
    }
}
```

- The zone detects an object only if **both** Areas have **Trigger Events** on. This is the most frequent setup mistake.
- A trigger does not push. The objects go through it.
- The set `m_Inside` replaces `OnTriggerStay2D`, which does not exist in Physics Core.

### 4.3 Detect the ship or bullets in a zone

The ship and bullet prefabs have **Trigger Events off**. To let a zone detect them:

1. Open `Assets/Prefabs/Ships/Ship-Aries.prefab`.
2. Select the child GameObject **ship-aries**, which has the ship `OutlineArea`.
3. In **Definition**, turn on **Trigger Events**.
4. Do the same on `Assets/Prefabs/Bullet.prefab` if bullets must trigger zones.
5. In the zone script, find the ship with `beginEvent.visitorArea.GetComponentInParent<ShipMovement>()`.

The ship parity tests do not change, because Trigger Events have no effect on movement.

## 5. Test the object

Test it in an EditMode test, with no play mode. Step the world yourself:

```csharp
[Test]
public void Ship_PushesCrateIntoGoal()
{
    GameObject ship = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Ships/Ship-Aries.prefab"));
    PhysicsBody shipBody = ship.GetComponent<PhysicsPose>().body;
    // Create the crate at (0, 3) and the zone at (0, 7) as in sections 1.5 and 4.1.

    shipBody.linearVelocity = new Vector2(0f, 8f);
    for (int step = 0; step < 200; step++)
        PhysicsStepper2D.Step(Time.fixedDeltaTime);

    // Assert the crate position, or the count of the goal.
}
```

- `PhysicsStepper2D.Step` runs one full physics step, with the callbacks, as in play mode.
- In edit mode, `Awake` does not run on the ship. So the ship has no bullet contact group, and its weapons do not work. Movement and collisions work.
- Destroy all test objects in `[TearDown]`.

## 6. Problems and solutions

| Problem | Cause | Solution |
|---|---|---|
| The object does not move | **Body Type** is Static (the default) | Set it to Dynamic. |
| The object slides forever | **Linear Damping** is 0 | Set 1 to 3. |
| The ship stops dead against the object | The object mass is too high | Use a lower mass (section 1.3). |
| The ship goes through a small object | The object is small and fast | Turn on **Fast Collisions Allowed** on its Pose. |
| No collision callback | **Contact Events** off, or no **Callback Target** | Check section 1.4 and section 2. |
| Callbacks stop after a change from a script | `area.definition` changed, but only `ApplyGeometry()` was called | Call `area.ApplyDefinition()`. |
| No trigger event | **Trigger Events** off on one of the two Areas | Turn it on on both (section 4.2). |
| The ship does not trigger a zone | The ship Area has **Trigger Events** off | See section 4.3. |
| `body.isValid` is false after you disable the object | Disabling a Pose destroys its body | Set `definition.enabled = false` (see `README.md`, section 4). |
| A green outline covers the object in the Game view | The debug drawing of the selected object | Deselect it, or set **Draw Target** to **Scene View** in the settings asset. |
