using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Automatically enables lightweight city traffic for the cars already placed in
/// the Cartoon City Demonstration scene. Nothing has to be assigned in the Inspector.
/// </summary>
public static class DemoTrafficBootstrap
{
    private static readonly HashSet<string> VehicleNames = new HashSet<string>(StringComparer.Ordinal)
    {
        "Car_06",
        "Car_13",
        "Car_16",
        "Car_19",
        "Futuristic_Car_1",
        "Van"
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnableTraffic()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid())
        {
            return;
        }

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            // The asset also contains a static showroom named "Overview". Only cars
            // under the city demonstration are intended to become traffic.
            if (!string.Equals(root.name, "Demonstration", StringComparison.Ordinal))
            {
                continue;
            }

            Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
            DemoTrafficCoordinator.RegisterSignals(transforms);

            foreach (Transform candidate in transforms)
            {
                if (!VehicleNames.Contains(candidate.name)
                    || !HasWheelChildren(candidate))
                {
                    continue;
                }

                DemoTrafficVehicle vehicle = candidate.GetComponent<DemoTrafficVehicle>();
                if (vehicle == null)
                {
                    vehicle = candidate.gameObject.AddComponent<DemoTrafficVehicle>();
                }

                // Give the cars small deterministic speed differences so the traffic
                // does not look synchronized while remaining reproducible.
                int seed = Mathf.Abs(
                    Mathf.RoundToInt(candidate.position.x * 10f) * 397
                    ^ Mathf.RoundToInt(candidate.position.z * 10f));
                vehicle.TopSpeed = 5.5f + (seed % 26) * 0.1f;
            }
        }
    }

    private static bool HasWheelChildren(Transform candidate)
    {
        Transform[] children = candidate.GetComponentsInChildren<Transform>(true);
        foreach (Transform child in children)
        {
            if (child != candidate
                && child.name.IndexOf("Wheel", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
        }

        return false;
    }
}

/// <summary>
/// Runs a synchronized two-axis traffic-light cycle for the static traffic-light
/// props in the demo city. Cars query this coordinator for the nearest stop line.
/// </summary>
public static class DemoTrafficCoordinator
{
    public enum SignalState { Green, Yellow, Red }

    private const float GreenDuration = 8f;
    private const float YellowDuration = 2f;
    private const float AllRedDuration = 2f;
    private const float HalfCycleDuration = GreenDuration + YellowDuration + AllRedDuration;
    private const float FullCycleDuration = HalfCycleDuration * 2f;

    private static readonly List<Vector3> SignalPositions = new List<Vector3>(64);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        SignalPositions.Clear();
    }

    public static void RegisterSignals(IReadOnlyList<Transform> sceneTransforms)
    {
        foreach (Transform sceneTransform in sceneTransforms)
        {
            if (sceneTransform.name.StartsWith("traffic_light_", StringComparison.OrdinalIgnoreCase))
            {
                SignalPositions.Add(sceneTransform.position);
            }
        }
    }

    public static SignalState GetState(Vector3 travelDirection)
    {
        bool northSouthApproach = Mathf.Abs(travelDirection.z) >= Mathf.Abs(travelDirection.x);
        float cycleTime = Mathf.Repeat(Time.timeSinceLevelLoad, FullCycleDuration);

        if (cycleTime < GreenDuration)
        {
            return northSouthApproach ? SignalState.Green : SignalState.Red;
        }

        if (cycleTime < GreenDuration + YellowDuration)
        {
            return northSouthApproach ? SignalState.Yellow : SignalState.Red;
        }

        if (cycleTime < HalfCycleDuration)
        {
            return SignalState.Red;
        }

        float secondPhaseTime = cycleTime - HalfCycleDuration;
        if (secondPhaseTime < GreenDuration)
        {
            return northSouthApproach ? SignalState.Red : SignalState.Green;
        }

        if (secondPhaseTime < GreenDuration + YellowDuration)
        {
            return northSouthApproach ? SignalState.Red : SignalState.Yellow;
        }

        return SignalState.Red;
    }

    public static bool TryGetStopLineDistance(
        Vector3 vehiclePosition,
        Vector3 travelDirection,
        float detectionDistance,
        float lateralRange,
        float stopLineOffset,
        out float stopLineDistance)
    {
        stopLineDistance = float.PositiveInfinity;
        if (GetState(travelDirection) == SignalState.Green)
        {
            return false;
        }

        Vector3 forward = Vector3.ProjectOnPlane(travelDirection, Vector3.up).normalized;
        if (forward.sqrMagnitude < 0.5f)
        {
            return false;
        }

        Vector3 right = Vector3.Cross(Vector3.up, forward);
        foreach (Vector3 signalPosition in SignalPositions)
        {
            Vector3 toSignal = signalPosition - vehiclePosition;
            if (Mathf.Abs(toSignal.y) > 4f)
            {
                continue;
            }

            Vector3 planarOffset = Vector3.ProjectOnPlane(toSignal, Vector3.up);
            float forwardDistance = Vector3.Dot(planarOffset, forward);
            float lateralDistance = Mathf.Abs(Vector3.Dot(planarOffset, right));

            // Once the front of a car has crossed a signal pole, it owns the
            // intersection long enough to clear it. Do not let a phase change
            // make it brake for a second pole on the far side of the junction.
            if (forwardDistance <= 0f
                && forwardDistance >= -8f
                && lateralDistance <= lateralRange)
            {
                return false;
            }

            if (forwardDistance <= 0f
                || forwardDistance > detectionDistance
                || lateralDistance > lateralRange)
            {
                continue;
            }

            float candidateDistance = Mathf.Max(0f, forwardDistance - stopLineOffset);
            stopLineDistance = Mathf.Min(stopLineDistance, candidateDistance);
        }

        return !float.IsPositiveInfinity(stopLineDistance);
    }
}

[DisallowMultipleComponent]
public sealed class DemoTrafficVehicle : MonoBehaviour
{
    private static readonly List<DemoTrafficVehicle> ActiveVehicles = new List<DemoTrafficVehicle>(48);

    [Header("Movement")]
    [SerializeField, Min(0.1f)] private float topSpeed = 6.5f;
    [SerializeField, Min(0.1f)] private float acceleration = 2.5f;
    [SerializeField, Min(0.1f)] private float braking = 7f;
    [SerializeField, Min(10f)] private float steeringSpeed = 75f;
    [SerializeField, Min(0.5f)] private float waypointReachDistance = 2.5f;
    [SerializeField, Min(0.5f)] private float laneLookAhead = 5f;
    [SerializeField, Min(0.5f)] private float maximumLaneDeviation = 4f;

    [Header("Traffic Sensor")]
    [SerializeField, Min(0.5f)] private float sensorDistance = 16f;
    [SerializeField, Min(0.1f)] private float stopDistance = 3f;
    [SerializeField, Min(0.5f)] private float laneWidth = 2.6f;
    [SerializeField, Min(0.5f)] private float collisionRadius = 2.4f;

    [Header("Traffic Lights")]
    [SerializeField, Min(2f)] private float signalDetectionDistance = 14f;
    [SerializeField, Min(1f)] private float signalLateralRange = 5.5f;
    [SerializeField, Min(0.5f)] private float signalStopLineOffset = 2.5f;
    [SerializeField, Min(0.1f)] private float signalBrakingDistance = 7f;

    [Header("City Loop")]
    [SerializeField] private float cityMinimum = -72f;
    [SerializeField] private float cityMaximum = 72f;
    [SerializeField, Min(0f)] private float wrapMargin = 2f;

    private readonly List<Transform> wheels = new List<Transform>(4);
    private readonly List<Vector3> routePoints = new List<Vector3>(8);

    private Vector3 travelDirection;
    private float currentSpeed;
    private float movementStartTime;
    private float wheelRadius = 0.38f;
    private int currentWaypoint;

    public float TopSpeed
    {
        get => topSpeed;
        set => topSpeed = Mathf.Max(0.1f, value);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetVehicleRegistry()
    {
        ActiveVehicles.Clear();
    }

    private void Awake()
    {
        travelDirection = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        if (travelDirection.sqrMagnitude < 0.5f)
        {
            travelDirection = Vector3.forward;
        }

        CollectWheels();
        BuildRoadRoute();
        currentSpeed = 0f;

        int startSeed = Mathf.Abs(
            Mathf.RoundToInt(transform.position.x * 10f) * 397
            ^ Mathf.RoundToInt(transform.position.z * 10f));
        movementStartTime = Time.timeSinceLevelLoad + (startSeed % 61) * 0.1f;
    }

    private void OnEnable()
    {
        if (!ActiveVehicles.Contains(this))
        {
            ActiveVehicles.Add(this);
        }
    }

    private void OnDisable()
    {
        ActiveVehicles.Remove(this);
    }

    private void Update()
    {
        if (Time.timeSinceLevelLoad < movementStartTime)
        {
            return;
        }

        UpdateSteering();

        float targetSpeed = CalculateAllowedSpeed();
        float rate = targetSpeed < currentSpeed ? braking : acceleration;
        currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, rate * Time.deltaTime);

        float distance = currentSpeed * Time.deltaTime;
        Vector3 proposedPosition = transform.position + travelDirection * distance;
        if (IsPositionClear(proposedPosition, collisionRadius))
        {
            transform.position = proposedPosition;
            SpinWheels(distance);
        }
        else
        {
            currentSpeed = Mathf.MoveTowards(currentSpeed, 0f, braking * Time.deltaTime);
        }

        if (routePoints.Count == 0)
        {
            WrapAtCityEdge();
        }
    }

    private void BuildRoadRoute()
    {
        Vector3 position = transform.position;

        // Vehicles on the outer ring use the closed road route below. Vehicles
        // inside the city keep their authored road direction and use edge
        // wrapping, which lets every placed car move without cutting across
        // buildings to reach the outer ring.
        if (Mathf.Abs(position.x) < 44f && Mathf.Abs(position.z) < 60f)
        {
            return;
        }

        float y = position.y;
        Vector3[] counterClockwiseLane =
        {
            new Vector3(46f, y, 69f),
            new Vector3(-46f, y, 69f),
            new Vector3(-54f, y, 61f),
            new Vector3(-54f, y, -61f),
            new Vector3(-46f, y, -69f),
            new Vector3(46f, y, -69f),
            new Vector3(54f, y, -61f),
            new Vector3(54f, y, 61f)
        };

        Vector3[] clockwiseLane =
        {
            new Vector3(-42f, y, 65f),
            new Vector3(42f, y, 65f),
            new Vector3(50f, y, 57f),
            new Vector3(50f, y, -57f),
            new Vector3(42f, y, -65f),
            new Vector3(-42f, y, -65f),
            new Vector3(-50f, y, -57f),
            new Vector3(-50f, y, 57f)
        };

        float counterClockwiseScore = FindBestSegment(
            counterClockwiseLane, position, travelDirection, out int counterClockwiseTarget);
        float clockwiseScore = FindBestSegment(
            clockwiseLane, position, travelDirection, out int clockwiseTarget);

        if (counterClockwiseScore <= clockwiseScore)
        {
            routePoints.AddRange(counterClockwiseLane);
            currentWaypoint = counterClockwiseTarget;
        }
        else
        {
            routePoints.AddRange(clockwiseLane);
            currentWaypoint = clockwiseTarget;
        }
    }

    private static float FindBestSegment(
        IReadOnlyList<Vector3> points,
        Vector3 position,
        Vector3 direction,
        out int targetWaypoint)
    {
        float bestScore = float.PositiveInfinity;
        targetWaypoint = 0;

        for (int index = 0; index < points.Count; index++)
        {
            int nextIndex = (index + 1) % points.Count;
            Vector3 start = points[index];
            Vector3 end = points[nextIndex];
            Vector3 segment = end - start;
            float segmentLengthSquared = segment.sqrMagnitude;
            if (segmentLengthSquared < 0.001f)
            {
                continue;
            }

            float projection = Mathf.Clamp01(Vector3.Dot(position - start, segment) / segmentLengthSquared);
            Vector3 closestPoint = start + segment * projection;
            float distance = Vector3.Distance(position, closestPoint);
            float alignment = Vector3.Dot(segment.normalized, direction);
            float score = distance + (1f - alignment) * 20f;

            if (score < bestScore)
            {
                bestScore = score;
                targetWaypoint = nextIndex;
            }
        }

        return bestScore;
    }

    private void UpdateSteering()
    {
        if (routePoints.Count == 0)
        {
            return;
        }

        AdvancePastReachedWaypoints();

        int previousWaypoint = PreviousWaypointIndex(currentWaypoint);
        Vector3 segmentStart = routePoints[previousWaypoint];
        Vector3 segmentEnd = routePoints[currentWaypoint];
        Vector3 segment = Vector3.ProjectOnPlane(segmentEnd - segmentStart, Vector3.up);
        float segmentLength = segment.magnitude;

        if (segmentLength < 0.001f)
        {
            currentWaypoint = (currentWaypoint + 1) % routePoints.Count;
            return;
        }

        Vector3 segmentDirection = segment / segmentLength;
        Vector3 planarPosition = new Vector3(transform.position.x, segmentStart.y, transform.position.z);
        float distanceAlongSegment = Vector3.Dot(planarPosition - segmentStart, segmentDirection);
        float targetDistance = Mathf.Clamp(distanceAlongSegment + laneLookAhead, 0f, segmentLength);
        Vector3 target = segmentStart + segmentDirection * targetDistance;

        // A vehicle can be pushed aside by another collider. In that case, aim at
        // the closest point on the lane first instead of cutting across the city.
        Vector3 closestPoint = segmentStart
            + segmentDirection * Mathf.Clamp(distanceAlongSegment, 0f, segmentLength);
        float laneDeviation = Vector3.Distance(planarPosition, closestPoint);
        if (laneDeviation > maximumLaneDeviation)
        {
            target = closestPoint;
        }

        Vector3 toTarget = Vector3.ProjectOnPlane(target - transform.position, Vector3.up);

        if (toTarget.sqrMagnitude < 0.001f)
        {
            return;
        }

        Quaternion desiredRotation = Quaternion.LookRotation(toTarget.normalized, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(
            transform.rotation,
            desiredRotation,
            steeringSpeed * Time.deltaTime);
        travelDirection = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
    }

    private void AdvancePastReachedWaypoints()
    {
        // Distance-only waypoint checks are unreliable: a fast vehicle can skip
        // the small arrival circle between two frames and keep steering backwards.
        // Also accept a waypoint once the vehicle crosses its perpendicular plane.
        for (int checkedWaypoints = 0; checkedWaypoints < routePoints.Count; checkedWaypoints++)
        {
            int previousWaypoint = PreviousWaypointIndex(currentWaypoint);
            Vector3 start = routePoints[previousWaypoint];
            Vector3 end = routePoints[currentWaypoint];
            Vector3 segment = Vector3.ProjectOnPlane(end - start, Vector3.up);
            Vector3 toEnd = Vector3.ProjectOnPlane(transform.position - end, Vector3.up);

            bool isCloseEnough = toEnd.magnitude <= waypointReachDistance;
            bool hasPassedEnd = segment.sqrMagnitude > 0.001f
                && Vector3.Dot(toEnd, segment.normalized) >= 0f;

            if (!isCloseEnough && !hasPassedEnd)
            {
                break;
            }

            currentWaypoint = (currentWaypoint + 1) % routePoints.Count;
        }
    }

    private int PreviousWaypointIndex(int waypointIndex)
    {
        return (waypointIndex - 1 + routePoints.Count) % routePoints.Count;
    }

    private float CalculateAllowedSpeed()
    {
        float allowedSpeed = CalculateVehicleFollowingSpeed();

        if (DemoTrafficCoordinator.TryGetStopLineDistance(
                transform.position,
                travelDirection,
                signalDetectionDistance,
                signalLateralRange,
                signalStopLineOffset,
                out float signalDistance))
        {
            float signalSpeedRatio = Mathf.InverseLerp(0.15f, signalBrakingDistance, signalDistance);
            allowedSpeed = Mathf.Min(allowedSpeed, topSpeed * signalSpeedRatio);
        }

        return allowedSpeed;
    }

    private float CalculateVehicleFollowingSpeed()
    {
        float allowedSpeed = topSpeed;
        Vector3 right = Vector3.Cross(Vector3.up, travelDirection);

        foreach (DemoTrafficVehicle other in ActiveVehicles)
        {
            if (other == null || other == this || !other.isActiveAndEnabled)
            {
                continue;
            }

            Vector3 offset = Vector3.ProjectOnPlane(
                other.transform.position - transform.position, Vector3.up);
            float centerDistance = offset.magnitude;
            if (centerDistance < 0.001f)
            {
                return 0f;
            }

            float forwardDistance = Vector3.Dot(offset, travelDirection);
            float lateralDistance = Mathf.Abs(Vector3.Dot(offset, right));
            float alignment = Vector3.Dot(travelDirection, other.travelDirection);

            // Same-lane following. The gap grows with speed, so a moving queue
            // remains visibly separated instead of compressing bumper-to-bumper.
            if (alignment > 0.65f
                && forwardDistance > 0f
                && forwardDistance < sensorDistance
                && lateralDistance < laneWidth)
            {
                float bodyClearance = Mathf.Max(0f, forwardDistance - 4.2f);
                float dynamicStopDistance = stopDistance + currentSpeed * 0.55f;
                float followRatio = Mathf.InverseLerp(
                    dynamicStopDistance,
                    sensorDistance,
                    bodyClearance);
                allowedSpeed = Mathf.Min(allowedSpeed, topSpeed * followRatio);
            }

            // Crossing traffic gets a deterministic priority. This prevents the
            // symmetric "everybody stops" deadlock and also prevents two cars
            // entering the same physical space at an intersection.
            if (alignment < 0.55f
                && centerDistance < 6.5f
                && forwardDistance > -1.2f
                && lateralDistance < 5f
                && MustYieldTo(other))
            {
                allowedSpeed = 0f;
            }
        }

        return allowedSpeed;
    }

    private bool MustYieldTo(DemoTrafficVehicle other)
    {
        DemoTrafficCoordinator.SignalState mySignal = DemoTrafficCoordinator.GetState(travelDirection);
        DemoTrafficCoordinator.SignalState otherSignal = DemoTrafficCoordinator.GetState(other.travelDirection);

        if (mySignal != DemoTrafficCoordinator.SignalState.Green
            && otherSignal == DemoTrafficCoordinator.SignalState.Green)
        {
            return true;
        }

        if (mySignal == DemoTrafficCoordinator.SignalState.Green
            && otherSignal != DemoTrafficCoordinator.SignalState.Green)
        {
            return false;
        }

        return GetInstanceID() > other.GetInstanceID();
    }

    private bool IsPositionClear(Vector3 proposedPosition, float minimumDistance)
    {
        foreach (DemoTrafficVehicle other in ActiveVehicles)
        {
            if (other == null || other == this || !other.isActiveAndEnabled)
            {
                continue;
            }

            Vector3 separation = Vector3.ProjectOnPlane(
                proposedPosition - other.transform.position, Vector3.up);
            if (separation.sqrMagnitude < minimumDistance * minimumDistance)
            {
                return false;
            }
        }

        return true;
    }

    private void CollectWheels()
    {
        wheels.Clear();
        Transform[] children = GetComponentsInChildren<Transform>(true);
        foreach (Transform child in children)
        {
            if (child != transform
                && child.name.IndexOf("Wheel", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                wheels.Add(child);
            }
        }

        if (wheels.Count > 0)
        {
            Renderer wheelRenderer = wheels[0].GetComponentInChildren<Renderer>();
            if (wheelRenderer != null)
            {
                wheelRadius = Mathf.Max(0.1f, wheelRenderer.bounds.extents.y);
            }
        }
    }

    private void SpinWheels(float travelledDistance)
    {
        float degrees = travelledDistance / (2f * Mathf.PI * wheelRadius) * 360f;
        foreach (Transform wheel in wheels)
        {
            wheel.Rotate(Vector3.right, degrees, Space.Self);
        }
    }

    private void WrapAtCityEdge()
    {
        Vector3 position = transform.position;
        float minimum = cityMinimum - wrapMargin;
        float maximum = cityMaximum + wrapMargin;
        bool needsWrap = false;

        if (Mathf.Abs(travelDirection.x) >= Mathf.Abs(travelDirection.z))
        {
            if (travelDirection.x > 0f && position.x > maximum)
            {
                position.x = minimum;
                needsWrap = true;
            }
            else if (travelDirection.x < 0f && position.x < minimum)
            {
                position.x = maximum;
                needsWrap = true;
            }
        }
        else
        {
            if (travelDirection.z > 0f && position.z > maximum)
            {
                position.z = minimum;
                needsWrap = true;
            }
            else if (travelDirection.z < 0f && position.z < minimum)
            {
                position.z = maximum;
                needsWrap = true;
            }
        }

        if (!needsWrap || IsPositionClear(position, collisionRadius * 2f))
        {
            transform.position = position;
        }
        else
        {
            currentSpeed = 0f;
        }
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 direction = Application.isPlaying
            ? travelDirection
            : Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        Vector3 origin = transform.position + Vector3.up * 0.65f + direction * 0.8f;

        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(origin, origin + direction * sensorDistance);
        Gizmos.DrawWireSphere(origin + direction * sensorDistance, collisionRadius);
    }
}
