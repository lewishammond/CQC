using System.Collections.Generic;
using CQC.Game.AI.Utility.Difficulty;
using CQC.Game.AI.Utility.Runtime;
using CQC.Game.Lifecycle;
using CQC.Game.Physics;
using CQC.Game.Ship;
using Unity.U2D.Physics;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CQC.Game.AI.Ship
{
    /// <summary>
    /// Who has been hurting this AI ship lately: remembers the damage each attacker dealt and lets it fade. Also caches
    /// other ships' guns and health so threat nodes can read them without a GetComponent per evaluation. Graph nodes read
    /// it through <c>brain.Agent.GetCachedComponent&lt;ShipThreatMemory&gt;()</c>, so it must sit on the same GameObject
    /// as the <see cref="UtilityAgent"/>.
    /// </summary>
    public sealed class ShipThreatMemory : MonoBehaviour, IRespawnable
    {
        private struct Grudge
        {
            public GameObject Attacker;
            /// <summary>Share of our max health, as of <see cref="Time"/>.</summary>
            public float Damage;
            public float Time;
        }

        [Tooltip("Seconds for remembered damage to fade to half. Higher = holds a grudge longer.")]
        [SerializeField] private ByDifficulty<float> m_HalfLife = new(4f);

        private readonly List<Grudge> m_Grudges = new(8);
        private readonly Dictionary<Object, IShipArmament> m_Armaments = new();
        private readonly Dictionary<Object, ShipHealth> m_Healths = new();

        private ShipHealth m_Health;
        private IUtilityAgent m_Agent;
        private ITrackable m_Self;
        private PhysicsBody m_OwnBody;

        /// <summary>This ship's own physics body (cached), so shot checks can ignore it.</summary>
        public PhysicsBody OwnBody
        {
            get
            {
                if (!m_OwnBody.isValid)
                    m_OwnBody = PhysicsUtils.BodyOf(m_Self as Object);
                return m_OwnBody;
            }
        }

        private void Awake()
        {
            m_Agent = GetComponentInParent<IUtilityAgent>();
            m_Self = GetComponentInParent<ITrackable>();
            m_Health = GetComponentInParent<ShipHealth>();
            if (m_Health == null)
                m_Health = GetComponentInChildren<ShipHealth>();
        }

        private void OnEnable()
        {
            if (m_Health != null)
                m_Health.Damaged += OnDamaged;
        }

        private void OnDisable()
        {
            if (m_Health != null)
                m_Health.Damaged -= OnDamaged;
            m_Grudges.Clear();
        }

        void IRespawnable.OnDied() => m_Grudges.Clear();

        void IRespawnable.OnRespawned() => m_Grudges.Clear();

        /// <summary>Damage <paramref name="attacker"/> dealt us recently, as a share of our max health, faded by age.</summary>
        public float RecentDamageFrom(Object attacker)
        {
            int index = IndexOf(attacker);
            return index >= 0 ? Faded(m_Grudges[index], Time.time) : 0f;
        }

        /// <summary>Damage every attacker dealt us recently, summed, as a share of our max health, faded by age.</summary>
        public float RecentDamageTotal()
        {
            float now = Time.time;
            float total = 0f;
            for (int i = 0; i < m_Grudges.Count; i++)
                total += Faded(m_Grudges[i], now);
            return total;
        }

        /// <summary><paramref name="ship"/>'s guns (a ship component or GameObject), or null when it has none.</summary>
        public IShipArmament ArmamentOf(Object ship) => Lookup(m_Armaments, ship);

        /// <summary><paramref name="ship"/>'s health (a ship component or GameObject), or null when it has none.</summary>
        public ShipHealth HealthOf(Object ship) => Lookup(m_Healths, ship);

        /// <summary>Whether <paramref name="a"/> and <paramref name="b"/> are parts of the same ship hierarchy.</summary>
        public static bool SameShip(GameObject a, Object b)
        {
            GameObject other = GameObjectOf(b);
            if (a == null || other == null)
                return false;
            return a == other || a.transform.IsChildOf(other.transform) || other.transform.IsChildOf(a.transform);
        }

        private void OnDamaged(ShipDamage damage)
        {
            GameObject attacker = damage.Instigator;
            if (attacker == null || SameShip(attacker, this))
                return;

            float now = Time.time;
            int index = IndexOf(attacker);
            if (index < 0)
            {
                m_Grudges.Add(new Grudge { Attacker = attacker, Damage = damage.Fraction, Time = now });
                return;
            }

            Grudge grudge = m_Grudges[index];
            grudge.Damage = Faded(grudge, now) + damage.Fraction;
            grudge.Time = now;
            m_Grudges[index] = grudge;
        }

        private float Faded(in Grudge grudge, float now)
        {
            float halfLife = m_HalfLife.Get(m_Agent != null ? m_Agent.Difficulty : null);
            if (halfLife <= 0f)
                return 0f;
            return grudge.Damage * Mathf.Pow(0.5f, Mathf.Max(0f, now - grudge.Time) / halfLife);
        }

        private int IndexOf(Object attacker)
        {
            for (int i = m_Grudges.Count - 1; i >= 0; i--)
            {
                if (m_Grudges[i].Attacker == null)
                {
                    m_Grudges.RemoveAt(i);
                    continue;
                }

                if (SameShip(m_Grudges[i].Attacker, attacker))
                    return i;
            }

            return -1;
        }

        /// <summary>
        /// <paramref name="ship"/>'s component of type <typeparamref name="T"/>, through <paramref name="memory"/>'s cache
        /// when the agent has one, otherwise looked up directly (GetComponent, no allocation).
        /// </summary>
        public static T Find<T>(ShipThreatMemory memory, Object ship) where T : class
        {
            if (memory != null)
                return typeof(T) == typeof(IShipArmament) ? memory.ArmamentOf(ship) as T
                    : typeof(T) == typeof(ShipHealth) ? memory.HealthOf(ship) as T
                    : FindOn<T>(ship);
            return FindOn<T>(ship);
        }

        private static T Lookup<T>(Dictionary<Object, T> cache, Object ship) where T : class
        {
            if (ship == null)
                return null;
            if (cache.TryGetValue(ship, out T found))
                return found;

            found = FindOn<T>(ship);
            cache[ship] = found;
            return found;
        }

        private static T FindOn<T>(Object ship) where T : class
        {
            GameObject go = GameObjectOf(ship);
            if (go == null)
                return null;
            T found = RealOrNull(go.GetComponentInParent<T>());
            return found ?? RealOrNull(go.GetComponentInChildren<T>());
        }

        // GetComponent can hand back Unity's fake-null; interface callers compare by reference, so make it a real null.
        private static T RealOrNull<T>(T found) where T : class
        {
            return found is Object unityObject && unityObject == null ? null : found;
        }

        private static GameObject GameObjectOf(Object obj) => obj is Component c ? c.gameObject : obj as GameObject;
    }
}
