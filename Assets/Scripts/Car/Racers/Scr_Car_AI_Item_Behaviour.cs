using System.Collections.Generic;
using System.Linq;
using Unity.VisualScripting;
//using UnityEditor.PackageManager;
using UnityEngine;
using UnityEngine.LowLevelPhysics;
using static UnityEngine.UI.Image;

public class Scr_Car_AI_Item_Behaviour : MonoBehaviour
{
    // reference item handler so we know what item we are holding
    private Scr_Item_Handler scr_ItemHandler;

    // what item are we holding
    private string itemHeld;

    // conditional checks for item use
    // Nitro
    private bool isInNitroTriggerZone = false;

    // my race progress to get next checkpoint position
    private scr_My_Race_Progress scr_MyRaceProgress;

    private Transform nextCheckpoint;

    // ai thresholds
    [SerializeField] private float aiHealThreshold = 0.75f; // health threshold to use healthpack

    // for health pack usage, we need to get out current health
    private Scr_Car_Health scr_CarHealth;

    // get car ai simple script
    private CarAISimple scr_CarAISimple;

    // item properties related to ai use
    // rocket properties for non-predictive firing
    private float firingAngleThreshold = 1.25f; // angle threshold in degrees to fire rocket

    // rocket properties for predictive firing
    private float initialRocketSpeed = 100f; // initial speed of rocket in units per second
    private float maxRocketSpeed = 375f; // max speed of rocket in units per second
    private float rocketAcceleration = 175f; // acceleration of rocket in units per second squared
    private float rocketMass = 1f; // mass of rocket in kg

    // debugging purposes for rocket firing
    // --- Debugging ---
    private Vector3 debugInterceptPoint;
    private List<Vector3> debugTargetArc = new List<Vector3>();
    private List<Vector3> debugRocketPath = new List<Vector3>();
    private bool debugHasSolution = false;

    // for position based item behaviour -----------------------------
    // track Racer position
    private int position;

    // laser fire toggle
    private bool fireLaserBurst = false;

    // get race manager script from race manager game object
    // race track object
    private GameObject RaceTrackObject;

    // race manager script reference
    private scr_RaceCheckpoints scr_raceCheckpointsScript;

    // object racer to keep track of
    private GameObject Racer;

    int orbitalRayFireAttempts = 0;

    int mineUseChanceIncrementer = 0;

    // get ai difficulty setter script component
    private Scr_RacerAIDifficultySetter scrRacerAIDifficultySetter;

    private string aiDifficulty; // AI difficulty modifier, can be set externally

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        // get the item handler component
        scr_ItemHandler = GetComponent<Scr_Item_Handler>();

        // get item held
        itemHeld = scr_ItemHandler.getItemHeld();

        // get race progress component
        scr_MyRaceProgress = GetComponent<scr_My_Race_Progress>();

        // set next checkpoint to the first checkpoint in the checkpoint list
        // by default
        nextCheckpoint = scr_MyRaceProgress.RaceCheckpointTransforms[scr_MyRaceProgress.nextCheckpointIndex];

        // get car health component
        scr_CarHealth = GetComponent<Scr_Car_Health>();

        // get car ai simple component
        scr_CarAISimple = GetComponent<CarAISimple>();

        // find the race track object in the scene
        // this will have the racers placement data that we need for position based item usage
        RaceTrackObject = GameObject.FindWithTag("Race");

        // get the race checkpoints script from the race track object
        scr_raceCheckpointsScript = RaceTrackObject.GetComponent<scr_RaceCheckpoints>();

        // set racer to this game object
        Racer = gameObject;

        // get racer ai difficulty setter script component
        scrRacerAIDifficultySetter = GetComponent<Scr_RacerAIDifficultySetter>(); // Get the AI difficulty setter script component

        // get ai difficulty from the ai difficulty setter script component
        aiDifficulty = scrRacerAIDifficultySetter.GetAIDifficulty(); // Get the AI difficulty modifier from the script component
    }

    // Update is called once per frame
    void FixedUpdate()
    {
        // update item held
        itemHeld = scr_ItemHandler.getItemHeld();

        // update racer position data
        position = scr_raceCheckpointsScript.GetRacerPosition(Racer);

        // if we have no items at all, exit
        if (itemHeld == "None") 
        {
            return;
        }

        // Nitro Use Case
        // Check if we are in a nitro trigger zone and have nitro to us
        if (itemHeld == "Nitro") 
        {
            // get our health and if it is at or below zero, we are dead.
            // do not use nitro.
            if (scr_CarHealth.GetCurrentHealth() <= 0) 
            {
                return;
            }

            if (isInNitroTriggerZone) 
            {
                // get the transform of the next checkpoint
                nextCheckpoint = scr_MyRaceProgress.RaceCheckpointTransforms[scr_MyRaceProgress.nextCheckpointIndex];

                // make sure our angle to next checkpoint is within acceptable range
                float alignment = Vector3.Dot((nextCheckpoint.position - transform.position).normalized, transform.forward);

                if (alignment > 0.9f) // adjust threshold as needed
                {
                    // use nitro
                    scr_ItemHandler.UseItemNitro();

                    // debug, log nitro use
                    // Debug.Log("Nitro used by " + gameObject.name + " at checkpoint " + scr_MyRaceProgress.nextCheckpointIndex + " angle alignment: " + alignment);

                }

            }


        }

        // healthpack use case
        // check if our health is below a set threshold and we have a healthpack to use
        if (itemHeld == "Health Pack") 
        {
            if (scr_CarHealth.GetCurrentHealth() < aiHealThreshold * scr_CarHealth.GetMaxHealth())
            {
                // use health pack
                scr_ItemHandler.UseItemHealthPack();
                // debug, log health pack use
                // Debug.Log("Health Pack used by " + gameObject.name + " at health: " + scr_CarHealth.GetCurrentHealth());
            }
            // we have more health that we need
            else 
            {
                // use randomized health pack function
                // so we use the item randomly based on our current health
                // try this function only 1 time every 3 seconds
                if (Time.frameCount % 180 == 0)
                {
                    healSelfChance();
                }

            }

        }
        
        // Rocket Use Case
        if (itemHeld == "Rocket")
        {
            RaycastHit hitInfo;
            float castRange = 175f;   // distance forward
            Vector3 boxHalfExtents = new Vector3(10f, 2f, 5f); // adjust box size as needed

            // Origin of cast
            Vector3 origin = scr_CarAISimple.getCarOrigin();

            LayerMask ItemTargetForMask = LayerMask.GetMask("Cars", "PlayerCars"); // Layer mask to filter for only Items

            // Forward direction
            Vector3 direction = transform.forward;

            // Perform BoxCast 
            // orientation of the box aligns with the car's rotation 
            bool hit = Physics.BoxCast(origin, boxHalfExtents, direction, out hitInfo, transform.rotation, castRange, ItemTargetForMask);
            
            if (hit)
            {
                
                
                if (hitInfo.collider.CompareTag("Player") || hitInfo.collider.CompareTag("Cars"))
                {
                    // set rocket initial speed based on our linear velocity
                    initialRocketSpeed = GetComponent<Rigidbody>().linearVelocity.magnitude * 1.1f; // add some extra speed

                    // first get the distance, if we are closer than a certain threshold, fire rocket
                    if (hitInfo.distance < 5f) // adjust close range threshold as needed
                    {
                        // get direction vector to the target inside our box collider
                        Vector3 directionToTarget = (hitInfo.collider.transform.position - transform.position).normalized;

                        fireRocketNonPredictive(directionToTarget, 5.0f, hitInfo, boxHalfExtents, origin, direction, castRange);

                    }
                    // not as close but still some what close
                    else if (hitInfo.distance < 15f) // adjust close range threshold as needed
                    {
                        // get direction vector to the target inside our box collider
                        Vector3 directionToTarget = (hitInfo.collider.transform.position - transform.position).normalized;

                        fireRocketNonPredictive(directionToTarget, 1.5f, hitInfo, boxHalfExtents, origin, direction, castRange);

                    }
                    else 
                    {
                        // get direction vector to the target inside our box collider
                        Vector3 directionToTarget = (hitInfo.collider.transform.position - transform.position).normalized;

                        // get the root game object of the target car
                        // if the game object tag is "player"
                        
                        GameObject targetRoot =
                        hitInfo.collider.GetComponentInParent<CarControllerAI>()?.gameObject ??
                        hitInfo.collider.GetComponentInParent<CarController>()?.gameObject ??
                        hitInfo.collider.gameObject;

                        fireRocketPredictive(directionToTarget, targetRoot, hitInfo, 
                            initialRocketSpeed, maxRocketSpeed, rocketAcceleration, rocketMass, 
                                firingAngleThreshold);

                    }

                }
                else
                {
                    Debug.DrawRay(origin, direction * castRange, Color.yellow);

                    // draw box cast for debugging
                    // DrawBoxCast(origin, boxHalfExtents, transform.rotation, transform.forward, castRange, Color.orange);

                    // random Rocket fire chance
                    // so we use the item randomly based on our race progress
                    // try this function only 1 time every 10 seconds
                    if (Time.frameCount % 600 == 0)
                    {
                        // this is based on race progress.
                        // the closer we are to finishing, the more likely we are to fire the Rocket when theres nothing nearby
                        fireRocketRandomChance();
                    }
                }

                
            }
        }

        // Missile Use Case
        if (itemHeld == "Missile")
        {
            RaycastHit hitInfo;
            float castRange = 225f;   // distance forward
            Vector3 boxHalfExtents = new Vector3(10f, 3.5f, 15f); // adjust box size as needed

            // Origin of cast
            Vector3 origin = scr_CarAISimple.getCarOrigin();

            LayerMask ItemTargetForMask = LayerMask.GetMask("Cars", "PlayerCars"); // Layer mask to filter for only Items

            // Forward direction
            Vector3 direction = transform.forward;

            // Perform BoxCast 
            // orientation of the box aligns with the car's rotation 
            bool hit = Physics.BoxCast(origin, boxHalfExtents, direction, out hitInfo, transform.rotation, castRange, ItemTargetForMask);

            if (hit)
            {

                if (hitInfo.collider.CompareTag("Player") || hitInfo.collider.CompareTag("Cars"))
                {
                    // first get the distance, if we are closer than a certain threshold, only fire missile when angle is small enough
                    if (hitInfo.distance < 10f) // adjust close range threshold as needed
                    {
                        
                        // get direction vector to the target inside our box collider
                        Vector3 directionToTarget = (hitInfo.collider.transform.position - transform.position);

                        fireMissileInRange(directionToTarget, 10f, hitInfo, boxHalfExtents, origin, direction, castRange);

                    }
                    else
                    {
                        // get direction vector to the target inside our box collider
                        Vector3 directionToTarget = (hitInfo.collider.transform.position - transform.position);

                        // they're inside the detection box, just fire missile
                        fireMissileInRange(directionToTarget, 30f, hitInfo, boxHalfExtents, origin, direction, castRange);

                    }

                }
                else
                {
                    Debug.DrawRay(origin, direction * castRange, Color.yellow);

                    // draw box cast for debugging
                    // DrawBoxCast(origin, boxHalfExtents, transform.rotation, transform.forward, castRange, Color.orange);

                    // random missile fire chance
                    // so we use the item randomly based on our race progress
                    // try this function only 1 time every 5 seconds
                    if (Time.frameCount % 300 == 0) 
                    {
                        // this is based on race progress.
                        // the closer we are to finishing, the more likely we are to fire the missile when theres nothing nearby
                        fireMissileRandomChance(); 
                    }

                }


            }

            
        }

        // Laser Use Case
        if (itemHeld == "Laser") 
        {
            // if this is true, fire laser, skip rest of the if statement
            if (fireLaserBurst == true) 
            {
                scr_ItemHandler.UseItemLaser();
                return;
            
            }

            RaycastHit hitInfo;
            float castRange = 150f;   // distance forward
            Vector3 boxHalfExtents = new Vector3(1.25f, 1.5f, 15f); // adjust box size as needed

            // Origin of cast
            Vector3 origin = scr_CarAISimple.getCarOrigin();

            LayerMask ItemTargetForMask = LayerMask.GetMask("Cars", "PlayerCars"); // Layer mask to filter for only Items

            // Forward direction
            Vector3 direction = transform.forward;

            // Perform BoxCast 
            // orientation of the box aligns with the car's rotation 
            bool hit = Physics.BoxCast(origin, boxHalfExtents, direction, out hitInfo, transform.rotation, castRange, ItemTargetForMask);

            if (hit)
            {
                // toggle bool for laser fire, as its a 3 round burst
                fireLaserBurst = true;
            }
            else 
            {
                // random Laser fire chance
                Debug.DrawRay(origin, direction * castRange, Color.yellow);

                // draw box cast for debugging
                // DrawBoxCast(origin, boxHalfExtents, transform.rotation, transform.forward, castRange, Color.orange);

                // random missile fire chance
                // so we use the item randomly based on our race progress
                // try this function only 1 time every 3 seconds
                if (Time.frameCount % 180 == 0)
                {
                    // this is based on race progress.
                    // the closer we are to finishing, the more likely we are to fire the missile when theres nothing nearby
                    fireLaserRandomChance();
                }

            }
        }

        // Use flamethrower when another car is in front of this one
        // or randomly when no other car is nearby, to get rid of it.
        if (itemHeld == "Flamethrower") 
        {
            // target zone in front of us
            // if targets are inside this zone, use flamethrower
            RaycastHit hitInfo;
            float castRange = 25f;   // distance forward
            Vector3 boxHalfExtents = new Vector3(6f, 4f, 2f); // adjust box size as needed

            // Origin of cast
            Vector3 origin = scr_CarAISimple.getCarOrigin();

            LayerMask ItemTargetForMask = LayerMask.GetMask("Cars", "PlayerCars"); // Layer mask to filter for only Items

            // Forward direction
            Vector3 direction = transform.forward;

            // Perform BoxCast 
            // orientation of the box aligns with the car's rotation 
            bool hit = Physics.BoxCast(origin, boxHalfExtents, direction, out hitInfo, transform.rotation, castRange, ItemTargetForMask);

            if (hit)
            {
                if (hitInfo.collider.CompareTag("Player") || hitInfo.collider.CompareTag("Cars"))
                {
                    // DrawBoxCast(origin, boxHalfExtents, transform.rotation, transform.forward, castRange, Color.green);
                    // use flamethrower
                    scr_ItemHandler.UseItemFlamethrower();

                }
                else
                {
                    // DrawBoxCast(origin, boxHalfExtents, transform.rotation, transform.forward, castRange, Color.yellow);
                }

            }
            // run random flamethrower use chance
            else
            {
                if (Time.frameCount % 420 == 0) // try this every 7 seconds
                {
                    // this is based on race progress.
                    // the further back in the race we are, the more likely we are to fire the flamethrower when theres nothing nearby
                    fireFlamethrowerRandomChance();
                }

            }
            
        }

        // use the orbital ray item 3 to 8 seconds upon getting it
        if (itemHeld == "Orbital Ray") 
        {

            // if we are position 0, dont run this logic
            if (position == 0) 
            {
                // debug your position
                // Debug.Log(gameObject.name + ": Not firing because Pos = " + position + ".");
                return;
            }

            // if we have completed race, dont run this logic
            if (scr_MyRaceProgress.GetCompletedRaceStatus() == true) 
            {
                // Debug.Log(gameObject.name + ": Not firing because of race completion status being true.");
                return;
            }

            // check if the car directly in front of us in the race has completed the race or not
            GameObject racerInFront = scr_raceCheckpointsScript.GetRacerByPosition(position - 1);

            // if this is a null entry, exit
            if (racerInFront == null) 
            {
                // Debug.Log(gameObject.name + ": Not firing because of racer in front is a null value.");
                return;
            }

            // if the racer in front of us completed the race, dont use, as the orbital ray targets the closest person to finishing a race that still hasnt completed it.
            if (racerInFront.GetComponent<scr_My_Race_Progress>().completedRace == true) 
            {
                // Debug.Log(gameObject.name + ": Not firing because of racer in front has completed the race.");
                return;
            
            }

            // every second, have a 25% to fire orbital ray
            // after 7 attempts, fire no matter what
            if (Time.frameCount % 60 == 0) // try this every 1 second
            {
                // this is based on race progress.
                // the further back in the race we are, the more likely we are to fire the flamethrower when theres nothing nearby
                fireOrbitalRayRandomChance();

                if (orbitalRayFireAttempts >= 7) 
                {
                    scr_ItemHandler.UseItemOrbitalRay();

                    // reset counter
                    orbitalRayFireAttempts = 0;
                }

                orbitalRayFireAttempts++;
            }
            
            
        }


        // shield use case
        // check if an offensive item is approaching us from behind within a certain range
        if (itemHeld == "Shield")
        {
            // check if we are being targeted by a flamethrower
            if (scr_CarHealth.IsInFlameArea()) 
            {
                // use shield to put out fire
                scr_ItemHandler.UseItemShield();
                return;
            }

            // check if we are in an ion beam
            if (scr_CarHealth.IsInIonBeam()) 
            {
                // use shield to block ion beam
                scr_ItemHandler.UseItemShield();
                return;
            }

            // check if we are in orbital Ray
            // check if we are in an ion beam
            if (scr_CarHealth.IsInOrbitalRay())
            {
                // use shield to block ion beam
                scr_ItemHandler.UseItemShield();
                return;
            }

            // if we arent in neither of those states, check behind us for offensive items
            // if there is an offensive item approaching us from behind, use shield
            RaycastHit hitInfo;
            float castRange = 25f;   // distance backwards
            Vector3 boxHalfExtents = new Vector3(15f, 5f, 7.5f); // adjust box size as needed

            // Origin of cast
            Vector3 origin = scr_CarAISimple.getCarOrigin();

            LayerMask ItemTargetForMask = LayerMask.GetMask("OffensiveItems", "Flamethrower"); // Layer mask to filter for only Items

            // backward direction
            Vector3 direction = -transform.forward;

            // Perform BoxCast 
            // orientation of the box aligns with the car's rotation 
            bool hit = Physics.BoxCast(origin, boxHalfExtents, direction, out hitInfo, transform.rotation, castRange, ItemTargetForMask);

            if (hit)
            {
                // There is an offensive item approaching us from behind, use shield
                scr_ItemHandler.UseItemShield();
                return;
            }

            // reverse direction to check for offensive items in front of us, such as mines
            hit = Physics.BoxCast(origin, boxHalfExtents, -direction, out hitInfo, transform.rotation, castRange * 0.75f, ItemTargetForMask);

            if (hit)
            {
                // There is an offensive item approaching us from behind, use shield
                scr_ItemHandler.UseItemShield();
                return;
            }

            // we have more health that we need
            else
            {
                // use randomized health pack function
                // so we use the item randomly based on our current health
                // try this function only 1 time every 3 seconds
                if (Time.frameCount % 180 == 0)
                {
                    shieldSelfChance();
                }

            }

        }

        // mine use case
        // check if there is a racer behind use that is within a certain range, and if so, use mine
        if (itemHeld == "Mine" || itemHeld == "EMP Mine")
        {
            // check if we are reversing
            if (scr_CarAISimple.getForwardAmount() < 0) 
            {
                // return and do not use mine
                return;
            }

            // if we arent in neither of those states, check behind us for offensive items
            // if there is an offensive item approaching us from behind, use shield
            RaycastHit hitInfo;
            float castRange = 12.5f;   // distance backwards
            Vector3 boxHalfExtents = new Vector3(2.5f, 5f, 2.5f); // adjust box size as needed

            // Origin of cast
            Vector3 origin = scr_CarAISimple.getCarOrigin();

            LayerMask ItemTargetForMask = LayerMask.GetMask("Cars", "PlayerCars", "Cops"); // Layer mask to filter for only Items

            // backward direction
            Vector3 direction = -transform.forward;

            // Perform BoxCast 
            // orientation of the box aligns with the car's rotation 
            bool hit = Physics.BoxCast(origin, boxHalfExtents, direction, out hitInfo, transform.rotation, castRange, ItemTargetForMask);

            if (hit)
            {
                // There is an car approaching us from behind, use Mine
                if (itemHeld == "EMP Mine") 
                {
                    scr_ItemHandler.UseItemMineEMP();
                }
                else 
                {
                    scr_ItemHandler.UseItemMine();
                }
                return;
            }
            // no collision, but we can use a random chance to use mine when no one is behind us
            else
            {
                // use randomized health pack function
                // so we use the item randomly based on our current health
                // try this function only 1 time every 5 seconds
                if (Time.frameCount % 300 == 0)
                {
                    useMineChance();
                }

            }

        }



        // Ghost ball use case
        if (itemHeld == "Ghosts") 
        {
            

            // target zone in front of us
            // if targets are inside this zone, use Ghosts
            RaycastHit hitInfo;
            float castRange = 75f;   // distance forward
            Vector3 boxHalfExtents = new Vector3(12f, 4f, 15f); // adjust box size as needed

            // Origin of cast
            Vector3 origin = scr_CarAISimple.getCarOrigin();

            LayerMask ItemTargetForMask = LayerMask.GetMask("Cars", "PlayerCars"); // Layer mask to filter for only Items

            // Forward direction
            Vector3 direction = transform.forward;

            // Perform BoxCast 
            // orientation of the box aligns with the car's rotation 
            bool hit = Physics.BoxCast(origin, boxHalfExtents, direction, out hitInfo, transform.rotation, castRange, ItemTargetForMask);

            if (hit)
            {
                if (hitInfo.collider.CompareTag("Player") || hitInfo.collider.CompareTag("Cars"))
                {
                    
                    // get car speed, if we are slower than 30 units per second
                    float speed = Vector3.Magnitude(scr_CarAISimple.getCarRigidbody().linearVelocity);

                    // if speed lower than 30 units per second, dont use ghosts.
                    if (speed < 30f)
                    {
                        return;
                    }

                    // DrawBoxCast(origin, boxHalfExtents, transform.rotation, transform.forward, castRange, Color.green);
                    // use Ghosts
                    scr_ItemHandler.UseItemGhosts();

                }
                
            }
            else 
            {
                if (Time.frameCount % 120 == 0) 
                {
                    // get car speed, if we are slower than 30 units per second
                    float speed = Vector3.Magnitude(scr_CarAISimple.getCarRigidbody().linearVelocity);

                    // if speed lower than 25 units per second, dont use ghosts.
                    if (speed < 25f)
                    {
                        return;
                    }

                    useGhostChance();
                }
                
            }

        }

        // Ion beam use case
        if (itemHeld == "Ion Beam")
        {
            // target zone in front of us
            // if targets are inside this zone, use flamethrower
            RaycastHit hitInfo;
            float castRange = 125f;   // distance forward
            Vector3 boxHalfExtents = new Vector3(0.25f, 2f, 1f); // adjust box size as needed

            // Origin of cast
            Vector3 origin = scr_CarAISimple.getCarOrigin();

            LayerMask ItemTargetForMask = LayerMask.GetMask("Cars", "PlayerCars"); // Layer mask to filter for only Items

            // Forward direction
            Vector3 direction = transform.forward;

            // Perform BoxCast 
            // orientation of the box aligns with the car's rotation 
            bool hit = Physics.BoxCast(origin, boxHalfExtents, direction, out hitInfo, transform.rotation, castRange, ItemTargetForMask);

            if (hit)
            {
                if (hitInfo.collider.CompareTag("Player") || hitInfo.collider.CompareTag("Cars"))
                {
                    // get ray from origin to target
                    Vector3 rayToTarget = (hitInfo.collider.transform.position - origin).normalized;

                    // create ray from origin to collision point
                    Ray ray = new Ray(origin, rayToTarget);

                    // raycast hit info to see if we have clear line of sight to target
                    RaycastHit ionBeamHitInfo;

                    // check if there is a clear line of sight to the target
                    if (Physics.Raycast(ray, out ionBeamHitInfo, castRange, ItemTargetForMask))
                    {
                        if (ionBeamHitInfo.collider == hitInfo.collider)
                        {
                            // clear line of sight to target, use ion beam
                            scr_ItemHandler.UseItemIonBeam();
                            
                        }
                    }

                }
                else
                {
                     // DrawBoxCast(origin, boxHalfExtents, transform.rotation, transform.forward, castRange, Color.yellow);
                }

            }
            // run random ion beam use chance
            else
            {
                //DrawBoxCast(origin, boxHalfExtents, transform.rotation, transform.forward, castRange, Color.red);

                if (Time.frameCount % 420 == 0) // try this every 7 seconds
                {
                    // this is based on race progress.
                    // the further back in the race we are, the more likely we are to fire the flamethrower when theres nothing nearby
                    IonBeamRandomChance();
                }

            }
        }
        


    }


    // Nitro Use case Hint
    // toggle sInNitroTriggerZone when we enter a nitro trigger zone to true
    private void OnTriggerEnter(Collider other)
    {
        // if we collide with Nitro Trigger volume
        if (other.gameObject.CompareTag("NitroZone"))
        {
            isInNitroTriggerZone = true;
        }
    }

    // switch isInNitroTriggerZone to false when we exit a nitro trigger zone
    private void OnTriggerExit(Collider other)
    {
        // if we exit a Nitro Trigger volume
        if (other.gameObject.CompareTag("NitroZone"))
        {
            isInNitroTriggerZone = false;
        }
    }

    // start of rocket firing functions -------------------------------

    public static void DrawBoxCast(Vector3 origin, Vector3 halfExtents, Quaternion orientation, Vector3 direction, float distance, Color color)
    {
        // Calculate the 8 corners of the box at the start and end of the cast
        Vector3[] startPoints = new Vector3[8];
        Vector3[] endPoints = new Vector3[8];

        // Local corner positions
        Vector3[] corners = new Vector3[8]
        {
        new Vector3( halfExtents.x,  halfExtents.y,  halfExtents.z),
        new Vector3( halfExtents.x,  halfExtents.y, -halfExtents.z),
        new Vector3( halfExtents.x, -halfExtents.y,  halfExtents.z),
        new Vector3( halfExtents.x, -halfExtents.y, -halfExtents.z),
        new Vector3(-halfExtents.x,  halfExtents.y,  halfExtents.z),
        new Vector3(-halfExtents.x,  halfExtents.y, -halfExtents.z),
        new Vector3(-halfExtents.x, -halfExtents.y,  halfExtents.z),
        new Vector3(-halfExtents.x, -halfExtents.y, -halfExtents.z)
        };

        // Compute world positions for start and end boxes
        for (int i = 0; i < 8; i++)
        {
            startPoints[i] = origin + orientation * corners[i];
            endPoints[i] = startPoints[i] + direction.normalized * distance;
        }

        // Draw edges for a box (4 top edges, 4 bottom edges, 4 vertical edges)
        void DrawBox(Vector3[] pts)
        {
            // Top square
            Debug.DrawLine(pts[0], pts[1], color);
            Debug.DrawLine(pts[1], pts[3], color);
            Debug.DrawLine(pts[3], pts[2], color);
            Debug.DrawLine(pts[2], pts[0], color);

            // Bottom square
            Debug.DrawLine(pts[4], pts[5], color);
            Debug.DrawLine(pts[5], pts[7], color);
            Debug.DrawLine(pts[7], pts[6], color);
            Debug.DrawLine(pts[6], pts[4], color);

            // Vertical edges
            Debug.DrawLine(pts[0], pts[4], color);
            Debug.DrawLine(pts[1], pts[5], color);
            Debug.DrawLine(pts[2], pts[6], color);
            Debug.DrawLine(pts[3], pts[7], color);
        }

        // Draw start box
        DrawBox(startPoints);

        // Draw end box
        DrawBox(endPoints);

        // Connect corresponding corners between start and end
        for (int i = 0; i < 8; i++)
        {
            Debug.DrawLine(startPoints[i], endPoints[i], color);
        }
    }

    // predictive rocket firing function
    // get direction to target as input
    // get target velocity and our rocket velocity to predict where and when to fire
    private void fireRocketPredictive(Vector3 directionToTarget, GameObject targetObject, RaycastHit hitInfo,
        float rocketInitialSpeed, float maxRocketSpeed, float rocketAcceleration, float rocketMass,
            float firingAngleThreshold)
    {
        // ----------------------------
        // 1. Extract target state
        // ----------------------------
        Rigidbody rb = targetObject.GetComponent<Rigidbody>();
        Vector3 targetVel = rb != null ? rb.linearVelocity : Vector3.zero;

        float targetAcc;
        if (hitInfo.collider.CompareTag("Cars")) 
        {
            // 
            if (targetObject.GetComponentInParent<CarControllerAI>() != null)
            {
                targetAcc = targetObject.GetComponentInParent<CarControllerAI>().getAcceleration();
            }
            else 
            {
                targetAcc = 0;
            }

        }
        else if (hitInfo.collider.CompareTag("Player")) 
        {
            if (targetObject.GetComponentInParent<CarController>() != null)
            {
                targetAcc = targetObject.GetComponentInParent<CarController>().getAcceleration();
            }
            else 
            {
                targetAcc = 0;
            }
        }
        else
        { 
            targetAcc = 0; 

        }

        Vector3 targetAccVec = targetAcc * targetObject.transform.forward;
        Vector3 targetPos = targetObject.transform.position;

        // ----------------------------
        // 2. Rocket launch geometry
        // ----------------------------
        Vector3 rocketPos =
            transform.position
            + transform.forward * scr_ItemHandler.getRocketSpawnOffset()
            + Vector3.up * scr_ItemHandler.getRocketSpawnHeightOffset();

        Vector3 fwd = transform.forward;

        // ----------------------------
        // 3. Try to find future intercept along forward direction only
        // ----------------------------
        float tHit = FindStraightLineInterceptTime(
            rocketPos, fwd,
            targetPos, targetVel, targetAccVec,
            rocketInitialSpeed, rocketAcceleration, maxRocketSpeed
        );

        if (tHit < 0f)
            return; // no intercept possible

        // Predicted intercept position
        Vector3 predictedTargetPos =
            targetPos
            + targetVel * tHit
            + 0.5f * targetAccVec * (tHit * tHit);

        // --------- DEBUG DATA ------------------------------------
        debugHasSolution = true;
        debugInterceptPoint = predictedTargetPos;

        // Build target arc for visualization
        debugTargetArc.Clear();
        float debugArcDuration = Mathf.Min(tHit, 5f);
        for (float t = 0; t <= debugArcDuration; t += 0.1f)
        {
            Vector3 pos =
                targetPos +
                targetVel * t +
                0.5f * targetAccVec * (t * t);

            debugTargetArc.Add(pos);
        }

        // Build rocket path visualization
        debugRocketPath.Clear();
        Vector3 rocketStart = rocketPos;

        float dt = 0.1f;
        float currentSpeed = rocketInitialSpeed;
        Vector3 currentPos = rocketStart;

        for (float t = 0; t <= debugArcDuration; t += dt)
        {
            // accelerate rocket
            currentSpeed = Mathf.Min(currentSpeed + rocketAcceleration * dt, maxRocketSpeed);
            currentPos += transform.forward * currentSpeed * dt;

            debugRocketPath.Add(currentPos);
        }


        // Direction to intercept point
        Vector3 aimDir = (predictedTargetPos - rocketPos).normalized;

        // ----------------------------
        // 4. Check angular threshold
        // ----------------------------
        float angle = Vector3.Angle(fwd, aimDir);
        if (angle > firingAngleThreshold)
            return; // shooter isn't pointing close enough

        // ----------------------------
        // 5. FIRE
        // ----------------------------
        scr_ItemHandler.UseItemRocket(); // rocket fired straight
    }


    // non-predictive rocket firing function
    // get direction to target as input
    // check if angle towards target is within angle threshold to fire rocket, then fire
    private void fireRocketNonPredictive(Vector3 directionToTarget, float angleThreshold, RaycastHit hitInfo, Vector3 boxHalfExtents, 
            Vector3 origin, Vector3 direction, float castRange) 
    {
        // get the angle between the cars forward vector and the vector towards our target
        float angleToTarget = Vector3.SignedAngle(transform.forward, directionToTarget, Vector3.up);

        // do a physics ray cast from the cars forward vector
        Ray rayToTarget = new Ray(origin, directionToTarget);
        // layer mask to ignore terrain and obstacles
        LayerMask layerMask = LayerMask.GetMask("PlayerCars", "Cars");
        if (Physics.Raycast(rayToTarget, out RaycastHit forwardHitInfo, castRange, layerMask))
        {
            
            if (Mathf.Abs(angleToTarget) < (angleThreshold)) // adjust angle threshold as needed
            {
                // angle is small enough to fire rocket
                // use rocket
                scr_ItemHandler.UseItemRocket();

                // Debug.Log("Rocket used by " + gameObject.name + " on target " + hitInfo.collider.name + " at close range.");

                // Debug.DrawRay(origin, direction * castRange, Color.green);

                // draw box cast for debugging
                // DrawBoxCast(origin, boxHalfExtents, transform.rotation, transform.forward, castRange, Color.green);

            }
            else 
            {
                // Debug.DrawRay(origin, directionToTarget * castRange, Color.cyan);

                // DrawBoxCast(origin, boxHalfExtents, transform.rotation, transform.forward, castRange, Color.cyan);

            }

            
        }
        else
        {
            // angle too large, dont fire
            // Debug.DrawRay(origin, direction * castRange, Color.magenta);

            // draw box cast for debugging
            // DrawBoxCast(origin, boxHalfExtents, transform.rotation, transform.forward, castRange, Color.magenta);


        }


    }

    // calculate rocket intercept time function
    private float FindStraightLineInterceptTime(Vector3 rocketPos, Vector3 forward,
        Vector3 targetPos, Vector3 targetVel, Vector3 targetAcc,
            float v0, float accel, float vmax)
    {
        const int steps = 45;     // search resolution
        const float dt = 0.05f;    // search step
        const float lateralTolerance = 1f; // how close target must be to forward line

        for (int i = 1; i < steps; i++)
        {
            float t = i * dt;

            // Rocket forward distance traveled at time t (accelerating)
            float rocketSpeed = Mathf.Min(v0 + accel * t, vmax);
            float dist;
            float tToMax = (vmax - v0) / accel;

            if (t <= tToMax)
            {
                dist = v0 * t + 0.5f * accel * t * t;
            }
            else
            {
                float accelDist = v0 * tToMax + 0.5f * accel * tToMax * tToMax;
                dist = accelDist + vmax * (t - tToMax);
            }

            Vector3 rocketPoint = rocketPos + forward * dist;

            // Target at time t
            Vector3 targetFuture =
                targetPos +
                targetVel * t +
                0.5f * targetAcc * t * t;

            // Compute lateral distance from rocket's forward line
            Vector3 toTarget = targetFuture - rocketPos;
            float lateral = Vector3.Magnitude(toTarget - Vector3.Project(toTarget, forward));

            // If lateral distance small enough → hit possible
            if (lateral < lateralTolerance)
                return t;
        }

        return -1f; // no intercept solution
    }

    // debug gizmos to visualize rocket firing solution
    private void OnDrawGizmos()
    {
        if (!debugHasSolution)
            return;

        // --------------------------
        // 1. Draw predicted intercept point
        // --------------------------
        Gizmos.color = Color.yellow;
        Gizmos.DrawSphere(debugInterceptPoint, 0.5f);

        // Cross marker
        float c = 1f;
        Gizmos.DrawLine(debugInterceptPoint + Vector3.right * c, debugInterceptPoint - Vector3.right * c);
        Gizmos.DrawLine(debugInterceptPoint + Vector3.up * c, debugInterceptPoint - Vector3.up * c);
        Gizmos.DrawLine(debugInterceptPoint + Vector3.forward * c, debugInterceptPoint - Vector3.forward * c);


        // --------------------------
        // 2. Draw target predicted motion arc
        // --------------------------
        Gizmos.color = Color.green;
        for (int i = 0; i < debugTargetArc.Count - 1; i++)
        {
            Gizmos.DrawLine(debugTargetArc[i], debugTargetArc[i + 1]);
        }


        // --------------------------
        // 3. Draw rocket predicted forward path
        // --------------------------
        Gizmos.color = Color.red;
        for (int i = 0; i < debugRocketPath.Count - 1; i++)
        {
            Gizmos.DrawLine(debugRocketPath[i], debugRocketPath[i + 1]);
        }
    }

    // random Rocket fire chance function
    private void fireRocketRandomChance()
    {
        // get total number of checkpoints
        // get our current checkpoint index
        // generate a random number between 0 and total checkpoints
        // if the random number equals to our current checkpoint index or is lower, fire Rocket
        int totalCheckpoints = scr_MyRaceProgress.RaceCheckpointTransforms.Count;
        int currentCheckpointIndex = scr_MyRaceProgress.nextCheckpointIndex;
        int randomValue = Random.Range(0, totalCheckpoints);
        if (randomValue <= currentCheckpointIndex)
        {
            // use Rocket
            scr_ItemHandler.UseItemRocket();
            // Debug.Log("Rocket used by " + gameObject.name + " at random chance at checkpoint " + currentCheckpointIndex + ".");

        }
    }

    // end of rocket firing functions ------------------------------

    // start of missile firing functions -------------------------------
    // fire missile at close range only when angle to target is small enough
    private void fireMissileInRange(Vector3 directionToTarget, float angleThreshold, RaycastHit hitInfo, Vector3 boxHalfExtents,
            Vector3 origin, Vector3 direction, float castRange)
    {
        // check clearance
        // if the ray hits terrain or obstacles, do not fire missile
        LayerMask clearanceLayerMask = LayerMask.GetMask("Terrain", "Obstacles");

        // range and origin 
        Ray rayClearance = new Ray(origin, transform.forward);

        // clearance check range
        float clearanceCheckRange = 7f; // amount of units ahead

        // if ray hits something in the clearance layer mask
        // exit function
        RaycastHit clearanceHit;

        if (Physics.Raycast(rayClearance, out clearanceHit, clearanceCheckRange, clearanceLayerMask))
        {
            // there is an obstacle in the way, do not fire missile
            return;
        }


        // get the angle between the cars forward vector and the vector towards our target
        float angleToTarget = Vector3.SignedAngle(transform.forward.normalized, directionToTarget.normalized, Vector3.up);

        // make angle positive
        float absAngleToTarget = Mathf.Abs(angleToTarget);

        if (absAngleToTarget < (angleThreshold)) // adjust angle threshold as needed
        {
            // angle is small enough to fire missile

            // set the homing target
            int desiredTargetPositionIndex = position - 1;

            // if our desired target position index is less than 0, set it to the last place racer
            if (desiredTargetPositionIndex < 0) 
            {
                desiredTargetPositionIndex = scr_raceCheckpointsScript.Racers.Count() - 1;
            }

            GameObject desiredTargetRacer = scr_raceCheckpointsScript.GetRacerByPosition(desiredTargetPositionIndex);

            int positionOneSpotAhead = position - 1;

            // if the value is negative, set it to last place racer
            if (positionOneSpotAhead < 0) 
            {
                positionOneSpotAhead = scr_raceCheckpointsScript.Racers.Count() - 1;

            }

            if (positionOneSpotAhead == desiredTargetPositionIndex)
            {
                // use missile
                scr_ItemHandler.UseItemMissile();
                // Debug.Log("Missile used by " + gameObject.name + " on target " + hitInfo.collider.name + " at close range.");

                // Debug.DrawRay(origin, directionToTarget, Color.green);

                // draw box cast for debugging
                // DrawBoxCast(origin, boxHalfExtents, transform.rotation, transform.forward, castRange, Color.green);

                // debug line, what is the position of the target racer
                // Debug.Log("Desired Targeted Racer: " + desiredTargetRacer.name + " Position: " + (desiredTargetPositionIndex + 1).ToString() + ", The position a spot ahead of us: " + (positionOneSpotAhead).ToString());
            }
            else 
            {
                // draw ray for debugging
                //Debug.DrawRay(origin, directionToTarget, Color.orange);

                // Debug.Log("Desired Targeted Racer: " + desiredTargetRacer.name + " Position: " + (desiredTargetPositionIndex + 1).ToString() + ", The position a spot ahead of us: " + (positionOneSpotAhead).ToString());

            }

        }
        else
        {
            // angle too large, dont fire
            // Debug.DrawRay(origin, directionToTarget * castRange, Color.cyan);
            // DrawBoxCast(origin, boxHalfExtents, transform.rotation, transform.forward, castRange, Color.cyan);
            // Debug.DrawRay(origin, directionToTarget, Color.red);
        }
        
        // draw the ray from the front of the car
        // Debug.DrawRay(origin, transform.forward * 12, Color.white);
    }

    // random missile fire chance function
    private void fireMissileRandomChance() 
    {
        // get total number of checkpoints
        // get our current checkpoint index
        // generate a random number between 0 and total checkpoints
        // if the random number equals to our current checkpoint index or is lower, fire missile
        int totalCheckpoints = scr_MyRaceProgress.RaceCheckpointTransforms.Count;
        int currentCheckpointIndex = scr_MyRaceProgress.nextCheckpointIndex;
        int randomValue = Random.Range(0, totalCheckpoints);
        if (randomValue <= currentCheckpointIndex)
        {
            // use missile
            scr_ItemHandler.UseItemMissile();
            // Debug.Log("Missile used by " + gameObject.name + " at random chance at checkpoint " + currentCheckpointIndex + ".");
        }
    }

    // end of missile firing function -------------------------------

    // laser fire random chance function
    private void fireLaserRandomChance()
    {
        // if there is a car behind us (close enough that you would see it from the camera view)
        // do not use health pack prematurely, save it on the chance the person behind may have an offensive item

        RaycastHit hitInfo;
        float castRange = 10f;   // distance backward
        Vector3 boxHalfExtents = new Vector3(10f, 2.5f, 1f); // adjust box size as needed

        // Origin of cast
        Vector3 origin = scr_CarAISimple.getCarOrigin();

        LayerMask ItemTargetForMask = LayerMask.GetMask("Cars", "PlayerCars"); // Layer mask to filter for only Items

        // backward direction
        Vector3 direction = -transform.forward;

        // Perform BoxCast 
        // orientation of the box aligns with the car's rotation 
        bool hit = Physics.BoxCast(origin, boxHalfExtents, direction, out hitInfo, transform.rotation, castRange, ItemTargetForMask);

        if (hit)
        {
            // There is a car close behind us
            // do not use item when above hp heal threshold
            return;
        }
        else
        {
            // If there isnt anyone behind us, roll random laser fire chance
            int randomLaserRoll = Random.Range(0, scr_raceCheckpointsScript.Racers.Count);

            // if the randomly generated number is higher than our current racer position, fire laser when no one is nearby
            // the odds to use laser are are higher the further back we are in the race
            if (randomLaserRoll <= position + 1)
            {
                // use laser burst
                fireLaserBurst = true;

            }

        }
    }

    // switch laser fire back to false
    // accessed in the item handler script
    public bool setFireLaserBurstToggle(bool laserFireToggle) 
    {
        fireLaserBurst = laserFireToggle;
        return fireLaserBurst;
    }

    // health use case when above heal threshold
    private void healSelfChance() 
    {
        // if there is a car behind us (close enough that you would see it from the camera view)
        // do not use health pack prematurely, save it on the chance the person behind may have an offensive item

        RaycastHit hitInfo;
        float castRange =25f;   // distance forward
        Vector3 boxHalfExtents = new Vector3(10f, 3.5f, 5f); // adjust box size as needed

        // Origin of cast
        Vector3 origin = scr_CarAISimple.getCarOrigin();

        LayerMask ItemTargetForMask = LayerMask.GetMask("Cars", "PlayerCars"); // Layer mask to filter for only Items

        // backward direction
        Vector3 direction = -transform.forward;

        // Perform BoxCast 
        // orientation of the box aligns with the car's rotation 
        bool hit = Physics.BoxCast(origin, boxHalfExtents, direction, out hitInfo, transform.rotation, castRange, ItemTargetForMask);

        if (hit)
        {
            // There is a car close behind us
            // do not use item when above hp heal threshold
            return;
        }
        // if we are in last, dont hold onto heal item, it does nothing for us to catch up to racers
        else if ((position + 1) == scr_raceCheckpointsScript.Racers.Count) 
        {
            // use health pack
            scr_ItemHandler.UseItemHealthPack();
        }
        else
        {
            // If there isnt anyone behind us, roll random heal chance
            int randomHealRoll = Random.Range(0, scr_CarHealth.GetMaxHealth());

            // if the randomly generated number is higher than our current health, heal
            // the odds to heal are higher the lower our current health
            if (randomHealRoll >= scr_CarHealth.GetCurrentHealth())
            {
                // use health pack
                scr_ItemHandler.UseItemHealthPack();

            }

        }

    }

    // random flamethrower fire chance function
    private void fireFlamethrowerRandomChance()
    {
        // if there is someone behind us close by, do not use flamethrower prematurely
        RaycastHit hitInfo;
        float castRange = 20f;   // distance backwards
        Vector3 boxHalfExtents = new Vector3(10f, 3.5f, 5f); // adjust box size as needed

        // Origin of cast
        Vector3 origin = scr_CarAISimple.getCarOrigin();

        LayerMask ItemTargetForMask = LayerMask.GetMask("Cars", "PlayerCars"); // Layer mask to filter for only Items

        // backward direction
        Vector3 direction = -transform.forward;

        // Perform BoxCast 
        // orientation of the box aligns with the car's rotation 
        bool hit = Physics.BoxCast(origin, boxHalfExtents, direction, out hitInfo, transform.rotation, castRange, ItemTargetForMask);

        if (hit)
        {
            // There is a car close behind us
            // do not use item when above hp heal threshold
            return;
        }

        // roll random flamethrower fire chance
        int randomFlamethrowerRoll = Random.Range(0, scr_raceCheckpointsScript.Racers.Count);

        // the further back we are in the race, the more likely we are to use flamethrower at random
        if (randomFlamethrowerRoll <= position + 1)
        {
            // use flamethrower
            scr_ItemHandler.UseItemFlamethrower();
        }

    }

    // random Ion Beam fire chance function
    private void IonBeamRandomChance()
    {
        // if there is someone behind us close by, do not use flamethrower prematurely
        RaycastHit hitInfo;
        float castRange = 20f;   // distance backwards
        Vector3 boxHalfExtents = new Vector3(10f, 3.5f, 5f); // adjust box size as needed

        // Origin of cast
        Vector3 origin = scr_CarAISimple.getCarOrigin();

        LayerMask ItemTargetForMask = LayerMask.GetMask("Cars", "PlayerCars"); // Layer mask to filter for only Items

        // backward direction
        Vector3 direction = -transform.forward;

        // Perform BoxCast 
        // orientation of the box aligns with the car's rotation 
        bool hit = Physics.BoxCast(origin, boxHalfExtents, direction, out hitInfo, transform.rotation, castRange, ItemTargetForMask);

        if (hit)
        {
            // There is a car close behind us
            // do not use item when above hp heal threshold
            return;
        }

        // roll random flamethrower fire chance
        int IonBeamRoll = Random.Range(0, scr_raceCheckpointsScript.Racers.Count);

        // the further back we are in the race, the more likely we are to use flamethrower at random
        if (IonBeamRoll <= position + 1)
        {
            // use flamethrower
            scr_ItemHandler.UseItemIonBeam();
        }

    }


    // health use case when above heal threshold
    private void shieldSelfChance()
    {
        // if there is a car behind us (close enough that you would see it from the camera view)
        // do not use shield prematurely, save it on the chance the person behind may have an offensive item

        RaycastHit hitInfo;
        float castRange = 50f;   // distance backward
        Vector3 boxHalfExtents = new Vector3(10f, 3.5f, 5f); // adjust box size as needed

        // Origin of cast
        Vector3 origin = scr_CarAISimple.getCarOrigin();

        LayerMask ItemTargetForMask = LayerMask.GetMask("Cars", "PlayerCars"); // Layer mask to filter for only Items

        // backward direction
        Vector3 direction = -transform.forward;

        // Perform BoxCast 
        // orientation of the box aligns with the car's rotation 
        bool hit = Physics.BoxCast(origin, boxHalfExtents, direction, out hitInfo, transform.rotation, castRange, ItemTargetForMask);

        if (hit)
        {
            // There is a car close behind us
            // do not use item when above hp heal threshold
            return;
        }
        // if we are in last, dont hold onto heal item, it does nothing for us to catch up to racers
        else if ((position + 1) == scr_raceCheckpointsScript.Racers.Count)
        {
            // use health pack
            scr_ItemHandler.UseItemShield();
        }
        else
        {
            // If there isnt anyone behind us, roll random heal chance
            int randomShieldRoll = Random.Range(0, scr_raceCheckpointsScript.Racers.Count);

            // if the randomly generated number is higher than our current health, heal
            // the odds to heal are higher the lower our current health
            if (randomShieldRoll <= (position + mineUseChanceIncrementer))
            {
                // use health pack
                scr_ItemHandler.UseItemShield();

                // reset incrementer on successful use
                mineUseChanceIncrementer = 0;
            }
            else 
            { 
                // on fail increment mine use chance, so the next attempt is more likely to pass
                mineUseChanceIncrementer++;

            }

        }

    }

    // Mine use case
    private void useMineChance()
    {
        if ((position + 1) == scr_raceCheckpointsScript.Racers.Count)
        {
            // use Mine
            if (itemHeld == "EMP Mine")
            {
                scr_ItemHandler.UseItemMineEMP();
            }
            else
            {
                scr_ItemHandler.UseItemMine();
            }
        }
        else
        {
            // If there isnt anyone behind us, roll random Mine chance
            int randomMineRoll = Random.Range(0, scr_raceCheckpointsScript.Racers.Count);

            // the closer we are to last place, the more likely we are to use Mine when no one is nearby
            if (randomMineRoll <= position + 1)
            {
                // use Mine
                if (itemHeld == "EMP Mine")
                {
                    scr_ItemHandler.UseItemMineEMP();
                }
                else
                {
                    scr_ItemHandler.UseItemMine();
                }
            }

        }

    }
    // Use ghost case 
    private void useGhostChance()
    {
        // increase odds of using ghost the further back we are
        // if we are in last, dont hold onto heal item, it does nothing for us to catch up to racers
        if ((position + 1) == scr_raceCheckpointsScript.Racers.Count)
        {
            // use health pack
            scr_ItemHandler.UseItemShield();
        }
        else
        {
            // If there isnt anyone behind us, roll random heal chance
            int randomGhostRoll = Random.Range(0, scr_raceCheckpointsScript.Racers.Count);

            // if the randomly generated number is higher than our current health, heal
            // the odds to heal are higher the lower our current health
            if (randomGhostRoll <= position)
            {
                // use health pack
                scr_ItemHandler.UseItemGhosts();

            }

        }

    }

    // Orbital Ray Use Case
    private void fireOrbitalRayRandomChance() 
    {
        // roll random flamethrower fire chance
        int randomOrbitalRayRoll = Random.Range(0, 4);

        // 25% chance to fire orbital ray when this function is called, adjust as needed
        if (randomOrbitalRayRoll == 0) 
        {
            scr_ItemHandler.UseItemOrbitalRay();

            // reset counter
            orbitalRayFireAttempts = 0;
        } 
    }
}
