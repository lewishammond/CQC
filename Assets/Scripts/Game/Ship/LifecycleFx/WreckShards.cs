using System;
using CQC.Game.UI.Palette;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace CQC.Game.Ship
{
    /// <summary>
    /// The hull cut into a grid of chunks that fly apart, spin and cool when the ship bursts, so everyone can see where
    /// it died. Built once per ship from the hull sprite; lives outside the ship so it stays put when the ship respawns.
    /// Call <see cref="Tick"/> every frame.
    /// </summary>
    internal sealed class WreckShards : IDisposable
    {
        private sealed class Shard
        {
            public SpriteRenderer Renderer;
            public Sprite Sprite;
            public Vector2 LocalOffset;
            public Vector2 Velocity;
            public float Spin;
        }

        private readonly Transform m_Root;
        private readonly Shard[] m_Shards;
        private float m_Age;
        private float m_Lifetime;
        private float m_Drag;
        private Color m_Hot;
        private Color m_Cool;

        public bool IsFlying { get; private set; }

        /// <summary>Positions of the chunks, for effects that follow the wreckage.</summary>
        public int Count => m_Shards.Length;
        public Vector2 PositionOf(int index) => m_Shards[index].Renderer.transform.position;

        /// <param name="scene">The scene to live in: the ship's, so a loading scene unloading doesn't take the chunks with it.</param>
        public WreckShards(string name, Scene scene, SpriteRenderer hull, int grid)
        {
            m_Root = new GameObject(name).transform;
            SceneManager.MoveGameObjectToScene(m_Root.gameObject, scene);
            Sprite source = hull != null ? hull.sprite : null;
            if (source == null || grid < 1)
            {
                m_Shards = Array.Empty<Shard>();
                return;
            }

            Rect rect = source.textureRect;
            float ppu = source.pixelsPerUnit;
            float cellWidth = rect.width / grid;
            float cellHeight = rect.height / grid;
            m_Shards = new Shard[grid * grid];
            for (int y = 0; y < grid; y++)
            {
                for (int x = 0; x < grid; x++)
                {
                    var cell = new Rect(rect.x + x * cellWidth, rect.y + y * cellHeight, cellWidth, cellHeight);
                    var sprite = Sprite.Create(source.texture, cell, new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect);
                    sprite.name = $"{source.name} Shard {x},{y}";

                    var go = new GameObject(sprite.name);
                    go.transform.SetParent(m_Root, false);
                    var renderer = go.AddComponent<SpriteRenderer>();
                    renderer.sprite = sprite;
                    renderer.sortingLayerID = hull.sortingLayerID;
                    renderer.sortingOrder = hull.sortingOrder;
                    renderer.enabled = false;

                    // Cell centre relative to the hull's pivot, in the hull's local units.
                    Vector2 centre = new Vector2((x + 0.5f) * cellWidth, (y + 0.5f) * cellHeight) - source.pivot;
                    m_Shards[x + y * grid] = new Shard { Renderer = renderer, Sprite = sprite, LocalOffset = centre / ppu };
                }
            }
        }

        public void Dispose()
        {
            foreach (var shard in m_Shards)
            {
                if (shard.Sprite != null)
                    Object.Destroy(shard.Sprite);
            }
            if (m_Root != null)
                Object.Destroy(m_Root.gameObject);
        }

        /// <summary>Breaks <paramref name="hull"/> apart where it is now, flinging chunks outward and along <paramref name="push"/>.</summary>
        public void Burst(Transform hull, Vector2 push, ShipDeathJuice j)
        {
            if (m_Shards.Length == 0)
                return;

            m_Age = 0f;
            m_Lifetime = j.shardLifetime;
            m_Drag = j.shardDrag;
            m_Hot = Superficial35PaletteUtility.Get(j.shardHotColour) * j.shardGlow;
            m_Cool = Superficial35PaletteUtility.Get(j.shardCoolColour);

            Vector2 centre = hull.position;
            Vector2 bias = push.sqrMagnitude > 1e-6f ? push.normalized * j.debrisPushBias : Vector2.zero;
            foreach (var shard in m_Shards)
            {
                var t = shard.Renderer.transform;
                Vector2 position = hull.TransformPoint(shard.LocalOffset);
                t.SetPositionAndRotation(position, hull.rotation);
                t.localScale = hull.lossyScale;

                Vector2 outward = position - centre;
                outward = outward.sqrMagnitude > 1e-6f ? outward.normalized : Random.insideUnitCircle.normalized;
                Vector2 direction = (outward + Random.insideUnitCircle * 0.5f + bias).normalized;
                shard.Velocity = direction * Random.Range(j.shardSpeed.x, j.shardSpeed.y);
                shard.Spin = Random.Range(j.shardSpin.x, j.shardSpin.y) * (Random.value < 0.5f ? -1f : 1f);
                shard.Renderer.color = m_Hot;
                shard.Renderer.enabled = true;
            }

            IsFlying = true;
        }

        public void Tick(float deltaTime)
        {
            if (!IsFlying)
                return;

            m_Age += deltaTime;
            float life = m_Lifetime > 0f ? Mathf.Clamp01(m_Age / m_Lifetime) : 1f;
            if (life >= 1f)
            {
                Hide();
                return;
            }

            // Hot for the first third, cooling to dull metal, then fading out over the last third.
            float cooling = Mathf.Clamp01(life * 3f);
            Color colour = Color.Lerp(m_Hot, m_Cool, cooling);
            colour.a = Mathf.Clamp01((1f - life) * 3f);

            float drag = Mathf.Exp(-m_Drag * deltaTime);
            foreach (var shard in m_Shards)
            {
                shard.Velocity *= drag;
                var t = shard.Renderer.transform;
                t.position += (Vector3)(shard.Velocity * deltaTime);
                t.Rotate(0f, 0f, shard.Spin * deltaTime);
                shard.Spin *= drag;
                shard.Renderer.color = colour;
            }
        }

        private void Hide()
        {
            IsFlying = false;
            foreach (var shard in m_Shards)
                shard.Renderer.enabled = false;
        }
    }
}
