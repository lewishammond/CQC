using System.IO;
using CQC.Game.Utils.ObjectPools;
using CQC.Game.Weapons;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace CQC.Game.UI.Logo
{
    /// <summary>
    /// Shoots the logo with real pooled game bullets, so the hole, scorch and shot particles come from the destruction
    /// system exactly as in a match. Optionally writes stills before the shot, mid-burst and once the debris settles.
    /// R reloads the scene to shoot again.
    /// </summary>
    public sealed class LogoShooter : MonoBehaviour
    {
        [SerializeField] private AssetReferenceGameObject bulletPrefab;
        [Tooltip("Where the shots land; bullets fly towards it along Shot Direction.")]
        [SerializeField] private Transform target;
        [SerializeField] private Vector2 shotDirection = new(-0.15f, -1f);
        [Tooltip("How far back along the shot the bullets start, in world units.")]
        [SerializeField, Min(0.1f)] private float launchDistance = 8f;
        [SerializeField, Min(1)] private int shots = 2;
        [SerializeField, Min(0f)] private float shotInterval = 0.09f;
        [SerializeField, Min(0f)] private float startDelay = 1f;
        [SerializeField, Min(0.1f)] private float bulletSpeed = 40f;
        [SerializeField, Min(0.1f)] private float bulletLife = 2f;

        [Header("Capture")]
        [SerializeField] private bool captureStills = true;
        [SerializeField] private Camera captureCamera;
        [SerializeField] private Vector2Int captureSize = new(1920, 1080);
        [Tooltip("Folder, relative to the project, the stills are written to.")]
        [SerializeField] private string captureFolder = "Temp/Logo";
        [Tooltip("Seconds after the last shot lands for the mid-burst still.")]
        [SerializeField, Min(0f)] private float burstStillDelay = 0.06f;
        [Tooltip("Seconds after the last shot lands for the settled still.")]
        [SerializeField, Min(0f)] private float settledStillDelay = 1.2f;

        private async Awaitable Start()
        {
            var launch = new GameObject("Logo Launch").transform;
            launch.SetParent(transform, false);

            PrefabPoolManager pools = PrefabPoolManager.Instance;
            await pools.LoadBeforePlayAsync();
            if (pools.HasLoadFailed || target == null)
                return;

            await Awaitable.WaitForSecondsAsync(startDelay);
            await CaptureAsync("Logo_Clean");

            GameObjectPool pool = pools.GetPool(bulletPrefab);
            Vector2 direction = shotDirection.sqrMagnitude > 0f ? shotDirection.normalized : Vector2.down;
            launch.SetPositionAndRotation((Vector2)target.position - direction * launchDistance,
                Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg));

            for (int i = 0; i < shots; i++)
            {
                GameObject bulletObject = pool.Pool.Get();
                if (bulletObject.TryGetComponent(out IBullet bullet))
                    bullet.StartFire(launch, bulletSpeed, bulletLife, default);
                else
                    pool.Pool.Release(bulletObject);

                await Awaitable.WaitForSecondsAsync(shotInterval);
            }

            await Awaitable.WaitForSecondsAsync(launchDistance / bulletSpeed + burstStillDelay);
            await CaptureAsync("Logo_Shot");
            await Awaitable.WaitForSecondsAsync(Mathf.Max(0f, settledStillDelay - burstStillDelay));
            await CaptureAsync("Logo_Settled");
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
                SceneManager.LoadScene(gameObject.scene.name);
        }

        private async Awaitable CaptureAsync(string fileName)
        {
            if (!captureStills || captureCamera == null)
                return;

            await Awaitable.EndOfFrameAsync();

            var renderTarget = RenderTexture.GetTemporary(captureSize.x, captureSize.y, 24, RenderTextureFormat.ARGB32);
            RenderTexture previousTarget = captureCamera.targetTexture;
            captureCamera.targetTexture = renderTarget;
            captureCamera.Render();
            captureCamera.targetTexture = previousTarget;

            RenderTexture previousActive = RenderTexture.active;
            RenderTexture.active = renderTarget;
            var still = new Texture2D(captureSize.x, captureSize.y, TextureFormat.RGB24, false);
            still.ReadPixels(new Rect(0, 0, captureSize.x, captureSize.y), 0, 0);
            still.Apply();
            RenderTexture.active = previousActive;
            RenderTexture.ReleaseTemporary(renderTarget);

            Directory.CreateDirectory(captureFolder);
            File.WriteAllBytes(Path.Combine(captureFolder, fileName + ".png"), still.EncodeToPNG());
            Destroy(still);
        }
    }
}
