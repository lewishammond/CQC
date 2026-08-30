using Unity.Collections;
using UnityEngine;

namespace CQC.Game.Destruction
{
    [RequireComponent(typeof(SpriteRenderer))]
    public partial class DestructionObject : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Texture2D destructionMapTexture = Texture2D.whiteTexture;
        
        private DestructionObjectSettings settings;
        private DestructionMap m_DestructionMap;

        
        private void Awake()
        {
            if (spriteRenderer == null)
                spriteRenderer = GetComponent<SpriteRenderer>();

            if (targetCollider == null)
                targetCollider = GetComponent<Collider2D>();

            settings = DestructionObjectGlobalSettings.Instance.Settings;

            m_DestructionMap = new DestructionMap(destructionMapTexture, spriteRenderer);
        }

        private void OnDisable()
        {
            CompleteAndDisposeDestructionJobs();
        }

        private void OnDestroy()
        {
            CompleteAndDisposeDestructionJobs();
            DestroyRuntimeAssets();
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (collision.contactCount == 0 ||
                spriteRenderer == null ||
                spriteRenderer.sprite == null)
            {
                return;
            }

            ScheduleDestruction(collision.GetContact(0).point);
        }

        private void FixedUpdate()
        {
            if (!CompleteScheduledDestruction())
                return;

            try
            {
                EmitCollisionParticles();
                ReplaceSprite(spriteRenderer.sprite, workingPixels);
                ApplyColliderPaths();
            }
            finally
            {
                DisposeDestructionJobs();
            }
        }
    }
}
