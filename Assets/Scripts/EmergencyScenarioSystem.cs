using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class EmergencyScenarioBootstrap
{
    // Kept disabled until the real NPC, emergency vehicle and fire assets are imported.
    public static bool EventsEnabled = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CreateScenario()
    {
        if (!EventsEnabled)
        {
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || EmergencyScenarioManager.Instance != null)
        {
            return;
        }

        Transform cityRoot = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (string.Equals(root.name, "Demonstration", StringComparison.Ordinal))
            {
                cityRoot = root.transform;
                break;
            }
        }

        if (cityRoot == null)
        {
            return;
        }

        GameObject managerObject = new GameObject("Emergency Scenario Manager");
        EmergencyScenarioManager manager = managerObject.AddComponent<EmergencyScenarioManager>();
        manager.Initialize(cityRoot);
    }
}

public sealed class EmergencyScenarioManager : MonoBehaviour
{
    public static EmergencyScenarioManager Instance { get; private set; }

    private const float DayDuration = 360f;
    private const float FirstEventTime = 90f;
    private const float NoNewEventTime = 330f;
    private const float FireDevelopmentTime = 10f;
    private const float RescueDuration = 7f;
    private const int EventCount = 3;

    private readonly List<BuildingSite> buildings = new List<BuildingSite>();
    private readonly List<Light> nightLights = new List<Light>();
    private readonly List<CitizenAgent> citizens = new List<CitizenAgent>();
    private readonly float[] eventTimes = new float[EventCount];

    private Transform cityRoot;
    private DirectionalLightSnapshot sun;
    private EmergencyEvent activeEvent;
    private EmergencyVehicle fireTruck;
    private EmergencyVehicle ambulance;
    private int eventsStarted;
    private int eventsCompleted;
    private int previousBuildingIndex = -1;
    private float elapsed;
    private float achievementUntil;
    private string achievementText = string.Empty;
    private bool scenarioFinished;
    private bool glassEventCreated;
    private GUIStyle titleStyle;
    private GUIStyle bodyStyle;
    private GUIStyle achievementStyle;

    public Vector3 CurrentFirePoint => activeEvent != null ? activeEvent.FirePoint : transform.position;
    public bool IsNight { get; private set; }

    private void Awake()
    {
        Instance = this;
    }

    public void Initialize(Transform root)
    {
        cityRoot = root;
        eventTimes[0] = FirstEventTime;
        eventTimes[1] = UnityEngine.Random.Range(155f, 205f);
        eventTimes[2] = UnityEngine.Random.Range(
            Mathf.Max(245f, eventTimes[1] + 45f),
            300f);
        FindBuildings();
        CreateEmergencyVehicles();
        CreateNightLights();
        CaptureSun();
    }

    private void Update()
    {
        elapsed = Mathf.Min(DayDuration, elapsed + Time.deltaTime);
        UpdateDayNight();
        HandleMouseInput();

        if (!scenarioFinished
            && eventsStarted < EventCount
            && elapsed >= eventTimes[eventsStarted]
            && elapsed < NoNewEventTime
            && activeEvent == null)
        {
            StartEmergencyEvent();
        }

        if (activeEvent != null)
        {
            UpdateEmergencyEvent();
        }

        if (elapsed >= NoNewEventTime && activeEvent != null)
        {
            // The final 30 seconds must be quiet. Finish an overdue rescue cleanly.
            CompleteActiveEvent();
        }

        if (elapsed >= DayDuration && !scenarioFinished)
        {
            scenarioFinished = true;
            achievementText = "HOAN THANH 1 NGAY - " + eventsCompleted + "/3 SU KIEN DA XU LY";
            achievementUntil = Time.time + 10f;
        }
    }

    private void FindBuildings()
    {
        Transform[] transforms = cityRoot.GetComponentsInChildren<Transform>(true);
        foreach (Transform candidate in transforms)
        {
            if (candidate.name.IndexOf("Building", StringComparison.OrdinalIgnoreCase) < 0)
            {
                continue;
            }

            Renderer[] renderers = candidate.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                continue;
            }

            Bounds bounds = renderers[0].bounds;
            foreach (Renderer renderer in renderers)
            {
                bounds.Encapsulate(renderer.bounds);
            }

            if (bounds.size.y < 8f || bounds.size.x < 4f || bounds.size.z < 4f)
            {
                continue;
            }

            bool overlapsExisting = false;
            foreach (BuildingSite site in buildings)
            {
                if (Vector3.Distance(site.Bounds.center, bounds.center) < 4f)
                {
                    overlapsExisting = true;
                    break;
                }
            }

            if (overlapsExisting)
            {
                continue;
            }

            Vector3 towardStreet = -new Vector3(bounds.center.x, 0f, bounds.center.z).normalized;
            if (towardStreet.sqrMagnitude < 0.1f)
            {
                towardStreet = candidate.forward;
            }

            float horizontalExtent = Mathf.Max(bounds.extents.x, bounds.extents.z);
            Vector3 door = new Vector3(bounds.center.x, bounds.min.y + 1f, bounds.center.z)
                + towardStreet * horizontalExtent;
            Vector3 approach = door + towardStreet * 7f;
            Vector3 firePoint = bounds.center
                + Vector3.up * Mathf.Max(2f, bounds.extents.y * 0.25f)
                + candidate.right * Mathf.Min(3f, bounds.extents.x * 0.4f);

            buildings.Add(new BuildingSite
            {
                Transform = candidate,
                Bounds = bounds,
                Door = door,
                Approach = approach,
                FirePoint = firePoint,
                Category = "A" + ((buildings.Count % 3) + 1)
            });
        }

        if (buildings.Count == 0)
        {
            buildings.Add(new BuildingSite
            {
                Transform = cityRoot,
                Bounds = new Bounds(Vector3.zero, new Vector3(10f, 20f, 10f)),
                Door = Vector3.zero,
                Approach = new Vector3(0f, 0f, -7f),
                FirePoint = new Vector3(0f, 8f, 0f),
                Category = "A1"
            });
        }
    }

    private void CreateEmergencyVehicles()
    {
        fireTruck = EmergencyVehicle.Create(
            "Fire Truck", new Vector3(-42f, 1.2f, -64f), new Color(0.85f, 0.05f, 0.03f), true);
        ambulance = EmergencyVehicle.Create(
            "Ambulance", new Vector3(-34f, 1.2f, -64f), Color.white, false);
    }

    private void CaptureSun()
    {
        Light[] lights = FindObjectsOfType<Light>(true);
        foreach (Light light in lights)
        {
            if (light.type == LightType.Directional)
            {
                sun = new DirectionalLightSnapshot(light);
                return;
            }
        }
    }

    private void CreateNightLights()
    {
        Transform[] transforms = cityRoot.GetComponentsInChildren<Transform>(true);
        int created = 0;
        for (int index = 0; index < transforms.Length && created < 18; index++)
        {
            Transform candidate = transforms[index];
            bool suitable = candidate.name.IndexOf("traffic_light_", StringComparison.OrdinalIgnoreCase) >= 0
                || candidate.name.IndexOf("Spotlight", StringComparison.OrdinalIgnoreCase) >= 0;
            if (!suitable || index % 3 != 0)
            {
                continue;
            }

            GameObject lightObject = new GameObject("Runtime Street Light");
            lightObject.transform.SetParent(candidate, false);
            lightObject.transform.position = candidate.position + Vector3.up * 4.5f;
            Light pointLight = lightObject.AddComponent<Light>();
            pointLight.type = LightType.Point;
            pointLight.color = new Color(1f, 0.78f, 0.42f);
            pointLight.range = 12f;
            pointLight.intensity = 2.2f;
            pointLight.enabled = false;
            nightLights.Add(pointLight);
            created++;
        }
    }

    private void UpdateDayNight()
    {
        float dayProgress = elapsed / DayDuration;
        float sunWave = Mathf.Sin(dayProgress * Mathf.PI * 2f - Mathf.PI * 0.5f);
        float daylight = Mathf.InverseLerp(-0.18f, 0.35f, sunWave);
        IsNight = daylight < 0.28f;

        if (sun.Light != null)
        {
            sun.Light.transform.rotation = Quaternion.Euler(dayProgress * 360f - 90f, 25f, 0f);
            sun.Light.intensity = Mathf.Lerp(0.03f, sun.OriginalIntensity, daylight);
            sun.Light.color = Color.Lerp(new Color(0.25f, 0.32f, 0.55f), sun.OriginalColor, daylight);
        }

        RenderSettings.ambientLight = Color.Lerp(
            new Color(0.025f, 0.035f, 0.08f),
            new Color(0.72f, 0.75f, 0.78f),
            daylight);

        foreach (Light light in nightLights)
        {
            light.enabled = IsNight;
        }

        if (fireTruck != null) fireTruck.SetNightLights(IsNight);
        if (ambulance != null) ambulance.SetNightLights(IsNight);
        if (activeEvent != null) activeEvent.SetNightIntensity(IsNight);
    }

    private void StartEmergencyEvent()
    {
        int buildingIndex = UnityEngine.Random.Range(0, buildings.Count);
        if (buildings.Count > 1 && buildingIndex == previousBuildingIndex)
        {
            buildingIndex = (buildingIndex + UnityEngine.Random.Range(1, buildings.Count)) % buildings.Count;
        }

        previousBuildingIndex = buildingIndex;
        BuildingSite site = buildings[buildingIndex];
        activeEvent = new EmergencyEvent(site, eventsStarted + 1);
        activeEvent.CreateEffects();
        eventsStarted++;
    }

    private void UpdateEmergencyEvent()
    {
        activeEvent.Age += Time.deltaTime;
        activeEvent.UpdateMarker();
        activeEvent.UpdateFire(IsNight);

        if (activeEvent.Age >= FireDevelopmentTime && !activeEvent.FireStarted)
        {
            activeEvent.StartFire();
        }

        if (Time.time >= activeEvent.NextCitizenTime && citizens.Count < 30)
        {
            CitizenAgent citizen = CitizenAgent.Create(activeEvent.Site.Door, activeEvent.Site.Approach);
            citizens.Add(citizen);
            activeEvent.NextCitizenTime = Time.time + UnityEngine.Random.Range(0.8f, 1.5f);
        }

        if (activeEvent.FireStarted && activeEvent.Age > 15f)
        {
            if (!activeEvent.FireTruckArrived) fireTruck.SetDestination(activeEvent.Site.Approach);
            if (!activeEvent.AmbulanceArrived) ambulance.SetDestination(activeEvent.Site.Approach + Vector3.right * 3f);
        }

        if (activeEvent.FireStarted && eventsStarted == 2 && !glassEventCreated && activeEvent.Age > 12f)
        {
            PurpleGlassHazard.Create(activeEvent.FirePoint + Vector3.up * 9f, activeEvent.Site.Door, citizens);
            glassEventCreated = true;
        }

        if (activeEvent.FireTruckArrived && activeEvent.AmbulanceArrived)
        {
            if (!activeEvent.RescueStarted)
            {
                activeEvent.RescueStarted = true;
                fireTruck.BeginRescue(activeEvent.FirePoint);
            }

            activeEvent.RescueProgress += Time.deltaTime;
            activeEvent.SetSuppression(activeEvent.RescueProgress / RescueDuration);
            if (activeEvent.RescueProgress >= RescueDuration)
            {
                CompleteActiveEvent();
            }
        }
    }

    private void CompleteActiveEvent()
    {
        if (activeEvent == null)
        {
            return;
        }

        fireTruck.EndRescue();
        activeEvent.DestroyEffects();
        eventsCompleted++;
        achievementText = "THANH TUU: CUU HO " + activeEvent.Site.Category
            + " - SU KIEN " + activeEvent.Number + " HOAN TAT";
        achievementUntil = Time.time + 5f;
        activeEvent = null;
    }

    private void HandleMouseInput()
    {
        if (!Input.GetMouseButtonDown(0) && !Input.GetMouseButtonDown(1))
        {
            return;
        }

        Camera camera = Camera.main;
        if (camera == null)
        {
            return;
        }

        Ray ray = camera.ScreenPointToRay(Input.mousePosition);
        if (!Physics.Raycast(ray, out RaycastHit hit, 500f, ~0, QueryTriggerInteraction.Ignore))
        {
            return;
        }

        EmergencyVehicle selectedVehicle = Input.GetMouseButtonDown(0) ? fireTruck : ambulance;
        selectedVehicle.SetDestination(hit.point);
        RuntimeVisuals.CreateClickMarker(hit.point, selectedVehicle.IsFireTruck ? Color.red : Color.cyan);
    }

    public void NotifyVehicleArrived(EmergencyVehicle vehicle)
    {
        if (activeEvent == null || Vector3.Distance(vehicle.transform.position, activeEvent.Site.Approach) > 12f)
        {
            return;
        }

        if (vehicle.IsFireTruck) activeEvent.FireTruckArrived = true;
        else activeEvent.AmbulanceArrived = true;
    }

    private void OnGUI()
    {
        EnsureGuiStyles();
        int remaining = Mathf.CeilToInt(DayDuration - elapsed);
        string phase = IsNight ? "DEM" : "NGAY";
        GUI.Box(new Rect(15f, 15f, 390f, 122f), string.Empty);
        GUI.Label(new Rect(28f, 22f, 360f, 28f), "TRUNG TAM CUU HO - " + phase, titleStyle);
        GUI.Label(new Rect(28f, 52f, 360f, 75f),
            "Thoi gian con lai: " + (remaining / 60).ToString("00") + ":" + (remaining % 60).ToString("00")
            + "\nSu kien: " + eventsCompleted + "/3 hoan tat"
            + "\nChuot trai: xe cuu hoa | Chuot phai: xe cuu thuong", bodyStyle);

        if (activeEvent != null)
        {
            string state = !activeEvent.FireStarted
                ? "KHOI - lua bung sau " + Mathf.CeilToInt(FireDevelopmentTime - activeEvent.Age) + "s"
                : activeEvent.RescueStarted
                    ? "DANG XU LY " + Mathf.CeilToInt(activeEvent.RescueProgress) + "/7s"
                    : "DANG CHAY - DIEU XE DEN MUI TEN";
            GUI.Box(new Rect(15f, 145f, 390f, 58f), string.Empty);
            GUI.Label(new Rect(28f, 157f, 365f, 40f),
                activeEvent.Site.Category + " | " + state, bodyStyle);
        }

        if (Time.time < achievementUntil)
        {
            GUI.Box(new Rect(Screen.width * 0.5f - 310f, 25f, 620f, 70f), string.Empty);
            GUI.Label(new Rect(Screen.width * 0.5f - 295f, 40f, 590f, 45f),
                achievementText, achievementStyle);
        }
    }

    private void EnsureGuiStyles()
    {
        if (titleStyle != null) return;
        titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold };
        titleStyle.normal.textColor = Color.white;
        bodyStyle = new GUIStyle(GUI.skin.label) { fontSize = 14 };
        bodyStyle.normal.textColor = Color.white;
        achievementStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 20,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        achievementStyle.normal.textColor = new Color(1f, 0.82f, 0.1f);
    }

    private sealed class BuildingSite
    {
        public Transform Transform;
        public Bounds Bounds;
        public Vector3 Door;
        public Vector3 Approach;
        public Vector3 FirePoint;
        public string Category;
    }

    private sealed class EmergencyEvent
    {
        public readonly BuildingSite Site;
        public readonly int Number;
        public float Age;
        public float NextCitizenTime;
        public float RescueProgress;
        public bool FireStarted;
        public bool FireTruckArrived;
        public bool AmbulanceArrived;
        public bool RescueStarted;

        private GameObject marker;
        private ParticleSystem smoke;
        private ParticleSystem fire;
        private Light fireLight;

        public Vector3 FirePoint => Site.FirePoint;

        public EmergencyEvent(BuildingSite site, int number)
        {
            Site = site;
            Number = number;
            NextCitizenTime = Time.time;
        }

        public void CreateEffects()
        {
            marker = RuntimeVisuals.CreateTargetMarker(Site.Approach);
            smoke = RuntimeVisuals.CreateParticleEffect("Emergency Smoke", Site.FirePoint, false);
        }

        public void StartFire()
        {
            FireStarted = true;
            fire = RuntimeVisuals.CreateParticleEffect("Emergency Fire", Site.FirePoint, true);
            GameObject lightObject = new GameObject("Fire Light");
            lightObject.transform.position = Site.FirePoint;
            fireLight = lightObject.AddComponent<Light>();
            fireLight.type = LightType.Point;
            fireLight.color = new Color(1f, 0.24f, 0.03f);
            fireLight.range = 18f;
            fireLight.intensity = 3f;
        }

        public void UpdateMarker()
        {
            if (marker != null)
            {
                marker.transform.position = Site.Approach
                    + Vector3.up * (4.5f + Mathf.Sin(Time.time * 3f) * 0.35f);
                marker.transform.Rotate(Vector3.up, 55f * Time.deltaTime, Space.World);
            }
        }

        public void UpdateFire(bool night)
        {
            if (fireLight != null)
            {
                fireLight.intensity = (night ? 5.5f : 2.7f) + Mathf.Sin(Time.time * 15f) * 0.5f;
            }
        }

        public void SetNightIntensity(bool night)
        {
            if (fireLight != null) fireLight.range = night ? 24f : 15f;
        }

        public void SetSuppression(float ratio)
        {
            if (fire != null)
            {
                ParticleSystem.EmissionModule emission = fire.emission;
                emission.rateOverTime = Mathf.Lerp(45f, 0f, Mathf.Clamp01(ratio));
            }
        }

        public void DestroyEffects()
        {
            if (marker != null) Destroy(marker);
            if (smoke != null) Destroy(smoke.gameObject);
            if (fire != null) Destroy(fire.gameObject);
            if (fireLight != null) Destroy(fireLight.gameObject);
        }
    }

    private struct DirectionalLightSnapshot
    {
        public Light Light;
        public float OriginalIntensity;
        public Color OriginalColor;

        public DirectionalLightSnapshot(Light light)
        {
            Light = light;
            OriginalIntensity = light.intensity;
            OriginalColor = light.color;
        }
    }
}

public sealed class EmergencyVehicle : MonoBehaviour
{
    private readonly RaycastHit[] obstacleHits = new RaycastHit[12];
    private Vector3 destination;
    private bool hasDestination;
    private Transform ladder;
    private LineRenderer waterStream;
    private Light[] headlights;
    private Vector3 rescueTarget;
    private bool rescuing;

    public bool IsFireTruck { get; private set; }

    public static EmergencyVehicle Create(string vehicleName, Vector3 position, Color color, bool fireTruck)
    {
        // Keep the controller root at unit scale so the ladder, lights and water
        // animation are not distorted by the truck body's visual scale.
        GameObject root = new GameObject(vehicleName);
        root.transform.position = position;
        RuntimeVisuals.CreateBox("Body", position, new Vector3(3.4f, 1.5f, 6f), color, root.transform);
        EmergencyVehicle vehicle = root.AddComponent<EmergencyVehicle>();
        vehicle.IsFireTruck = fireTruck;

        RuntimeVisuals.CreateBox("Cab", position + Vector3.up * 1.25f + Vector3.forward * 1.2f,
            new Vector3(3.1f, 1.5f, 2.4f), color, root.transform);
        RuntimeVisuals.CreateBox("Emergency Beacon", position + Vector3.up * 2.15f,
            new Vector3(1.7f, 0.2f, 0.45f), fireTruck ? Color.blue : Color.red, root.transform);

        if (fireTruck)
        {
            GameObject ladderObject = RuntimeVisuals.CreateBox("Animated Ladder",
                position + Vector3.up * 2.2f - Vector3.forward * 0.5f,
                new Vector3(0.55f, 0.22f, 3.5f), new Color(0.78f, 0.8f, 0.83f), root.transform);
            vehicle.ladder = ladderObject.transform;
            vehicle.waterStream = root.AddComponent<LineRenderer>();
            vehicle.waterStream.enabled = false;
            vehicle.waterStream.positionCount = 8;
            vehicle.waterStream.startWidth = 0.16f;
            vehicle.waterStream.endWidth = 0.05f;
            vehicle.waterStream.material = RuntimeVisuals.CreateMaterial(Color.cyan, true);
        }

        vehicle.CreateHeadlights();
        return vehicle;
    }

    public void SetDestination(Vector3 point)
    {
        destination = new Vector3(point.x, transform.position.y, point.z);
        hasDestination = true;
        rescuing = false;
        if (waterStream != null) waterStream.enabled = false;
    }

    private void Update()
    {
        if (hasDestination)
        {
            Vector3 offset = destination - transform.position;
            offset.y = 0f;
            if (offset.magnitude <= 1.2f)
            {
                hasDestination = false;
                EmergencyScenarioManager.Instance?.NotifyVehicleArrived(this);
            }
            else
            {
                Quaternion targetRotation = Quaternion.LookRotation(offset.normalized, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, 130f * Time.deltaTime);
                if (!HasVehicleAhead())
                {
                    transform.position += transform.forward * 14f * Time.deltaTime;
                }
            }
        }

        if (rescuing)
        {
            AnimateRescue();
        }
    }

    private bool HasVehicleAhead()
    {
        Vector3 origin = transform.position + Vector3.up * 0.7f + transform.forward * 2.4f;
        int count = Physics.SphereCastNonAlloc(origin, 0.65f, transform.forward,
            obstacleHits, 6f, ~0, QueryTriggerInteraction.Ignore);
        for (int index = 0; index < count; index++)
        {
            Collider collider = obstacleHits[index].collider;
            if (collider == null || collider.transform.IsChildOf(transform))
            {
                continue;
            }

            if (collider.GetComponentInParent<DemoTrafficVehicle>() != null
                || collider.GetComponentInParent<EmergencyVehicle>() != null)
            {
                return true;
            }
        }

        return false;
    }

    public void BeginRescue(Vector3 target)
    {
        if (!IsFireTruck) return;
        rescueTarget = target;
        rescuing = true;
        waterStream.enabled = true;
    }

    public void EndRescue()
    {
        rescuing = false;
        if (waterStream != null) waterStream.enabled = false;
        if (ladder != null) ladder.localScale = new Vector3(0.55f, 0.22f, 3.5f);
    }

    private void AnimateRescue()
    {
        if (ladder != null)
        {
            float extension = 1f + Mathf.PingPong(Time.time * 0.45f, 0.25f);
            ladder.localScale = new Vector3(0.55f, 0.22f, 5.5f * extension);
            Vector3 targetDirection = rescueTarget - ladder.position;
            if (targetDirection.sqrMagnitude > 0.1f)
            {
                ladder.rotation = Quaternion.Slerp(ladder.rotation,
                    Quaternion.LookRotation(targetDirection.normalized), 4f * Time.deltaTime);
            }
        }

        if (waterStream != null)
        {
            Vector3 start = ladder != null ? ladder.position + ladder.forward * 2.5f : transform.position + Vector3.up * 2f;
            for (int index = 0; index < waterStream.positionCount; index++)
            {
                float ratio = index / (float)(waterStream.positionCount - 1);
                Vector3 point = Vector3.Lerp(start, rescueTarget, ratio);
                point.y += Mathf.Sin(ratio * Mathf.PI) * 1.5f + Mathf.Sin(Time.time * 18f + index) * 0.08f;
                waterStream.SetPosition(index, point);
            }
        }
    }

    private void CreateHeadlights()
    {
        headlights = new Light[2];
        for (int index = 0; index < 2; index++)
        {
            GameObject lightObject = new GameObject("Vehicle Headlight");
            lightObject.transform.SetParent(transform, false);
            lightObject.transform.localPosition = new Vector3(index == 0 ? -1f : 1f, 0.45f, 3f);
            lightObject.transform.localRotation = Quaternion.identity;
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Spot;
            light.range = 22f;
            light.spotAngle = 42f;
            light.intensity = 4f;
            light.color = new Color(1f, 0.9f, 0.68f);
            light.enabled = false;
            headlights[index] = light;
        }
    }

    public void SetNightLights(bool enabled)
    {
        if (headlights == null) return;
        foreach (Light light in headlights) light.enabled = enabled;
    }
}

public sealed class CitizenAgent : MonoBehaviour
{
    private Vector3 destination;

    public static CitizenAgent Create(Vector3 door, Vector3 safeDirection)
    {
        GameObject citizenObject = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        citizenObject.name = "Evacuating Citizen";
        citizenObject.transform.position = door + Vector3.up;
        citizenObject.transform.localScale = new Vector3(0.55f, 1f, 0.55f);
        Renderer renderer = citizenObject.GetComponent<Renderer>();
        renderer.material = RuntimeVisuals.CreateMaterial(new Color(
            UnityEngine.Random.Range(0.2f, 1f),
            UnityEngine.Random.Range(0.2f, 1f),
            UnityEngine.Random.Range(0.2f, 1f)));
        CitizenAgent citizen = citizenObject.AddComponent<CitizenAgent>();
        Vector3 direction = (safeDirection - door).normalized;
        citizen.destination = door + direction * UnityEngine.Random.Range(10f, 18f)
            + Vector3.Cross(Vector3.up, direction) * UnityEngine.Random.Range(-5f, 5f);
        return citizen;
    }

    private void Update()
    {
        Vector3 offset = destination - transform.position;
        offset.y = 0f;
        if (offset.magnitude > 0.4f)
        {
            transform.rotation = Quaternion.Slerp(transform.rotation,
                Quaternion.LookRotation(offset.normalized), 5f * Time.deltaTime);
            transform.position += transform.forward * 2.2f * Time.deltaTime;
        }
    }
}

public sealed class PurpleGlassHazard : MonoBehaviour
{
    private Vector3 target;
    private List<CitizenAgent> citizens;
    private float fallSpeed;

    public static void Create(Vector3 start, Vector3 groundTarget, List<CitizenAgent> citizenList)
    {
        GameObject glass = RuntimeVisuals.CreateBox("Falling Purple Glass", start,
            new Vector3(3f, 2.2f, 0.16f), new Color(0.55f, 0.12f, 0.82f, 0.72f));
        PurpleGlassHazard hazard = glass.AddComponent<PurpleGlassHazard>();
        hazard.target = groundTarget + Vector3.up * 0.2f;
        hazard.citizens = citizenList;
    }

    private void Update()
    {
        fallSpeed += 9.81f * Time.deltaTime;
        transform.position = Vector3.MoveTowards(transform.position, target, fallSpeed * Time.deltaTime);
        transform.Rotate(130f * Time.deltaTime, 75f * Time.deltaTime, 30f * Time.deltaTime);
        if (Vector3.Distance(transform.position, target) < 0.25f)
        {
            BreakGlass();
        }
    }

    private void BreakGlass()
    {
        CitizenAgent closest = null;
        float closestDistance = 8f;
        foreach (CitizenAgent citizen in citizens)
        {
            if (citizen == null) continue;
            float distance = Vector3.Distance(citizen.transform.position, transform.position);
            if (distance < closestDistance)
            {
                closest = citizen;
                closestDistance = distance;
            }
        }

        for (int index = 0; index < 7; index++)
        {
            Vector3 shardPosition = transform.position + UnityEngine.Random.insideUnitSphere * 1.4f;
            GameObject shard = RuntimeVisuals.CreateBox("Purple Glass Shard", shardPosition,
                new Vector3(0.25f, 0.08f, 0.45f), new Color(0.6f, 0.16f, 0.9f));
            shard.transform.rotation = UnityEngine.Random.rotation;
            Destroy(shard, 12f);
        }

        if (closest != null)
        {
            GameObject attachedShard = RuntimeVisuals.CreateBox("Glass Attached To Citizen",
                closest.transform.position + Vector3.up * 0.8f,
                new Vector3(0.28f, 0.1f, 0.5f), new Color(0.65f, 0.12f, 0.9f), closest.transform);
            attachedShard.transform.localPosition = new Vector3(0.3f, 0.4f, 0.1f);
        }

        Destroy(gameObject);
    }
}

public static class RuntimeVisuals
{
    public static GameObject CreateBox(
        string objectName, Vector3 position, Vector3 scale, Color color, Transform parent = null)
    {
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = objectName;
        box.transform.position = position;
        box.transform.localScale = scale;
        if (parent != null) box.transform.SetParent(parent, true);
        Renderer renderer = box.GetComponent<Renderer>();
        renderer.material = CreateMaterial(color);
        return box;
    }

    public static Material CreateMaterial(Color color, bool transparent = false)
    {
        Shader shader = transparent ? Shader.Find("Universal Render Pipeline/Particles/Unlit") : null;
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        Material material = new Material(shader);
        material.color = color;
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (transparent)
        {
            material.EnableKeyword("_EMISSION");
            if (material.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", color * 2f);
        }
        return material;
    }

    public static ParticleSystem CreateParticleEffect(string effectName, Vector3 position, bool fire)
    {
        GameObject effectObject = new GameObject(effectName);
        effectObject.transform.position = position;
        ParticleSystem system = effectObject.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = system.main;
        main.loop = true;
        main.startLifetime = fire ? 1.4f : 4.5f;
        main.startSpeed = fire ? 3f : 1.7f;
        main.startSize = fire ? 1.5f : 2.7f;
        main.startColor = fire
            ? new ParticleSystem.MinMaxGradient(new Color(1f, 0.08f, 0f), new Color(1f, 0.75f, 0.05f))
            : new ParticleSystem.MinMaxGradient(new Color(0.12f, 0.12f, 0.12f, 0.8f), new Color(0.48f, 0.48f, 0.48f, 0.45f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        ParticleSystem.EmissionModule emission = system.emission;
        emission.rateOverTime = fire ? 45f : 18f;
        ParticleSystem.ShapeModule shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.radius = fire ? 1.3f : 1.8f;
        shape.angle = fire ? 16f : 25f;
        ParticleSystemRenderer particleRenderer = system.GetComponent<ParticleSystemRenderer>();
        particleRenderer.material = CreateMaterial(fire ? new Color(1f, 0.22f, 0.02f) : Color.gray, true);
        system.Play();
        return system;
    }

    public static GameObject CreateTargetMarker(Vector3 position)
    {
        GameObject marker = new GameObject("Emergency Target Arrow");
        marker.transform.position = position + Vector3.up * 5f;
        CreateBox("Arrow Shaft", marker.transform.position, new Vector3(0.35f, 2.2f, 0.35f),
            new Color(1f, 0.12f, 0.05f), marker.transform).transform.localPosition = Vector3.zero;
        GameObject head = CreateBox("Arrow Head", marker.transform.position - Vector3.up * 1.25f,
            new Vector3(1.3f, 0.45f, 1.3f), new Color(1f, 0.78f, 0.05f), marker.transform);
        head.transform.localPosition = new Vector3(0f, -1.25f, 0f);
        RemoveColliders(marker);
        return marker;
    }

    public static void CreateClickMarker(Vector3 position, Color color)
    {
        GameObject marker = new GameObject("Click Route Arrow");
        marker.transform.position = position + Vector3.up * 0.65f;
        GameObject shaft = CreateBox("Small Arrow Shaft", marker.transform.position,
            new Vector3(0.16f, 0.75f, 0.16f), color, marker.transform);
        shaft.transform.localPosition = Vector3.zero;
        GameObject head = CreateBox("Small Arrow Head", marker.transform.position - Vector3.up * 0.5f,
            new Vector3(0.55f, 0.22f, 0.55f), color, marker.transform);
        head.transform.localPosition = new Vector3(0f, -0.5f, 0f);
        marker.transform.rotation = Quaternion.Euler(0f, 45f, 0f);
        RemoveColliders(marker);
        UnityEngine.Object.Destroy(marker, 4f);
    }

    private static void RemoveColliders(GameObject root)
    {
        Collider[] colliders = root.GetComponentsInChildren<Collider>();
        foreach (Collider collider in colliders) UnityEngine.Object.Destroy(collider);
    }
}
