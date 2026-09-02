/* Copyright (c) 2024 dr. ext (Vladimir Sigalkin) */

using UnityEngine;
using UnityEngine.InputSystem;

namespace extDebug.Menu
{
	internal class DMDefaultInput : IDMInput
	{
		public EventKey GetKey(bool isVisible, out bool shift)
		{
			shift = false;

			var keyboard = Keyboard.current;
			var gamepad = Gamepad.current;

			// Toggle Menu:
			// Keyboard = Q
			// Gamepad = Right Bumper + Left Stick Click (R3? actually L3)
			if ((keyboard?.qKey.wasPressedThisFrame ?? false) ||
			    ((gamepad?.rightShoulder.isPressed ?? false) &&
			     (gamepad?.leftStickButton.wasPressedThisFrame ?? false)))
			{
				return EventKey.ToggleMenu;
			}

			if (isVisible)
			{
				shift =
					(keyboard?.leftShiftKey.isPressed ?? false) ||
					(keyboard?.rightShiftKey.isPressed ?? false);

				if ((keyboard?.wKey.isPressed ?? false) ||
				    (gamepad?.leftStick.up.isPressed ?? false))
					return EventKey.Up;

				if ((keyboard?.sKey.isPressed ?? false) ||
				    (gamepad?.leftStick.down.isPressed ?? false))
					return EventKey.Down;

				if ((keyboard?.aKey.isPressed ?? false) ||
				    (gamepad?.leftStick.left.isPressed ?? false))
					return EventKey.Left;

				if ((keyboard?.dKey.isPressed ?? false) ||
				    (gamepad?.leftStick.right.isPressed ?? false))
					return EventKey.Right;

				if ((keyboard?.eKey.isPressed ?? false) ||
				    (gamepad?.buttonEast.isPressed ?? false))
					return EventKey.Back;

				if ((keyboard?.rKey.isPressed ?? false) ||
				    (gamepad?.buttonNorth.isPressed ?? false))
					return EventKey.Reset;
			}
			else
			{
				bool modifier = keyboard?.leftShiftKey.isPressed ?? false;

				if (modifier)
				{
					if (keyboard?.aKey.isPressed ?? false)
						return EventKey.Left;

					if (keyboard?.dKey.isPressed ?? false)
						return EventKey.Right;

					if (keyboard?.rKey.isPressed ?? false)
						return EventKey.Reset;
				}
			}

			return EventKey.None;
		}
	}
}