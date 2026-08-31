using UnityEditor;
using UnityEngine;

namespace CQC.Game.ParticleSim.Editor
{
    [CustomEditor(typeof(Spawner))]
    [CanEditMultipleObjects]
    public sealed class SpawnerEditor : UnityEditor.Editor
    {
        private SerializedProperty m_ParticlePrefab;
        private SerializedProperty m_ParticleMaterial;
        private SerializedProperty m_PlayOnEnable;
        private SerializedProperty m_Loop;
        private SerializedProperty m_Duration;
        private SerializedProperty m_EmissionRate;
        private SerializedProperty m_BurstCount;
        private SerializedProperty m_SpawnShape;
        private SerializedProperty m_SpawnRadius;
        private SerializedProperty m_SpawnBoxSize;
        private SerializedProperty m_SpawnFromEdge;
        private SerializedProperty m_DirectionShape;
        private SerializedProperty m_DirectionAngle;
        private SerializedProperty m_ConeAngle;
        private SerializedProperty m_Speed;
        private SerializedProperty m_Lifetime;
        private SerializedProperty m_Size;
        private SerializedProperty m_StartColour;
        private SerializedProperty m_Rotation;
        private SerializedProperty m_AngularVelocity;
        private SerializedProperty m_SpeedOverLifetime;
        private SerializedProperty m_SizeOverLifetime;
        private SerializedProperty m_AlphaOverLifetime;
        private SerializedProperty m_ColourOverLifetime;
        private SerializedProperty m_EnableCollisions;
        private SerializedProperty m_CollisionMask;
        private SerializedProperty m_ParticleRadius;
        private SerializedProperty m_Bounciness;
        private SerializedProperty m_CollisionSkin;
        private SerializedProperty m_CollisionWorldRefreshInterval;

        private void OnEnable()
        {
            m_ParticlePrefab = Find("particlePrefab");
            m_ParticleMaterial = Find("particleMaterial");
            m_PlayOnEnable = Find("playOnEnable");
            m_Loop = Find("loop");
            m_Duration = Find("duration");
            m_EmissionRate = Find("emissionRate");
            m_BurstCount = Find("burstCount");
            m_SpawnShape = Find("spawnShape");
            m_SpawnRadius = Find("spawnRadius");
            m_SpawnBoxSize = Find("spawnBoxSize");
            m_SpawnFromEdge = Find("spawnFromEdge");
            m_DirectionShape = Find("directionShape");
            m_DirectionAngle = Find("directionAngle");
            m_ConeAngle = Find("coneAngle");
            m_Speed = Find("speed");
            m_Lifetime = Find("lifetime");
            m_Size = Find("size");
            m_StartColour = Find("startColour");
            m_Rotation = Find("rotation");
            m_AngularVelocity = Find("angularVelocity");
            m_SpeedOverLifetime = Find("speedOverLifetime");
            m_SizeOverLifetime = Find("sizeOverLifetime");
            m_AlphaOverLifetime = Find("alphaOverLifetime");
            m_ColourOverLifetime = Find("colourOverLifetime");
            m_EnableCollisions = Find("enableCollisions");
            m_CollisionMask = Find("collisionMask");
            m_ParticleRadius = Find("particleRadius");
            m_Bounciness = Find("bounciness");
            m_CollisionSkin = Find("collisionSkin");
            m_CollisionWorldRefreshInterval = Find("collisionWorldRefreshInterval");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            DrawHeading("Pool");
            EditorGUILayout.PropertyField(m_ParticlePrefab);
            EditorGUILayout.PropertyField(m_ParticleMaterial);
            var particlePrefabGuid = m_ParticlePrefab.FindPropertyRelative("m_AssetGUID");
            if (particlePrefabGuid == null || string.IsNullOrEmpty(particlePrefabGuid.stringValue))
                EditorGUILayout.HelpBox("Assign the same Addressable particle prefab registered with PrefabPoolManager.", MessageType.Info);
            if (m_ParticleMaterial.objectReferenceValue == null)
                EditorGUILayout.HelpBox("Assign the shared CQC SRP Batcher particle material. A runtime fallback is available, but an asset reference prevents shader stripping.", MessageType.Warning);

            DrawHeading("Emission");
            EditorGUILayout.PropertyField(m_PlayOnEnable);
            EditorGUILayout.PropertyField(m_Loop);
            if (!m_Loop.boolValue)
                EditorGUILayout.PropertyField(m_Duration);
            EditorGUILayout.PropertyField(m_EmissionRate);
            EditorGUILayout.PropertyField(m_BurstCount);
            EditorGUILayout.HelpBox("Pool-owned spawners return automatically after emission stops and their final particle dies.", MessageType.None);

            DrawHeading("Spawn Area");
            EditorGUILayout.PropertyField(m_SpawnShape, new GUIContent("Shape"));
            var spawnShape = (Spawner.SpawnShape)m_SpawnShape.enumValueIndex;
            if (spawnShape == Spawner.SpawnShape.Circle)
            {
                EditorGUILayout.PropertyField(m_SpawnRadius, new GUIContent("Radius"));
                EditorGUILayout.PropertyField(m_SpawnFromEdge, new GUIContent("From Edge"));
            }
            else if (spawnShape == Spawner.SpawnShape.Box)
            {
                EditorGUILayout.PropertyField(m_SpawnBoxSize, new GUIContent("Size"));
                EditorGUILayout.PropertyField(m_SpawnFromEdge, new GUIContent("From Edge"));
            }

            DrawHeading("Direction");
            EditorGUILayout.PropertyField(m_DirectionShape, new GUIContent("Shape"));
            var direction = (Spawner.DirectionShape)m_DirectionShape.enumValueIndex;
            if (direction != Spawner.DirectionShape.Circle)
                EditorGUILayout.PropertyField(m_DirectionAngle, new GUIContent("Heading"));
            if (direction == Spawner.DirectionShape.Cone)
                EditorGUILayout.PropertyField(m_ConeAngle, new GUIContent("Cone Angle"));

            DrawHeading("Initial Particle");
            DrawMinMax(m_Speed, "Speed");
            DrawMinMax(m_Lifetime, "Lifetime");
            DrawMinMax(m_Size, "Size");
            EditorGUILayout.PropertyField(m_StartColour, new GUIContent("Start Colour"));
            DrawMinMax(m_Rotation, "Rotation");
            DrawMinMax(m_AngularVelocity, "Angular Velocity");

            DrawHeading("Over Lifetime");
            EditorGUILayout.PropertyField(m_SpeedOverLifetime);
            EditorGUILayout.PropertyField(m_SizeOverLifetime);
            EditorGUILayout.PropertyField(m_AlphaOverLifetime);
            EditorGUILayout.PropertyField(m_ColourOverLifetime);

            DrawHeading("2D Collisions");
            EditorGUILayout.PropertyField(m_EnableCollisions, new GUIContent("Enable Collisions"));
            if (m_EnableCollisions.boolValue)
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(m_CollisionMask);
                EditorGUILayout.PropertyField(m_ParticleRadius);
                EditorGUILayout.PropertyField(m_Bounciness);
                EditorGUILayout.PropertyField(m_CollisionSkin);
                EditorGUILayout.PropertyField(m_CollisionWorldRefreshInterval, new GUIContent("World Refresh Interval"));
                EditorGUILayout.HelpBox("Collider discovery is amortized. Unity physics shapes are snapshotted every FixedUpdate, then continuous circle, capsule, edge, and polygon sweeps run inside the Burst transform job.", MessageType.None);
                EditorGUI.indentLevel--;
            }

            serializedObject.ApplyModifiedProperties();

            if (Application.isPlaying && targets.Length == 1)
                DrawRuntimeControls((Spawner)target);
        }

        private static void DrawRuntimeControls(Spawner spawner)
        {
            DrawHeading("Runtime");
            EditorGUILayout.LabelField("Active Particles", spawner.ActiveParticleCount.ToString());
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(spawner.IsPlaying ? "Restart" : "Spawn"))
                    spawner.Spawn();
                if (GUILayout.Button("Stop"))
                    spawner.Stop();
                if (GUILayout.Button("Stop & Clear"))
                    spawner.Stop(true);
                if (GUILayout.Button("Emit Burst"))
                    spawner.Emit(Mathf.Max(1, spawner.BurstCount));
            }
            SceneView.RepaintAll();
            EditorApplication.QueuePlayerLoopUpdate();
        }

        private void OnSceneGUI()
        {
            if (target is not Spawner spawner)
                return;

            var origin = spawner.transform.position;
            var guideLength = Mathf.Max(HandleUtility.GetHandleSize(origin) * 1.5f, 0.75f);
            var heading = spawner.transform.eulerAngles.z + spawner.DirectionAngle;

            using (new Handles.DrawingScope(new Color(1f, 0.75f, 0.15f, 0.95f)))
            {
                switch (spawner.EmissionDirection)
                {
                    case Spawner.DirectionShape.Line:
                        DrawDirectionArrow(origin, heading, guideLength);
                        Handles.Label(origin + Direction(heading) * (guideLength + 0.08f), "Particle direction");
                        break;

                    case Spawner.DirectionShape.Cone:
                    {
                        var halfAngle = spawner.ConeAngle * 0.5f;
                        var startAngle = heading - halfAngle;
                        Handles.DrawWireArc(origin, Vector3.forward, Direction(startAngle), spawner.ConeAngle, guideLength);
                        DrawDirectionArrow(origin, heading, guideLength);
                        Handles.DrawDottedLine(origin, origin + Direction(startAngle) * guideLength, 4f);
                        Handles.DrawDottedLine(origin, origin + Direction(heading + halfAngle) * guideLength, 4f);
                        Handles.Label(origin + Direction(heading) * (guideLength + 0.08f),
                            $"Particle cone ({spawner.ConeAngle:0.#}°)");
                        break;
                    }

                    default:
                        Handles.DrawWireDisc(origin, Vector3.forward, guideLength);
                        DrawDirectionArrow(origin, 0f, guideLength);
                        DrawDirectionArrow(origin, 90f, guideLength);
                        DrawDirectionArrow(origin, 180f, guideLength);
                        DrawDirectionArrow(origin, 270f, guideLength);
                        Handles.Label(origin + Vector3.up * (guideLength + 0.08f), "Particle directions (360°)");
                        break;
                }
            }
        }

        private static void DrawDirectionArrow(Vector3 origin, float angleDegrees, float length)
        {
            var direction = Direction(angleDegrees);
            var tip = origin + direction * length;
            var headLength = Mathf.Min(length * 0.25f, HandleUtility.GetHandleSize(origin) * 0.35f);
            var left = Direction(angleDegrees + 150f);
            var right = Direction(angleDegrees - 150f);

            Handles.DrawAAPolyLine(3f, origin, tip);
            Handles.DrawAAPolyLine(3f, tip, tip + left * headLength);
            Handles.DrawAAPolyLine(3f, tip, tip + right * headLength);
        }

        private static Vector3 Direction(float angleDegrees)
        {
            var radians = angleDegrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(radians), Mathf.Sin(radians), 0f);
        }

        private static void DrawMinMax(SerializedProperty property, string label)
        {
            EditorGUILayout.PropertyField(property, new GUIContent(label));
        }

        private static void DrawHeading(string label)
        {
            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField(label, EditorStyles.boldLabel);
        }

        private SerializedProperty Find(string propertyName)
        {
            return serializedObject.FindProperty(propertyName);
        }
    }
}
