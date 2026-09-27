---
name: unity-input-simulator
description: >
  Use the Input System Gamepad Simulator package (Packages/com.unity.inputsystem.simulator,
  namespace Unity.GamepadSimulator.Editor) whenever you need to drive gamepad input without a
  physical controller attached — testing CQC's local multiplayer join flow (PlayerJoin, JoinUI,
  CallsignLetterSelector), navigating menus in the Editor by hand, or writing EditMode/PlayMode
  tests that need real Gamepad devices. Always reach for this when the task involves "test input",
  "navigate menus", "simulate a controller/gamepad", "join a player", "no controller plugged in",
  multi-controller/split-screen device assignment testing, or automating a PlayerInput/action test.
  This is an Editor-only tool — never reference it from runtime game assemblies.
---

# Unity Input System Gamepad Simulator

This package (`Packages/com.unity.inputsystem.simulator`) adds up to 9 simulated gamepads that
register as real Input System devices — `SimulatedDualSenseGamepad`, `SimulatedXboxController`, and
`SimulatedSwitchProController` are actual subclasses of `DualSenseGamepadHID`, `XInputController`,
and `SwitchProControllerHID`. Game code, Input Actions, and `PlayerInput` cannot tell them apart
from a real controller. That's what makes it useful for CQC: you can test the split-screen player
join flow (`Assets/Scripts/Menu/PlayerJoin/...`) and menu navigation end-to-end without plugging in
physical hardware.

Everything here lives under `namespace Unity.GamepadSimulator.Editor` and only exists in the Editor
assembly (`Unity.GamepadSimulator.Editor.asmdef`). Don't `#if UNITY_EDITOR`-gate it into runtime
code — it belongs in editor tools, EditMode/PlayMode tests, or manual Editor use only.

## Two ways to use it: by hand, or by script

**By hand (manual menu/UX testing):** Open **Window > Input Simulator**. Pick a slot (1-9), pick a
controller type, click **Connect** — the Input System adds the device immediately. Drag buttons/
sticks with the left mouse button to press/move them; right-click latches a button, stick-click, or
trigger held down so you don't need to keep the mouse button down while you tab over to the Game
view. The **Quick Connect** panel's **Join All** button presses and releases south (A/Cross) on
every connected slot at once — this is the fast way to simulate several players joining CQC's local
multiplayer at the same time.

**By script (automated tests or Editor tooling):** Drive the same underlying API that the window
uses. This is the better choice whenever the check should run repeatedly (CI, regression tests) or
needs precise timing/values that are awkward to reproduce by dragging a mouse.

```csharp
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using Unity.GamepadSimulator.Editor;

public class PlayerJoinTests : InputTestFixture
{
    public override void Setup()
    {
        base.Setup();
        // The window normally registers layouts via [InitializeOnLoad], which may not have
        // run inside the isolated test input system — register explicitly to be safe.
        SimulatedLayouts.Register();
    }

    [Test]
    public void PressingSouth_JoinsPlayer()
    {
        var controller = new SimulatedController(0, ControllerType.Xbox);
        controller.Connect();

        controller.SetValue("buttonSouth", 1f);
        InputSystem.Update(); // flush the queued state event before reading/asserting
        Assert.That(((Gamepad)controller.device).buttonSouth.isPressed, Is.True);

        controller.SetValue("buttonSouth", 0f);
        InputSystem.Update();

        controller.Disconnect(); // tests should clean up slots they connect
    }
}
```

## Core API

- `SimulatedController(int index, ControllerType type = ControllerType.DualSense)` — one slot
  (index 0-8). `Connect()` adds the device to the Input System, `Disconnect()` removes it,
  `SetType(...)` swaps the layout (reconnecting if it was connected).
- `SetValue(string path, float value)` / `SetValue(string path, Vector2 value)` — queues a control
  value by its Gamepad control path (see below) and sends a state event. **Values only reach the
  device after the next `InputSystem.Update()`** — call it before asserting or before code that
  reads the device this frame.
- `GetValue(string path)`, `ReleaseAll()` (clears every held control), `device` (the live
  `InputDevice`, or `null` if not connected), `connected`, `deviceName`.
- `SimulatorState.instance` — the `ScriptableSingleton` behind the window; `.controllers` (all 9
  slots), `.selected` / `.selectedIndex`. Use this if you want to reuse the same slots the window UI
  shows rather than creating throwaway `SimulatedController`s.
- `QuickJoin.Press(IEnumerable<SimulatedController> controllers)` — presses `buttonSouth` on every
  *connected* controller in the list, then auto-releases it after the Input System's next update via
  `InputSystem.onAfterUpdate`. Returns how many controllers it pressed. It's a no-op while a
  previous press is still pending release, so don't call it twice back-to-back without letting a
  frame pass.
- `device is ISimulatedDevice` — the reliable way to tell a simulated gamepad apart from a real one
  in code that needs to branch on it (e.g. hiding a "no controller detected" prompt in tests).

### Control paths

Paths match the real `Gamepad` control names: `"buttonSouth"`, `"buttonNorth"`, `"buttonEast"`,
`"buttonWest"`, `"leftShoulder"`, `"rightShoulder"`, `"leftTrigger"`, `"rightTrigger"`, `"leftStick"`
/ `"rightStick"` (as `Vector2`), `"dpad/up"`, `"dpad/right"`, `"dpad/down"`, `"dpad/left"`,
`"leftStickPress"`, `"rightStickPress"`. D-pad directions are written individually but collapsed
into a single hat value internally, so setting `dpad/up` and `dpad/right` together correctly reads
back as the up-right diagonal, not two independent presses.

## Gotchas specific to CQC

- **Editor-only, but state persists across domain reloads.** A slot connected before a script
  recompile stays connected after; it does *not* survive a full Editor restart. If you write a test
  or tool that assumes a clean slate, call `Disconnect()`/`ReleaseAll()` in setup, not just teardown.
- **This is for local-multiplayer join/menu testing, not for automated gameplay bots.** It's the
  right tool for exercising `PlayerJoin`, `JoinUI`, `CallsignLetterSelector`, and split-screen device
  assignment (see `unity-input-correctness` for the local-multiplayer device-assignment patterns
  those systems rely on) without physical hardware. For general Input System usage in game code
  (actions, action maps, `PlayerInput`), see the `unity-input` and `unity-input-correctness` skills
  instead — this package only fabricates the device side of the equation.
- **Don't forget `InputSystem.Update()`.** The single most common mistake: calling `SetValue` and
  immediately asserting/reading without flushing. The value is queued as a state event, not applied
  synchronously.
- **Use `unity:unity-cli` to drive this headlessly.** If you want to script a full join-flow smoke
  test from the terminal against a running Editor rather than through the Unity Test Runner, use the
  `unity:unity-cli` skill to run C# in a live Editor and call this API directly — the simulator
  registers its layouts on load, so no extra setup is needed outside of tests.
