using Unity.U2D.Physics;

namespace CQC.Game.Physics
{
    /// <summary>Physics Core definitions that match the defaults of the built-in Rigidbody2D and Collider2D.</summary>
    public static class PhysicsDefaults2D
    {
        public const float Friction = 0.4f;
        public const float Bounciness = 0f;
        public const float AngularDamping = 0.05f;

        /// <summary>The polygon skin that built-in 2D physics adds as its default contact offset.</summary>
        public const float PolygonRadius = 0.01f;

        public static PhysicsShapeDefinition ShapeDefinition
        {
            get
            {
                PhysicsShapeDefinition definition = PhysicsShapeDefinition.defaultDefinition;
                PhysicsShape.SurfaceMaterial surfaceMaterial = definition.surfaceMaterial;
                surfaceMaterial.friction = Friction;
                surfaceMaterial.bounciness = Bounciness;
                definition.surfaceMaterial = surfaceMaterial;
                definition.contactEvents = true;
                return definition;
            }
        }

        public static PhysicsBodyDefinition DynamicBodyDefinition
        {
            get
            {
                PhysicsBodyDefinition definition = PhysicsBodyDefinition.defaultDefinition;
                definition.type = PhysicsBody.BodyType.Dynamic;
                definition.gravityScale = 1f;
                definition.linearDamping = 0f;
                definition.angularDamping = AngularDamping;
                definition.transformWriteMode = PhysicsBody.TransformWriteMode.Current;
                definition.massOverride = PhysicsBody.MassOverride.Mass;
                PhysicsBody.MassConfiguration massConfiguration = definition.massConfiguration;
                massConfiguration.mass = 1f;
                definition.massConfiguration = massConfiguration;
                return definition;
            }
        }
    }
}
