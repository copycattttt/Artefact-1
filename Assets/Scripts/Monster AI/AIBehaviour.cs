using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.AI;

public class AIBehaviour : MonoBehaviour
{
    public AIController aiController;
    [SerializeField] private GameObject model;

    [Header("Stats")]
    [SerializeField] private float walkSpeed;
    [SerializeField] private float chaseSpeed;
    [SerializeField] private float angularBase;
    private float currentSpeed;

    [Header("AI")]
    public Vector3 target;
    private NavMeshAgent agent;
    private float distance;

    [Header("Line of Sight")]
    public bool hasLOS;

    public float radius;
    [Range(0, 360)]
    public float angle;

    public LayerMask targetMask;
    public LayerMask obstructionMask;

    [Header("Random Movement")]
    public float stoppingRange;
    public float randomPointRange;

    [Header("Tunnels")]
    public List<GameObject> tunnelHoles;
    [SerializeField] private Transform newTunnelPos;
    [SerializeField] private GameObject tunnelHolePrefab;
    public Transform targetTunnel;
    public Transform closestTunnel;
    private Transform oldClosestTunnel;
    private int tunnelMode;
    [SerializeField] private float tunnelTravelTime;
    public float areaTime;

    void Start()
    {
        aiController = GetComponent<AIController>();
        agent = GetComponent<NavMeshAgent>();

        target = aiController.DecideNextLocation(randomPointRange);
        agent.SetDestination(target);

        currentSpeed = walkSpeed;

        StartCoroutine(LOSRoutine());
    }

    void Update()
    {
        //handle the speed of the player
        agent.speed = currentSpeed;
        agent.angularSpeed = angularBase * currentSpeed;

        distance = Vector3.Distance(transform.position, agent.destination);

        //checks if it can see the player
        if (hasLOS)
        {
            target = aiController.player.position;
            agent.SetDestination(target);
            StartChaseBehaviour();
        }
        else
        {         
            if (distance < stoppingRange && tunnelMode == 0)
            {
                EndChaseBehaviour();

                aiController.ChooseAction();
            }
            else if (distance < stoppingRange && tunnelMode == 1)
            {
                model.SetActive(false);
                Invoke("TunnelLogic", tunnelTravelTime);
                tunnelMode = 2;
            }
        }

        float smallestDist = 0f;

        //keeps track of closest tunnel
        for (int i = 0; i < tunnelHoles.Count; i++)
        {
            float distance = Vector3.Distance(transform.position, tunnelHoles[i].transform.position);

            if (smallestDist == 0)
            {
                smallestDist = distance;
                closestTunnel = tunnelHoles[i].transform;
            }
            else if (distance < smallestDist)
            {
                smallestDist = distance;
                closestTunnel = tunnelHoles[i].transform;
            }
        }

        //handles incrementing and reseting area time
        if (closestTunnel == oldClosestTunnel)
        {
            areaTime += 1 * Time.deltaTime;
        }
        else
        {
            areaTime = 0f;
            oldClosestTunnel = closestTunnel;
        }
    }

    //logic for the tunnel system
    public void StartTunnel()
    {
        agent.SetDestination(closestTunnel.position);
        tunnelMode = 1;
    }

    /// <summary>
    /// handles picking a target tunnel when necessary, moving the AI from tunnel to tunnel
    /// and preventing the ai from infintley going from tunnel to tunnel
    /// </summary>
    private void TunnelLogic()
    {
        if (targetTunnel == null)
        {
            Debug.Log("ITS NULL");
            int randTunnel = UnityEngine.Random.Range(0, tunnelHoles.Count);
            targetTunnel = tunnelHoles[randTunnel].transform;

            while (targetTunnel == closestTunnel)
            {
                randTunnel = UnityEngine.Random.Range(0, tunnelHoles.Count);
                targetTunnel = tunnelHoles[randTunnel].transform;
                Debug.Log(targetTunnel);

                if (targetTunnel != closestTunnel)
                {
                    break;
                }
            }

            agent.SetDestination(targetTunnel.position);
        }

        //moves AI to the target tunnel using warp as otherwise it is placed at 0 0 0 (idk why)
        agent.Warp(targetTunnel.position);

        //prevents weird infinite tunnel loop
        closestTunnel = targetTunnel;

        //prevents ai from heading back to where it was patrolling before
        target = transform.position;
        agent.SetDestination(target);

        //makes the monster visible and resets everything out of tunnelMode
        model.SetActive(true);
        tunnelMode = 0;
        targetTunnel = null;
    }

    /// <summary>
    /// spawns a new tunnel, sets its position to the AIs and then runs Choose action
    /// so it can decide and carry out its next action
    /// </summary>
    public void MakeTunnel()
    {
        GameObject newTunnel = Instantiate(tunnelHolePrefab);
        newTunnel.transform.position = newTunnelPos.position;
        tunnelHoles.Add(newTunnel);

        aiController.ChooseAction();
        aiController.preventDouble = false;
    }

    //Logic for Line of Sight
    private IEnumerator LOSRoutine()
    {
        WaitForSeconds wait = new WaitForSeconds(0.2f);

        while (true)
        {
            yield return wait;
            LineOfSightCheck();
        }
    }

    /// <summary>
    /// checks with in the range to see if anything from the target mask is present
    /// </summary>
    private void LineOfSightCheck()
    {
        Collider[] rangeChecks = Physics.OverlapSphere(transform.position, radius, targetMask);

        if (rangeChecks.Length != 0)
        {
            Transform target = rangeChecks[0].transform;
            Vector3 targetDirection = (target.position - transform.position).normalized;

            if (Vector3.Angle(transform.forward, targetDirection) < angle / 2)
            {
                float targetDist = Vector3.Distance(transform.position, target.position);

                if (!Physics.Raycast(transform.position, targetDirection, targetDist, obstructionMask))
                    hasLOS = true;
                else
                    hasLOS = false;
            }
            else
                hasLOS = false;
        }
        else if (hasLOS)
            hasLOS = false;
    }

    //handles changing speed based on if it sees the player
    public void StartChaseBehaviour()
    {
        currentSpeed = chaseSpeed;
    }

    public void EndChaseBehaviour()
    {
        currentSpeed = walkSpeed;
    }

}
