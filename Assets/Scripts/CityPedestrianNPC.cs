using UnityEngine;

[RequireComponent(typeof(CharacterController))]
[DisallowMultipleComponent]
public sealed class CityPedestrianNPC : MonoBehaviour
{
    [SerializeField] private Vector3[] waypoints;
    [SerializeField, Min(0.2f)] private float walkSpeed = 1.15f;
    [SerializeField, Min(30f)] private float rotationSpeed = 180f;
    [SerializeField, Min(0.1f)] private float waypointDistance = 0.45f;
    [SerializeField] private float waitDuration = 1.5f;
    [SerializeField] private int currentWaypoint;

    private CharacterController characterController;
    private Animator animator;
    private float waitTimer;
    private bool routeForward = true;
    private float stalledFor;
    private float recoveryUntil;
    private int recoveryAttempts;
    private Vector3 recoveryDirection;
    private float verticalVelocity;

    public void Configure(Vector3[] route, float speed, float initialWait)
    {
        waypoints = route;
        walkSpeed = Mathf.Max(0.2f, speed);
        waitTimer = Mathf.Max(0f, initialWait);
        currentWaypoint = route != null && route.Length > 1
            ? Random.Range(0, route.Length)
            : 0;
    }

    private void Awake()
    {
        int npcLayer = LayerMask.NameToLayer("NPC");
        if (npcLayer >= 0) gameObject.layer = npcLayer;
        characterController = GetComponent<CharacterController>();
        characterController.height = 1.8f;
        characterController.radius = 0.26f;
        characterController.skinWidth = 0.02f;
        characterController.center = new Vector3(0f, 0.92f, 0f);
        characterController.stepOffset = 0.25f;

        animator = GetComponentInChildren<Animator>(true);
        if (animator != null)
        {
            animator.enabled = true;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }
    }

    private void Update()
    {
        float deltaTime = Time.deltaTime;
        if (deltaTime <= 0f) return;

        if (waypoints == null || waypoints.Length < 2)
        {
            ApplyGravity(deltaTime);
            SetAnimation(0f);
            return;
        }

        if (waitTimer > 0f)
        {
            waitTimer -= deltaTime;
            ApplyGravity(deltaTime);
            SetAnimation(0f);
            return;
        }

        Vector3 target = waypoints[Mathf.Clamp(currentWaypoint, 0, waypoints.Length - 1)];
        Vector3 offset = Vector3.ProjectOnPlane(target - transform.position, Vector3.up);
        if (offset.magnitude <= waypointDistance)
        {
            AdvanceWaypoint();
            waitTimer = waitDuration + Random.Range(0f, 1.8f);
            ApplyGravity(deltaTime);
            SetAnimation(0f);
            return;
        }

        Vector3 direction = offset.normalized;
        Vector3 travelDirection = Time.time < recoveryUntil ? recoveryDirection : direction;
        Vector3 fireAvoid = BuildingFireSystem.ComputeFireAvoidance(transform.position, 3.6f);
        if (fireAvoid.sqrMagnitude > 0.001f)
        {
            travelDirection = (travelDirection + fireAvoid * 1.8f).normalized;
        }
        Quaternion desiredRotation = Quaternion.LookRotation(travelDirection, Vector3.up);
        float turnRate = Mathf.Max(rotationSpeed, 360f);
        transform.rotation = Quaternion.RotateTowards(
            transform.rotation, desiredRotation, turnRate * deltaTime);

        float effectiveSpeed = Mathf.Max(walkSpeed, 1.35f);
        float facingAlignment = Vector3.Dot(transform.forward, travelDirection);
        float moveFactor = Mathf.Clamp01((facingAlignment + 0.15f) / 1.15f);

        Vector3 previousPosition = transform.position;
        verticalVelocity = characterController.isGrounded
            ? -2f
            : verticalVelocity + Physics.gravity.y * deltaTime;

        Vector3 horizontalVelocity = transform.forward * (effectiveSpeed * moveFactor);
        Vector3 velocity = new Vector3(horizontalVelocity.x, verticalVelocity, horizontalVelocity.z);
        characterController.Move(velocity * deltaTime);

        float moved = Vector3.ProjectOnPlane(transform.position - previousPosition, Vector3.up).magnitude;
        float horizontalSpeed = moved / deltaTime;

        if (moveFactor > 0.5f && horizontalSpeed < effectiveSpeed * 0.15f)
        {
            stalledFor += deltaTime;
            if (stalledFor >= 0.65f) BeginRecovery(direction);
        }
        else
        {
            stalledFor = 0f;
            recoveryAttempts = 0;
        }

        float animWalk = horizontalSpeed > 0.08f
            ? Mathf.Clamp(horizontalSpeed / effectiveSpeed, 0.45f, 1f)
            : 0f;
        SetAnimation(animWalk);
    }

    private void BeginRecovery(Vector3 desiredDirection)
    {
        stalledFor = 0f;
        recoveryAttempts++;
        float sideSign = recoveryAttempts % 2 == 0 ? -1f : 1f;
        Vector3 side = Vector3.Cross(Vector3.up, desiredDirection) * sideSign;
        recoveryDirection = (side * 0.85f + desiredDirection * 0.35f).normalized;
        recoveryUntil = Time.time + 1.1f;

        if (recoveryAttempts < 3) return;
        recoveryAttempts = 0;
        recoveryUntil = 0f;
        AdvanceWaypoint();
    }

    private void AdvanceWaypoint()
    {
        if (routeForward)
        {
            currentWaypoint++;
            if (currentWaypoint >= waypoints.Length)
            {
                currentWaypoint = waypoints.Length - 2;
                routeForward = false;
            }
        }
        else
        {
            currentWaypoint--;
            if (currentWaypoint < 0)
            {
                currentWaypoint = 1;
                routeForward = true;
            }
        }
    }

    private void ApplyGravity(float deltaTime)
    {
        verticalVelocity = characterController.isGrounded
            ? -2f
            : verticalVelocity + Physics.gravity.y * deltaTime;
        characterController.Move(Vector3.up * (verticalVelocity * deltaTime));
    }

    private void SetAnimation(float forward)
    {
        if (animator == null)
        {
            return;
        }

        animator.SetFloat("Hor", 0f, 0.15f, Time.deltaTime);
        animator.SetFloat("Vert", forward, 0.15f, Time.deltaTime);
        animator.SetFloat("State", 0f, 0.15f, Time.deltaTime);
        animator.SetBool("IsJump", false);
    }
}
