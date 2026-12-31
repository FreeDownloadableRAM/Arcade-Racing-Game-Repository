using UnityEngine;

public class Scr_Item_Mine : MonoBehaviour
{
    // get rigidbody component
    private Rigidbody mineRB;

    // get collider component
    private Collider mineCollider;

    // get trigger collider of child object in the mine
    [SerializeField] private Collider mineTriggerCollider;

    // prefab for mine explosion object we will create on trigger or collision with player / cop / ai cars
    [SerializeField] private GameObject mineExplosionPrefab;

    // did we spawn a mine explosion object yet?
    private bool hasSpawnedMineExplosionObject = false;

    // get this game object
    private GameObject mineObject;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        // get rigidbody component of this object
        mineRB = GetComponent<Rigidbody>();

        // get collider component of this object
        mineCollider = GetComponent<Collider>();

        // get his game object component
        mineObject = GetComponent<GameObject>();
    }

    // when another collider enters the trigger collider of this object, check if it has a tag of "Player" or "Cop" or "AI", and if so, run the mine activation function
    private void OnTriggerEnter(Collider other)
    {
        // check if the other object has a tag of "Player" or "Cop" or "AI"
        if (other.CompareTag("Player") || other.CompareTag("Cop") || other.CompareTag("AI") || other.CompareTag("Untagged") || other.CompareTag("Cars"))
        {
            // run the mine activation function
            activateMine();
        }
    }

    // when another collider hits us, check if it has a tag of "Player" or "Cop" or "AI", and if so, run the mine activation function
    private void OnCollisionEnter(Collision collision)
    {
        // check if the other object has a tag of "Player" or "Cop" or "AI"
        if (collision.gameObject.CompareTag("Player") || collision.gameObject.CompareTag("Cop") || collision.gameObject.CompareTag("AI") || collision.gameObject.CompareTag("Untagged") || collision.gameObject.CompareTag("Cars"))
        {
            // run the mine activation function
            activateMine();
        }
    }

    private void activateMine() 
    {
        // create explosion object prefab at the position of the mine
        // only spawn one of these, so check if we already spawned one before spawning another one
        if (hasSpawnedMineExplosionObject == false)
        {
            // spawn the impact effect object at this position and rotation
            Instantiate(mineExplosionPrefab, transform.position, transform.rotation);
            hasSpawnedMineExplosionObject = true;

        }
        // destroy the mine object and its children after creating the explosion object
        Destroy(gameObject);

    }

}
