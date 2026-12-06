using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class NPC_AdvancedFSM : MonoBehaviour
{
    public enum State { Idle, Patrol, Chase }

    [Header("FSM State")]
    public State currentState;

    [Header("References")]
    public Transform player;
    public Transform[] patrolPoints;

    [Header("Sensor Settings")]
    public float detectionRadius = 10f;
    public float loseSightRadius = 13f;
    public float fieldOfViewAngle = 90f;
    public LayerMask obstacleMask;

    [Header("Idle Settings")]
    public float idleDuration = 2f;
    private float idleTimer = 0f;
    private int currentPatrolIndex = 0;

    private UnityEngine.AI.NavMeshAgent agent;
    private Renderer npcRenderer;
    // Start is called before the first frame update
    void Start()
    {
        agent = GetComponent<UnityEngine.AI.NavMeshAgent>();
        npcRenderer = GetComponent<Renderer>();
        ChangeState(State.Idle);
    }
    // Update is called once per frame
    void Update()
    {
        CheckTransitions();

        switch (currentState)
        {
            case State.Idle: HandleIdle(); break;
            case State.Patrol: HandlePatrol(); break;
            case State.Chase: HandleChase(); break;
        }
    }
    void CheckTransitions()
    {
        if (player == null) return;

        bool canSeePlayer = EvaluateSensors();

        if (currentState != State.Chase && canSeePlayer)
        {
            ChangeState(State.Chase);
        }
        else if (currentState == State.Chase)
        {
            float distanceToPlayer = Vector3.Distance(transform.position, player.position);
            if (distanceToPlayer > loseSightRadius)
            {
                Debug.Log("Lost sight of player (Too far).");
                ChangeState(State.Patrol);
            }
        }
    }
    bool EvaluateSensors()
    {
        Vector3 directionToPlayer = player.position - transform.position;
        float distanceToPlayer = directionToPlayer.magnitude;

        if (distanceToPlayer <= detectionRadius)
        {
            float angleToPlayer = Vector3.Angle(transform.forward, directionToPlayer);
            if (angleToPlayer <= fieldOfViewAngle / 2f)
            {
                if (!Physics.Raycast(transform.position + Vector3.up, directionToPlayer.normalized, distanceToPlayer, obstacleMask))
                {
                    return true;
                }
            }
        }
        return false;
    }
    void ChangeState(State newState)
    {
        currentState = newState;
        switch (currentState)
        {
            case State.Idle:
                if (npcRenderer != null) npcRenderer.material.color = Color.green;
                Debug.Log("FSM State: IDLE");
                if (agent != null) agent.isStopped = true;
                idleTimer = idleDuration;
                break;

            case State.Patrol:
                if (npcRenderer != null) npcRenderer.material.color = Color.yellow;
                Debug.Log("FSM State: PATROL");
                if (agent != null) agent.isStopped = false;
                break;

            case State.Chase:
                if (npcRenderer != null) npcRenderer.material.color = Color.red;
                Debug.Log("FSM State: CHASE! Player Detected!");
                if (agent != null) agent.isStopped = false;
                break;
        }
    }
    void HandleIdle()
    {
        idleTimer -= Time.deltaTime;
        if (idleTimer <= 0)
        {
            ChangeState(State.Patrol);
        }
    }
    void HandlePatrol()
    {
        if (patrolPoints == null || patrolPoints.Length == 0) return;

        if (agent != null)
        {
            agent.SetDestination(patrolPoints[currentPatrolIndex].position);

            if (!agent.pathPending && agent.remainingDistance < 0.5f)
            {
                currentPatrolIndex = (currentPatrolIndex + 1) % patrolPoints.Length;
                ChangeState(State.Idle);
            }
        }
    }
    void HandleChase()
    {
        if (player != null && agent != null)
        {
            agent.SetDestination(player.position);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectionRadius);
        Gizmos.color = Color.blue;
        Gizmos.DrawWireSphere(transform.position, loseSightRadius);
    }
}
