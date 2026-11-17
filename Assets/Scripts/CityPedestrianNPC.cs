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
        characterController = GetComponent<CharacterController>();
        characterController.height = 1.8f;
        characterController.radius = 0.32f;
        characterController.center = new Vector3(0f, 0.9f, 0f);
        characterController.stepOffset = 0.25f;

        animator = GetComponentInChildren<Animator>(true);
        if (animator != null)
        {
            animator.applyRootMotion = false;
        }
    }

    private void Update()
    {
        if (waypoints == null || waypoints.Length < 2)
        {
            SetAnimation(0f);
            return;
        }

        if (waitTimer > 0f)
        {
            waitTimer -= Time.deltaTime;
            ApplyGravity();
            SetAnimation(0f);
            return;
        }

        Vector3 target = waypoints[Mathf.Clamp(currentWaypoint, 0, waypoints.Length - 1)];
        Vector3 offset = Vector3.ProjectOnPlane(target - transform.position, Vector3.up);
        if (offset.magnitude <= waypointDistance)
        {
            AdvanceWaypoint();
            waitTimer = waitDuration + Random.Range(0f, 1.8f);
            SetAnimation(0f);
            return;
        }

        Vector3 direction = offset.normalized;
        Quaternion desiredRotation = Quaternion.LookRotation(direction, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(
            transform.rotation, desiredRotation, rotationSpeed * Time.deltaTime);

        Vector3 velocity = transform.forward * walkSpeed;
        velocity.y = characterController.isGrounded ? -1f : Physics.gravity.y;
        characterController.Move(velocity * Time.deltaTime);
        SetAnimation(1f);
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

    private void ApplyGravity()
    {
        characterController.Move(Vector3.down * Time.deltaTime);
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
