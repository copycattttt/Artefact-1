using Unity.VisualScripting;
using UnityEditor.Searcher;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem.XR;
using static UnityEngine.GraphicsBuffer;

public class AIController : MonoBehaviour
{
    private AIBehaviour aiBehaviour;
    private NavMeshAgent agent;

    public Transform player;

    [Header("Score system")]
    [SerializeField] private options[] possibleActions;
    [SerializeField] private string bestOption;
    [SerializeField] private bool isChasing;

    [Header("Tunnels")]
    [SerializeField] private int maxTunnels;
    public bool preventDouble;

    [Header("Stage Control")]
    public bool FrontStage;
    [SerializeField] private bool pushTowardsPlayer;
    [SerializeField] private float pushTowardsCDReset;
    private float pushTowardsCoolDown;
    [SerializeField] private float playerRange;
    [SerializeField] private float minRangeFromPlayer;
    [SerializeField] private float frontStageTimerMax;
    [SerializeField] private float frontStageTimer;
    private bool preDecided;

    private void Start()
    {
        aiBehaviour = GetComponent<AIBehaviour>();
        agent = GetComponent<NavMeshAgent>();

        pushTowardsCoolDown = pushTowardsCDReset;
    }

    private void Update()
    {
        //handle switching between frontstage and backstage
        if (FrontStage)
        {
            //handles pushing the ai into an area near the player
            float distance = Vector3.Distance(transform.position, player.position);

            if (distance > playerRange)
            {
                if (pushTowardsCoolDown <= 0)
                {
                    pushTowardsPlayer = true;
                    pushTowardsCoolDown = pushTowardsCDReset;
                }
                else
                {
                    pushTowardsCoolDown -= 1 * Time.deltaTime;
                }
            }
            else
            {
                pushTowardsPlayer = false;

                //timer for switching out of frontstage, ran in this part so its only changed when in the frontstage radius round the player
                frontStageTimer += 1 * Time.deltaTime;

                if (frontStageTimer >= frontStageTimerMax)
                {
                    frontStageTimer = frontStageTimerMax;
                    FrontStage = false;
                }
            }
        }
        else
        {
            //timer for switching to frontstage
            frontStageTimer -= 1 * Time.deltaTime;

            if (frontStageTimer <= 0)
            {
                frontStageTimer = 0;
                FrontStage = true;
            }
        }
    }

    //Scoring system functions
    public void ChooseAction()
    {
        //Buckets tasks based on if the player is being chased
        if (isChasing)
        {
            possibleActions[0].score = 0;
            possibleActions[1].score = 0;
            possibleActions[2].score = 0;
        }
        else
        {
            possibleActions[0].score = 2f;
            possibleActions[1].score = ScoreTunnel();
            possibleActions[2].score = ScoreMakeTunnel();
        }

        float bestScore = 0;

        for (int i = 0; i < possibleActions.Length; i++)
        {
            if (bestScore < possibleActions[i].score)
            {
                bestScore = possibleActions[i].score;
                bestOption = possibleActions[i].optionName;
            }
        }

        //runs the appropiate function depending on which has the best score
        switch (bestOption)
        {
            case "Search":
                float distance = Vector3.Distance(transform.position, aiBehaviour.target);                

                if (distance < aiBehaviour.stoppingRange)
                {
                    aiBehaviour.target = DecideNextLocation(aiBehaviour.randomPointRange);
                    agent.SetDestination(aiBehaviour.target);
                }
                else
                {
                    agent.SetDestination(aiBehaviour.target);
                }

                break;
            case "Tunnel":
                aiBehaviour.StartTunnel();
                break;
            case "MakeTunnel":
                if (preventDouble == false) //prevent double is checked and changed to prevent more than 1 tunnel spawning at once
                {
                    preventDouble = true;
                    aiBehaviour.MakeTunnel();
                }
                break;
            case "ChargePlayer":
                break;
            case "CutOffPlayer":
                break;
            default:
                break;
        }
    }

    /// <summary>
    /// scores using tunnels based on if the AI is in frontstage and if it needs to be pushed towards the player
    /// </summary>
    /// <returns>final score for tunnel action</returns>
    private float ScoreTunnel()
    {
        float newScore = 0f;
        float smallestDist = 0f;

        Transform newTarget = null;

        if (!FrontStage)
        {
            newScore = 100f;
        }
        else if (pushTowardsPlayer)
        {
            float playerTunnelDist = 0f;
            aiBehaviour.target = DecideNextLocation(aiBehaviour.randomPointRange);

            //Gets the closest tunnel hole to the player
            for (int i = 0; i < aiBehaviour.tunnelHoles.Count; i++)
            {
                float distance = Vector3.Distance(player.transform.position, aiBehaviour.tunnelHoles[i].transform.position);

                if (playerTunnelDist == 0)
                {
                    playerTunnelDist = distance;
                    newTarget = aiBehaviour.tunnelHoles[i].transform;
                }
                else if (distance < playerTunnelDist)
                {
                    playerTunnelDist = distance;
                    newTarget = aiBehaviour.tunnelHoles[i].transform;
                }
            }

            //gets the distance to the closest tunnel to the AI
            float tunnelDist = Vector3.Distance(transform.position, aiBehaviour.closestTunnel.position);

            //sets the score to 5 if the distance to the player is more than the time to use a tunnel
            if (tunnelDist + playerTunnelDist * 1.5f < Vector3.Distance(transform.position, aiBehaviour.target))
            {
                newScore = 5f;
                aiBehaviour.targetTunnel = newTarget;
            }
        }
        else
        {
            smallestDist = Vector3.Distance(transform.position, aiBehaviour.closestTunnel.position);

            float distValue = smallestDist * 0.00025f;
            newScore = aiBehaviour.areaTime * distValue;
        }

        return newScore;
    }

    /// <summary>
    /// calculates the score for the MakeTunnel action
    /// </summary>
    /// <returns>the final score for MakeTunnel action</returns>
    private float ScoreMakeTunnel()
    {
        float newScore = 0f;
        float smallestDist = 0f;

        if (aiBehaviour.tunnelHoles.Count < maxTunnels)
        {
            smallestDist = Vector3.Distance(transform.position, aiBehaviour.closestTunnel.position);

            float tunnelsLeft = maxTunnels / aiBehaviour.tunnelHoles.Count;
            float distValue = smallestDist * 0.005f;

            newScore = distValue * tunnelsLeft;
        }

        return newScore;
    }

    //Random movement functions

    /// <summary>
    /// determines wether the next position should be near the player or a random position near itself
    /// it then runs RandomNavmeshLocation from different positions depending on which it does
    /// </summary>
    /// <param name="range">the area around either the player or itself to choose the random position from</param>
    /// <returns></returns>
    public Vector3 DecideNextLocation(float range)
    {
        Vector3 target = transform.position;

        if (pushTowardsPlayer == false)
        {
            target = RandomNavmeshLocation(range, transform.position);
        }
        else
        {
            target = RandomNavmeshLocation(playerRange, player.position);

            float distance = Vector3.Distance(player.position, target);

            while (distance < minRangeFromPlayer)
            {
                target = RandomNavmeshLocation(playerRange, player.position);
                distance = Vector3.Distance(transform.position, target);

                if (distance > minRangeFromPlayer)
                {
                    break;
                }
            }
        }

        return target;
    }

    /// <summary>
    /// Gets a random location on the navmesh
    /// </summary>
    /// <param name="radius">the radius to get the position in</param>
    /// <param name="basePosition">the position of the radiuses centre such as the player</param>
    /// <returns>a randomly chosen position on the navmesh with in the given radius</returns>
    private Vector3 RandomNavmeshLocation(float radius, Vector3 basePosition)
    {
        Vector3 randomDirection = Random.insideUnitSphere * radius;
        randomDirection += basePosition;
        NavMeshHit hit;
        Vector3 finalPosition = transform.position;
        if (NavMesh.SamplePosition(randomDirection, out hit, radius, 1))
        {
            finalPosition = hit.position;
        }
        return finalPosition;
    }

    [System.Serializable] public struct options
    {
        public string optionName;
        public float score;
    }
}
