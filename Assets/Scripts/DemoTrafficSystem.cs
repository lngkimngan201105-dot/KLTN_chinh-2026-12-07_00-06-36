using System;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class DemoTrafficSystem : MonoBehaviour
{
    private static readonly HashSet<string> VehicleNames = new HashSet<string>(StringComparer.Ordinal)
    {
        "Car_06", "Car_13", "Car_16", "Car_19", "Futuristic_Car_1", "Van"
    };

    private readonly List<VehicleVisual> vehicles = new List<VehicleVisual>();
    private readonly CityTrafficFlow flow = new CityTrafficFlow();

    private void Start()
    {
        foreach (Transform child in GetComponentsInChildren<Transform>())
        {
            if (VehicleNames.Contains(child.name)) AddVehicle(child);
        }
    }

    private void AddVehicle(Transform body)
    {
        var wheels = new List<Transform>(4);
        foreach (Transform child in body.GetComponentsInChildren<Transform>())
        {
            if (child != body && child.name.IndexOf("Wheel", StringComparison.OrdinalIgnoreCase) >= 0)
                wheels.Add(child);
        }
        if (wheels.Count == 0) return;

        // Project model and wheel bounds into the vehicle's forward/right axes, in world units.
        Vector3 minimum = Vector3.zero;
        Vector3 maximum = Vector3.zero;
        Quaternion inverseRotation = Quaternion.Inverse(body.rotation);
        foreach (Renderer renderer in body.GetComponentsInChildren<Renderer>())
        {
            Bounds local = renderer.localBounds;
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 vertex = local.center + Vector3.Scale(local.extents, new Vector3(
                    (corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1));
                Vector3 offset = inverseRotation * (renderer.transform.TransformPoint(vertex) - body.position);
                minimum = Vector3.Min(minimum, offset);
                maximum = Vector3.Max(maximum, offset);
            }
        }

        Vector3 position = body.position;
        var car = flow.Add(new Vector2(position.x, position.z), new Vector2(body.forward.x, body.forward.z),
            maximum.z, -minimum.z, Mathf.Max(-minimum.x, maximum.x));

        Renderer wheelRenderer = wheels[0].GetComponentInChildren<Renderer>();
        float wheelRadius = wheelRenderer != null ? Mathf.Max(0.1f, wheelRenderer.bounds.extents.y) : 0.38f;
        var vehicle = new VehicleVisual(body, wheels, wheelRadius, car);
        vehicles.Add(vehicle);
        vehicle.Apply(0f);
    }

    private void FixedUpdate()
    {
        for (int index = vehicles.Count - 1; index >= 0; index--)
        {
            VehicleVisual vehicle = vehicles[index];
            if (vehicle.Body != null && vehicle.Body.gameObject.activeInHierarchy) continue;

            flow.Remove(vehicle.Car);
            vehicles.RemoveAt(index);
        }

        flow.Step(Time.fixedDeltaTime);
        foreach (VehicleVisual vehicle in vehicles) vehicle.Apply(vehicle.Car.Travelled);
    }

    private sealed class VehicleVisual
    {
        internal readonly Transform Body;
        internal readonly CityTrafficFlow.Car Car;

        private readonly List<Transform> wheels;
        private readonly float wheelRadius;
        private readonly float height;

        internal VehicleVisual(Transform body, List<Transform> wheels, float radius, CityTrafficFlow.Car car)
        {
            Body = body;
            Car = car;
            this.wheels = wheels;
            wheelRadius = radius;
            height = body.position.y;
        }

        internal void Apply(float travelled)
        {
            Body.SetPositionAndRotation(new Vector3(Car.Position.x, height, Car.Position.y),
                Quaternion.LookRotation(new Vector3(Car.Heading.x, 0f, Car.Heading.y)));
            float wheelRotation = travelled / wheelRadius * Mathf.Rad2Deg;
            foreach (Transform wheel in wheels) wheel.Rotate(Vector3.right, wheelRotation, Space.Self);
        }
    }
}

// Fixed centerlines in NewMap. The perimeter lanes retain their original directions
// and coordinates. The interior loops share those lanes only at controlled junctions.
internal sealed class CityTrafficFlow
{
    private const float BumperGap = 1.2f;
    private const float StopLineGap = 0.8f;
    private const float ApproachDistance = 7f;
    private const float Braking = 5f;
    private const float Acceleration = 2.5f;

    private readonly List<Car> cars = new List<Car>(24);
    private readonly Junction[] junctions =
    {
        new Junction(-7.5f, 67.5f, 13.5f, 7.5f),
        new Junction(-7.5f, -67.5f, 13.5f, 7.5f),
        new Junction(-52.5f, 22.5f, 8.5f, 12.5f),
        new Junction(-7.5f, 22.5f, 8.5f, 12.5f)
    };
    private readonly Route outer;
    private readonly Route inner;
    private readonly Route centralNorth;
    private readonly Route centralSouth;
    private readonly Route westConnector;

    private int stepNumber;
    private float signalTime;

    internal CityTrafficFlow()
    {
        outer = new Route("Perimeter counter-clockwise", junctions,
            new Vector2(54, -69), new Vector2(54, 69), new Vector2(-54, 69), new Vector2(-54, -69));
        inner = new Route("Perimeter clockwise", junctions,
            new Vector2(-50, -65), new Vector2(-50, 65), new Vector2(50, 65), new Vector2(50, -65));
        centralNorth = new Route("Central north", junctions,
            new Vector2(-54, -69), new Vector2(-5.85f, -69), new Vector2(-5.85f, 69), new Vector2(-54, 69));
        centralSouth = new Route("Central south", junctions,
            new Vector2(-50, -65), new Vector2(-50, 65), new Vector2(-10.8f, 65), new Vector2(-10.8f, -65));
        westConnector = new Route("West connector", junctions,
            new Vector2(-54, -69), new Vector2(-5.85f, -69), new Vector2(-5.85f, 24.05f), new Vector2(-54, 24.05f));
    }

    internal Car Add(Vector2 position, Vector2 heading, float front, float rear, float halfWidth)
    {
        Route route;
        float start;
        if (Mathf.Abs(position.x) >= 44f || Mathf.Abs(position.y) >= 60f)
        {
            float outerError = outer.Project(position, heading, out float outerStart);
            float innerError = inner.Project(position, heading, out float innerStart);
            route = outerError <= innerError ? outer : inner;
            start = outerError <= innerError ? outerStart : innerStart;
        }
        else
        {
            route = Mathf.Abs(heading.x) > Mathf.Abs(heading.y) ? westConnector
                : heading.y > 0f ? centralNorth : centralSouth;
            route.Project(position, heading, out start);
        }

        int seed = (Mathf.RoundToInt(position.x * 10f) * 397 ^ Mathf.RoundToInt(position.y * 10f)) & int.MaxValue;
        var car = new Car(route, front, rear, halfWidth, 5.5f + (seed % 26) * 0.1f);

        // Normalize authored spawns once, before the first traffic tick. Approach from
        // behind the line if a prefab starts in the junction or shares its spawn space.
        for (float moved = 0f; moved < route.Length; moved += 0.5f)
        {
            car.Place(start - moved);
            if (OutsideJunctions(car) && IsClear(car, car.Box, 0.5f)) break;
        }

        cars.Add(car);
        return car;
    }

    internal void Remove(Car car)
    {
        if (car.Reservation != null) car.Reservation.Junction.Owner = null;
        cars.Remove(car);
    }

    internal void Step(float deltaTime)
    {
        stepNumber++;
        signalTime = (signalTime + deltaTime) % 24f;

        // Establish waiting order before granting any reservation this tick.
        foreach (Car car in cars)
        {
            car.Travelled = 0f;
            car.FollowingGap = FollowingGap(car);
            if (car.Reservation != null) continue;

            Pass next = car.Route.NextPass(car.Distance, out float entryDistance);
            car.StopGap = entryDistance - car.Front - StopLineGap;
            Pass approach = car.StopGap <= ApproachDistance ? next : null;
            if (car.Approach != approach)
            {
                car.Approach = approach;
                car.WaitStarted = stepNumber;
            }
        }

        foreach (Junction junction in junctions)
        {
            if (junction.Owner != null) continue;

            Car first = null;
            foreach (Car car in cars)
            {
                Pass pass = car.Approach;
                if (car.Reservation != null || pass == null || pass.Junction != junction
                    || (first != null && car.WaitStarted >= first.WaitStarted)
                    || !Green(pass.Incoming, signalTime)
                    || car.FollowingGap - BumperGap < car.StopGap - 0.05f
                    || !ExitIsClear(car, pass))
                    continue;

                first = car;
            }

            if (first == null) continue;
            Pass reservation = first.Approach;
            first.Reservation = reservation;
            first.Approach = null;
            first.ClearanceRemaining = first.Route.Forward(first.Distance, reservation.Exit) + first.Rear + StopLineGap;
            junction.Owner = first;
        }

        foreach (Car car in cars) Move(car, deltaTime);
    }

    private static bool Green(Vector2 direction, float time)
    {
        // Same 8s green, 2s yellow, 2s all red on each axis as the previous signals.
        bool northSouth = Mathf.Abs(direction.y) >= Mathf.Abs(direction.x);
        return northSouth ? time < 8f : time >= 12f && time < 20f;
    }

    private static bool OutsideJunctions(Car car)
    {
        foreach (Pass pass in car.Route.Passes)
        {
            float fromEntry = car.Route.Forward(pass.Entry, car.Distance);
            if (fromEntry <= pass.Exit - pass.Entry + car.Rear + StopLineGap
                || car.Route.Forward(car.Distance, pass.Entry) < car.Front + StopLineGap)
                return false;
        }
        return true;
    }

    private bool ExitIsClear(Car car, Pass pass)
    {
        // Reserve enough outbound space for the whole vehicle and its following gap.
        float clearance = car.Rear + StopLineGap;
        for (float offset = 0f; offset < clearance; offset += 0.75f)
        {
            car.Route.Sample(pass.Exit + offset, out Vector2 position, out Vector2 heading);
            if (!IsClear(car, car.GetBox(position, heading), BumperGap)) return false;
        }

        car.Route.Sample(pass.Exit + clearance, out Vector2 end, out Vector2 direction);
        return IsClear(car, car.GetBox(end, direction), BumperGap);
    }

    private float FollowingGap(Car car)
    {
        float nearest = float.PositiveInfinity;
        Box box = car.Box;
        Vector2 right = new Vector2(box.Axis.y, -box.Axis.x);
        foreach (Car other in cars)
        {
            if (other == car || Vector2.Dot(car.Heading, other.Heading) < 0.7f) continue;

            Box ahead = other.Box;
            Vector2 offset = ahead.Center - box.Center;
            float forward = Vector2.Dot(offset, box.Axis);
            if (forward <= 0f || forward > 20f
                || Mathf.Abs(Vector2.Dot(offset, right)) >= box.Width + ahead.ExtentOn(right) + 0.15f)
                continue;

            nearest = Mathf.Min(nearest, forward - box.Length - ahead.ExtentOn(box.Axis));
        }
        return nearest;
    }

    private void Move(Car car, float deltaTime)
    {
        float available = Mathf.Max(0f, FollowingGap(car) - BumperGap);
        if (car.Reservation == null) available = Mathf.Min(available, Mathf.Max(0f, car.StopGap));

        float targetSpeed = Mathf.Min(car.TopSpeed, Mathf.Sqrt(2f * Braking * available));
        car.Speed = Mathf.MoveTowards(car.Speed, targetSpeed,
            (targetSpeed < car.Speed ? Braking : Acceleration) * deltaTime);
        float travel = Mathf.Min(car.Speed * deltaTime, available);
        if (travel <= 0f)
        {
            car.Speed = 0f;
            return;
        }

        car.Route.Sample(car.Distance + travel, out Vector2 position, out Vector2 direction);
        if (!IsClear(car, car.GetBox(position, direction), 0.14f))
        {
            car.Speed = 0f;
            return;
        }

        car.Place(car.Distance + travel);
        car.Travelled = travel;
        car.Speed = travel / deltaTime;

        if (car.Reservation == null) return;

        car.ClearanceRemaining -= travel;
        if (car.ClearanceRemaining > 0f) return;

        car.Reservation.Junction.Owner = null;
        car.Reservation = null;
    }

    private bool IsClear(Car car, Box candidate, float clearance)
    {
        foreach (Car other in cars)
        {
            if (other != car && candidate.Overlaps(other.Box, clearance)) return false;
        }
        return true;
    }

    internal sealed class Car
    {
        internal readonly Route Route;
        internal readonly float Front;
        internal readonly float Rear;
        internal readonly float HalfWidth;
        internal readonly float TopSpeed;
        internal float Distance;
        internal Vector2 Position;
        internal Vector2 Heading;
        internal Box Box;
        internal float Speed;
        internal float Travelled;
        internal float FollowingGap;
        internal float StopGap;
        internal Pass Approach;
        internal int WaitStarted;
        internal Pass Reservation;
        internal float ClearanceRemaining;

        internal Car(Route route, float front, float rear, float halfWidth, float topSpeed)
        {
            Route = route;
            Front = Mathf.Max(0.4f, front);
            Rear = Mathf.Max(0.4f, rear);
            HalfWidth = Mathf.Max(0.4f, halfWidth);
            TopSpeed = topSpeed;
        }

        internal void Place(float distance)
        {
            Distance = Route.Wrap(distance);
            Route.Sample(Distance, out Position, out Heading);
            Box = GetBox(Position, Heading);
        }

        internal Box GetBox(Vector2 position, Vector2 heading)
        {
            return new Box(position + heading * (Front - Rear) * 0.5f, heading, (Front + Rear) * 0.5f, HalfWidth);
        }
    }

    internal readonly struct Box
    {
        internal readonly Vector2 Center;
        internal readonly Vector2 Axis;
        internal readonly float Length;
        internal readonly float Width;

        internal Box(Vector2 center, Vector2 axis, float length, float width)
        {
            Center = center;
            Axis = axis;
            Length = length;
            Width = width;
        }

        private Vector2 Right => new Vector2(Axis.y, -Axis.x);

        internal float ExtentOn(Vector2 axis) =>
            Mathf.Abs(Vector2.Dot(Axis, axis)) * Length + Mathf.Abs(Vector2.Dot(Right, axis)) * Width;

        internal bool Overlaps(Box other, float clearance)
        {
            Vector2 offset = other.Center - Center;
            float reach = Length + Width + other.Length + other.Width + clearance;
            if (offset.sqrMagnitude > reach * reach) return false;

            return OverlapsOn(Axis, other, offset, clearance) && OverlapsOn(Right, other, offset, clearance)
                && OverlapsOn(other.Axis, other, offset, clearance) && OverlapsOn(other.Right, other, offset, clearance);
        }

        private bool OverlapsOn(Vector2 axis, Box other, Vector2 offset, float clearance) =>
            Mathf.Abs(Vector2.Dot(offset, axis)) < ExtentOn(axis) + other.ExtentOn(axis) + clearance;
    }

    internal sealed class Junction
    {
        private readonly Vector2 center;
        private readonly Vector2 halfSize;
        internal Car Owner;

        internal Junction(float x, float z, float halfWidth, float halfLength)
        {
            center = new Vector2(x, z);
            halfSize = new Vector2(halfWidth, halfLength);
        }

        internal bool Contains(Vector2 position) =>
            Mathf.Abs(position.x - center.x) <= halfSize.x && Mathf.Abs(position.y - center.y) <= halfSize.y;
    }

    internal sealed class Pass
    {
        internal readonly Junction Junction;
        internal readonly float Entry;
        internal readonly float Exit;
        internal readonly Vector2 Incoming;

        internal Pass(Junction junction, float entry, float exit, Vector2 incoming)
        {
            Junction = junction;
            Entry = entry;
            Exit = exit;
            Incoming = incoming;
        }
    }

    internal sealed class Route
    {
        private readonly List<Vector2> points = new List<Vector2>(36);
        private readonly float[] distances;
        internal readonly List<Pass> Passes = new List<Pass>();
        internal readonly string Name;
        internal float Length => distances[distances.Length - 1];

        internal Route(string name, Junction[] junctions, params Vector2[] corners)
        {
            Name = name;
            for (int index = 0; index < corners.Length; index++)
            {
                Vector2 corner = corners[index];
                Vector2 before = corner + (corners[(index + corners.Length - 1) % corners.Length] - corner).normalized * 8f;
                Vector2 after = corner + (corners[(index + 1) % corners.Length] - corner).normalized * 8f;
                for (int point = 0; point <= 8; point++)
                {
                    float t = point / 8f;
                    points.Add(Vector2.Lerp(Vector2.Lerp(before, corner, t), Vector2.Lerp(corner, after, t), t));
                }
            }

            distances = new float[points.Count + 1];
            for (int index = 0; index < points.Count; index++)
                distances[index + 1] = distances[index] + Vector2.Distance(points[index], points[(index + 1) % points.Count]);

            foreach (Junction junction in junctions)
            {
                float entry = -1f;
                for (float distance = 0f; distance < Length; distance += 0.2f)
                {
                    bool inside = junction.Contains(PointAt(distance));
                    if (inside && entry < 0f) entry = distance;
                    if (inside || entry < 0f) continue;

                    Sample(entry - 1f, out _, out Vector2 incoming);
                    Passes.Add(new Pass(junction, entry, distance, incoming));
                    entry = -1f;
                }
            }
        }

        internal float Wrap(float value)
        {
            float wrapped = value % Length;
            return wrapped < 0f ? wrapped + Length : wrapped;
        }

        internal float Forward(float from, float to) => Wrap(to - from);

        internal Pass NextPass(float from, out float distance)
        {
            Pass nearest = null;
            distance = float.PositiveInfinity;
            foreach (Pass pass in Passes)
            {
                float forward = Forward(from, pass.Entry);
                if (forward >= distance) continue;

                distance = forward;
                nearest = pass;
            }
            return nearest;
        }

        private Vector2 PointAt(float distance)
        {
            distance = Wrap(distance);
            int index = Array.BinarySearch(distances, distance);
            if (index < 0) index = ~index - 1;
            if (index >= points.Count) return points[0];

            return Vector2.Lerp(points[index], points[(index + 1) % points.Count],
                (distance - distances[index]) / (distances[index + 1] - distances[index]));
        }

        internal void Sample(float distance, out Vector2 position, out Vector2 heading)
        {
            position = PointAt(distance);
            heading = (PointAt(distance + 0.35f) - PointAt(distance - 0.35f)).normalized;
        }

        internal float Project(Vector2 position, Vector2 heading, out float distance)
        {
            float best = float.PositiveInfinity;
            distance = 0f;
            for (int index = 0; index < points.Count; index++)
            {
                Vector2 edge = points[(index + 1) % points.Count] - points[index];
                float fraction = Mathf.Clamp01(Vector2.Dot(position - points[index], edge) / edge.sqrMagnitude);
                float error = Vector2.Distance(position, points[index] + edge * fraction)
                    + (1f - Vector2.Dot(edge.normalized, heading)) * 20f;
                if (error >= best) continue;

                best = error;
                distance = distances[index] + edge.magnitude * fraction;
            }
            return best;
        }
    }
}
