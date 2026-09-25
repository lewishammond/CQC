using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;
using UnityEngine.InputSystem.Switch;
using UnityEngine.InputSystem.XInput;

namespace Unity.GamepadSimulator.Editor.Tests
{
    public class SimulatedControllerTests : InputTestFixture
    {
        const float k_ByteTolerance = 0.02f;

        public override void Setup()
        {
            base.Setup();
            SimulatedLayouts.Register();
        }

        static readonly ControllerType[] k_AllTypes = { ControllerType.DualSense, ControllerType.Xbox, ControllerType.SwitchPro };

        [TestCase(ControllerType.DualSense, typeof(SimulatedDualSenseGamepad), typeof(DualSenseGamepadHID))]
        [TestCase(ControllerType.Xbox, typeof(SimulatedXboxController), typeof(XInputController))]
        [TestCase(ControllerType.SwitchPro, typeof(SimulatedSwitchProController), typeof(SwitchProControllerHID))]
        public void Connect_AddsDeviceOfSimulatedType(ControllerType type, Type simulatedType, Type baseType)
        {
            var controller = new SimulatedController(0, type);

            controller.Connect();

            Assert.That(controller.connected, Is.True);
            Assert.That(controller.device, Is.InstanceOf(simulatedType));
            Assert.That(controller.device, Is.InstanceOf(baseType));
            Assert.That(controller.device, Is.InstanceOf<Gamepad>());
            Assert.That(InputSystem.devices, Has.Member(controller.device));
        }

        [TestCaseSource(nameof(k_AllTypes))]
        public void Disconnect_RemovesDevice(ControllerType type)
        {
            var controller = new SimulatedController(0, type);
            controller.Connect();
            var device = controller.device;

            controller.Disconnect();

            Assert.That(controller.connected, Is.False);
            Assert.That(controller.device, Is.Null);
            Assert.That(InputSystem.devices, Has.No.Member(device));
        }

        [Test]
        public void Connect_AllSlots_AddsOneDevicePerSlot()
        {
            var controllers = Enumerable.Range(0, SimulatorState.SlotCount)
                .Select(i => new SimulatedController(i, k_AllTypes[i % k_AllTypes.Length]))
                .ToArray();

            foreach (var controller in controllers)
                controller.Connect();

            Assert.That(controllers.Select(c => c.device).Distinct().Count(), Is.EqualTo(SimulatorState.SlotCount));
            Assert.That(Gamepad.all.Count, Is.EqualTo(SimulatorState.SlotCount));
        }

        [TestCaseSource(nameof(k_AllTypes))]
        public void SetValue_ButtonSouth_PressesAndReleases(ControllerType type)
        {
            var controller = new SimulatedController(0, type);
            controller.Connect();
            var gamepad = (Gamepad)controller.device;

            controller.SetValue("buttonSouth", 1f);
            InputSystem.Update();
            Assert.That(gamepad.buttonSouth.isPressed, Is.True);

            controller.SetValue("buttonSouth", 0f);
            InputSystem.Update();
            Assert.That(gamepad.buttonSouth.isPressed, Is.False);
        }

        [TestCaseSource(nameof(k_AllTypes))]
        public void SetValue_LeftStickAndTrigger_ReadBack(ControllerType type)
        {
            var controller = new SimulatedController(0, type);
            controller.Connect();
            var gamepad = (Gamepad)controller.device;

            controller.SetValue("leftStick", new Vector2(0.5f, -1f));
            controller.SetValue("rightTrigger", 1f);
            InputSystem.Update();

            var stick = gamepad.leftStick.ReadUnprocessedValue();
            Assert.That(stick.x, Is.EqualTo(0.5f).Within(k_ByteTolerance));
            Assert.That(stick.y, Is.EqualTo(-1f).Within(k_ByteTolerance));
            Assert.That(gamepad.rightTrigger.isPressed, Is.True);
        }

        [TestCaseSource(nameof(k_AllTypes))]
        public void SetValue_TwoChangesInOneFrame_KeepsBoth(ControllerType type)
        {
            var controller = new SimulatedController(0, type);
            controller.Connect();
            var gamepad = (Gamepad)controller.device;

            controller.SetValue("buttonEast", 1f);
            controller.SetValue("leftShoulder", 1f);
            InputSystem.Update();

            Assert.That(gamepad.buttonEast.isPressed, Is.True);
            Assert.That(gamepad.leftShoulder.isPressed, Is.True);
        }

        [TestCase(ControllerType.DualSense, false, false)]
        [TestCase(ControllerType.DualSense, true, false)]
        [TestCase(ControllerType.DualSense, true, true)]
        [TestCase(ControllerType.Xbox, true, true)]
        [TestCase(ControllerType.SwitchPro, true, true)]
        public void SetValue_Dpad_ReadsBack(ControllerType type, bool up, bool right)
        {
            var controller = new SimulatedController(0, type);
            controller.Connect();
            var gamepad = (Gamepad)controller.device;

            controller.SetValue("dpad/up", up ? 1f : 0f);
            controller.SetValue("dpad/right", right ? 1f : 0f);
            InputSystem.Update();

            Assert.That(gamepad.dpad.up.isPressed, Is.EqualTo(up));
            Assert.That(gamepad.dpad.right.isPressed, Is.EqualTo(right));
            Assert.That(gamepad.dpad.down.isPressed, Is.False);
            Assert.That(gamepad.dpad.left.isPressed, Is.False);
        }

        [TestCase(false, false, false, false, 8)]
        [TestCase(true, false, false, false, 0)]
        [TestCase(true, true, false, false, 1)]
        [TestCase(false, false, true, true, 5)]
        [TestCase(true, false, true, false, 8)]
        public void GetHatValue_MapsDirections(bool up, bool right, bool down, bool left, int expected)
        {
            Assert.That(StateEventWriter.GetHatValue(up, right, down, left), Is.EqualTo(expected));
        }

        [Test]
        public void QuickJoin_PressesSouthButtonOnConnectedControllersThenReleases()
        {
            var controllers = new[]
            {
                new SimulatedController(0, ControllerType.DualSense),
                new SimulatedController(1, ControllerType.Xbox),
                new SimulatedController(2, ControllerType.SwitchPro),
            };
            controllers[0].Connect();
            controllers[1].Connect();

            Assert.That(QuickJoin.Press(controllers), Is.EqualTo(2));
            InputSystem.Update();
            Assert.That(((Gamepad)controllers[0].device).buttonSouth.isPressed, Is.True);
            Assert.That(((Gamepad)controllers[1].device).buttonSouth.isPressed, Is.True);
            Assert.That(controllers[2].device, Is.Null);

            InputSystem.Update();
            Assert.That(((Gamepad)controllers[0].device).buttonSouth.isPressed, Is.False);
            Assert.That(((Gamepad)controllers[1].device).buttonSouth.isPressed, Is.False);
        }

        [Test]
        public void SetType_WhileConnected_ReconnectsWithNewLayout()
        {
            var controller = new SimulatedController(0, ControllerType.DualSense);
            controller.Connect();
            var oldDevice = controller.device;

            controller.SetType(ControllerType.SwitchPro);

            Assert.That(controller.connected, Is.True);
            Assert.That(controller.device, Is.InstanceOf<SimulatedSwitchProController>());
            Assert.That(InputSystem.devices, Has.No.Member(oldDevice));
        }
    }
}
