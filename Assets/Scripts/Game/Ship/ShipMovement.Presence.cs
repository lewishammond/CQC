using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>
    /// Physical presence from the movement profile: collision mass, bounce and wall friction. These only change how the
    /// ship meets the world (walls, other ships, impacts); handling stays purely stat-driven.
    /// </summary>
    public partial class ShipMovement
    {
        private bool m_HasAuthoredMass;
        private PhysicsBody.MassConfiguration m_AuthoredMass;
        private PhysicsArea[] m_Areas;
        private ShipMovementProfile m_SubscribedProfile;

        private void OnEnable()
        {
            SubscribeToProfile();
            ShipRegistry.Register(this);
        }

        private void OnDisable()
        {
            ShipRegistry.Unregister(this);

            if (m_SubscribedProfile != null)
                m_SubscribedProfile.Changed -= ApplyPresence;
            m_SubscribedProfile = null;
        }

        private void Start()
        {
            ApplyPresence();
        }

        // Live tuning: editing the profile in Play Mode re-applies mass and surface settings immediately.
        private void SubscribeToProfile()
        {
            if (m_SubscribedProfile == movementProfile)
                return;
            if (m_SubscribedProfile != null)
                m_SubscribedProfile.Changed -= ApplyPresence;
            m_SubscribedProfile = movementProfile;
            if (m_SubscribedProfile != null)
                m_SubscribedProfile.Changed += ApplyPresence;
        }

        /// <summary>Pushes the profile's collision mass, bounciness and wall friction onto the body and its colliders.</summary>
        internal void ApplyPresence()
        {
            if (this == null || movementProfile == null)
                return;

            PhysicsBody body = Body;
            if (body.isValid)
            {
                if (!m_HasAuthoredMass)
                {
                    m_AuthoredMass = body.massConfiguration;
                    m_HasAuthoredMass = true;
                }

                // Scale inertia with mass so heavier hulls also resist being spun by impacts.
                PhysicsBody.MassConfiguration mass = m_AuthoredMass;
                mass.mass = m_AuthoredMass.mass * movementProfile.collisionMassScale;
                mass.rotationalInertia = m_AuthoredMass.rotationalInertia * movementProfile.collisionMassScale;
                body.massConfiguration = mass;
            }

            m_Areas ??= GetComponentsInChildren<PhysicsArea>(true);
            foreach (PhysicsArea area in m_Areas)
            {
                if (area == null)
                    continue;

                PhysicsShapeDefinition definition = area.definition;
                if (definition.isTrigger)
                    continue;

                PhysicsShape.SurfaceMaterial material = definition.surfaceMaterial;
                material.bounciness = movementProfile.bounciness;
                material.friction = movementProfile.wallFriction;
                definition.surfaceMaterial = material;
                area.definition = definition;
                area.ApplyDefinition();
            }
        }
    }
}
