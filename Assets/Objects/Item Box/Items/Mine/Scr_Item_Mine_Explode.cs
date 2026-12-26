using UnityEngine;

public class Scr_Item_Mine_Explode : MonoBehaviour
{
    // self destruct timer in seconds
    [SerializeField] private float selfDestructTimer = 0.25f;

    // get mine explosion particles effect object
    [SerializeField] private GameObject MineExplosionEffectObject;

    // orbital ray damage per second
    [SerializeField] private int mineDPS = 800;

    // track if we spawned a mine explosion particle object yet
    private bool hasSpawnedMineExplosionParticleObject = false;

    // is this an EMP mine?
    [SerializeField] private bool isEMPMine = false;

    // What is the emp duration
    [SerializeField] private float empDuration = 5f; // in seconds

    // mine explosion force
    [SerializeField] private float mineExplosionForce = 1000f;

    // Update is called once per frame
    void Update()
    {
        // fade in line alpha from 0 to 1 over the entire object duration, so it looks like the line is firing up from the ground
        //lineRenderer.startColor = new Color(lineRenderer.startColor.r, lineRenderer.startColor.g, lineRenderer.startColor.b, 1f - (selfDestructTimer / 0.2f));

        // count down self destruct timer
        // destroy this object when it reaches zero and spawn the impact effect object at this position and rotation
        if (selfDestructTimer <= 0f)
        {

            // destroy this object and its children
            Destroy(gameObject);
        }
        else
        {
            // only spawn one of these, so check if we already spawned one before spawning another one
            if (hasSpawnedMineExplosionParticleObject == false)
            {
                // spawn the impact effect object at this position and rotation
                Instantiate(MineExplosionEffectObject, transform.position, transform.rotation);
                hasSpawnedMineExplosionParticleObject = true;

            }

            selfDestructTimer -= Time.deltaTime;
        }
    }

    // return the damage amount the orbital ray does on impact
    public int GetMineDPS()
    {
        return mineDPS;
    }

    // return if this is an EMP mine or not
    public bool GetIsEMPMine()
    {
        return isEMPMine;
    }

    // return emp duration in seconds
    public float GetEMPMineDuration()
    {
        return empDuration;
    }

    // return the mine explosion force
    public float GetMineExplosionForce()
    {
        return mineExplosionForce;
    }
}
