using System.Collections.Generic;
using System.Reflection;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Jobs;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace PixelLight.HeightLit2D
{
    // Feeds Point lights (including spot cones) to PixelHeightLighting.hlsl so height-lit sprites can shadow themselves.
    // Per frame the main thread only schedules two Burst jobs and uploads one buffer; the shader projects the
    // world-space lights with each camera's own matrices, so split-screen views cost one SetGlobalVector each.
    [ExecuteAlways]
    public class HeightShadowLights2D : MonoBehaviour
    {
        // Must match HEIGHT_SHADOW_MAX_LIGHTS and HEIGHT_SHADOW_MAX_CAMERAS in PixelHeightLighting.hlsl.
        public const int MaxLightsPerCamera = 16;
        const int MaxCameras = 4;
        const int EntriesPerLight = 3;
        const int EntriesPerCamera = MaxLightsPerCamera * EntriesPerLight;
        const int InlineLightLimit = 64;

        static readonly int BufferId = Shader.PropertyToID("_HeightShadowLightBuffer");
        static readonly int CameraId = Shader.PropertyToID("_HeightShadowCamera");
        static readonly int ParamsId = Shader.PropertyToID("_HeightShadowParams");
        static readonly int AmbientId = Shader.PropertyToID("_HeightShadowAmbient");
        static readonly int CavityId = Shader.PropertyToID("_HeightShadowCavity");
        static readonly ProfilerMarker ScheduleMarker = new ProfilerMarker("HeightShadowLights2D.Schedule");
        static readonly ProfilerMarker UploadMarker = new ProfilerMarker("HeightShadowLights2D.Upload");
        static readonly HashSet<HeightShadowLights2D> Instances = new HashSet<HeightShadowLights2D>();
        static List<Light2D> s_EnabledLights;
        static bool s_EnabledLightsLookedUp;

        [Tooltip("Point lights that cast height shadows. Empty = every Point light in the scene. Each camera uses its 16 nearest.")]
        [SerializeField] List<Light2D> m_Lights = new List<Light2D>();
        [Tooltip("Global light that stays unshadowed. Empty = the first active global light in the scene.")]
        [SerializeField] Light2D m_GlobalLight;
        [Tooltip("Re-read light intensity, colour, radius and normal map distance every frame. Off = only on RefreshLights(). Always on in Edit Mode.")]
        [SerializeField] bool m_LivePropertyUpdates;
        [Tooltip("How much of a blocked point light is removed. The global light is never shadowed.")]
        [SerializeField, Range(0f, 1f)] float m_Strength = 1f;
        [Tooltip("How far (in height-map texels) terrain must rise above the light ray to fully block it. Higher = softer shadow edges.")]
        [SerializeField, Range(0.05f, 4f)] float m_Penumbra = 1f;

        [Header("Cavity")]
        [Tooltip("How much grooves and craters darken from the light their walls block, whichever side the light is on.")]
        [SerializeField, Range(0f, 1f)] float m_CavityStrength = 1f;
        [Tooltip("How far around each texel (in height-map texels) to look for surrounding walls. Roughly the groove width.")]
        [SerializeField, Range(1f, 6f)] float m_CavityRadius = 3f;
        [Tooltip("How deep (in height-map texels) a hollow must be to go fully dark.")]
        [SerializeField, Range(0.25f, 6f)] float m_CavityDepth = 1.5f;

        readonly List<Light2D> m_Active = new List<Light2D>();
        readonly Camera[] m_Cameras = new Camera[MaxCameras];
        Camera[] m_CameraScratch = new Camera[MaxCameras];
        CommandBuffer m_Cmd;
        readonly Vector4[] m_Upload = new Vector4[MaxCameras * EntriesPerCamera];
        TransformAccessArray m_Transforms;
        NativeArray<float3> m_Positions;
        NativeArray<float4> m_Properties; // brightness, range, normal map distance
        NativeArray<float2> m_Cones;      // cos of half outer / inner spot angle; below -1 = no cone
        NativeArray<float2> m_Directions; // light up axis (spot direction), world xy
        NativeArray<float4> m_Views;
        NativeArray<float4> m_Packed;
        NativeArray<int> m_Counts;
        JobHandle m_Handle;
        bool m_Scheduled;
        bool m_Dirty = true;
        int m_CameraCount;
        Vector4 m_Ambient;
        Light2D m_Global;
        bool[] m_Enabled = new bool[0];
        readonly HashSet<Light2D> m_Known = new HashSet<Light2D>();
        int m_SeenEnabledCount = -1;

        // Call after spawning or destroying lights at runtime, or after changing their properties with live updates off.
        public static void RefreshLights()
        {
            foreach (var instance in Instances)
                instance.m_Dirty = true;
        }

        void OnEnable()
        {
            Instances.Add(this);
            m_Dirty = true;
            m_Cmd = new CommandBuffer { name = "Height Shadow Lights" };
            m_Views = new NativeArray<float4>(MaxCameras, Allocator.Persistent);
            m_Packed = new NativeArray<float4>(MaxCameras * EntriesPerCamera, Allocator.Persistent);
            m_Counts = new NativeArray<int>(MaxCameras, Allocator.Persistent);
            Shader.SetGlobalVector(CameraId, Vector4.zero);

            SceneManager.sceneLoaded += OnSceneLoaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
            RenderPipelineManager.beginContextRendering += OnBeginContext;
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.hierarchyChanged += RefreshLights;
#endif
        }

        void OnDisable()
        {
            Instances.Remove(this);
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            RenderPipelineManager.beginContextRendering -= OnBeginContext;
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.hierarchyChanged -= RefreshLights;
#endif

            m_Handle.Complete();
            m_Scheduled = false;
            Shader.SetGlobalVector(CameraId, Vector4.zero);
            Shader.SetGlobalVector(CavityId, Vector4.zero);
            DisposeLightArrays();
            if (m_Views.IsCreated) m_Views.Dispose();
            if (m_Packed.IsCreated) m_Packed.Dispose();
            if (m_Counts.IsCreated) m_Counts.Dispose();
            m_Cmd?.Release();
            m_Cmd = null;
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode) => m_Dirty = true;
        void OnSceneUnloaded(Scene scene) => m_Dirty = true;
        void OnValidate() => m_Dirty = true;

        void LateUpdate()
        {
            using (ScheduleMarker.Auto())
            {
                m_Handle.Complete();
                if (!m_Dirty)
                    DetectNewLights();
                if (m_Dirty)
                    RebuildLights();
                else if (m_LivePropertyUpdates || !Application.isPlaying)
                    ReadLightProperties();
                else
                    SyncEnabledStates();
                m_Ambient = m_Global != null && m_Global.isActiveAndEnabled
                    ? (Vector4)(m_Global.color.linear * m_Global.intensity)
                    : Vector4.zero;

                m_CameraCount = GatherCameras();
                if (m_Active.Count == 0 || m_CameraCount == 0)
                {
                    m_Scheduled = false;
                    m_CameraCount = 0;
                    Shader.SetGlobalVector(CameraId, Vector4.zero);
                    return;
                }

                var select = new SelectLightsJob
                {
                    Positions = m_Positions,
                    Directions = m_Directions,
                    Cones = m_Cones,
                    Properties = m_Properties,
                    Views = m_Views,
                    CameraCount = m_CameraCount,
                    Packed = m_Packed,
                    Counts = m_Counts,
                };

                // A handful of lights is cheaper to do inline (still Burst) than to hand to worker threads and wait on.
                if (m_Active.Count <= InlineLightLimit)
                {
                    for (var i = 0; i < m_Active.Count; i++)
                    {
                        var t = m_Active[i] != null ? m_Active[i].transform : null;
                        m_Positions[i] = t != null ? (float3)t.position : new float3(float.MaxValue);
                        m_Directions[i] = t != null ? ((float3)t.up).xy : float2.zero;
                    }
                    select.Run();
                    m_Handle = default;
                }
                else
                {
                    var gather = new GatherPositionsJob { Positions = m_Positions, Directions = m_Directions }.ScheduleReadOnly(m_Transforms, 32);
                    m_Handle = select.Schedule(gather);
                    JobHandle.ScheduleBatchedJobs();
                }
                m_Scheduled = true;
            }
        }

        // Once per frame, before any camera renders: finish the jobs and upload every camera's lights in one go.
        // With nothing new scheduled (Edit Mode repaints) the last upload stays valid.
        void OnBeginContext(ScriptableRenderContext context, List<Camera> cameras)
        {
            // Edit Mode repaints do not always run LateUpdate, so refresh here to never draw stale lights.
            if (!m_Scheduled && !Application.isPlaying)
                LateUpdate();
            if (!m_Scheduled)
                return;

            using (UploadMarker.Auto())
            {
                m_Handle.Complete();
                m_Scheduled = false;
                // Straight memory copy: float4 and Vector4 share a layout.
                NativeArray<Vector4>.Copy(m_Packed.Reinterpret<Vector4>(), m_Upload, m_CameraCount * EntriesPerCamera);
                Shader.SetGlobalVectorArray(BufferId, m_Upload);
                Shader.SetGlobalVector(ParamsId, new Vector4(0f, 0f, m_Penumbra, m_Strength));
                Shader.SetGlobalVector(AmbientId, m_Ambient);
                Shader.SetGlobalVector(CavityId, new Vector4(m_CavityStrength, m_CavityRadius, m_CavityDepth, 0f));
                Shader.SetGlobalVector(CameraId, new Vector4(0f, m_Counts[0], 0f, 0f));
            }
        }

        // Only split screen needs this: point the camera at its own slice of the buffer.
        void OnBeginCamera(ScriptableRenderContext context, Camera camera)
        {
            if (m_CameraCount <= 1)
                return;

            var slot = 0;
            for (var i = 0; i < m_CameraCount; i++)
            {
                if (m_Cameras[i] == camera)
                {
                    slot = i;
                    break;
                }
            }
            m_Cmd.SetGlobalVector(CameraId, new Vector4(slot * EntriesPerCamera, m_Counts[slot], 0f, 0f));
            context.ExecuteCommandBuffer(m_Cmd);
            m_Cmd.Clear();
        }

        int GatherCameras()
        {
            var total = Camera.allCamerasCount;
            if (m_CameraScratch.Length < total)
                m_CameraScratch = new Camera[total];
            total = Camera.GetAllCameras(m_CameraScratch);

            var count = 0;
            for (var i = 0; i < total && count < MaxCameras; i++)
            {
                var camera = m_CameraScratch[i];
                var position = camera.transform.position;
                var viewRadius = camera.orthographic
                    ? camera.orthographicSize * math.sqrt(1f + camera.aspect * camera.aspect)
                    : float.MaxValue;
                m_Cameras[count] = camera;
                m_Views[count] = new float4(position.x, position.y, viewRadius, 0f);
                count++;
            }

            // Scene view and other cameras not in the list fall back to slot 0.
            if (count == 0 && Camera.main != null)
            {
                var position = Camera.main.transform.position;
                m_Cameras[0] = Camera.main;
                m_Views[0] = new float4(position.x, position.y, float.MaxValue, 0f);
                count = 1;
            }
            return count;
        }

        // URP keeps every enabled Light2D in an internal list. Watching its count lets lights spawned at runtime
        // (pooled explosions, muzzle flashes) cast height shadows with no component of their own. Only a count change
        // triggers a scan, and only a light this component has never seen triggers a rebuild.
        void DetectNewLights()
        {
            var enabledLights = EnabledLights();
            if (enabledLights == null || enabledLights.Count == m_SeenEnabledCount)
                return;
            m_SeenEnabledCount = enabledLights.Count;

            var watchPoints = m_Lights.Count == 0;
            var watchGlobal = m_GlobalLight == null && m_Global == null;
            if (!watchPoints && !watchGlobal)
                return;

            for (var i = 0; i < enabledLights.Count; i++)
            {
                var light = enabledLights[i];
                if (light == null)
                    continue;
                var lightType = light.lightType;
                if ((watchPoints && lightType == Light2D.LightType.Point && !m_Known.Contains(light)) ||
                    (watchGlobal && lightType == Light2D.LightType.Global))
                {
                    m_Dirty = true;
                    return;
                }
            }
        }

        static List<Light2D> EnabledLights()
        {
            if (s_EnabledLightsLookedUp)
                return s_EnabledLights;
            s_EnabledLightsLookedUp = true;

            var manager = typeof(Light2D).Assembly.GetType("UnityEngine.Rendering.Universal.Light2DManager");
            var field = manager?.GetField("s_Lights", BindingFlags.Static | BindingFlags.NonPublic);
            s_EnabledLights = field?.GetValue(null) as List<Light2D>;
            if (s_EnabledLights == null)
                Debug.LogWarning("HeightShadowLights2D: URP's Light2D registry was not found, so lights spawned at runtime " +
                    "need HeightShadowLights2D.RefreshLights().");
            return s_EnabledLights;
        }

        void RebuildLights()
        {
            m_Dirty = false;
            m_Active.Clear();
            var sceneLights = m_Lights.Count == 0 || m_GlobalLight == null
                ? FindObjectsByType<Light2D>(FindObjectsInactive.Include)
                : null;

            // Disabled lights are kept (with zero brightness) so switching them back on needs no rebuild.
            foreach (var light in m_Lights.Count > 0 ? (IEnumerable<Light2D>)m_Lights : sceneLights)
            {
                if (light != null && light.lightType == Light2D.LightType.Point)
                    m_Active.Add(light);
            }

            var global = m_GlobalLight;
            // Keep the ambient light already in use; FindObjectsByType order is arbitrary, so a rescan could swap it for a newly spawned one.
            if (global == null && m_Global != null && m_Global.isActiveAndEnabled && m_Global.lightType == Light2D.LightType.Global)
                global = m_Global;
            if (global == null && sceneLights != null)
            {
                foreach (var light in sceneLights)
                {
                    if (light.lightType == Light2D.LightType.Global && (global == null || light.isActiveAndEnabled))
                    {
                        global = light;
                        break;
                    }
                }
            }
            m_Global = global;
            m_Known.Clear();
            m_Known.UnionWith(m_Active);
            m_SeenEnabledCount = -1;

            DisposeLightArrays();
            var transforms = new Transform[m_Active.Count];
            for (var i = 0; i < transforms.Length; i++)
                transforms[i] = m_Active[i].transform;
            m_Transforms = new TransformAccessArray(transforms);
            m_Positions = new NativeArray<float3>(m_Active.Count, Allocator.Persistent);
            m_Properties = new NativeArray<float4>(m_Active.Count, Allocator.Persistent);
            m_Cones = new NativeArray<float2>(m_Active.Count, Allocator.Persistent);
            m_Directions = new NativeArray<float2>(m_Active.Count, Allocator.Persistent);
            m_Enabled = new bool[m_Active.Count];
            ReadLightProperties();
        }

        // Light2D state is managed, so these loops have to stay on the main thread.
        void ReadLightProperties()
        {
            for (var i = 0; i < m_Active.Count; i++)
                ReadLightProperties(i);
        }

        void ReadLightProperties(int i)
        {
            var light = m_Active[i];
            var enabled = light != null && light.isActiveAndEnabled;
            m_Enabled[i] = enabled;
            if (!enabled)
            {
                m_Properties[i] = float4.zero;
                return;
            }
            var color = light.color;
            var brightness = light.intensity * math.max(color.r, math.max(color.g, color.b));
            m_Properties[i] = new float4(brightness, light.pointLightOuterRadius, light.normalMapDistance, 0f);

            // A Point light with angles below 360 is a spot; URP's angles are the full cone.
            var isSpot = light.pointLightOuterAngle < 360f;
            m_Cones[i] = isSpot
                ? new float2(math.cos(math.radians(light.pointLightOuterAngle * 0.5f)), math.cos(math.radians(light.pointLightInnerAngle * 0.5f)))
                : new float2(-2f, -1.5f);
        }

        // Enabling or disabling a light raises no hierarchy event, so poll it; properties are only re-read on a change.
        void SyncEnabledStates()
        {
            for (var i = 0; i < m_Active.Count; i++)
            {
                var light = m_Active[i];
                if ((light != null && light.isActiveAndEnabled) != m_Enabled[i])
                    ReadLightProperties(i);
            }
        }

        void DisposeLightArrays()
        {
            if (m_Transforms.isCreated) m_Transforms.Dispose();
            if (m_Positions.IsCreated) m_Positions.Dispose();
            if (m_Properties.IsCreated) m_Properties.Dispose();
            if (m_Cones.IsCreated) m_Cones.Dispose();
            if (m_Directions.IsCreated) m_Directions.Dispose();
        }

        [BurstCompile]
        struct GatherPositionsJob : IJobParallelForTransform
        {
            [WriteOnly] public NativeArray<float3> Positions;
            [WriteOnly] public NativeArray<float2> Directions;

            public void Execute(int index, TransformAccess transform)
            {
                if (!transform.isValid)
                {
                    Positions[index] = new float3(float.MaxValue);
                    Directions[index] = float2.zero;
                    return;
                }
                Positions[index] = (float3)transform.position;
                Directions[index] = math.mul((quaternion)transform.rotation, math.up()).xy;
            }
        }

        // For each camera keeps the lights whose range reaches nearest its view centre, packed for the shader.
        [BurstCompile]
        struct SelectLightsJob : IJob
        {
            [ReadOnly] public NativeArray<float3> Positions;
            [ReadOnly] public NativeArray<float2> Directions;
            [ReadOnly] public NativeArray<float2> Cones;
            [ReadOnly] public NativeArray<float4> Properties;
            [ReadOnly] public NativeArray<float4> Views;
            public int CameraCount;
            [WriteOnly] public NativeArray<float4> Packed;
            [WriteOnly] public NativeArray<int> Counts;

            public void Execute()
            {
                var gaps = new FixedList128Bytes<float>();
                var picks = new FixedList128Bytes<int>();
                for (var c = 0; c < CameraCount; c++)
                {
                    gaps.Clear();
                    picks.Clear();
                    var view = Views[c];
                    for (var i = 0; i < Positions.Length; i++)
                    {
                        var properties = Properties[i];
                        if (properties.x <= 0f)
                            continue;
                        var gap = math.distance(view.xy, Positions[i].xy) - properties.y;
                        if (gap > view.z)
                            continue;
                        if (picks.Length == MaxLightsPerCamera && gap >= gaps[MaxLightsPerCamera - 1])
                            continue;

                        // Insertion into a small sorted list.
                        if (picks.Length < MaxLightsPerCamera)
                        {
                            gaps.Add(gap);
                            picks.Add(i);
                        }
                        var slot = picks.Length - 1;
                        while (slot > 0 && gap < gaps[slot - 1])
                        {
                            gaps[slot] = gaps[slot - 1];
                            picks[slot] = picks[slot - 1];
                            slot--;
                        }
                        gaps[slot] = gap;
                        picks[slot] = i;
                    }

                    var baseIndex = c * EntriesPerCamera;
                    for (var p = 0; p < picks.Length; p++)
                    {
                        var index = picks[p];
                        var properties = Properties[index];
                        Packed[baseIndex + p * EntriesPerLight] = new float4(Positions[index], properties.x);
                        Packed[baseIndex + p * EntriesPerLight + 1] = new float4(properties.y, properties.z, Cones[index]);
                        Packed[baseIndex + p * EntriesPerLight + 2] = new float4(Directions[index], 0f, 0f);
                    }
                    Counts[c] = picks.Length;
                }
            }
        }
    }
}
