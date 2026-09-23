using Unity.Scripting.LifecycleManagement;
using Unity.U2D.Physics;

namespace CQC.Game.Physics
{
    [AutoStaticsCleanup]
    public static partial class PhysicsContactGroups
    {
        private static int s_LastGroup;

        /// <summary>Creates a negative contact group: shapes that share it never produce contacts with each other.</summary>
        public static int CreateNoContactGroup() => --s_LastGroup;

        public static void SetGroup(PhysicsArea area, int group)
        {
            PhysicsShapeDefinition definition = area.definition;
            PhysicsShape.ContactFilter contactFilter = definition.contactFilter;
            contactFilter.groupIndex = group;
            definition.contactFilter = contactFilter;
            area.definition = definition;
            area.ApplyDefinition();
        }
    }
}
