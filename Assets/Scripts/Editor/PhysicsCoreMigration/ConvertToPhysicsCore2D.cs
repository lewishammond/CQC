using System.Collections.Generic;
using System.Linq;
using CQC.Game.Destruction;
using CQC.Game.Physics;
using Unity.U2D.Physics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CQC.Editor.PhysicsCoreMigration
{
    /// <summary>Replaces built-in Rigidbody2D and Collider2D components with Physics Core 2D poses and areas.</summary>
    public static class ConvertToPhysicsCore2D
    {
        private static readonly string[] k_ContentFolders = { "Assets/Prefabs", "Assets/Scenes" };

        private readonly struct InstanceBody
        {
            public readonly string ObjectPath;
            public readonly PhysicsBodyDefinition Definition;

            public InstanceBody(string objectPath, PhysicsBodyDefinition definition)
            {
                ObjectPath = objectPath;
                Definition = definition;
            }
        }

        [MenuItem("CQC/Tools/Physics Core 2D/Convert Project Content", priority = 550)]
        public static void ConvertProjectContent()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            string activeScenePath = SceneManager.GetActiveScene().path;
            string[] scenePaths = FindAssetPaths("t:Scene");
            string[] prefabPaths = FindAssetPaths("t:Prefab");

            Dictionary<string, List<InstanceBody>> instanceBodies = RecordPrefabInstanceBodies(scenePaths);
            int prefabCount = prefabPaths.Count(ConvertPrefab);
            int sceneCount = scenePaths.Count(path => ConvertScene(path, instanceBodies));
            AssetDatabase.SaveAssets();

            if (!string.IsNullOrEmpty(activeScenePath))
                EditorSceneManager.OpenScene(activeScenePath, OpenSceneMode.Single);

            Debug.Log($"Physics Core 2D conversion changed {prefabCount} prefabs and {sceneCount} scenes.");
        }

        /// <summary>Converts the components owned by this hierarchy and returns true if anything changed.</summary>
        public static bool ConvertHierarchy(GameObject root)
        {
            var replacements = new Dictionary<Object, Object>();

            foreach (Rigidbody2D rigidbody in root.GetComponentsInChildren<Rigidbody2D>(true))
            {
                if (PrefabUtility.IsPartOfPrefabInstance(rigidbody))
                    continue;

                PhysicsPose pose = GetOrAddComponent<PhysicsPose>(rigidbody.gameObject);
                pose.definition = ToBodyDefinition(rigidbody);
                replacements[rigidbody] = pose;
            }

            foreach (Collider2D collider in root.GetComponentsInChildren<Collider2D>(true))
            {
                if (PrefabUtility.IsPartOfPrefabInstance(collider))
                    continue;

                if (collider.GetComponentInParent<PhysicsPose>(true) == null)
                {
                    PhysicsPose staticPose = collider.gameObject.AddComponent<PhysicsPose>();
                    PhysicsBodyDefinition staticDefinition = PhysicsBodyDefinition.defaultDefinition;
                    staticDefinition.transformWriteMode = PhysicsBody.TransformWriteMode.Current;
                    staticPose.definition = staticDefinition;
                }

                PhysicsArea area = CreateArea(collider);
                if (area == null)
                {
                    Debug.LogWarning($"{collider.GetType().Name} on {collider.name} has no Physics Core 2D equivalent and was not converted.", collider);
                    continue;
                }

                replacements[collider] = area;
            }

            if (replacements.Count == 0)
                return false;

            RemapReferences(root, replacements);
            RouteContactCallbacks(replacements.Values.OfType<PhysicsArea>());

            foreach (Object replaced in replacements.Keys.OfType<Collider2D>().Concat<Object>(replacements.Keys.OfType<Rigidbody2D>()).ToArray())
                Object.DestroyImmediate(replaced, true);

            return true;
        }

        private static string[] FindAssetPaths(string filter)
        {
            return AssetDatabase.FindAssets(filter, k_ContentFolders)
                .Select(AssetDatabase.GUIDToAssetPath)
                .Distinct()
                .ToArray();
        }

        private static bool ConvertPrefab(string path)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (!ConvertHierarchy(root))
                    return false;

                PrefabUtility.SaveAsPrefabAsset(root, path);
                return true;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static Dictionary<string, List<InstanceBody>> RecordPrefabInstanceBodies(IEnumerable<string> scenePaths)
        {
            var recorded = new Dictionary<string, List<InstanceBody>>();
            foreach (string scenePath in scenePaths)
            {
                Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                var bodies = new List<InstanceBody>();
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    foreach (Rigidbody2D rigidbody in root.GetComponentsInChildren<Rigidbody2D>(true))
                    {
                        if (PrefabUtility.IsPartOfPrefabInstance(rigidbody))
                            bodies.Add(new InstanceBody(GetHierarchyPath(rigidbody.transform), ToBodyDefinition(rigidbody)));
                    }
                }

                if (bodies.Count > 0)
                    recorded.Add(scenePath, bodies);
            }

            return recorded;
        }

        private static bool ConvertScene(string scenePath, Dictionary<string, List<InstanceBody>> instanceBodies)
        {
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            bool changed = false;
            foreach (GameObject root in scene.GetRootGameObjects())
                changed |= ConvertHierarchy(root);

            if (instanceBodies.TryGetValue(scenePath, out List<InstanceBody> bodies))
            {
                foreach (InstanceBody body in bodies)
                    changed |= RestoreInstanceBody(scene, body);
            }

            if (changed)
                EditorSceneManager.SaveScene(scene);

            return changed;
        }

        private static bool RestoreInstanceBody(Scene scene, InstanceBody body)
        {
            GameObject target = FindByHierarchyPath(scene, body.ObjectPath);
            PhysicsPose pose = target != null ? target.GetComponent<PhysicsPose>() : null;
            if (pose == null)
            {
                Debug.LogWarning($"Could not restore the body settings of {body.ObjectPath} in {scene.path}.");
                return false;
            }

            if (pose.definition.Equals(body.Definition))
                return false;

            pose.definition = body.Definition;
            PrefabUtility.RecordPrefabInstancePropertyModifications(pose);
            return true;
        }

        private static PhysicsBodyDefinition ToBodyDefinition(Rigidbody2D rigidbody)
        {
            PhysicsBodyDefinition definition = PhysicsBodyDefinition.defaultDefinition;
            definition.type = rigidbody.bodyType switch
            {
                RigidbodyType2D.Dynamic => PhysicsBody.BodyType.Dynamic,
                RigidbodyType2D.Kinematic => PhysicsBody.BodyType.Kinematic,
                _ => PhysicsBody.BodyType.Static
            };
            definition.enabled = rigidbody.simulated;
            definition.gravityScale = rigidbody.gravityScale;
            definition.linearDamping = rigidbody.linearDamping;
            definition.angularDamping = rigidbody.angularDamping;
            definition.linearVelocity = rigidbody.linearVelocity;
            definition.angularVelocity = rigidbody.angularVelocity;
            definition.fastCollisionsAllowed = rigidbody.collisionDetectionMode == CollisionDetectionMode2D.Continuous;
            definition.sleepingAllowed = rigidbody.sleepMode != RigidbodySleepMode2D.NeverSleep;
            definition.awake = rigidbody.sleepMode != RigidbodySleepMode2D.StartAsleep;
            definition.transformWriteMode = rigidbody.interpolation switch
            {
                RigidbodyInterpolation2D.Interpolate => PhysicsBody.TransformWriteMode.Interpolate,
                RigidbodyInterpolation2D.Extrapolate => PhysicsBody.TransformWriteMode.Extrapolate,
                _ => PhysicsBody.TransformWriteMode.Current
            };
            definition.constraints = ToBodyConstraints(rigidbody.constraints);

            if (!rigidbody.useAutoMass)
            {
                PhysicsBody.MassConfiguration massConfiguration = definition.massConfiguration;
                massConfiguration.mass = rigidbody.mass;
                definition.massOverride = PhysicsBody.MassOverride.Mass;

                // Box2D v3 decomposes and skins polygons differently, so keep the inertia and center of mass that the game was tuned with.
                if (rigidbody.inertia > 0f)
                {
                    massConfiguration.rotationalInertia = rigidbody.inertia;
                    massConfiguration.center = rigidbody.centerOfMass;
                    definition.massOverride = PhysicsBody.MassOverride.All;
                }

                definition.massConfiguration = massConfiguration;
            }

            return definition;
        }

        private static PhysicsBody.BodyConstraints ToBodyConstraints(RigidbodyConstraints2D constraints)
        {
            PhysicsBody.BodyConstraints result = PhysicsBody.BodyConstraints.None;
            if ((constraints & RigidbodyConstraints2D.FreezePositionX) != 0)
                result |= PhysicsBody.BodyConstraints.PositionX;
            if ((constraints & RigidbodyConstraints2D.FreezePositionY) != 0)
                result |= PhysicsBody.BodyConstraints.PositionY;
            if ((constraints & RigidbodyConstraints2D.FreezeRotation) != 0)
                result |= PhysicsBody.BodyConstraints.Rotation;
            return result;
        }

        private static PhysicsArea CreateArea(Collider2D collider)
        {
            GameObject gameObject = collider.gameObject;
            Vector2 offset = collider.offset;
            PhysicsArea area;

            switch (collider)
            {
                case BoxCollider2D box:
                {
                    var polygon = gameObject.AddComponent<PhysicsAreaPolygon>();
                    polygon.geometry = PolygonGeometry.CreateBox(box.size, box.edgeRadius, new PhysicsTransform(offset));
                    area = polygon;
                    break;
                }
                case CircleCollider2D circle:
                {
                    var circleArea = gameObject.AddComponent<PhysicsAreaCircle>();
                    circleArea.geometry = CircleGeometry.Create(circle.radius, offset);
                    area = circleArea;
                    break;
                }
                case CapsuleCollider2D capsule:
                {
                    var capsuleArea = gameObject.AddComponent<PhysicsAreaCapsule>();
                    capsuleArea.geometry = ToCapsuleGeometry(capsule, offset);
                    area = capsuleArea;
                    break;
                }
                case PolygonCollider2D polygonCollider:
                    area = CreatePolygonArea(polygonCollider, offset);
                    break;
                case EdgeCollider2D edge when edge.pointCount == 2:
                {
                    var segment = gameObject.AddComponent<PhysicsAreaSegment>();
                    segment.geometry = SegmentGeometry.Create(edge.points[0] + offset, edge.points[1] + offset);
                    area = segment;
                    break;
                }
                default:
                    return null;
            }

            area.definition = ToShapeDefinition(collider);
            area.ApplyGeometry();
            return area;
        }

        private static CapsuleGeometry ToCapsuleGeometry(CapsuleCollider2D capsule, Vector2 offset)
        {
            bool vertical = capsule.direction == CapsuleDirection2D.Vertical;
            float radius = (vertical ? capsule.size.x : capsule.size.y) * 0.5f;
            float halfLength = Mathf.Max(0f, (vertical ? capsule.size.y : capsule.size.x) * 0.5f - radius);
            Vector2 axis = vertical ? Vector2.up * halfLength : Vector2.right * halfLength;
            return CapsuleGeometry.Create(offset - axis, offset + axis, radius);
        }

        private static PhysicsArea CreatePolygonArea(PolygonCollider2D collider, Vector2 offset)
        {
            var paths = new List<Vector2[]>();
            for (int i = 0; i < collider.pathCount; i++)
                paths.Add(collider.GetPath(i).Select(point => point + offset).ToArray());

            paths.RemoveAll(path => path.Length == 0);
            Bounds bounds = paths.Count > 0 ? GetBounds(paths) : default;
            if (paths.Count > 0 && Mathf.Min(bounds.size.x, bounds.size.y) <= 2f * PhysicsWorld.linearSlop)
            {
                var capsule = collider.gameObject.AddComponent<PhysicsAreaCapsule>();
                capsule.geometry = ToCapsuleGeometry(bounds, PhysicsDefaults2D.PolygonRadius);
                return capsule;
            }

            var outline = collider.gameObject.AddComponent<OutlineArea>();
            outline.ClearPaths();
            foreach (Vector2[] path in paths)
                outline.AddPath(path);
            return outline;
        }

        // Box2D v3 cannot build a hull thinner than its linear slop, so a thin outline becomes a capsule over the same skinned extent.
        private static CapsuleGeometry ToCapsuleGeometry(Bounds bounds, float skin)
        {
            Vector2 size = (Vector2)bounds.size + Vector2.one * (2f * skin);
            bool horizontal = size.x >= size.y;
            float radius = (horizontal ? size.y : size.x) * 0.5f;
            float halfLength = Mathf.Max(0f, (horizontal ? size.x : size.y) * 0.5f - radius);
            Vector2 axis = horizontal ? Vector2.right * halfLength : Vector2.up * halfLength;
            Vector2 center = bounds.center;
            return CapsuleGeometry.Create(center - axis, center + axis, radius);
        }

        private static Bounds GetBounds(List<Vector2[]> paths)
        {
            var bounds = new Bounds(paths[0][0], Vector3.zero);
            foreach (Vector2[] path in paths)
            {
                foreach (Vector2 point in path)
                    bounds.Encapsulate(point);
            }

            return bounds;
        }

        private static PhysicsShapeDefinition ToShapeDefinition(Collider2D collider)
        {
            PhysicsShapeDefinition definition = PhysicsDefaults2D.ShapeDefinition;
            definition.isTrigger = collider.isTrigger;
            definition.density = collider.density;

            Rigidbody2D rigidbody = collider.GetComponentInParent<Rigidbody2D>(true);
            PhysicsMaterial2D material = collider.sharedMaterial != null ? collider.sharedMaterial
                : rigidbody != null ? rigidbody.sharedMaterial
                : null;
            if (material != null)
            {
                PhysicsShape.SurfaceMaterial surfaceMaterial = definition.surfaceMaterial;
                surfaceMaterial.friction = material.friction;
                surfaceMaterial.bounciness = material.bounciness;
                definition.surfaceMaterial = surfaceMaterial;
            }

            return definition;
        }

        private static void RemapReferences(GameObject root, Dictionary<Object, Object> replacements)
        {
            foreach (MonoBehaviour behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (behaviour == null || behaviour is PhysicsPose || behaviour is PhysicsArea || PrefabUtility.IsPartOfPrefabInstance(behaviour))
                    continue;

                var serializedObject = new SerializedObject(behaviour);
                SerializedProperty property = serializedObject.GetIterator();
                while (property.Next(true))
                {
                    if (property.propertyType != SerializedPropertyType.ObjectReference)
                        continue;

                    if (property.objectReferenceValue != null && replacements.TryGetValue(property.objectReferenceValue, out Object replacement))
                        property.objectReferenceValue = replacement;
                    else if (property.objectReferenceValue == null)
                        property.objectReferenceValue = FindPhysicsComponent(behaviour, property.type);
                }

                serializedObject.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static Object FindPhysicsComponent(MonoBehaviour behaviour, string propertyType)
        {
            if (propertyType == "PPtr<$PhysicsPose>")
                return behaviour.GetComponentInParent<PhysicsPose>(true);

            if (propertyType.StartsWith("PPtr<$PhysicsArea"))
                return behaviour.GetComponentInChildren<PhysicsArea>(true);

            return null;
        }

        private static void RouteContactCallbacks(IEnumerable<PhysicsArea> areas)
        {
            foreach (PhysicsArea area in areas)
            {
                MonoBehaviour target = area.GetComponentsInParent<MonoBehaviour>(true)
                    .FirstOrDefault(behaviour => behaviour is PhysicsAreaCallbacks.IContactCallback && behaviour is not PhysicsArea);
                if (target == null)
                    continue;

                area.callbackSource = PhysicsArea.CallbackSourceType.Area;
                area.callbackTarget = target;
            }
        }

        private static T GetOrAddComponent<T>(GameObject gameObject) where T : Component
        {
            return gameObject.TryGetComponent(out T component) ? component : gameObject.AddComponent<T>();
        }

        private static string GetHierarchyPath(Transform transform)
        {
            var names = new Stack<string>();
            for (Transform current = transform; current != null; current = current.parent)
                names.Push($"{current.name}#{current.GetSiblingIndex()}");
            return string.Join("/", names);
        }

        private static GameObject FindByHierarchyPath(Scene scene, string path)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                Transform found = FindByHierarchyPath(root.transform, path);
                if (found != null)
                    return found.gameObject;
            }

            return null;
        }

        private static Transform FindByHierarchyPath(Transform transform, string path)
        {
            string current = $"{transform.name}#{transform.GetSiblingIndex()}";
            if (path == current)
                return transform;

            if (!path.StartsWith(current + "/"))
                return null;

            string remainder = path.Substring(current.Length + 1);
            foreach (Transform child in transform)
            {
                Transform found = FindByHierarchyPath(child, remainder);
                if (found != null)
                    return found;
            }

            return null;
        }
    }
}
