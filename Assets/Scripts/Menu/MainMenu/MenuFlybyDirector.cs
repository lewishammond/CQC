using System.Collections.Generic;
using CQC.Game.ShipDefinition;
using CQC.Game.Ship;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace CQC.Game.Menu.MainMenu
{
    /// <summary>
    /// The main menu's background traffic: roster ships crossing the view on gentle curves, alone, in pairs or one
    /// chasing another, burning the ship's real main engine flames (copied from its prefab). Ship objects are built once
    /// and reused, so flying them allocates nothing. Presentation only: no physics, no gameplay.
    /// </summary>
    [AddComponentMenu("CQC/Menu/Main Menu Flyby Director")]
    public sealed class MenuFlybyDirector : MonoBehaviour
    {
        /// <summary>One reusable ship. <see cref="Serial"/> changes every time it's reused, so trackers can tell.</summary>
        public sealed class Ship
        {
            internal GameObject Root;
            internal SpriteRenderer Body;
            /// <summary>Per roster ship: the main engines copied onto this flyby (built the first time it flies that ship).</summary>
            internal GameObject[] Engines;
            internal FlybyPath Path;
            internal float Travelled;
            internal float Speed;
            internal float Side;

            public bool Active { get; internal set; }
            public int Serial { get; internal set; }
            public Vector2 Position { get; internal set; }
            public int RosterIndex { get; internal set; }
            /// <summary>True once the ship is on its path (it waits off-screen while queued behind its lead).</summary>
            public bool OnPath => Active && Travelled >= 0f;
        }

        [SerializeField] private MainMenuJuice juice;
        [SerializeField, Tooltip("The menu camera (orthographic). Passes are planned in its view and it drifts slowly.")]
        private Camera viewCamera;

        private readonly List<Ship> m_Ships = new();
        private readonly List<AsyncOperationHandle<Sprite>> m_Sprites = new();
        private readonly List<AsyncOperationHandle<GameObject>> m_Prefabs = new();
        private float m_NextPass = float.PositiveInfinity;
        private int m_Serial;
        private bool m_Running;

        public IReadOnlyList<Ship> Ships => m_Ships;
        public Camera ViewCamera => viewCamera;

        private void Awake()
        {
            if (juice == null || viewCamera == null) {
                Debug.LogError($"{nameof(MenuFlybyDirector)} needs its juice and camera set.", this);
                enabled = false;
                return;
            }
            LoadSprites();
            for (int i = 0; i < juice.poolSize; i++)
                m_Ships.Add(CreateShip(i));
        }

        private void OnDestroy()
        {
            foreach (var handle in m_Sprites) {
                if (handle.IsValid())
                    Addressables.Release(handle);
            }
            m_Sprites.Clear();
            foreach (var handle in m_Prefabs) {
                if (handle.IsValid())
                    Addressables.Release(handle);
            }
            m_Prefabs.Clear();
        }

        /// <summary>Starts the traffic; the first pass flies after <paramref name="delay"/> seconds.</summary>
        public void Begin(float delay)
        {
            m_Running = true;
            m_NextPass = Time.unscaledTime + delay;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            var drift = juice.CameraDrift * dt;
            viewCamera.transform.position += new Vector3(drift.x, drift.y, 0f);

            if (m_Running && Time.unscaledTime >= m_NextPass && TryLaunchPass())
                m_NextPass = Time.unscaledTime + Random.Range(juice.passIntervalBeats.x, juice.passIntervalBeats.y) * juice.beat;

            foreach (var ship in m_Ships) {
                if (ship.Active)
                    Fly(ship, dt);
            }
        }

        private void Fly(Ship ship, float dt)
        {
            ship.Travelled += ship.Speed * dt;
            float t = ship.Travelled / ship.Path.Length;
            if (t > 1f) {
                Park(ship);
                return;
            }

            bool visible = ship.Travelled >= 0f;
            if (ship.Root.activeSelf != visible)
                ship.Root.SetActive(visible);
            if (!visible)
                return;

            var forward = ship.Path.Tangent(t);
            var side = new Vector2(-forward.y, forward.x);
            var position = ship.Path.Evaluate(t) + side * ship.Side;
            ship.Position = position;
            ship.Root.transform.SetPositionAndRotation(position,
                Quaternion.Euler(0f, 0f, Mathf.Atan2(forward.y, forward.x) * Mathf.Rad2Deg + juice.spriteFacing));
        }

        private bool TryLaunchPass()
        {
            int spriteCount = LoadedSpriteCount();
            if (spriteCount == 0)
                return false;

            var kind = FlybyPaths.PickKind(juice.singleWeight, juice.pairWeight, juice.chaseWeight, Random.value);
            int needed = kind == FlybyPassKind.Single ? 1 : 2;
            if (FreeShipCount() < needed)
                return false;

            var path = FlybyPaths.Create(ViewRect(), juice.offscreenMargin, juice.curve,
                Random.value, Random.value, Random.value, Random.value);
            float speed = Random.Range(juice.speedRange.x, juice.speedRange.y);
            Launch(path, speed, 0f, 0f, RandomSprite());
            switch (kind) {
                case FlybyPassKind.Pair:
                    float sideSign = Random.value < 0.5f ? -1f : 1f;
                    Launch(path, speed, -juice.wingmanOffset.x, juice.wingmanOffset.y * sideSign, RandomSprite());
                    break;
                case FlybyPassKind.Chase:
                    Launch(path, speed, -juice.chaseGap, 0f, RandomSprite());
                    break;
            }
            return true;
        }

        private void Launch(FlybyPath path, float speed, float startTravelled, float side, int rosterIndex)
        {
            var ship = FirstFreeShip();
            if (ship == null || !TryGetSprite(rosterIndex, out var sprite))
                return;

            ship.Active = true;
            ship.Serial = ++m_Serial;
            ship.Path = path;
            ship.Speed = speed;
            ship.Travelled = startTravelled;
            ship.Side = side;
            ship.RosterIndex = rosterIndex;
            ship.Body.sprite = sprite;

            ShowEngines(ship, rosterIndex);
            Fly(ship, 0f);
        }

        private static void Park(Ship ship)
        {
            ship.Active = false;
            ship.Root.SetActive(false);
        }

        private Ship CreateShip(int index)
        {
            var root = new GameObject($"Flyby Ship {index}");
            root.transform.SetParent(transform, false);
            root.transform.localScale = Vector3.one * juice.shipScale;

            var body = root.AddComponent<SpriteRenderer>();
            body.sortingOrder = juice.shipSortingOrder;

            root.SetActive(false);
            return new Ship { Root = root, Body = body, Engines = new GameObject[m_Sprites.Count] };
        }

        // Shows the engines for this roster ship, copying them from its prefab the first time.
        private void ShowEngines(Ship ship, int rosterIndex)
        {
            for (int i = 0; i < ship.Engines.Length; i++) {
                if (ship.Engines[i] != null)
                    ship.Engines[i].SetActive(i == rosterIndex);
            }
            if (rosterIndex < 0 || rosterIndex >= ship.Engines.Length || ship.Engines[rosterIndex] != null)
                return;
            if (rosterIndex >= m_Prefabs.Count || !m_Prefabs[rosterIndex].IsValid()
                || m_Prefabs[rosterIndex].Status != AsyncOperationStatus.Succeeded)
                return;

            var prefab = m_Prefabs[rosterIndex].Result.transform;
            var group = new GameObject("Engines");
            group.transform.SetParent(ship.Root.transform, false);
            // The flyby's local up is its nose, like a ship's; undo the sprite facing so engines sit as on the hull.
            group.transform.localRotation = Quaternion.Euler(0f, 0f, -juice.spriteFacing - 90f);
            group.SetActive(false);
            foreach (var engine in prefab.GetComponentsInChildren<Engine>(true)) {
                if (engine.Role != Engine.EngineRole.Main)
                    continue;
                var copy = Instantiate(engine.gameObject, group.transform, false);
                copy.transform.SetLocalPositionAndRotation(prefab.InverseTransformPoint(engine.transform.position),
                    Quaternion.Inverse(prefab.rotation) * engine.transform.rotation);
                copy.GetComponent<Engine>().SetThrottle(juice.engineThrottle);
            }
            group.SetActive(true);
            ship.Engines[rosterIndex] = group;
        }

        private Ship FirstFreeShip()
        {
            foreach (var ship in m_Ships) {
                if (!ship.Active)
                    return ship;
            }
            return null;
        }

        private int FreeShipCount()
        {
            int count = 0;
            foreach (var ship in m_Ships) {
                if (!ship.Active)
                    count++;
            }
            return count;
        }

        /// <summary>The camera's view on the XY plane.</summary>
        public Rect ViewRect()
        {
            float height = viewCamera.orthographicSize * 2f;
            float width = height * viewCamera.aspect;
            var centre = (Vector2)viewCamera.transform.position;
            return new Rect(centre.x - width * 0.5f, centre.y - height * 0.5f, width, height);
        }

        // Preview sprites load by runtime key, like the join screen's ship browser.
        private void LoadSprites()
        {
            var roster = juice.roster;
            if (roster == null)
                return;
            for (int i = 0; i < roster.Count; i++) {
                var reference = roster[i].PreviewSprite;
                m_Sprites.Add(reference != null && reference.RuntimeKeyIsValid()
                    ? Addressables.LoadAssetAsync<Sprite>(reference.RuntimeKey)
                    : default);
                var prefab = roster[i].ShipGameObject;
                m_Prefabs.Add(prefab != null && prefab.RuntimeKeyIsValid()
                    ? Addressables.LoadAssetAsync<GameObject>(prefab.RuntimeKey)
                    : default);
            }
        }

        private bool TryGetSprite(int index, out Sprite sprite)
        {
            sprite = null;
            if (index < 0 || index >= m_Sprites.Count)
                return false;
            var handle = m_Sprites[index];
            if (!handle.IsValid() || handle.Status != AsyncOperationStatus.Succeeded)
                return false;
            sprite = handle.Result;
            return sprite != null;
        }

        private int LoadedSpriteCount()
        {
            int count = 0;
            for (int i = 0; i < m_Sprites.Count; i++) {
                if (TryGetSprite(i, out _))
                    count++;
            }
            return count;
        }

        // A random loaded sprite: start at a random index and take the first that has loaded.
        private int RandomSprite()
        {
            int count = m_Sprites.Count;
            int start = Random.Range(0, Mathf.Max(1, count));
            for (int i = 0; i < count; i++) {
                int index = (start + i) % count;
                if (TryGetSprite(index, out _))
                    return index;
            }
            return -1;
        }
    }
}
