/* Copyright (c) 2024 dr. ext (Vladimir Sigalkin) */

#if UNITY_6000_5_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif

namespace extDebug.Menu
{
	public enum EventTag
	{
		None,			// -
		OpenBranch,		// Menu open
		CloseBranch,	// Menu closed
		Repaint,		// Repaint item
		Input			// Process input
	}

	public enum EventKey
	{
		None,		// -
		ToggleMenu, // Key menu toggled
		Up,			// Key up
		Down,		// Key down
		Left,		// Key left
		Right,		// Key right
		Back,		// Key back
		Reset		// Key reset value
	}

	public partial class EventArgs
	{
		#region Static Public Methods

#if UNITY_6000_5_OR_NEWER
		[AutoStaticsCleanup] public static EventArgs OpenBranch => new EventArgs { Tag = EventTag.OpenBranch };

		[AutoStaticsCleanup] public static EventArgs CloseBranch => new EventArgs { Tag = EventTag.CloseBranch };

		[AutoStaticsCleanup] public static EventArgs Repaint => new EventArgs { Tag = EventTag.Repaint };
#endif

		#endregion

		#region Public Vars

		public EventTag Tag;

		public EventKey Key;

		public bool IsShift;

		#endregion
	}

	public interface IDMInput
	{
		#region Methods

		EventKey GetKey(bool isVisible, out bool shift);

		#endregion
	}
}