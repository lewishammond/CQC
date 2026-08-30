using CQC.Game.ParticleSim;
using UnityEngine;

public class Test : MonoBehaviour
{
    private int i = 0;
    [SerializeField] private Spawner spawner;
    
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        spawner.Spawn(
            new Spawner.SpawnParams
            {
                Count = 500,

                CenterPos = transform.position,
                Radius = 0.5f,

                MinMaxSpeed =
                    new Vector2(3f, 8f),

                // Random direction anywhere
                // around the particle.
                MinMaxDirection =
                    new Vector2(0f, 360f),

                MinMaxLifetime =
                    new Vector2(1f, 3f)
            }
        );
    }

    // Update is called once per frame
    void Update()
    {

    }
}
