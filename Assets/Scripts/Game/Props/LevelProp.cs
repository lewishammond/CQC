using System.Collections.Generic;
using CQC.Game.Destruction;
using CQC.Game.Fracture;
using CQC.Game.Physics;
using CQC.Game.UI.Palette;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Game.Props
{
    /// <summary>
    /// Makes a prefab a level prop: it shows in the Level Editor's palette under its <see cref="Category"/>, and the
    /// editor bakes its sprite's destruction and height maps, mass and collider. Everything else is the prefab's own
    /// components, so edit it like any prefab. A placed copy is an instance of the prefab; its flip and key colour are
    /// its own, and any other change is a normal prefab override.
    /// <para>Looks of the same prop are separate prefabs named <c>&lt;Name&gt;_&lt;n&gt;</c> in the same folder.</para>
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-1000)] // Mirrors the collider before DestructionObject and BreakableObject read it.
    [RequireComponent(typeof(SpriteRenderer))]
    [AddComponentMenu("CQC/Level/Level Prop")]
    [AutoStaticsCleanup]
    public sealed partial class LevelProp : MonoBehaviour
    {
        public const string KeyColourProperty = "_KeyColour";

        private static readonly int s_KeyColourId = Shader.PropertyToID(KeyColourProperty);
        private static readonly List<Vector2> s_ShapePoints = new();
        private static readonly List<Vector2> s_PathPoints = new();
        private static readonly List<Vector2Int> s_PathRanges = new();
        private static MaterialPropertyBlock s_Block;

        [SerializeField, Tooltip("Palette group in the Level Editor.")]
        private PropCategory category = PropCategory.Other;

        [Header("Baking (Level Editor)")]
        [SerializeField, Tooltip("Keep the Outline Area when the art is re-baked. Tick it after editing the collider by hand.")]
        private bool customCollider;
        [SerializeField, Min(0f), Tooltip("Mass per opaque pixel, written into the Physics Pose when baking. A ship weighs 2000; 0.05 makes a half-ship rock about 160.")]
        private float massPerPixel = 0.05f;
        [SerializeField, Range(0f, 1f), Tooltip("Generated height map: 0 = flat with a bevelled edge, 1 = a full dome.")]
        private float heightRoundness = 0.45f;
        [SerializeField, Range(0f, 1f), Tooltip("Generated height map: how much the art's light and dark pixels raise and dent the surface.")]
        private float heightBumps = 0.5f;
        [SerializeField, HideInInspector] private Sprite bakedSprite;
        [SerializeField, HideInInspector] private string bakeKey;

        [Header("Key colour")]
        [SerializeField, Tooltip("Magenta pixels in the art are replaced by Key Colour (e.g. a gate's team colour).")]
        private bool usesKeyColour;
        [SerializeField] private Color keyColour = Superficial35Palette.Blue;

        [Header("This copy")]
        [SerializeField, Tooltip("Mirror the art and collider left to right.")]
        private bool flip;

        private DestructionObject m_Destruction;
        private BreakableObject m_Breakable;
        private ImpactReceiver m_Receiver;

        public PropCategory Category => category;
        public bool CustomCollider => customCollider;
        public float MassPerPixel => massPerPixel;
        public float HeightRoundness => heightRoundness;
        public float HeightBumps => heightBumps;
        public bool UsesKeyColour => usesKeyColour;
        public Color KeyColour => keyColour;
        public bool Flip => flip;

        /// <summary>The art this prop shows.</summary>
        public Sprite Sprite => TryGetComponent(out SpriteRenderer spriteRenderer) ? spriteRenderer.sprite : null;

        /// <summary>The switches this prop has, read from its components.</summary>
        public PropBehaviour Behaviour => PropBehaviour.Of(gameObject);

        private void Awake()
        {
            // The prefab's collider is unflipped; mirror it before the physics and destruction components build from it.
            if (flip && TryGetComponent(out OutlineArea area))
                MirrorOutline(area);

            m_Destruction = GetComponent<DestructionObject>();
            m_Breakable = GetComponent<BreakableObject>();
            if (m_Breakable == null)
                return;

            if (m_Destruction != null)
                m_Destruction.Severed += OnSevered;
            else if (TryGetComponent(out m_Receiver))
                m_Receiver.Impacted += OnImpacted;
        }

        private void OnEnable()
        {
            ApplyKeyColour();
        }

#if UNITY_EDITOR
        // Property blocks aren't saved, so the Scene view needs the key colour re-applied whenever the prop loads.
        private void OnValidate()
        {
            ApplyKeyColour();
        }
#endif

        private void OnDestroy()
        {
            if (m_Destruction != null)
                m_Destruction.Severed -= OnSevered;
            if (m_Receiver != null)
                m_Receiver.Impacted -= OnImpacted;
        }

        // A hit that cuts a fracturing prop apart shatters the rest of it.
        private void OnSevered(DestructionObject _)
        {
            if (m_Breakable != null)
                m_Breakable.TryBreak();
        }

        // Without pixel destruction, the first hit shatters a fracturing prop.
        private void OnImpacted(ImpactInfo _)
        {
            if (m_Breakable != null)
                m_Breakable.TryBreak();
        }

        /// <summary>Sets this copy's own look: mirrored or not, and its key colour.</summary>
        public void SetPlacement(bool newFlip, Color newKeyColour)
        {
            flip = newFlip;
            keyColour = newKeyColour;
            GetComponent<SpriteRenderer>().flipX = flip;
            ApplyKeyColour();
        }

#if UNITY_EDITOR
        /// <summary>Editor tools: the bake bookkeeping (what the maps were made from).</summary>
        public Sprite EditorBakedSprite => bakedSprite;
        public string EditorBakeKey => bakeKey;

        public void EditorSetBaked(Sprite sprite, string key)
        {
            bakedSprite = sprite;
            bakeKey = key;
        }

        public void EditorSetCategory(PropCategory value) => category = value;
        public void EditorSetCustomCollider(bool value) => customCollider = value;
        public void EditorSetUsesKeyColour(bool value) => usesKeyColour = value;
        public void EditorSetMassPerPixel(float value) => massPerPixel = Mathf.Max(0f, value);

        public void EditorSetHeight(float roundness, float bumps)
        {
            heightRoundness = Mathf.Clamp01(roundness);
            heightBumps = Mathf.Clamp01(bumps);
        }
#endif

        /// <summary>Sets <paramref name="area"/> to the physics shape of <paramref name="sprite"/>.</summary>
        public static void ApplyOutline(OutlineArea area, Sprite sprite)
        {
            area.ClearPaths();
            int shapes = sprite.GetPhysicsOutlineCount();
            for (int i = 0; i < shapes; i++)
            {
                sprite.GetPhysicsOutline(i, s_ShapePoints);
                if (s_ShapePoints.Count >= 3)
                    area.AddPath(s_ShapePoints.ToArray());
            }

            s_ShapePoints.Clear();
        }

        // Mirrors every path left to right, reversing it so the winding stays the same.
        private static void MirrorOutline(OutlineArea area)
        {
            area.GetPaths(s_PathPoints, s_PathRanges);
            foreach (Vector2Int range in s_PathRanges)
            {
                for (int p = range.x; p < range.x + range.y; p++)
                    s_PathPoints[p] = new Vector2(-s_PathPoints[p].x, s_PathPoints[p].y);
                s_PathPoints.Reverse(range.x, range.y);
            }

            area.SetPaths(s_PathPoints, s_PathRanges);
        }

        private void ApplyKeyColour()
        {
            if (!usesKeyColour || !TryGetComponent(out SpriteRenderer spriteRenderer))
                return;

            s_Block ??= new MaterialPropertyBlock();
            spriteRenderer.GetPropertyBlock(s_Block);
            s_Block.SetColor(s_KeyColourId, keyColour);
            spriteRenderer.SetPropertyBlock(s_Block);
        }
    }
}
