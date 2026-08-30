using System;
using System.Collections.Generic;
using CQC.Game.Destruction.CQC.Game.Destruction;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Serialization;

namespace CQC.Game.Destruction
{
    [RequireComponent(typeof(SpriteRenderer))]
    public partial class DestructionObject : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer spriteRenderer;

        private readonly List<RunningCollisionJob> GetCollisionJobs = new();
        
        private struct RunningCollisionJob
        {
            public JobHandle CollisionFindJob;
            public JobHandle HoleJob;
            public NativeArray<Color32> TempPixels;
            public NativeArray<TextureCollisionPoint> Output;
        }

        private void OnDestroy()
        {
            CompleteRunningJobs();
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            var tempPixels = new NativeArray<Color32>(spriteRenderer.sprite.texture.GetPixels32(), Allocator.TempJob);
            
            if (!CreateCollisionPixelJob(collision, tempPixels, out var output, out var collisionFindHandle))
            {
                return;
            }

            if (!CreateHoleJob(output, tempPixels, ref collisionFindHandle, out var holeJobHandle))
            {
                collisionFindHandle.Complete();
                return;
            }

            var collisionJob = new RunningCollisionJob
            {
                CollisionFindJob = collisionFindHandle,
                HoleJob = holeJobHandle,
                Output = output,
                TempPixels = tempPixels,
            };
            
            GetCollisionJobs.Add(collisionJob);
        }

        private bool CreateHoleJob(NativeArray<TextureCollisionPoint> output, NativeArray<Color32> tempPixels, ref JobHandle dep, out JobHandle jobHandle)
        {
            var holeJob = new TextureHoleFromCollisionJob
            {
                CollisionResult = output,

                Radius = 10f,

                TextureWidth = spriteRenderer.sprite.texture.width,
                TextureHeight = spriteRenderer.sprite.texture.height, 

                Pixels = tempPixels
            };

            jobHandle = holeJob.Schedule(dep);
            return true;
        }

        private void LateUpdate()
        {
            // ReSharper disable once ForCanBeConvertedToForeach
            // It will invoke a struct copy
            for (int i = 0; i < GetCollisionJobs.Count; i++)
            {
                RunningCollisionJob job = GetCollisionJobs[i];
                job.CollisionFindJob.Complete();

                Color32 resultColor = job.Output[0].Color;
                Vector2 resultPos = job.Output[0].WorldPosition;
                
                Color color = resultColor * spriteRenderer.color;
                EmitParticles(resultPos, color);
            }

            var sr = spriteRenderer;
            var oldSprite = sr.sprite;

            for (var index = 0; index < GetCollisionJobs.Count; index++)
            {
                var runningCollisionJob = GetCollisionJobs[index];
                runningCollisionJob.HoleJob.Complete();

                var texture = new Texture2D(
                    oldSprite.texture.width,
                    oldSprite.texture.height,
                    oldSprite.texture.graphicsFormat,
                    TextureCreationFlags.DontUploadUponCreate
                );

                texture.SetPixels32(runningCollisionJob.TempPixels.ToArray());
                texture.Apply(true);

                var sprite = Sprite.Create(
                    texture,
                    oldSprite.rect,
                    oldSprite.pivot / oldSprite.rect.size,
                    oldSprite.pixelsPerUnit
                );

                sr.sprite = sprite;
            }

            for (var index = 0; index < GetCollisionJobs.Count; index++)
            {
                var job = GetCollisionJobs[index];
                job.TempPixels.Dispose();
                job.Output.Dispose();
            }

            GetCollisionJobs.Clear();
        }

        private void EmitParticles(Vector3 position, Color color)
        {
            Debug.Log("Emit Colour Particles here");
        }

        private void CompleteRunningJobs()
        {
            for (int i = 0; i < GetCollisionJobs.Count; i++)
            {
                GetCollisionJobs[i].CollisionFindJob.Complete();
            }
            
            GetCollisionJobs.Clear();
        }
    }
}