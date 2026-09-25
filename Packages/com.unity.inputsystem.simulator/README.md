# Input System Gamepad Simulator

An Editor window that simulates up to 9 gamepads as real Input System devices.

## Open the window

Select **Window > Input Simulator**.

## Use the window

1. Select a slot in the top row (Controller 1 to 9). A green dot means the slot is connected, a red dot means it is not.
   Use the **Quick Connect** panel to connect or disconnect slots with a checkbox, or use **Connect All** and **Disconnect All**.
2. Select the type: PlayStation DualSense, Xbox Controller, or Switch Pro Controller.
3. Click **Connect**. The Input System adds the device. Game code, actions, and `PlayerInput` see it as a real gamepad.
4. Use the controller view:
   - Buttons: hold the left mouse button to press. Right-click to latch the button.
   - Sticks: drag to move. The stick goes back to the centre on release. Right-click to latch the stick press (L3 or R3).
   - Triggers: drag down to pull. Right-click to latch at full.
5. Click **Release All** to release all inputs of the slot. Click **Disconnect** to remove the device.
6. Click **Join All** in the **Quick Connect** panel to press and release the south button (A or Cross) on every connected controller, which joins them to the game.

## Devices

Each type is a subclass of the Input System device class:

| Type | Class | Base class |
|------|-------|------------|
| DualSense | `SimulatedDualSenseGamepad` | `DualSenseGamepadHID` |
| Xbox | `SimulatedXboxController` | `XInputControllerWindows` (Windows Editor), `XInputController` (other Editors) |
| Switch Pro | `SimulatedSwitchProController` | `SwitchProControllerHID` |

Bindings to `<Gamepad>` and to the base class layouts also match the simulated devices. Use `device is ISimulatedDevice` to identify a simulated device.

The slots stay connected after a domain reload. They do not stay connected after an Editor restart.

## Tests

`Projects~/SimulatorTestProject` is a test project for Unity 6000.6.0f1. Open it, and run the `Unity.GamepadSimulator.Editor.Tests` EditMode tests.
