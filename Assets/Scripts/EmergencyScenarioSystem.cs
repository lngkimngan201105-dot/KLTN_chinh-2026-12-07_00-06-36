using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class EmergencyScenarioSystem : MonoBehaviour
{
    private const float AlertDelay = 2f;
    private const float ResponseTime = 60f;
    private const float SuppressionTime = 7f;
    private const float VehicleSpeed = 7f;
    private const float BlockedTime = 8f;

    [SerializeField] private Camera demoCamera;
    [SerializeField] private Transform incidentBuilding;
    [SerializeField] private GameObject fireEffectPrefab;
    [SerializeField] private GameObject fireTruckPrefab;
    [SerializeField] private GameObject ambulancePrefab;
    [SerializeField] private Material urpMaterial;
    [SerializeField] private Vector3 fireTruckStart;
    [SerializeField] private Vector3 fireTruckBay;
    [SerializeField] private Vector3 ambulanceStart;
    [SerializeField] private Vector3 ambulanceBay;

    private readonly FireResponse response = new FireResponse(AlertDelay, ResponseTime, SuppressionTime);
    private readonly Dictionary<Material, Material> convertedMaterials = new Dictionary<Material, Material>();
    private readonly RaycastHit[] obstacleHits = new RaycastHit[24];

    private EmergencyVehicle fireTruck;
    private EmergencyVehicle ambulance;
    private Vector3 firePoint;
    private GameObject fireEffect;
    private LineRenderer waterStream;
    private Material redMaterial;
    private Material blueMaterial;

    private void Start()
    {
        Renderer buildingRenderer = incidentBuilding != null
            ? incidentBuilding.GetComponentInChildren<Renderer>()
            : null;
        if (demoCamera == null || buildingRenderer == null || fireEffectPrefab == null
            || fireTruckPrefab == null || ambulancePrefab == null || urpMaterial == null
            || !ValidRoute(fireTruckStart, fireTruckBay) || !ValidRoute(ambulanceStart, ambulanceBay)
            || (fireTruckBay - ambulanceBay).sqrMagnitude < 25f)
        {
            Debug.LogError("Emergency demo: check the building, camera, prefabs, material and separate parking bays.", this);
            enabled = false;
            return;
        }

        Bounds buildingBounds = buildingRenderer.bounds;
        foreach (Renderer renderer in incidentBuilding.GetComponentsInChildren<Renderer>())
        {
            buildingBounds.Encapsulate(renderer.bounds);
        }

        firePoint = new Vector3(buildingBounds.min.x - 0.6f,
            buildingBounds.min.y + buildingBounds.size.y * 0.55f, buildingBounds.center.z);

        demoCamera.transform.position = new Vector3(-91f, 50f, -22f);
        demoCamera.transform.LookAt(new Vector3(-39f, 5f, -15f));
        demoCamera.fieldOfView = 50f;

        redMaterial = new Material(urpMaterial) { color = new Color(1f, 0.13f, 0.07f) };
        blueMaterial = new Material(urpMaterial) { color = new Color(0.13f, 0.8f, 1f) };
        fireTruck = CreateVehicle("Xe cứu hỏa", fireTruckPrefab, fireTruckStart, fireTruckBay, redMaterial);
        ambulance = CreateVehicle("Xe cứu thương", ambulancePrefab, ambulanceStart, ambulanceBay, blueMaterial);
        waterStream = CreateLine("Vòi phun", blueMaterial, 12, 0.22f);
        waterStream.enabled = false;
    }

    private static bool ValidRoute(Vector3 start, Vector3 bay)
    {
        return Mathf.Abs(start.y - bay.y) < 0.01f && (bay - start).sqrMagnitude > 1f;
    }

    private void LateUpdate()
    {
        float deltaTime = Time.deltaTime;
        FireResponse.Phase previousPhase = response.Status;
        response.Advance(deltaTime);
        if (previousPhase == FireResponse.Phase.Waiting && response.Status == FireResponse.Phase.Dispatch)
        {
            fireEffect = Instantiate(fireEffectPrefab, firePoint, Quaternion.identity, transform);
            fireTruck.Marker.enabled = true;
            ambulance.Marker.enabled = true;
        }

        if (response.Status == FireResponse.Phase.Dispatch)
        {
            if (Input.GetKeyDown(KeyCode.Alpha1)) response.Dispatch(0);
            if (Input.GetKeyDown(KeyCode.Alpha2)) response.Dispatch(1);

            // Traffic moves its transforms in Update. Query their current collider positions.
            if (response.GetVehicle(0) == FireResponse.VehicleStatus.EnRoute
                || response.GetVehicle(1) == FireResponse.VehicleStatus.EnRoute)
            {
                Physics.SyncTransforms();
                MoveVehicle(0, fireTruck, deltaTime);
                MoveVehicle(1, ambulance, deltaTime);
            }
        }

        waterStream.enabled = response.Status == FireResponse.Phase.Suppressing;
        if (waterStream.enabled)
        {
            AnimateWaterStream();
        }

        if (response.Status != previousPhase && response.IsFinished)
        {
            fireTruck.Marker.enabled = false;
            ambulance.Marker.enabled = false;
            if (response.Status == FireResponse.Phase.Succeeded)
            {
                Destroy(fireEffect);
            }
        }
    }

    private EmergencyVehicle CreateVehicle(
        string label, GameObject prefab, Vector3 start, Vector3 bay, Material markerMaterial)
    {
        Quaternion facing = Quaternion.LookRotation(bay - start);
        GameObject vehicle = Instantiate(prefab, start, facing, transform);
        vehicle.name = label;

        // The Toon Vehicles ambulance ships with Built-in Standard materials.
        float roofHeight = 0f;
        foreach (Renderer renderer in vehicle.GetComponentsInChildren<Renderer>())
        {
            roofHeight = Mathf.Max(roofHeight, renderer.bounds.max.y - start.y);
            Material[] materials = renderer.sharedMaterials;
            for (int index = 0; index < materials.Length; index++)
            {
                Material source = materials[index];
                if (source == null || source.shader.name != "Standard") continue;
                if (!convertedMaterials.TryGetValue(source, out Material replacement))
                {
                    replacement = new Material(urpMaterial) { color = source.color };
                    convertedMaterials.Add(source, replacement);
                }

                materials[index] = replacement;
            }
            renderer.sharedMaterials = materials;
        }

        GameObject beacon = GameObject.CreatePrimitive(PrimitiveType.Cube);
        beacon.name = "Đèn nhận diện";
        beacon.GetComponent<Collider>().enabled = false;
        beacon.transform.SetParent(vehicle.transform, false);
        beacon.transform.localPosition = new Vector3(0f, roofHeight + 0.08f, 0.35f);
        beacon.transform.localScale = new Vector3(1.3f, 0.22f, 0.46f);
        beacon.GetComponent<Renderer>().sharedMaterial = markerMaterial;

        LineRenderer marker = CreateLine(label + " — điểm đỗ", markerMaterial, 4, 0.16f);
        marker.loop = true;
        Vector3 ground = bay + Vector3.up * 0.09f;
        marker.SetPosition(0, ground + facing * new Vector3(-1.45f, 0f, -2.6f));
        marker.SetPosition(1, ground + facing * new Vector3(-1.45f, 0f, 2.6f));
        marker.SetPosition(2, ground + facing * new Vector3(1.45f, 0f, 2.6f));
        marker.SetPosition(3, ground + facing * new Vector3(1.45f, 0f, -2.6f));
        marker.enabled = false;
        return new EmergencyVehicle(vehicle.transform, bay, marker);
    }

    private LineRenderer CreateLine(string label, Material material, int points, float width)
    {
        var lineObject = new GameObject(label);
        lineObject.transform.SetParent(transform, false);
        LineRenderer line = lineObject.AddComponent<LineRenderer>();
        line.sharedMaterial = material;
        line.positionCount = points;
        line.widthMultiplier = width;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return line;
    }

    private void MoveVehicle(int index, EmergencyVehicle vehicle, float deltaTime)
    {
        if (response.Status != FireResponse.Phase.Dispatch
            || response.GetVehicle(index) != FireResponse.VehicleStatus.EnRoute)
        {
            return;
        }

        if (vehicle.Body == null)
        {
            response.Block(index);
            return;
        }

        Vector3 current = vehicle.Body.position;
        float remaining = Vector3.Distance(current, vehicle.Bay);
        float step = Mathf.Min(VehicleSpeed * deltaTime, remaining);
        if (HasObstacle(vehicle.Body, step))
        {
            vehicle.BlockedFor += deltaTime;
            if (vehicle.BlockedFor >= BlockedTime) response.Block(index);
            return;
        }

        vehicle.BlockedFor = 0f;
        vehicle.Body.position = Vector3.MoveTowards(current, vehicle.Bay, step);
        if (step >= remaining)
        {
            response.Arrive(index);
        }
    }

    private bool HasObstacle(Transform vehicle, float step)
    {
        // The sweep starts inside the vehicle and above the road surface.
        int count = Physics.BoxCastNonAlloc(vehicle.position + Vector3.up * 1.15f,
            new Vector3(1.12f, 0.6f, 2.35f), vehicle.forward, obstacleHits,
            vehicle.rotation, step + 0.25f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int index = 0; index < count; index++)
        {
            Collider hit = obstacleHits[index].collider;
            if (hit != null && hit.transform != vehicle && !hit.transform.IsChildOf(vehicle)) return true;
        }

        return count == obstacleHits.Length;
    }

    private void AnimateWaterStream()
    {
        Vector3 start = fireTruck.Bay + Vector3.up * 2.7f;
        for (int index = 0; index < waterStream.positionCount; index++)
        {
            float ratio = index / (float)(waterStream.positionCount - 1);
            Vector3 point = Vector3.Lerp(start, firePoint, ratio);
            point.y += Mathf.Sin(ratio * Mathf.PI) * 2.7f;
            waterStream.SetPosition(index, point);
        }
    }

    private void OnGUI()
    {
        const float Width = 420f;
        const float Height = 230f;
        float scale = Mathf.Min(1f, (Screen.width - 24f) / Width, (Screen.height - 24f) / Height);
        if (scale <= 0f) return;

        Matrix4x4 previousMatrix = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(new Vector3(12f, 12f, 0f), Quaternion.identity,
            new Vector3(scale, scale, 1f));

        GUILayout.BeginArea(new Rect(0f, 0f, Width, Height), GUI.skin.box);
        GUILayout.Label("ĐIỀU PHỐI CỨU HỘ · NEWMAP");
        GUILayout.Label(GetIncidentMessage());
        GUILayout.Label("Bấm nút hoặc nhấn 1 / 2 để điều xe đến ô đỗ đã đánh dấu.");
        DrawDispatchButton(0, "1  Xe cứu hỏa · ô đỏ");
        DrawDispatchButton(1, "2  Xe cứu thương · ô xanh");
        GUILayout.Label("Số ca xử lý thành công: " + response.CompletedCount + "/1");
        GUILayout.EndArea();

        GUI.matrix = previousMatrix;
    }

    private void DrawDispatchButton(int index, string label)
    {
        FireResponse.VehicleStatus status = response.GetVehicle(index);
        bool wasEnabled = GUI.enabled;
        GUI.enabled = wasEnabled && response.Status == FireResponse.Phase.Dispatch
            && status == FireResponse.VehicleStatus.Ready;
        if (GUILayout.Button(label + " — " + GetVehicleMessage(status), GUILayout.Height(30f)))
        {
            response.Dispatch(index);
        }
        GUI.enabled = wasEnabled;
    }

    private string GetIncidentMessage()
    {
        switch (response.Status)
        {
            case FireResponse.Phase.Waiting:
                return "Đang theo dõi thành phố…";
            case FireResponse.Phase.Dispatch:
                return $"Phát hiện cháy tại Eco Building Grid · còn {Mathf.CeilToInt(response.Remaining)} giây";
            case FireResponse.Phase.Suppressing:
                return $"Hai xe đã đến. Đang dập lửa · còn {Mathf.CeilToInt(response.Remaining)} giây";
            case FireResponse.Phase.Succeeded:
                return "ĐÃ XỬ LÝ · Hai xe đã đến và hoàn tất dập lửa.";
            case FireResponse.Phase.TimedOut:
                return "HẾT GIỜ · Ca cháy chưa được xử lý.";
            default:
                return "KHÔNG TỚI ĐƯỢC ĐÍCH · Xe bị chặn hoặc không còn khả dụng.";
        }
    }

    private string GetVehicleMessage(FireResponse.VehicleStatus status)
    {
        switch (status)
        {
            case FireResponse.VehicleStatus.EnRoute: return response.IsFinished ? "Đã dừng" : "Đang đến";
            case FireResponse.VehicleStatus.Arrived: return "Đã đến";
            case FireResponse.VehicleStatus.Blocked: return "Không đến được";
            default: return "Chờ lệnh";
        }
    }

    private void OnDestroy()
    {
        foreach (Material material in convertedMaterials.Values) Destroy(material);
        if (redMaterial != null) Destroy(redMaterial);
        if (blueMaterial != null) Destroy(blueMaterial);
    }

    private sealed class EmergencyVehicle
    {
        public readonly Transform Body;
        public readonly Vector3 Bay;
        public readonly LineRenderer Marker;
        public float BlockedFor;

        public EmergencyVehicle(Transform body, Vector3 bay, LineRenderer marker)
        {
            Body = body;
            Bay = bay;
            Marker = marker;
        }
    }
}

// Tracks the incident independently of the scene and its frame-by-frame vehicle movement.
internal sealed class FireResponse
{
    internal enum Phase { Waiting, Dispatch, Suppressing, Succeeded, TimedOut, RouteBlocked }
    internal enum VehicleStatus { Ready, EnRoute, Arrived, Blocked }

    private readonly VehicleStatus[] vehicles = new VehicleStatus[2];
    private readonly float alertDelay;
    private readonly float responseTime;
    private readonly float suppressionTime;
    private float waiting;
    private float suppressionProgress;

    internal Phase Status { get; private set; }
    internal float Remaining { get; private set; }
    internal int CompletedCount => Status == Phase.Succeeded ? 1 : 0;
    internal bool IsFinished => Status == Phase.Succeeded || Status == Phase.TimedOut || Status == Phase.RouteBlocked;

    internal FireResponse(float alertDelay, float responseTime, float suppressionTime)
    {
        this.alertDelay = alertDelay;
        this.responseTime = responseTime;
        this.suppressionTime = suppressionTime;
    }

    internal VehicleStatus GetVehicle(int index) => vehicles[index];

    internal void Dispatch(int index)
    {
        if (Status == Phase.Dispatch && vehicles[index] == VehicleStatus.Ready)
            vehicles[index] = VehicleStatus.EnRoute;
    }

    internal void Arrive(int index)
    {
        if (Status != Phase.Dispatch || vehicles[index] != VehicleStatus.EnRoute) return;

        vehicles[index] = VehicleStatus.Arrived;
        if (vehicles[0] == VehicleStatus.Arrived && vehicles[1] == VehicleStatus.Arrived)
            Status = Phase.Suppressing;
    }

    internal void Block(int index)
    {
        if (Status != Phase.Dispatch || vehicles[index] != VehicleStatus.EnRoute) return;

        vehicles[index] = VehicleStatus.Blocked;
        Status = Phase.RouteBlocked;
    }

    internal void Advance(float deltaTime)
    {
        if (IsFinished) return;
        if (Status == Phase.Waiting)
        {
            waiting += deltaTime;
            if (waiting >= alertDelay)
            {
                Remaining = responseTime;
                Status = Phase.Dispatch;
            }
            return;
        }

        if (Status == Phase.Suppressing)
        {
            float timeToFinish = suppressionTime - suppressionProgress;
            if (timeToFinish <= Remaining && timeToFinish <= deltaTime)
            {
                Remaining -= timeToFinish;
                Status = Phase.Succeeded;
                return;
            }

            suppressionProgress += deltaTime;
        }

        Remaining -= deltaTime;
        if (Remaining <= 0f)
        {
            Remaining = 0f;
            Status = Phase.TimedOut;
        }
    }
}
