using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class BuildingFireSystem : MonoBehaviour
{
    public readonly struct BuildingSiteInfo
    {
        public readonly int Id;
        public readonly Transform Building;
        public readonly Vector3 BuildingPosition;
        public readonly Vector3 HelpPoint;
        public readonly bool IsBurning;

        public BuildingSiteInfo(int id, Transform building, Vector3 buildingPosition, Vector3 helpPoint, bool isBurning)
        {
            Id = id;
            Building = building;
            BuildingPosition = buildingPosition;
            HelpPoint = helpPoint;
            IsBurning = isBurning;
        }
    }

    [Serializable]
    private sealed class Site
    {
        public int id;
        public Transform building;
        public Vector3 fireOffset;
        public Vector3 labelOffset;
    }

    private enum IncidentPhase { None, AwaitingPlayer, Decision, Evacuating, TruckEnRoute, Suppressing, Summary }

    public static bool IsModalUiOpen { get; private set; }
    public static bool IsPointerOverUi { get; private set; }
    private static readonly List<Vector3> ActiveGroundFirePoints = new List<Vector3>();

    public static Vector3 ComputeFireAvoidance(Vector3 worldPos, float avoidRadius)
    {
        if (ActiveGroundFirePoints.Count == 0) return Vector3.zero;
        Vector3 total = Vector3.zero;
        float rSq = avoidRadius * avoidRadius;
        for (int i = 0; i < ActiveGroundFirePoints.Count; i++)
        {
            Vector3 diff = Vector3.ProjectOnPlane(worldPos - ActiveGroundFirePoints[i], Vector3.up);
            float sqr = diff.sqrMagnitude;
            if (sqr < rSq && sqr > 0.0001f)
            {
                float dist = Mathf.Sqrt(sqr);
                float strength = 1f - dist / avoidRadius;
                total += (diff / dist) * strength;
            }
        }
        return total;
    }

    [SerializeField] private Camera mainCamera;
    [SerializeField] private GameObject fireAndSmokePrefab;
    [SerializeField] private GameObject fireTruckPrefab;
    [SerializeField] private GameObject firefighterPrefab;
    [SerializeField] private GameObject nozzlePrefab;
    [SerializeField] private GameObject waterJetPrefab;
    [SerializeField, Min(0.1f)] private float intervalSeconds = 20f;
    [SerializeField, Min(0.1f)] private float effectScale = 2.4f;
    [SerializeField, Min(0.1f)] private float evacuationSeconds = 3f;
    [SerializeField, Min(0.1f)] private float suppressionSeconds = 7f;
    [SerializeField, Min(0.5f)] private float truckSpeed = 8f;
    [SerializeField, Min(2f)] private float playerHelpRadius = 15f;
    [SerializeField, Min(30f)] private float responseTimeLimit = 90f;
    [Header("Optional facility links")]
    [SerializeField] private Transform fireStationExit;
    [SerializeField] private Transform hospitalEntrance;
    [SerializeField] private Transform policeStationExit;
    [SerializeField] private Site[] sites;

    private readonly List<GameObject> evacuees = new List<GameObject>();
    private readonly List<GameObject> activeFireEffects = new List<GameObject>();
    private readonly List<Vector3> activeFireBaseScales = new List<Vector3>();
    private readonly List<GameObject> hazardProps = new List<GameObject>();
    private readonly List<Material> runtimeUrpMaterials = new List<Material>();

    private BuildingFireSchedule schedule;
    private Transform effectsRoot;
    private Light activeFireLight;
    private GameObject fireTruck;
    private GameObject firefighter;
    private GameObject nozzle;
    private GameObject waterJet;
    private LineRenderer waterStream;
    private LineRenderer fireHoseLine;
    private ParticleSystem waterSprayParticles;
    private ParticleSystem waterMist;
    private Transform waterOrigin;
    private Material waterMaterial;
    private Material waterParticleMaterial;
    private Material hoseMaterial;
    private Material hazardMaterial;
    private FirefighterHoseActor firefighterActor;
    private float nextBurnPenaltyTime;
    private float burnWarningUntil;
    private RectTransform burnWarningPillRt;
    private Vector3 currentWaterTarget;
    private readonly List<float> activeFireHealth = new List<float>();
    private int activeSprayFireIndex = -1;
    private bool allFiresExtinguished;
    private float postExtinguishDelay;
    private bool pendingSummaryOutcome = true;

    private double startedAt;
    private int activeIncident;
    private int latestIncident;
    private IncidentPhase incidentPhase;
    private float phaseTimer;
    private Bounds activeBuildingBounds;
    private Vector3 activeFirePoint;
    private Vector3 activeHelpPoint;
    private Vector3 activeSafePoint;
    private Vector3 truckTarget;
    private bool truckDispatched;
    private bool truckArrived;
    private bool evacuationStarted;

    private CityPlayerController cachedPlayer;
    private FireMissionSession currentMission;
    private int completedMissions;

    // uGUI elements
    private RectTransform uiRootRt;
    private RectTransform patrolPillRt;
    private Text patrolPillText;

    private RectTransform topAlertRt;
    private Text topAlertBadgeText;
    private Text topAlertMainText;
    private Text topAlertSubText;

    private RectTransform promptPillRt;

    private RectTransform decisionCardRt;
    private Text decisionStepText;
    private Text decisionPromptText;
    private readonly Button[] decisionOptionButtons = new Button[3];
    private readonly Text[] decisionOptionLabels = new Text[3];
    private Image decisionFeedbackBg;
    private Text decisionFeedbackText;
    private int lastRenderedDecisionStep = -1;

    private CityUiKit.MissionSummaryModal summaryModal;

    private sealed class FloatingTagUi
    {
        public RectTransform RootRt;
        public Image Bg;
        public Text Label;
    }

    private readonly List<FloatingTagUi> buildingTags = new List<FloatingTagUi>();
    private readonly List<FloatingTagUi> victimTags = new List<FloatingTagUi>();

    public int ActiveIncidentId => activeIncident;
    public float PlayerHelpRadius => playerHelpRadius;
    public int SiteCount => sites != null ? sites.Length : 0;
    public bool AutoIgnitionManagedExternally { get; set; }
    public event Action OnFireIncidentClosed;

    public bool TriggerRandomFireNow()
    {
        if (schedule == null || activeIncident != 0) return false;
        int id = UnityEngine.Random.Range(1, sites.Length + 1);
        if (id == latestIncident && sites.Length > 1)
            id = (id % sites.Length) + 1;
        schedule.ForceIgnite(id);
        Ignite(id);
        return true;
    }

    public void CancelActiveFireIfAny()
    {
        if (activeIncident > 0)
        {
            ClearFire(activeIncident);
            currentMission = null;
        }
    }

    public bool TryGetSiteInfo(int index, out BuildingSiteInfo info)
    {
        info = default;
        if (sites == null || index < 0 || index >= sites.Length) return false;
        Site site = sites[index];
        if (site == null || site.building == null) return false;

        Bounds bounds = GetBuildingBounds(site.building);
        Vector3 helpPoint = GetPlazaHelpPoint(bounds);
        bool burning = schedule != null && schedule.IsBurning(site.id);
        info = new BuildingSiteInfo(site.id, site.building, bounds.center, helpPoint, burning);
        return true;
    }

    private void OnEnable()
    {
        ResolveMissingReferences();
        if (mainCamera == null || fireAndSmokePrefab == null
            || sites == null || sites.Length != 3 || !ValidSites())
        {
            Debug.LogError(
                "Building fire setup is incomplete. Camera=" + (mainCamera != null)
                + ", FirePrefab=" + (fireAndSmokePrefab != null)
                + ", TruckPrefab=" + (fireTruckPrefab != null)
                + ", Sites=" + (sites == null ? 0 : sites.Length)
                + ", ValidSites=" + (sites != null && sites.Length == 3 && ValidSites()), this);
            enabled = false;
            return;
        }

        float firstDelay = Mathf.Min(3f, Mathf.Max(0.5f, intervalSeconds));
        schedule = new BuildingFireSchedule(sites.Length, Mathf.Max(0.1f, intervalSeconds), firstDelay);
        effectsRoot = new GameObject("Active building incident").transform;
        effectsRoot.SetParent(transform, false);
        startedAt = Time.timeAsDouble;
        activeIncident = 0;
        latestIncident = 0;
        incidentPhase = IncidentPhase.None;
        currentMission = null;
        completedMissions = 0;
        IsModalUiOpen = false;
        IsPointerOverUi = false;

        BuildFireHud();
    }

    private void ResolveMissingReferences()
    {
        if (mainCamera == null) mainCamera = Camera.main;
        if (fireAndSmokePrefab != null && fireTruckPrefab != null) return;

        EmergencyScenarioSystem emergency = FindObjectOfType<EmergencyScenarioSystem>(true);
        if (emergency == null) return;
        if (fireAndSmokePrefab == null) fireAndSmokePrefab = emergency.SharedFireEffectPrefab;
        if (fireTruckPrefab == null) fireTruckPrefab = emergency.SharedFireTruckPrefab;
    }

    private bool ValidSites()
    {
        for (int index = 0; index < sites.Length; index++)
        {
            Site site = sites[index];
            if (site == null || site.id != index + 1 || site.building == null) return false;
            for (int previous = 0; previous < index; previous++)
            {
                if (sites[previous].building == site.building) return false;
            }
        }

        return true;
    }

    private static Bounds GetBuildingBounds(Transform building)
    {
        Renderer[] renderers = building.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
        {
            return new Bounds(building.position + Vector3.up * 15f, new Vector3(26f, 30f, 22f));
        }

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }

        return bounds;
    }

    private static Vector3 GetPlazaHelpPoint(Bounds bounds)
    {
        // Front facade faces -X onto the tiled pedestrian courtyard
        return new Vector3(bounds.min.x - 2.6f, 1.05f, bounds.center.z);
    }

    private static Vector3 GetSafeAssemblyPoint(Bounds bounds)
    {
        // Escape cleanly along the wide obstacle-free tiled sidewalk parallel to the building (away from planters & car lanes)
        float escapeZ = bounds.center.z > 0f ? bounds.min.z - 8.5f : bounds.max.z + 8.5f;
        return new Vector3(bounds.min.x - 3.6f, 1.05f, escapeZ);
    }

    private void Update()
    {
        if (CityStartMenuSystem.IsMenuOpen)
        {
            RefreshHud();
            return;
        }

        double elapsed = Time.timeAsDouble - startedAt;
        if (activeIncident == 0)
        {
            if (!AutoIgnitionManagedExternally && schedule.TryIgnite(elapsed, ChooseSite, out int id))
                Ignite(id);
        }
        else
        {
            UpdateFireLight();
            EnforcePlayerFireBarrier();
            UpdateIncident(Time.deltaTime);
        }

        RefreshHud();
    }

    private void LateUpdate()
    {
        UpdateWorldFloatingTags();
    }

    private static int ChooseSite(int available) => UnityEngine.Random.Range(0, available);

    private void Ignite(int id)
    {
        Site site = sites[id - 1];
        activeIncident = id;
        latestIncident = id;
        activeBuildingBounds = GetBuildingBounds(site.building);
        activeHelpPoint = GetPlazaHelpPoint(activeBuildingBounds);
        activeSafePoint = GetSafeAssemblyPoint(activeBuildingBounds);
        truckDispatched = false;
        truckArrived = false;
        evacuationStarted = false;
        lastRenderedDecisionStep = -1;

        SpawnRandomFireClusters(id, site.building, activeBuildingBounds);
        SpawnTrappedVictims(activeBuildingBounds);

        currentMission = new FireMissionSession(id, responseTimeLimit);
        incidentPhase = IncidentPhase.AwaitingPlayer;
        IsModalUiOpen = false;
        IsPointerOverUi = false;

        CityAudioSystem.SetFireLoop(true, activeFirePoint);
        CityAudioSystem.PlayDispatchAlert(
            "! PCCC 114",
            $"TIN BÁO KHẨN CẤP · CHÁY TÒA {id}",
            "Lấy bình PCCC [F] gần lề đường hoặc tới thẳng hiện trường bấm [E]!",
            CityUiKit.AccentDanger);

        Vector3 kitPos = activeHelpPoint + new Vector3(-3.4f, 0f, -5.2f);
        kitPos.y = 1.05f;
        CityRescueKitSystem.Instance?.SpawnKitForScenario(RescueScenarioKind.BuildingFire, kitPos, activeHelpPoint);
    }

    private void SpawnRandomFireClusters(int id, Transform building, Bounds bounds)
    {
        float mainZ = bounds.center.z + UnityEngine.Random.Range(-2.8f, 2.8f);
        float secondaryZ = mainZ >= bounds.center.z
            ? bounds.center.z - UnityEngine.Random.Range(3.5f, 6.2f)
            : bounds.center.z + UnityEngine.Random.Range(3.5f, 6.2f);
        float upperZ = bounds.center.z + UnityEngine.Random.Range(-4.5f, 4.5f);
        bool northSide = UnityEngine.Random.value > 0.5f;

        // Snap every flame directly onto the actual solid building facade/terrace so NO flame floats in mid-air or spills onto the road!
        activeFirePoint = SnapToBuildingSurface(
            building,
            new Vector3(bounds.min.x - 6f, 2.0f, mainZ),
            new Vector3(bounds.center.x, 2.0f, mainZ),
            new Vector3(bounds.min.x + 0.25f, 1.9f, mainZ));

        Vector3 secondGroundSpot = SnapToBuildingSurface(
            building,
            new Vector3(bounds.min.x - 6f, 2.4f, secondaryZ),
            new Vector3(bounds.center.x, 2.4f, secondaryZ),
            new Vector3(bounds.min.x + 0.3f, 2.3f, secondaryZ));

        Vector3 upperTerraceSpot = SnapToBuildingSurface(
            building,
            new Vector3(bounds.min.x - 6f, 9.5f + UnityEngine.Random.Range(0f, 3.5f), upperZ),
            new Vector3(bounds.center.x, 9.5f, upperZ),
            new Vector3(bounds.min.x + 3.2f, 9.5f, upperZ));

        float sideZStart = northSide ? bounds.max.z + 6f : bounds.min.z - 6f;
        float sideX = bounds.center.x + UnityEngine.Random.Range(-4.5f, 2.0f);
        Vector3 sideWallSpot = SnapToBuildingSurface(
            building,
            new Vector3(sideX, 2.2f, sideZStart),
            new Vector3(sideX, 2.2f, bounds.center.z),
            new Vector3(sideX, 2.1f, northSide ? bounds.max.z - 0.3f : bounds.min.z + 0.3f));

        Vector3[] positions = { activeFirePoint, secondGroundSpot, upperTerraceSpot, sideWallSpot };
        float[] scaleMultipliers = { 0.95f, 0.8f, 1.1f, 0.8f };
        ActiveGroundFirePoints.Clear();

        for (int i = 0; i < positions.Length; i++)
        {
            GameObject effect = Instantiate(fireAndSmokePrefab, positions[i], Quaternion.identity, effectsRoot);
            effect.name = $"BuildingFire_{id}_{i + 1}";
            Vector3 finalScale = effect.transform.localScale * (effectScale * scaleMultipliers[i]);
            effect.transform.localScale = finalScale;
            SetLayerRecursively(effect, LayerMask.NameToLayer("FireZone"));
            PlayAllParticles(effect);
            activeFireEffects.Add(effect);
            activeFireBaseScales.Add(finalScale);
            activeFireHealth.Add(1f);

            if (positions[i].y < 4.5f)
            {
                ActiveGroundFirePoints.Add(positions[i]);
            }
        }

        GameObject lightObj = new GameObject("FireGlowLight");
        lightObj.transform.SetParent(effectsRoot, false);
        lightObj.transform.position = activeFirePoint + new Vector3(-2.0f, 1.8f, 0f);
        activeFireLight = lightObj.AddComponent<Light>();
        activeFireLight.type = LightType.Point;
        activeFireLight.color = new Color(1f, 0.48f, 0.14f, 1f);
        activeFireLight.range = 24f;
        activeFireLight.intensity = 4.8f;
    }

    private static Vector3 SnapToBuildingSurface(Transform building, Vector3 outsideStart, Vector3 insideTarget, Vector3 fallback)
    {
        Vector3 dir = insideTarget - outsideStart;
        float dist = dir.magnitude;
        if (dist < 0.01f) return fallback;

        RaycastHit[] hits = Physics.RaycastAll(outsideStart, dir / dist, dist + 2f, ~0, QueryTriggerInteraction.Ignore);
        float bestDist = float.PositiveInfinity;
        Vector3 bestPoint = fallback;
        bool found = false;

        foreach (RaycastHit hit in hits)
        {
            if (hit.collider == null) continue;
            if (hit.transform == building || hit.transform.IsChildOf(building))
            {
                if (hit.distance < bestDist)
                {
                    bestDist = hit.distance;
                    bestPoint = hit.point + hit.normal * 0.25f;
                    found = true;
                }
            }
        }

        return found ? bestPoint : fallback;
    }

    private static void PlayAllParticles(GameObject root)
    {
        foreach (ParticleSystem ps in root.GetComponentsInChildren<ParticleSystem>(true))
        {
            ps.Clear(true);
            ps.Play(true);
        }
    }

    private void UpdateFireLight()
    {
        if (activeFireLight == null) return;
        float flicker = 4.0f + Mathf.PerlinNoise(Time.time * 9f, 0.37f) * 2.2f;
        if (incidentPhase == IncidentPhase.Suppressing && activeFireHealth.Count > 0)
        {
            float sum = 0f;
            for (int i = 0; i < activeFireHealth.Count; i++) sum += Mathf.Clamp01(activeFireHealth[i]);
            float remainRatio = sum / activeFireHealth.Count;
            activeFireLight.intensity = flicker * remainRatio;
        }
        else
        {
            activeFireLight.intensity = flicker;
        }
    }

    private void SpawnTrappedVictims(Bounds bounds)
    {
        CityPedestrianNPC[] templates = FindObjectsOfType<CityPedestrianNPC>();
        if (templates.Length == 0) return;

        float[] zOffsets = { -3.2f, -1.1f, 1.2f, 3.3f };
        float[] xOffsets = { -1.9f, -2.7f, -2.0f, -2.8f };

        int spawned = 0;
        for (int templateIndex = 0; templateIndex < templates.Length && spawned < 4; templateIndex++)
        {
            CityPedestrianNPC template = templates[(latestIncident * 3 + templateIndex) % templates.Length];
            if (template == null || template.GetComponent<CityPlayerController>() != null) continue;
            if (evacuees.Contains(template.gameObject)) continue;

            GameObject npc = template.gameObject;
            template.enabled = false;
            npc.name = "Victim_" + (spawned + 1);
            SetLayerRecursively(npc, LayerMask.NameToLayer("NPC"));

            Vector3 standPos = new Vector3(bounds.min.x + xOffsets[spawned], 1.05f, bounds.center.z + zOffsets[spawned]);
            // Keep victims safely outside any ground flame radius so they never spawn inside fire
            Vector3 pushFromFire = ComputeFireAvoidance(standPos, 3.4f);
            if (pushFromFire.sqrMagnitude > 0.001f)
            {
                standPos += pushFromFire.normalized * 2.2f;
                standPos.y = 1.05f;
            }
            TeleportCharacter(npc, standPos, Quaternion.LookRotation(Vector3.left, Vector3.up));

            EvacuationRunner oldRunner = npc.GetComponent<EvacuationRunner>();
            if (oldRunner != null) Destroy(oldRunner);

            TrappedVictimBehaviour victim = npc.GetComponent<TrappedVictimBehaviour>();
            if (victim == null) victim = npc.AddComponent<TrappedVictimBehaviour>();
            victim.Configure(activeFirePoint, spawned * 0.7f);

            evacuees.Add(npc);
            spawned++;
        }
    }

    private static void TeleportCharacter(GameObject npc, Vector3 position, Quaternion rotation)
    {
        CharacterController cc = npc.GetComponent<CharacterController>();
        bool wasEnabled = cc != null && cc.enabled;
        if (cc != null) cc.enabled = false;
        npc.transform.SetPositionAndRotation(position, rotation);
        if (cc != null) cc.enabled = wasEnabled;
    }

    private void SpawnHazardPerimeter()
    {
        if (hazardProps.Count > 0) return;

        GameObject conePrefab = LoadEditorPrefab("Assets/Jucho/FirefightersPack/Models/Prefabs/Equipment/TrafficCone.prefab");
        if (conePrefab == null)
        {
            hazardMaterial = CreateUrpUnlitMaterial(new Color(0.95f, 0.36f, 0.08f, 1f));
        }
        int ignoreLayer = LayerMask.NameToLayer("Ignore Raycast");

        // Real 3D Traffic Cones placed neatly along the tiled sidewalk edge
        for (int i = 0; i < 4; i++)
        {
            float zOff = Mathf.Lerp(-4.5f, 4.5f, i / 3f);
            Vector3 pos = new Vector3(activeBuildingBounds.min.x - 4.8f, 1.05f, activeBuildingBounds.center.z + zOff);
            GameObject cone;
            if (conePrefab != null)
            {
                cone = Instantiate(conePrefab, pos, Quaternion.identity, effectsRoot);
                ConvertStandardMaterialsToUrp(cone);
                foreach (Collider c in cone.GetComponentsInChildren<Collider>(true)) Destroy(c);
            }
            else
            {
                cone = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Collider col = cone.GetComponent<Collider>();
                if (col != null) Destroy(col);
                cone.transform.SetParent(effectsRoot, false);
                cone.transform.position = pos + Vector3.up * 0.2f;
                cone.transform.localScale = new Vector3(0.22f, 0.22f, 0.22f);
                MeshRenderer mr = cone.GetComponent<MeshRenderer>();
                if (mr != null) mr.sharedMaterial = hazardMaterial;
            }
            cone.name = "SafetyCone_" + (i + 1);
            if (ignoreLayer >= 0) SetLayerRecursively(cone, ignoreLayer);
            hazardProps.Add(cone);
        }
    }

    private static GameObject LoadEditorPrefab(string path)
    {
#if UNITY_EDITOR
        return UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
#else
        return null;
#endif
    }

    private static Material CreateUrpUnlitMaterial(Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        Material mat = new Material(shader) { color = color };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        return mat;
    }

    private void ConvertStandardMaterialsToUrp(GameObject root)
    {
        if (root == null) return;
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null) urpLit = Shader.Find("Universal Render Pipeline/Simple Lit");
        if (urpLit == null) return;

        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            Material[] mats = renderer.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                Material src = mats[i];
                if (src == null) continue;
                string shaderName = src.shader != null ? src.shader.name : string.Empty;
                if (shaderName.StartsWith("Universal Render Pipeline/", StringComparison.Ordinal)
                    || shaderName.StartsWith("Shader Graphs/", StringComparison.Ordinal)
                    || shaderName == "Sprites/Default")
                {
                    continue;
                }

                Material converted = new Material(urpLit);
                Color col = src.HasProperty("_Color") ? src.color : Color.white;
                converted.color = col;
                if (converted.HasProperty("_BaseColor")) converted.SetColor("_BaseColor", col);
                if (src.HasProperty("_MainTex") && src.mainTexture != null)
                {
                    converted.mainTexture = src.mainTexture;
                    if (converted.HasProperty("_BaseMap")) converted.SetTexture("_BaseMap", src.mainTexture);
                }

                runtimeUrpMaterials.Add(converted);
                mats[i] = converted;
                changed = true;
            }

            if (changed) renderer.sharedMaterials = mats;
        }
    }

    private void StartVictimEvacuation(int rescuedCount)
    {
        if (evacuationStarted) return;
        evacuationStarted = true;

        int toEvacuate = Mathf.Clamp(rescuedCount, 1, evacuees.Count);
        for (int i = 0; i < evacuees.Count; i++)
        {
            GameObject npc = evacuees[i];
            if (npc == null) continue;

            TrappedVictimBehaviour victim = npc.GetComponent<TrappedVictimBehaviour>();
            if (i < toEvacuate)
            {
                if (victim != null) Destroy(victim);
                Vector3 safeSpot = activeSafePoint + new Vector3((i % 2 == 0 ? -0.9f : 0.9f), 0f, (i / 2) * 2.0f);
                EvacuationRunner runner = npc.GetComponent<EvacuationRunner>();
                if (runner == null) runner = npc.AddComponent<EvacuationRunner>();
                runner.Configure(safeSpot, 4.0f);
            }
            else if (victim != null)
            {
                victim.MarkSmokeAffected();
            }
        }
    }

    private void EnforcePlayerFireBarrier()
    {
        if (ActiveGroundFirePoints.Count == 0 || incidentPhase == IncidentPhase.Summary) return;
        if (cachedPlayer == null) cachedPlayer = FindObjectOfType<CityPlayerController>();
        if (cachedPlayer == null) return;

        CharacterController cc = cachedPlayer.GetComponent<CharacterController>();
        if (cc == null || !cc.enabled) return;

        const float FireBlockRadius = 2.35f;
        Vector3 playerPos = cachedPlayer.transform.position;
        Vector3 pushTotal = Vector3.zero;
        bool touchedFire = false;

        for (int i = 0; i < ActiveGroundFirePoints.Count; i++)
        {
            Vector3 diff = Vector3.ProjectOnPlane(playerPos - ActiveGroundFirePoints[i], Vector3.up);
            float dist = diff.magnitude;
            if (dist < FireBlockRadius)
            {
                Vector3 outDir = dist > 0.01f ? diff / dist : Vector3.left;
                pushTotal += outDir * (FireBlockRadius - dist + 0.25f);
                touchedFire = true;
            }
        }

        if (!touchedFire) return;

        cc.Move(pushTotal);
        burnWarningUntil = Time.time + 2.0f;
        CityCharacterAppearance.SetExpression(cachedPlayer.gameObject, CityFaceEmotion.Distressed, 2.0f);
        if (Time.time >= nextBurnPenaltyTime)
        {
            nextBurnPenaltyTime = Time.time + 1.8f;
            currentMission?.ApplyFireHazardPenalty(3);
            CityAudioSystem.PlayHazardWarning();
        }
    }

    private void UpdateIncident(float deltaTime)
    {
        IsModalUiOpen = incidentPhase == IncidentPhase.Summary;
        IsPointerOverUi = CityUiKit.IsPointerOverRect(decisionCardRt) || CityUiKit.IsPointerOverRect(topAlertRt);

        if (truckDispatched && !truckArrived && incidentPhase != IncidentPhase.Summary)
        {
            MoveTruckLive(deltaTime);
        }

        if (currentMission != null)
        {
            CityRescueKitSystem.Instance?.UpdateObjectiveState(
                activeHelpPoint,
                incidentPhase != IncidentPhase.AwaitingPlayer,
                currentMission.IsDecisionComplete ? 3 : currentMission.CurrentStepIndex,
                incidentPhase == IncidentPhase.Decision);
        }

        switch (incidentPhase)
        {
            case IncidentPhase.AwaitingPlayer:
                if (currentMission != null && currentMission.TickTimer(deltaTime))
                {
                    BeginFinalFirefighting(false);
                    return;
                }

                if (PlayerCanHelp() && Input.GetKeyDown(KeyCode.E))
                {
                    incidentPhase = IncidentPhase.Decision;
                    lastRenderedDecisionStep = -1;
                }
                break;

            case IncidentPhase.Decision:
                if (currentMission != null && currentMission.TickTimer(deltaTime))
                {
                    BeginFinalFirefighting(false);
                    return;
                }

                UpdateFireConversationFacing(deltaTime);

                if (Input.GetKeyDown(KeyCode.Alpha1)) HandleDecisionChoice(0);
                else if (Input.GetKeyDown(KeyCode.Alpha2)) HandleDecisionChoice(1);
                else if (Input.GetKeyDown(KeyCode.Alpha3)) HandleDecisionChoice(2);
                break;

            case IncidentPhase.Evacuating:
                phaseTimer -= deltaTime;
                if (AllEvacueesAreSafe() || phaseTimer <= 0f)
                {
                    if (!truckDispatched) DispatchTruck();
                    if (truckArrived) BeginSuppression();
                    else incidentPhase = IncidentPhase.TruckEnRoute;
                }
                break;

            case IncidentPhase.TruckEnRoute:
                if (truckArrived) BeginSuppression();
                break;

            case IncidentPhase.Suppressing:
                UpdateSuppressionSequence(deltaTime);
                break;

            case IncidentPhase.Summary:
                break;
        }
    }

    private void UpdateFireConversationFacing(float dt)
    {
        if (cachedPlayer == null) cachedPlayer = FindObjectOfType<CityPlayerController>();
        if (cachedPlayer == null || evacuees.Count == 0) return;

        Transform playerTf = cachedPlayer.transform;
        GameObject nearestNpc = null;
        float nearestSqr = float.MaxValue;

        for (int i = 0; i < evacuees.Count; i++)
        {
            GameObject npc = evacuees[i];
            if (npc == null) continue;
            EvacuationRunner runner = npc.GetComponent<EvacuationRunner>();
            if (runner != null && !runner.HasArrived) continue;

            TrappedVictimBehaviour panic = npc.GetComponent<TrappedVictimBehaviour>();
            if (panic != null)
            {
                panic.SetConversationTarget(playerTf);
            }
            else
            {
                FaceTargetHorizontal(npc.transform, playerTf.position, 540f * dt);
            }

            float sqr = Vector3.ProjectOnPlane(npc.transform.position - playerTf.position, Vector3.up).sqrMagnitude;
            if (sqr < nearestSqr)
            {
                nearestSqr = sqr;
                nearestNpc = npc;
            }
        }

        if (nearestNpc != null && !IsPlayerHoldingMoveInput())
        {
            FaceTargetHorizontal(playerTf, nearestNpc.transform.position, 540f * dt);
        }
    }

    private static bool IsPlayerHoldingMoveInput()
    {
        return Mathf.Abs(Input.GetAxisRaw("Horizontal")) > 0.05f
            || Mathf.Abs(Input.GetAxisRaw("Vertical")) > 0.05f;
    }

    private static void FaceTargetHorizontal(Transform subject, Vector3 targetPos, float maxDegreesDelta)
    {
        Vector3 dir = Vector3.ProjectOnPlane(targetPos - subject.position, Vector3.up);
        if (dir.sqrMagnitude < 0.001f) return;
        Quaternion targetRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
        subject.rotation = Quaternion.RotateTowards(subject.rotation, targetRot, maxDegreesDelta);
    }

    private void HandleDecisionChoice(int optionIndex)
    {
        if (incidentPhase != IncidentPhase.Decision || currentMission == null) return;
        int stepBefore = currentMission.CurrentStepIndex;
        bool wasCorrect = currentMission.SubmitOption(optionIndex);
        CityAudioSystem.PlayDecisionFeedback(wasCorrect);
        lastRenderedDecisionStep = -1;

        if (currentMission.IsTimedOut)
        {
            BeginFinalFirefighting(false);
            return;
        }

        if (!wasCorrect) return;

        if (stepBefore == 0)
        {
            SpawnHazardPerimeter();
            DispatchTruck();
        }
        else if (stepBefore == 1)
        {
            StartVictimEvacuation(currentMission.VictimsRescued);
        }
        else if (currentMission.IsDecisionComplete)
        {
            pendingSummaryOutcome = true;
            if (!evacuationStarted) StartVictimEvacuation(currentMission.VictimsRescued);
            if (!truckDispatched) DispatchTruck();
            incidentPhase = IncidentPhase.Evacuating;
            phaseTimer = Mathf.Max(3.5f, evacuationSeconds);
        }
    }

    private void FinishIncidentToSummary(bool succeeded)
    {
        if (currentMission != null)
        {
            if (succeeded)
            {
                if (CityRescueKitSystem.Instance != null && CityRescueKitSystem.Instance.IsCollected)
                    currentMission.ApplyPreparationBonus(5);
                currentMission.CompleteSuccess();
                completedMissions++;
                CityRescueProgress.RecordMission(
                    RescueScenarioKind.BuildingFire, true, currentMission.TotalScore, currentMission.OverallStars);
                if (cachedPlayer != null)
                    CityCharacterAppearance.SetExpression(cachedPlayer.gameObject, CityFaceEmotion.Happy, 5f);
            }
            else
            {
                currentMission.FailTimedOut();
            }
        }

        CityAudioSystem.SetFireLoop(false);
        CityAudioSystem.SetSirenLoop(false);
        CityAudioSystem.SetWaterSprayLoop(false);
        CityAudioSystem.PlayMissionSummary(succeeded);

        CleanupActiveVisuals();
        incidentPhase = IncidentPhase.Summary;
        IsModalUiOpen = true;
        PopulateSummaryUi();
    }

    private void DismissSummaryAndResume()
    {
        int idToClear = activeIncident;
        currentMission = null;
        IsModalUiOpen = false;
        IsPointerOverUi = false;
        if (idToClear > 0)
        {
            ClearFire(idToClear);
        }
        else
        {
            incidentPhase = IncidentPhase.None;
        }

        OnFireIncidentClosed?.Invoke();
    }

    private bool PlayerCanHelp()
    {
        if (cachedPlayer == null) cachedPlayer = FindObjectOfType<CityPlayerController>();
        if (cachedPlayer == null) return false;

        Vector3 playerPos = cachedPlayer.transform.position;
        if (Vector3.ProjectOnPlane(playerPos - activeHelpPoint, Vector3.up).sqrMagnitude <= playerHelpRadius * playerHelpRadius)
            return true;

        foreach (GameObject victim in evacuees)
        {
            if (victim == null) continue;
            if (Vector3.ProjectOnPlane(playerPos - victim.transform.position, Vector3.up).sqrMagnitude <= 100f)
                return true;
        }

        Vector3 closestOnBounds = activeBuildingBounds.ClosestPoint(playerPos);
        return Vector3.ProjectOnPlane(playerPos - closestOnBounds, Vector3.up).sqrMagnitude <= 100f;
    }

    private bool AllEvacueesAreSafe()
    {
        if (evacuees.Count == 0) return true;
        foreach (GameObject evacuee in evacuees)
        {
            if (evacuee == null) continue;
            EvacuationRunner runner = evacuee.GetComponent<EvacuationRunner>();
            if (runner != null && !runner.HasArrived) return false;
        }
        return true;
    }

    private void DispatchTruck()
    {
        if (truckDispatched) return;
        truckDispatched = true;
        truckArrived = false;

        // Park neatly on the plaza apron beside the burning entrance, clear of car traffic
        truckTarget = new Vector3(activeBuildingBounds.min.x - 7.4f, 1.03f, activeBuildingBounds.center.z + 5.2f);
        float startZOffset = activeBuildingBounds.center.z > 0f ? -26f : 26f;
        Vector3 truckStart = fireStationExit != null
            ? fireStationExit.position
            : new Vector3(activeBuildingBounds.min.x - 9.2f, 1.03f, activeBuildingBounds.center.z + startZOffset);

        Vector3 direction = Vector3.ProjectOnPlane(truckTarget - truckStart, Vector3.up);
        Quaternion rotation = direction.sqrMagnitude > 0.01f
            ? Quaternion.LookRotation(direction, Vector3.up)
            : Quaternion.identity;

        fireTruck = fireTruckPrefab != null
            ? Instantiate(fireTruckPrefab, truckStart, rotation, effectsRoot)
            : CreateFallbackTruck(truckStart, rotation);
        fireTruck.name = "Fire truck responding to building " + activeIncident;
        ConvertStandardMaterialsToUrp(fireTruck);
        SetLayerRecursively(fireTruck, LayerMask.NameToLayer("EmergencyVehicle"));
        CityAudioSystem.SetSirenLoop(true, fireTruck.transform, isAmbulance: false);
    }

    private static void SetLayerRecursively(GameObject root, int layer)
    {
        if (root == null || layer < 0) return;
        root.layer = layer;
        foreach (Transform child in root.transform)
            SetLayerRecursively(child.gameObject, layer);
    }

    private GameObject CreateFallbackTruck(Vector3 position, Quaternion rotation)
    {
        GameObject truck = GameObject.CreatePrimitive(PrimitiveType.Cube);
        truck.transform.SetParent(effectsRoot, false);
        truck.transform.SetPositionAndRotation(position, rotation);
        truck.transform.localScale = new Vector3(2.2f, 1.6f, 4.5f);
        Renderer renderer = truck.GetComponent<Renderer>();
        if (renderer != null) renderer.sharedMaterial = CreateUrpUnlitMaterial(new Color(0.8f, 0.08f, 0.06f));
        return truck;
    }

    private void MoveTruckLive(float deltaTime)
    {
        if (fireTruck == null)
        {
            truckArrived = true;
            return;
        }

        Vector3 offset = truckTarget - fireTruck.transform.position;
        offset.y = 0f;
        if (offset.sqrMagnitude <= 0.35f)
        {
            fireTruck.transform.position = truckTarget;
            Vector3 lookFire = Vector3.ProjectOnPlane(activeFirePoint - truckTarget, Vector3.up);
            if (lookFire.sqrMagnitude > 0.01f)
                fireTruck.transform.rotation = Quaternion.LookRotation(lookFire, Vector3.up);
            truckArrived = true;
            return;
        }

        Vector3 direction = offset.normalized;
        fireTruck.transform.rotation = Quaternion.RotateTowards(fireTruck.transform.rotation,
            Quaternion.LookRotation(direction, Vector3.up), 240f * deltaTime);
        fireTruck.transform.position = Vector3.MoveTowards(fireTruck.transform.position,
            truckTarget, truckSpeed * deltaTime);
    }

    private void BeginFinalFirefighting(bool succeeded)
    {
        pendingSummaryOutcome = succeeded;
        if (!truckDispatched) DispatchTruck();
        if (truckArrived) BeginSuppression();
        else incidentPhase = IncidentPhase.TruckEnRoute;
    }

    private void BeginSuppression()
    {
        if (incidentPhase == IncidentPhase.Suppressing) return;

        SpawnFirefighterAndNozzle();
        CreatePressurizedWaterSystem();
        CityAudioSystem.SetSirenLoop(false);
        CityAudioSystem.SetWaterSprayLoop(true, activeFirePoint);

        incidentPhase = IncidentPhase.Suppressing;
        allFiresExtinguished = false;
        postExtinguishDelay = 1.0f;
        activeSprayFireIndex = FindNextBurningFireIndex();
        currentWaterTarget = activeSprayFireIndex >= 0
            ? GetFireAimCenter(activeSprayFireIndex)
            : activeFirePoint + Vector3.up * 0.55f;
        UpdateWaterStream(currentWaterTarget);
    }

    private void CreatePressurizedWaterSystem()
    {
        // 1. High-visibility pressurized water jet arc (URP Unlit, never pink!)
        GameObject streamObject = new GameObject("Pressurized water stream");
        streamObject.transform.SetParent(effectsRoot, false);
        waterStream = streamObject.AddComponent<LineRenderer>();
        waterStream.positionCount = 14;
        waterStream.useWorldSpace = true;
        waterStream.startWidth = 0.22f;
        waterStream.endWidth = 0.42f;
        waterStream.numCapVertices = 4;
        waterMaterial = CreateUrpUnlitMaterial(new Color(0.76f, 0.94f, 1f, 0.95f));
        waterStream.material = waterMaterial;

        // 2. Fire hose connecting the fire truck pump directly to the firefighter's nozzle
        GameObject hoseObj = new GameObject("Connected fire hose");
        hoseObj.transform.SetParent(effectsRoot, false);
        fireHoseLine = hoseObj.AddComponent<LineRenderer>();
        fireHoseLine.positionCount = 10;
        fireHoseLine.useWorldSpace = true;
        fireHoseLine.startWidth = 0.11f;
        fireHoseLine.endWidth = 0.09f;
        hoseMaterial = CreateUrpUnlitMaterial(new Color(0.88f, 0.82f, 0.26f, 1f));
        fireHoseLine.material = hoseMaterial;

        // 3. Forward-shooting sparkling water droplets along the jet
        waterParticleMaterial = CreateUrpParticleMaterial(new Color(0.82f, 0.95f, 1f, 0.92f));
        GameObject sprayObj = new GameObject("Water jet spray");
        sprayObj.transform.SetParent(waterOrigin, false);
        sprayObj.transform.localPosition = Vector3.forward * 0.28f;
        sprayObj.transform.localRotation = Quaternion.identity;
        waterSprayParticles = sprayObj.AddComponent<ParticleSystem>();

        ParticleSystem.MainModule sprayMain = waterSprayParticles.main;
        sprayMain.loop = true;
        sprayMain.startLifetime = 0.45f;
        sprayMain.startSpeed = 16f;
        sprayMain.startSize = 0.26f;
        sprayMain.gravityModifier = 0.45f;
        sprayMain.startColor = new Color(0.82f, 0.96f, 1f, 0.92f);
        sprayMain.simulationSpace = ParticleSystemSimulationSpace.World;
        sprayMain.maxParticles = 180;

        ParticleSystem.EmissionModule sprayEmit = waterSprayParticles.emission;
        sprayEmit.rateOverTime = 95f;

        ParticleSystem.ShapeModule sprayShape = waterSprayParticles.shape;
        sprayShape.shapeType = ParticleSystemShapeType.Cone;
        sprayShape.angle = 5.5f;
        sprayShape.radius = 0.06f;

        ParticleSystemRenderer sprayRenderer = sprayObj.GetComponent<ParticleSystemRenderer>();
        sprayRenderer.renderMode = ParticleSystemRenderMode.Billboard;
        sprayRenderer.material = waterParticleMaterial;
        waterSprayParticles.Play();

        // 4. Steam & splash mist bursting where water hits the fire
        CreateWaterMist();
    }

    private static Material CreateUrpParticleMaterial(Color color)
    {
        // Always assign a smooth soft-circle alpha texture on Sprites/Default so particles NEVER render as blocky squares!
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        Material mat = new Material(shader)
        {
            color = color,
            mainTexture = BuildSoftParticleTexture()
        };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", mat.mainTexture);
        return mat;
    }

    private static Texture2D softParticleTex;

    internal static Texture2D BuildSoftParticleTexture()
    {
        if (softParticleTex != null) return softParticleTex;
        const int Size = 64;
        softParticleTex = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        float half = Size * 0.5f;
        Color[] pixels = new Color[Size * Size];
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                float dx = (x + 0.5f - half) / half;
                float dy = (y + 0.5f - half) / half;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Pow(Mathf.Clamp01(1f - dist), 1.85f);
                pixels[y * Size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }
        softParticleTex.SetPixels(pixels);
        softParticleTex.Apply();
        return softParticleTex;
    }

    private int FindNextBurningFireIndex()
    {
        int bestIdx = -1;
        float bestScore = float.MaxValue;
        Vector3 nozzlePos = waterOrigin != null ? waterOrigin.position : (firefighter != null ? firefighter.transform.position : activeFirePoint);
        for (int i = 0; i < activeFireEffects.Count; i++)
        {
            if (activeFireEffects[i] == null || i >= activeFireHealth.Count || activeFireHealth[i] <= 0f) continue;
            Vector3 fp = activeFireEffects[i].transform.position;
            // Prioritize lower/closer flames first, then upper balcony flames cleanly
            float score = Vector3.Distance(nozzlePos, fp) + fp.y * 1.35f;
            if (score < bestScore)
            {
                bestScore = score;
                bestIdx = i;
            }
        }
        return bestIdx;
    }

    private Vector3 GetFireAimCenter(int fireIndex)
    {
        if (fireIndex >= 0 && fireIndex < activeFireEffects.Count && activeFireEffects[fireIndex] != null)
        {
            return activeFireEffects[fireIndex].transform.position + Vector3.up * 0.52f;
        }
        return activeFirePoint + Vector3.up * 0.52f;
    }

    private void UpdateSuppressionSequence(float deltaTime)
    {
        if (allFiresExtinguished)
        {
            postExtinguishDelay -= deltaTime;
            if (postExtinguishDelay <= 0f)
            {
                FinishIncidentToSummary(pendingSummaryOutcome);
            }
            return;
        }

        if (activeSprayFireIndex < 0
            || activeSprayFireIndex >= activeFireHealth.Count
            || activeFireEffects[activeSprayFireIndex] == null
            || activeFireHealth[activeSprayFireIndex] <= 0f)
        {
            activeSprayFireIndex = FindNextBurningFireIndex();
        }

        if (activeSprayFireIndex < 0)
        {
            // Every single flame is now 100% extinguished!
            allFiresExtinguished = true;
            postExtinguishDelay = 1.0f;
            ActiveGroundFirePoints.Clear();
            CityAudioSystem.SetFireLoop(false);
            CityAudioSystem.SetWaterSprayLoop(false);
            if (waterStream != null) waterStream.enabled = false;
            if (waterSprayParticles != null) waterSprayParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (waterMist != null) waterMist.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            return;
        }

        Vector3 exactFireCenter = GetFireAimCenter(activeSprayFireIndex);
        Vector3 tinyNozzleSweep = new Vector3(
            Mathf.Sin(Time.time * 7.5f) * 0.12f,
            Mathf.Cos(Time.time * 6.2f) * 0.10f,
            Mathf.Sin(Time.time * 5.8f) * 0.14f);
        Vector3 desiredTarget = exactFireCenter + tinyNozzleSweep;

        UpdateWaterStream(desiredTarget);

        // Only extinguish the targeted flame while the water stream is actually hitting it!
        float aimError = Vector3.Distance(currentWaterTarget, exactFireCenter);
        if (aimError <= 1.35f)
        {
            float extinguishDuration = Mathf.Clamp(suppressionSeconds / Mathf.Max(1, activeFireEffects.Count), 1.45f, 2.2f);
            float hp = Mathf.Max(0f, activeFireHealth[activeSprayFireIndex] - (deltaTime / extinguishDuration));
            activeFireHealth[activeSprayFireIndex] = hp;

            GameObject fireObj = activeFireEffects[activeSprayFireIndex];
            if (fireObj != null)
            {
                if (hp <= 0f)
                {
                    // Completely extinguish this fire spot & emit a puff of white steam!
                    foreach (ParticleSystem ps in fireObj.GetComponentsInChildren<ParticleSystem>(true))
                    {
                        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    }
                    fireObj.transform.localScale = Vector3.zero;
                    fireObj.SetActive(false);
                    if (waterMist != null)
                    {
                        waterMist.transform.position = exactFireCenter;
                        waterMist.Emit(26);
                    }
                    // Remove from ground fire hazard list so player is safe near extinguished spots
                    Vector3 fPos = fireObj.transform.position;
                    for (int g = ActiveGroundFirePoints.Count - 1; g >= 0; g--)
                    {
                        if (Vector3.SqrMagnitude(ActiveGroundFirePoints[g] - fPos) < 1.5f)
                            ActiveGroundFirePoints.RemoveAt(g);
                    }
                    activeSprayFireIndex = FindNextBurningFireIndex();
                }
                else if (activeSprayFireIndex < activeFireBaseScales.Count)
                {
                    float scaleFactor = Mathf.Lerp(0.16f, 1f, hp);
                    fireObj.transform.localScale = activeFireBaseScales[activeSprayFireIndex] * scaleFactor;
                }
            }
        }
    }

    private void UpdateWaterStream(Vector3 desiredTarget)
    {
        if (fireTruck == null) return;

        currentWaterTarget = Vector3.Lerp(currentWaterTarget, desiredTarget, 1f - Mathf.Exp(-11f * Time.deltaTime));

        // Rotate firefighter smoothly to face & aim directly at the flame being sprayed!
        if (firefighter != null)
        {
            Vector3 flatAim = Vector3.ProjectOnPlane(currentWaterTarget - firefighter.transform.position, Vector3.up);
            if (flatAim.sqrMagnitude > 0.01f)
            {
                Quaternion targetRot = Quaternion.LookRotation(flatAim.normalized, Vector3.up);
                firefighter.transform.rotation = Quaternion.Slerp(
                    firefighter.transform.rotation, targetRot, 1f - Mathf.Exp(-9f * Time.deltaTime));
            }
        }

        Vector3 start = waterOrigin != null
            ? waterOrigin.position
            : fireTruck.transform.position + Vector3.up * 2.4f;

        Vector3 direction = currentWaterTarget - start;
        if (waterOrigin != null && direction.sqrMagnitude > 0.01f)
            waterOrigin.rotation = Quaternion.LookRotation(direction, Vector3.up);

        if (firefighterActor != null)
        {
            firefighterActor.SetAim(waterOrigin, currentWaterTarget);
        }

        if (waterStream != null)
        {
            float pulse = 1f + Mathf.Sin(Time.time * 24f) * 0.12f;
            waterStream.startWidth = 0.16f * pulse;
            waterStream.endWidth = 0.34f * pulse;
            Vector3 tipStart = waterOrigin != null ? start + direction.normalized * 0.25f : start;

            // Tighter high-pressure arc when aiming upward at upper-floor balcony flames so jet hits dead-center!
            float heightDelta = currentWaterTarget.y - tipStart.y;
            float arcLift = heightDelta > 2.0f ? 0.52f : 0.85f;

            for (int index = 0; index < waterStream.positionCount; index++)
            {
                float ratio = index / (waterStream.positionCount - 1f);
                Vector3 point = Vector3.Lerp(tipStart, currentWaterTarget, ratio);
                point.y += Mathf.Sin(ratio * Mathf.PI) * arcLift;
                point += Vector3.up * (Mathf.Sin(Time.time * 20f + ratio * 8f) * 0.03f * ratio);
                waterStream.SetPosition(index, point);
            }
        }

        if (fireHoseLine != null && waterOrigin != null)
        {
            Vector3 truckPump = fireTruck.transform.position - fireTruck.transform.forward * 1.4f + Vector3.up * 0.75f;
            Vector3 nozzleBack = waterOrigin.position - waterOrigin.forward * 0.15f;
            for (int i = 0; i < fireHoseLine.positionCount; i++)
            {
                float t = i / (fireHoseLine.positionCount - 1f);
                Vector3 p = Vector3.Lerp(truckPump, nozzleBack, t);
                // Natural hose sag onto the ground between truck and firefighter
                p.y = Mathf.Lerp(p.y, 1.12f, Mathf.Sin(t * Mathf.PI) * 0.88f);
                fireHoseLine.SetPosition(i, p);
            }
        }

        if (waterMist != null)
        {
            waterMist.transform.position = currentWaterTarget;
            waterMist.transform.rotation = Quaternion.LookRotation(start - currentWaterTarget, Vector3.up);
        }
    }

    private void SpawnFirefighterAndNozzle()
    {
        Vector3 flatDirection = Vector3.ProjectOnPlane(activeFirePoint - truckTarget, Vector3.up);
        if (flatDirection.sqrMagnitude < 0.01f) flatDirection = Vector3.right;
        flatDirection.Normalize();
        Vector3 position = truckTarget + Vector3.Cross(Vector3.up, flatDirection) * 2.0f + flatDirection * 1.5f;
        position.y = 1.05f;
        Quaternion rotation = Quaternion.LookRotation(flatDirection, Vector3.up);

        if (firefighterPrefab != null)
        {
            firefighter = Instantiate(firefighterPrefab, position, rotation, effectsRoot);
        }
        else
        {
            firefighter = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            firefighter.transform.SetParent(effectsRoot, false);
            firefighter.transform.SetPositionAndRotation(position, rotation);
            firefighter.transform.localScale = new Vector3(0.65f, 0.9f, 0.65f);
        }

        firefighter.name = "Firefighter operating hose";
        ConvertStandardMaterialsToUrp(firefighter);
        SetLayerRecursively(firefighter, LayerMask.NameToLayer("EmergencyVehicle"));

        GameObject originObject = new GameObject("WaterOrigin");
        waterOrigin = originObject.transform;
        waterOrigin.SetParent(firefighter.transform, false);
        waterOrigin.localPosition = new Vector3(0.06f, 1.16f, 0.56f);
        waterOrigin.rotation = Quaternion.LookRotation(activeFirePoint - waterOrigin.position, Vector3.up);

        if (nozzlePrefab != null)
        {
            nozzle = Instantiate(nozzlePrefab, waterOrigin);
            nozzle.transform.localPosition = Vector3.zero;
            nozzle.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            ConvertStandardMaterialsToUrp(nozzle);
        }
        else
        {
            nozzle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            nozzle.transform.SetParent(waterOrigin, false);
            nozzle.transform.localPosition = Vector3.forward * 0.22f;
            nozzle.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            nozzle.transform.localScale = new Vector3(0.09f, 0.35f, 0.09f);
            Collider nozzleCollider = nozzle.GetComponent<Collider>();
            if (nozzleCollider != null) Destroy(nozzleCollider);
            ConvertStandardMaterialsToUrp(nozzle);
        }

        nozzle.name = "Fire hose nozzle";
        SetLayerRecursively(nozzle, LayerMask.NameToLayer("EmergencyVehicle"));

        // Attach procedural pose & active aiming controller so firefighter NEVER stands in T-pose!
        firefighterActor = firefighter.AddComponent<FirefighterHoseActor>();
        firefighterActor.SetAim(waterOrigin, activeFirePoint);
    }

    private void CreateWaterMist()
    {
        GameObject mistObject = new GameObject("Water impact mist");
        mistObject.transform.SetParent(effectsRoot, false);
        mistObject.transform.position = activeFirePoint;
        waterMist = mistObject.AddComponent<ParticleSystem>();

        ParticleSystem.MainModule main = waterMist.main;
        main.loop = true;
        main.startLifetime = 0.6f;
        main.startSpeed = 2.6f;
        main.startSize = 0.85f;
        main.startColor = new Color(0.88f, 0.96f, 1f, 0.58f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 120;

        ParticleSystem.ColorOverLifetimeModule colLife = waterMist.colorOverLifetime;
        colLife.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0.75f, 0f), new GradientAlphaKey(0f, 1f) });
        colLife.color = grad;

        ParticleSystem.EmissionModule emission = waterMist.emission;
        emission.rateOverTime = 55f;
        ParticleSystem.ShapeModule shape = waterMist.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.45f;

        ParticleSystemRenderer particleRenderer = mistObject.GetComponent<ParticleSystemRenderer>();
        particleRenderer.renderMode = ParticleSystemRenderMode.Billboard;
        particleRenderer.material = waterParticleMaterial != null ? waterParticleMaterial : waterMaterial;
        waterMist.Play();
    }

    private void CleanupActiveVisuals()
    {
        CityAudioSystem.SetFireLoop(false);
        CityAudioSystem.SetSirenLoop(false);
        CityAudioSystem.SetWaterSprayLoop(false);
        CityRescueKitSystem.Instance?.ClearActiveKit();
        foreach (GameObject fireObj in activeFireEffects)
        {
            if (fireObj != null) Destroy(fireObj);
        }
        activeFireEffects.Clear();
        activeFireBaseScales.Clear();
        activeFireHealth.Clear();
        activeSprayFireIndex = -1;
        allFiresExtinguished = false;
        ActiveGroundFirePoints.Clear();

        foreach (GameObject prop in hazardProps)
        {
            if (prop != null) Destroy(prop);
        }
        hazardProps.Clear();

        if (activeFireLight != null) Destroy(activeFireLight.gameObject);
        if (waterStream != null) Destroy(waterStream.gameObject);
        if (fireHoseLine != null) Destroy(fireHoseLine.gameObject);
        if (waterSprayParticles != null) Destroy(waterSprayParticles.gameObject);
        if (waterJet != null) Destroy(waterJet);
        if (waterMist != null) Destroy(waterMist.gameObject);
        if (waterMaterial != null) Destroy(waterMaterial);
        if (waterParticleMaterial != null) Destroy(waterParticleMaterial);
        if (hoseMaterial != null) Destroy(hoseMaterial);
        if (hazardMaterial != null) Destroy(hazardMaterial);
        if (fireTruck != null) Destroy(fireTruck, 2f);
        if (firefighter != null) Destroy(firefighter, 2f);

        foreach (GameObject evacuee in evacuees)
        {
            if (evacuee == null) continue;
            EvacuationRunner runner = evacuee.GetComponent<EvacuationRunner>();
            if (runner != null) Destroy(runner);
            TrappedVictimBehaviour victim = evacuee.GetComponent<TrappedVictimBehaviour>();
            if (victim != null) Destroy(victim);
            CityPedestrianNPC pedestrian = evacuee.GetComponent<CityPedestrianNPC>();
            if (pedestrian != null) pedestrian.enabled = true;
            CityCharacterAppearance.ReleaseExpression(evacuee);
        }

        evacuees.Clear();
        activeFireLight = null;
        waterStream = null;
        fireHoseLine = null;
        waterSprayParticles = null;
        waterJet = null;
        waterMist = null;
        waterMaterial = null;
        waterParticleMaterial = null;
        hoseMaterial = null;
        hazardMaterial = null;
        fireTruck = null;
        firefighter = null;
        firefighterActor = null;
        nozzle = null;
        waterOrigin = null;
        truckDispatched = false;
        truckArrived = false;
        evacuationStarted = false;
    }

    public bool ClearFire(int id)
    {
        if (schedule == null || id != activeIncident
            || !schedule.Clear(id, Time.timeAsDouble - startedAt)) return false;

        CleanupActiveVisuals();
        activeIncident = 0;
        incidentPhase = IncidentPhase.None;
        IsModalUiOpen = false;
        IsPointerOverUi = false;
        return true;
    }

    private string CompactStatusText()
    {
        if (currentMission != null)
        {
            CityRescueKitSystem.Instance?.UpdateObjectiveState(
                activeHelpPoint,
                incidentPhase != IncidentPhase.AwaitingPlayer,
                currentMission.IsDecisionComplete ? 3 : currentMission.CurrentStepIndex,
                incidentPhase == IncidentPhase.Decision);
        }

        switch (incidentPhase)
        {
            case IncidentPhase.AwaitingPlayer: return "Đến mặt tiền tòa cháy cứu 4 nạn nhân";
            case IncidentPhase.Decision: return "Chọn phương án xử lý ở bảng bên phải (1 / 2 / 3)";
            case IncidentPhase.Evacuating: return "4 nạn nhân đang sơ tán ra khu an toàn";
            case IncidentPhase.TruckEnRoute: return "Xe cứu hỏa 114 đang tiến vào hiện trường";
            case IncidentPhase.Suppressing:
                if (allFiresExtinguished) return "✓ Đã dập tắt toàn bộ đám cháy — Đang tổng kết...";
                int totalFires = activeFireHealth.Count;
                int outCount = 0;
                for (int i = 0; i < totalFires; i++) if (activeFireHealth[i] <= 0f) outCount++;
                return totalFires > 0
                    ? $"Lính cứu hỏa đang phun nước dập tắt lửa ({outCount}/{totalFires} điểm đã tắt)"
                    : "Lính cứu hỏa đang phun nước dập tắt lửa";
            default: return $"Tuần tra thành phố  ·  {completedMissions} ca xong";
        }
    }

    // ==================== MODERN uGUI BUILDER ====================

    private void BuildFireHud()
    {
        if (uiRootRt != null) return;
        Canvas canvas = CityUiKit.GetOrCreateCanvas();

        GameObject root = new GameObject("FireSystemUiRoot", typeof(RectTransform));
        root.transform.SetParent(canvas.transform, false);
        uiRootRt = root.GetComponent<RectTransform>();
        uiRootRt.anchorMin = Vector2.zero;
        uiRootRt.anchorMax = Vector2.one;
        uiRootRt.offsetMin = Vector2.zero;
        uiRootRt.offsetMax = Vector2.zero;
        uiRootRt.SetAsFirstSibling();

        BuildWorldTagPools();
        BuildTopStatusBars();
        BuildPromptPill();
        BuildSideDecisionCard();
        BuildSummaryModal();
    }

    private void BuildWorldTagPools()
    {
        GameObject tagsLayer = new GameObject("WorldTagsLayer", typeof(RectTransform));
        tagsLayer.transform.SetParent(uiRootRt, false);
        RectTransform layerRt = tagsLayer.GetComponent<RectTransform>();
        layerRt.anchorMin = Vector2.zero;
        layerRt.anchorMax = Vector2.one;
        layerRt.offsetMin = Vector2.zero;
        layerRt.offsetMax = Vector2.zero;

        for (int i = 0; i < sites.Length; i++)
        {
            buildingTags.Add(CreateFloatingTag("BTag_" + (i + 1), tagsLayer.transform, 58f, 22f, 11));
        }
        for (int i = 0; i < 4; i++)
        {
            victimTags.Add(CreateFloatingTag("VTag_" + (i + 1), tagsLayer.transform, 76f, 20f, 11));
        }
    }

    private static FloatingTagUi CreateFloatingTag(string name, Transform parent, float w, float h, int fontSize)
    {
        Image bg = CityUiKit.CreateRoundedImage(name, parent, CityUiKit.CardBg, pill: true, raycastTarget: false);
        RectTransform rt = bg.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.zero;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(w, h);

        Text lbl = CityUiKit.CreateText("Lbl", bg.transform, "", fontSize, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
        RectTransform lrt = lbl.rectTransform;
        lrt.anchorMin = Vector2.zero;
        lrt.anchorMax = Vector2.one;
        lrt.offsetMin = new Vector2(4f, 0f);
        lrt.offsetMax = new Vector2(-4f, 0f);

        bg.gameObject.SetActive(false);
        return new FloatingTagUi { RootRt = rt, Bg = bg, Label = lbl };
    }

    private void BuildTopStatusBars()
    {
        // Calm patrol pill (top-right, ultra-unobtrusive)
        Image patrol = CityUiKit.CreateBorderedCard("PatrolPill", uiRootRt, CityUiKit.CardBg, CityUiKit.BorderBlue, 1.2f, pill: true);
        patrolPillRt = patrol.rectTransform;
        patrolPillRt.anchorMin = new Vector2(1f, 1f);
        patrolPillRt.anchorMax = new Vector2(1f, 1f);
        patrolPillRt.pivot = new Vector2(1f, 1f);
        patrolPillRt.anchoredPosition = new Vector2(-14f, -14f);
        patrolPillRt.sizeDelta = new Vector2(216f, 28f);
        patrolPillText = CityUiKit.CreateText("Text", patrol.transform, "", 12, CityUiKit.TextMuted, TextAnchor.MiddleCenter, FontStyle.Bold);
        Stretch(patrolPillText.rectTransform, 10f, 0f);

        // Active fire compact pill (top-center)
        Image alert = CityUiKit.CreateBorderedCard("FireAlertBar", uiRootRt, CityUiKit.CardBg, CityUiKit.BorderDanger, 1.5f, pill: true);
        topAlertRt = alert.rectTransform;
        topAlertRt.anchorMin = new Vector2(0.5f, 1f);
        topAlertRt.anchorMax = new Vector2(0.5f, 1f);
        topAlertRt.pivot = new Vector2(0.5f, 1f);
        topAlertRt.anchoredPosition = new Vector2(0f, -18f);
        topAlertRt.sizeDelta = new Vector2(468f, 50f);

        // Red badge on left of pill
        Image badge = CityUiKit.CreateRoundedImage("FireBadge", alert.transform, CityUiKit.AccentDanger, pill: true, raycastTarget: false);
        RectTransform brt = badge.rectTransform;
        brt.anchorMin = new Vector2(0f, 0.5f);
        brt.anchorMax = new Vector2(0f, 0.5f);
        brt.pivot = new Vector2(0f, 0.5f);
        brt.anchoredPosition = new Vector2(8f, 0f);
        brt.sizeDelta = new Vector2(92f, 30f);
        topAlertBadgeText = CityUiKit.CreateText("BadgeTxt", badge.transform, "CHÁY T1", 12, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
        Stretch(topAlertBadgeText.rectTransform, 4f, 0f);

        topAlertMainText = CityUiKit.CreateText("MainTxt", alert.transform, "", 13, CityUiKit.TextGold, TextAnchor.MiddleLeft, FontStyle.Bold);
        RectTransform mrt = topAlertMainText.rectTransform;
        mrt.anchorMin = new Vector2(0f, 0.5f);
        mrt.anchorMax = new Vector2(1f, 1f);
        mrt.offsetMin = new Vector2(110f, 0f);
        mrt.offsetMax = new Vector2(-14f, -3f);

        topAlertSubText = CityUiKit.CreateText("SubTxt", alert.transform, "", 11, CityUiKit.TextMuted, TextAnchor.MiddleLeft);
        RectTransform srt = topAlertSubText.rectTransform;
        srt.anchorMin = new Vector2(0f, 0f);
        srt.anchorMax = new Vector2(1f, 0.5f);
        srt.offsetMin = new Vector2(110f, 3f);
        srt.offsetMax = new Vector2(-14f, 0f);

        topAlertRt.gameObject.SetActive(false);
    }

    private void BuildPromptPill()
    {
        Image prompt = CityUiKit.CreateBorderedCard("HelpPromptPill", uiRootRt, CityUiKit.AccentDanger, CityUiKit.BorderGold, 1.8f, pill: true);
        promptPillRt = prompt.rectTransform;
        promptPillRt.anchorMin = new Vector2(0.5f, 0f);
        promptPillRt.anchorMax = new Vector2(0.5f, 0f);
        promptPillRt.pivot = new Vector2(0.5f, 0f);
        promptPillRt.anchoredPosition = new Vector2(0f, 48f);
        promptPillRt.sizeDelta = new Vector2(310f, 38f);

        Text txt = CityUiKit.CreateText("Text", prompt.transform, "[E] Tiếp cận cứu 4 nạn nhân", 14, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
        Stretch(txt.rectTransform, 14f, 0f);
        promptPillRt.gameObject.SetActive(false);

        Image burn = CityUiKit.CreateBorderedCard("BurnWarningPill", uiRootRt, new Color(0.68f, 0.12f, 0.08f, 0.94f), CityUiKit.BorderGold, 1.5f, pill: true);
        burnWarningPillRt = burn.rectTransform;
        burnWarningPillRt.anchorMin = new Vector2(0.5f, 0f);
        burnWarningPillRt.anchorMax = new Vector2(0.5f, 0f);
        burnWarningPillRt.pivot = new Vector2(0.5f, 0f);
        burnWarningPillRt.anchoredPosition = new Vector2(0f, 94f);
        burnWarningPillRt.sizeDelta = new Vector2(390f, 34f);

        Text burnTxt = CityUiKit.CreateText("BurnTxt", burn.transform, "NGUY HIỂM! Không bước vào đám cháy (-3 An toàn)", 13, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
        Stretch(burnTxt.rectTransform, 12f, 0f);
        burnWarningPillRt.gameObject.SetActive(false);
    }

    private void BuildSideDecisionCard()
    {
        // Compact right-side glass card so the center 3D view (player + fire + victims) stays 100% open!
        Image card = CityUiKit.CreateBorderedCard("SideDecisionCard", uiRootRt, CityUiKit.CardBgDeep, CityUiKit.BorderGold, 1.5f);
        decisionCardRt = card.rectTransform;
        decisionCardRt.anchorMin = new Vector2(1f, 0.5f);
        decisionCardRt.anchorMax = new Vector2(1f, 0.5f);
        decisionCardRt.pivot = new Vector2(1f, 0.5f);
        decisionCardRt.anchoredPosition = new Vector2(-16f, -10f);
        decisionCardRt.sizeDelta = new Vector2(376f, 0f);

        VerticalLayoutGroup vlg = card.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(14, 14, 14, 14);
        vlg.spacing = 8f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        ContentSizeFitter csf = card.gameObject.AddComponent<ContentSizeFitter>();
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // Ensure inner Fill background is ignored by layout group
        Transform fill = card.transform.Find("Fill");
        if (fill != null) fill.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

        decisionStepText = CityUiKit.CreateText("StepTitle", card.transform, "", 12, CityUiKit.TextGold, TextAnchor.MiddleLeft, FontStyle.Bold);
        decisionStepText.gameObject.AddComponent<LayoutElement>().minHeight = 20f;

        decisionPromptText = CityUiKit.CreateText("Prompt", card.transform, "", 13, CityUiKit.TextPrimary, TextAnchor.UpperLeft);
        decisionPromptText.gameObject.AddComponent<LayoutElement>().minHeight = 36f;

        for (int i = 0; i < 3; i++)
        {
            int idx = i;
            Button btn = CityUiKit.CreateRoundedButton(
                "Opt_" + (i + 1), card.transform, "", 12,
                CityUiKit.SubCardBg, CityUiKit.TextPrimary,
                () => HandleDecisionChoice(idx), TextAnchor.MiddleLeft);
            LayoutElement le = btn.gameObject.AddComponent<LayoutElement>();
            le.minHeight = 46f;
            le.preferredHeight = 52f;
            decisionOptionButtons[i] = btn;
            decisionOptionLabels[i] = btn.GetComponentInChildren<Text>();
        }

        decisionFeedbackBg = CityUiKit.CreateRoundedImage("FeedbackBg", card.transform, CityUiKit.AccentSuccess, false, false);
        LayoutElement fbLe = decisionFeedbackBg.gameObject.AddComponent<LayoutElement>();
        fbLe.minHeight = 38f;
        VerticalLayoutGroup fbVlg = decisionFeedbackBg.gameObject.AddComponent<VerticalLayoutGroup>();
        fbVlg.padding = new RectOffset(10, 10, 6, 6);
        fbVlg.childControlWidth = true;
        fbVlg.childControlHeight = true;

        decisionFeedbackText = CityUiKit.CreateText("FbTxt", decisionFeedbackBg.transform, "", 11, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
        decisionFeedbackBg.gameObject.SetActive(false);

        decisionCardRt.gameObject.SetActive(false);
    }

    private void BuildSummaryModal()
    {
        summaryModal = CityUiKit.BuildMissionSummaryModal(uiRootRt, "Fire", DismissSummaryAndResume);
    }

    private static void Stretch(RectTransform rt, float padX, float padY)
    {
        CityUiKit.Stretch(rt, padX, padY);
    }

    private void PopulateSummaryUi()
    {
        if (currentMission == null || summaryModal == null) return;

        string mistake = currentMission.MistakeLessons.Count > 0 ? currentMission.MistakeLessons[0] : null;
        summaryModal.Populate(
            currentMission.Succeeded,
            completedMissions,
            $"XỬ LÝ CHÁY NHÀ  —  TÒA {currentMission.BuildingId}",
            currentMission.OverallStars,
            currentMission.TotalScore,
            currentMission.SafetyScore,
            currentMission.SafetyStars,
            currentMission.DecisionScore,
            currentMission.DecisionStars,
            currentMission.TimeScore,
            currentMission.TimeStars,
            currentMission.VictimsRescued,
            currentMission.VictimsTotal,
            currentMission.WrongDecisions,
            "KIẾN THỨC PCCC ÁP DỤNG TRONG CUỘC SỐNG THẬT",
            mistake,
            FireMissionSession.FireSafetyKnowledge);
    }

    private void RefreshHud()
    {
        if (uiRootRt == null) return;

        bool hiddenByMenu = CityStartMenuSystem.IsMenuOpen;
        if (hiddenByMenu)
        {
            if (patrolPillRt != null) patrolPillRt.gameObject.SetActive(false);
            if (topAlertRt != null) topAlertRt.gameObject.SetActive(false);
            if (promptPillRt != null) promptPillRt.gameObject.SetActive(false);
            if (burnWarningPillRt != null) burnWarningPillRt.gameObject.SetActive(false);
            if (decisionCardRt != null) decisionCardRt.gameObject.SetActive(false);
            summaryModal?.SetActive(false);
            return;
        }

        bool isSummary = incidentPhase == IncidentPhase.Summary;
        bool hasFire = activeIncident > 0 && !isSummary;

        if (patrolPillRt != null)
        {
            patrolPillRt.gameObject.SetActive(!AutoIgnitionManagedExternally && activeIncident == 0);
            if (!AutoIgnitionManagedExternally && activeIncident == 0) patrolPillText.text = CompactStatusText();
        }

        if (topAlertRt != null)
        {
            topAlertRt.gameObject.SetActive(hasFire);
            if (hasFire)
            {
                topAlertBadgeText.text = $"CHÁY TÒA {activeIncident}";
                topAlertMainText.text = currentMission != null
                    ? $"Còn {Mathf.CeilToInt(currentMission.TimeRemaining)}s  ·  An toàn {currentMission.SafetyScore}/30  ·  Xử lý {currentMission.DecisionScore}/30"
                    : "Đang xử lý sự cố";
                topAlertSubText.text = CompactStatusText();
            }
        }

        if (promptPillRt != null)
        {
            promptPillRt.gameObject.SetActive(incidentPhase == IncidentPhase.AwaitingPlayer && PlayerCanHelp());
        }

        if (burnWarningPillRt != null)
        {
            burnWarningPillRt.gameObject.SetActive(!isSummary && Time.time < burnWarningUntil);
        }

        if (decisionCardRt != null)
        {
            bool showDecision = incidentPhase == IncidentPhase.Decision && currentMission != null && currentMission.CurrentStep != null;
            decisionCardRt.gameObject.SetActive(showDecision);
            if (showDecision && lastRenderedDecisionStep != currentMission.CurrentStepIndex)
            {
                FireDecisionStep step = currentMission.CurrentStep;
                decisionStepText.text = step.StepTitle;
                decisionPromptText.text = step.Prompt;
                for (int i = 0; i < 3; i++)
                {
                    if (i < step.Options.Length)
                    {
                        decisionOptionButtons[i].gameObject.SetActive(true);
                        decisionOptionLabels[i].text = $"[{i + 1}]  {step.Options[i].Text}";
                    }
                    else
                    {
                        decisionOptionButtons[i].gameObject.SetActive(false);
                    }
                }

                bool hasFb = !string.IsNullOrEmpty(currentMission.LastFeedback);
                bool showKitHint = !hasFb && CityRescueKitSystem.Instance != null && CityRescueKitSystem.Instance.IsCollected;
                decisionFeedbackBg.gameObject.SetActive(hasFb || showKitHint);
                if (hasFb)
                {
                    decisionFeedbackBg.color = currentMission.LastChoiceWasCorrect
                        ? new Color(0.1f, 0.44f, 0.22f, 0.95f)
                        : new Color(0.62f, 0.16f, 0.12f, 0.95f);
                    decisionFeedbackText.text = currentMission.LastFeedback;
                }
                else if (showKitHint)
                {
                    decisionFeedbackBg.color = new Color(0.10f, 0.30f, 0.44f, 0.96f);
                    decisionFeedbackText.text = "★ " + CityRescueKitSystem.Instance.ActiveExpertHint;
                }

                lastRenderedDecisionStep = currentMission.CurrentStepIndex;
                LayoutRebuilder.ForceRebuildLayoutImmediate(decisionCardRt);
            }
        }

        summaryModal?.SetActive(isSummary);
    }

    private void UpdateWorldFloatingTags()
    {
        if (mainCamera == null || uiRootRt == null) return;

        bool hideAll = CityStartMenuSystem.IsMenuOpen || incidentPhase == IncidentPhase.Summary || CityNavigationMap.IsFullMapOpen;
        Rect mapRect = CityNavigationMap.MapScreenRect;
        Rect topRect = CityUiKit.GetScreenRect(topAlertRt);
        Rect decRect = CityUiKit.GetScreenRect(decisionCardRt);

        Canvas canvas = CityUiKit.GetOrCreateCanvas();
        float scaleFactor = canvas != null && canvas.scaleFactor > 0.01f ? canvas.scaleFactor : 1f;

        // 1. Building tags
        for (int i = 0; i < buildingTags.Count; i++)
        {
            FloatingTagUi tag = buildingTags[i];
            if (hideAll || i >= sites.Length || sites[i]?.building == null)
            {
                tag.RootRt.gameObject.SetActive(false);
                continue;
            }

            Vector3 screenPos = mainCamera.WorldToScreenPoint(sites[i].building.TransformPoint(sites[i].labelOffset));
            if (!IsTagScreenPosClear(screenPos, 180f, mapRect, topRect, decRect))
            {
                tag.RootRt.gameObject.SetActive(false);
                continue;
            }

            bool burning = schedule != null && schedule.IsBurning(sites[i].id);
            tag.RootRt.gameObject.SetActive(true);
            tag.RootRt.anchoredPosition = new Vector2(screenPos.x / scaleFactor, screenPos.y / scaleFactor);
            tag.Bg.color = burning ? CityUiKit.AccentDanger : new Color(0.08f, 0.12f, 0.2f, 0.78f);
            tag.Label.text = "Tòa " + sites[i].id;
        }

        // 2. Victim tags (fade away 2.2s after reaching safety + vertical de-overlap!)
        var placedPositions = new List<Vector2>(4);
        for (int i = 0; i < victimTags.Count; i++)
        {
            FloatingTagUi tag = victimTags[i];
            if (hideAll || i >= evacuees.Count || evacuees[i] == null)
            {
                tag.RootRt.gameObject.SetActive(false);
                continue;
            }

            GameObject npc = evacuees[i];
            EvacuationRunner runner = npc.GetComponent<EvacuationRunner>();
            TrappedVictimBehaviour victim = npc.GetComponent<TrappedVictimBehaviour>();

            // Hide green "An toàn" tag cleanly after 2.2 seconds so the screen stays clean!
            if (runner != null && runner.HasArrived && Time.time - runner.ArrivedAt > 2.2f)
            {
                tag.RootRt.gameObject.SetActive(false);
                continue;
            }

            Vector3 screenPos = mainCamera.WorldToScreenPoint(npc.transform.position + Vector3.up * 2.25f);
            if (!IsTagScreenPosClear(screenPos, 48f, mapRect, topRect, decRect))
            {
                tag.RootRt.gameObject.SetActive(false);
                continue;
            }

            Vector2 canvasPos = new Vector2(screenPos.x / scaleFactor, screenPos.y / scaleFactor);
            // De-overlap vertically if two victims stand right behind each other in screen space
            for (int p = 0; p < placedPositions.Count; p++)
            {
                if (Mathf.Abs(canvasPos.x - placedPositions[p].x) < 74f
                    && Mathf.Abs(canvasPos.y - placedPositions[p].y) < 22f)
                {
                    canvasPos.y = placedPositions[p].y + 23f;
                }
            }
            placedPositions.Add(canvasPos);

            tag.RootRt.gameObject.SetActive(true);
            tag.RootRt.anchoredPosition = canvasPos;

            if (runner != null)
            {
                tag.Label.text = runner.HasArrived ? "✓ An toàn" : "Đang thoát";
                tag.Bg.color = runner.HasArrived ? CityUiKit.AccentSuccess : CityUiKit.AccentBlue;
            }
            else if (victim != null && victim.IsSmokeAffected)
            {
                tag.Label.text = "Ngạt khói";
                tag.Bg.color = new Color(0.55f, 0.14f, 0.1f, 0.92f);
            }
            else
            {
                tag.Label.text = "CỨU TÔI!";
                float pulse = 0.85f + Mathf.Sin(Time.time * 7f) * 0.15f;
                tag.Bg.color = new Color(0.92f * pulse, 0.18f, 0.1f, 0.94f);
            }
        }
    }

    private static bool IsTagScreenPosClear(Vector3 screenPos, float maxDist, Rect mapRect, Rect topRect, Rect decRect)
    {
        if (screenPos.z <= 0.5f || screenPos.z > maxDist) return false;
        if (screenPos.x < 20f || screenPos.x > Screen.width - 20f
            || screenPos.y < 36f || screenPos.y > Screen.height - 20f)
        {
            return false;
        }

        Vector2 pt = new Vector2(screenPos.x, screenPos.y);
        if (mapRect.width > 0f && ExpandRect(mapRect, 34f).Contains(pt)) return false;
        if (topRect.width > 0f && ExpandRect(topRect, 14f).Contains(pt)) return false;
        if (decRect.width > 0f && ExpandRect(decRect, 14f).Contains(pt)) return false;
        return true;
    }

    private static Rect ExpandRect(Rect r, float pad)
    {
        return new Rect(r.x - pad, r.y - pad, r.width + pad * 2f, r.height + pad * 2f);
    }

    private void OnDisable()
    {
        IsModalUiOpen = false;
        IsPointerOverUi = false;
        CleanupActiveVisuals();
        foreach (Material mat in runtimeUrpMaterials)
        {
            if (mat != null) Destroy(mat);
        }
        runtimeUrpMaterials.Clear();

        if (effectsRoot != null) Destroy(effectsRoot.gameObject);
        if (uiRootRt != null) Destroy(uiRootRt.gameObject);
        effectsRoot = null;
        uiRootRt = null;
        schedule = null;
    }

    private void OnDrawGizmosSelected()
    {
        if (sites == null) return;
        Gizmos.color = new Color(1f, 0.5f, 0.12f);
        foreach (Site site in sites)
        {
            if (site?.building == null) continue;
            Gizmos.DrawWireSphere(GetPlazaHelpPoint(GetBuildingBounds(site.building)), 1.2f);
        }
    }
}

internal sealed class BuildingFireSchedule
{
    private readonly bool[] burning;
    private readonly double interval;
    private double nextIgnition;
    private int active;
    private int lastIgnited = -1;

    internal BuildingFireSchedule(int count, double interval, double firstDelay)
    {
        burning = new bool[count];
        this.interval = interval;
        nextIgnition = firstDelay;
    }

    internal bool IsBurning(int id) => burning[id - 1];

    internal bool TryIgnite(double elapsed, Func<int, int> choose, out int id)
    {
        id = 0;
        if (active != 0 || elapsed < nextIgnition) return false;
        int choices = lastIgnited >= 0 && burning.Length > 1 ? burning.Length - 1 : burning.Length;
        int selected = Mathf.Clamp(choose(choices), 0, choices - 1);
        if (lastIgnited >= 0 && selected >= lastIgnited) selected++;
        burning[selected] = true;
        active = 1;
        lastIgnited = selected;
        id = selected + 1;
        return true;
    }

    internal void ForceIgnite(int id)
    {
        if (id < 1 || id > burning.Length) return;
        for (int i = 0; i < burning.Length; i++) burning[i] = false;
        burning[id - 1] = true;
        active = 1;
        lastIgnited = id - 1;
    }

    internal bool Clear(int id, double elapsed)
    {
        if (id < 1 || id > burning.Length || !IsBurning(id)) return false;
        burning[id - 1] = false;
        active = 0;
        nextIgnition = elapsed + interval;
        return true;
    }
}

internal sealed class TrappedVictimBehaviour : MonoBehaviour
{
    private CharacterController controller;
    private Animator animator;
    private Vector3 firePosition;
    private float phaseOffset;
    private float verticalVelocity;
    private Transform conversationTarget;

    internal bool IsSmokeAffected { get; private set; }

    internal void SetConversationTarget(Transform target)
    {
        conversationTarget = target;
    }

    internal void Configure(Vector3 firePos, float offset)
    {
        firePosition = firePos;
        phaseOffset = offset;
        IsSmokeAffected = false;
        CityCharacterAppearance.SetExpression(gameObject, CityFaceEmotion.Distressed);
        controller = GetComponent<CharacterController>();
        animator = GetComponentInChildren<Animator>(true);
        if (animator != null)
        {
            animator.enabled = true;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }
    }

    internal void MarkSmokeAffected()
    {
        IsSmokeAffected = true;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (conversationTarget != null)
        {
            Vector3 toTarget = Vector3.ProjectOnPlane(conversationTarget.position - transform.position, Vector3.up);
            if (toTarget.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation, Quaternion.LookRotation(toTarget.normalized, Vector3.up), 540f * dt);
            }
        }
        else
        {
            float panicCycle = Mathf.Sin(Time.time * 2.2f + phaseOffset);
            Vector3 awayFromFire = Vector3.ProjectOnPlane(transform.position - firePosition, Vector3.up);
            if (awayFromFire.sqrMagnitude < 0.01f) awayFromFire = Vector3.left;
            awayFromFire.Normalize();

            Vector3 lookDir = Quaternion.Euler(0f, panicCycle * 42f, 0f) * awayFromFire;
            transform.rotation = Quaternion.RotateTowards(
                transform.rotation, Quaternion.LookRotation(lookDir, Vector3.up), 240f * dt);
        }

        if (controller != null)
        {
            verticalVelocity = controller.isGrounded ? -2f : verticalVelocity + Physics.gravity.y * dt;
            controller.Move(Vector3.up * (verticalVelocity * dt));
        }

        if (animator != null)
        {
            bool talking = conversationTarget != null;
            bool wavePanic = !talking && !IsSmokeAffected && Mathf.Sin(Time.time * 3.4f + phaseOffset) > 0.72f;
            animator.SetFloat("Hor", 0f, 0.1f, dt);
            animator.SetFloat("Vert", (talking || IsSmokeAffected) ? 0f : 0.25f, 0.1f, dt);
            animator.SetFloat("State", 0f, 0.1f, dt);
            animator.SetBool("IsJump", wavePanic);
        }
    }
}

internal sealed class EvacuationRunner : MonoBehaviour
{
    private CharacterController controller;
    private Animator animator;
    private Vector3 destination;
    private List<Vector3> pathWaypoints;
    private int currentWaypointIndex;
    private float speed;
    private float verticalVelocity;
    private float stalledFor;
    private float sidestepUntil;
    private float sidestepSign = 1f;
    private int obstacleMask;

    internal bool HasArrived { get; private set; }
    internal float ArrivedAt { get; private set; }

    internal void Configure(Vector3 target, float runSpeed)
    {
        pathWaypoints = null;
        currentWaypointIndex = 0;
        destination = target;
        InitRunner(runSpeed);
    }

    internal void ConfigurePath(List<Vector3> waypoints, float runSpeed)
    {
        if (waypoints != null && waypoints.Count > 0)
        {
            pathWaypoints = waypoints;
            currentWaypointIndex = 0;
            destination = waypoints[0];
        }
        else
        {
            pathWaypoints = null;
            currentWaypointIndex = 0;
        }
        InitRunner(runSpeed);
    }

    private void InitRunner(float runSpeed)
    {
        HasArrived = false;
        ArrivedAt = 0f;
        stalledFor = 0f;
        sidestepUntil = 0f;
        speed = Mathf.Max(1.5f, runSpeed);
        controller = GetComponent<CharacterController>();
        animator = GetComponentInChildren<Animator>(true);
        if (animator != null)
        {
            animator.enabled = true;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }

        int ignore = 0;
        AddLayer(ref ignore, "Player");
        AddLayer(ref ignore, "NPC");
        AddLayer(ref ignore, "Ignore Raycast");
        AddLayer(ref ignore, "FireZone");
        obstacleMask = ~ignore;
    }

    private static void AddLayer(ref int mask, string layerName)
    {
        int layer = LayerMask.NameToLayer(layerName);
        if (layer >= 0) mask |= (1 << layer);
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (controller == null || dt <= 0f) return;

        Vector3 offset = Vector3.ProjectOnPlane(destination - transform.position, Vector3.up);
        bool hasGridPath = pathWaypoints != null && pathWaypoints.Count > 0;
        bool isIntermediateWaypoint = hasGridPath && currentWaypointIndex < pathWaypoints.Count - 1;
        float arriveSqr = isIntermediateWaypoint ? 0.24f : 1.15f;
        if (offset.sqrMagnitude <= arriveSqr)
        {
            if (isIntermediateWaypoint)
            {
                currentWaypointIndex++;
                destination = pathWaypoints[currentWaypointIndex];
                stalledFor = 0f;
                return;
            }
            HasArrived = true;
            ArrivedAt = Time.time;
            StopAnimationImmediate();
            CityCharacterAppearance.SetExpression(gameObject, CityFaceEmotion.Happy);
            enabled = false;
            return;
        }

        Vector3 desiredDir = offset.normalized;
        Vector3 direction = desiredDir;

        if (!hasGridPath)
        {
            // Avoid fire spots
            Vector3 fireAvoid = BuildingFireSystem.ComputeFireAvoidance(transform.position, 3.6f);
            if (fireAvoid.sqrMagnitude > 0.001f)
            {
                direction = (direction + fireAvoid * 2.4f).normalized;
            }

            // Proactive obstacle check (planters, poles, benches, vehicles) only in open-area mode
            Vector3 probeOrigin = transform.position + Vector3.up * 0.75f;
            if (Physics.SphereCast(probeOrigin, 0.35f, direction, out RaycastHit hit, 1.4f, obstacleMask, QueryTriggerInteraction.Ignore))
            {
                Vector3 side = Vector3.Cross(Vector3.up, direction).normalized;
                bool rightBlocked = Physics.Raycast(probeOrigin, side, 1.5f, obstacleMask, QueryTriggerInteraction.Ignore);
                bool leftBlocked = Physics.Raycast(probeOrigin, -side, 1.5f, obstacleMask, QueryTriggerInteraction.Ignore);
                float pickSign = (rightBlocked && !leftBlocked) ? -1f : (!rightBlocked && leftBlocked ? 1f : sidestepSign);
                direction = (direction * 0.25f + side * (pickSign * 1.1f)).normalized;
            }

            if (Time.time < sidestepUntil)
            {
                Vector3 side = Vector3.Cross(Vector3.up, desiredDir).normalized * sidestepSign;
                direction = (side * 0.95f + desiredDir * 0.25f).normalized;
            }
        }
        else if (Time.time < sidestepUntil)
        {
            // Gentle micro-nudge off a tight hedge corner while keeping strong forward pull toward the corridor waypoint
            Vector3 side = Vector3.Cross(Vector3.up, desiredDir).normalized * sidestepSign;
            direction = (desiredDir * 0.72f + side * 0.68f).normalized;
        }

        transform.rotation = Quaternion.RotateTowards(transform.rotation,
            Quaternion.LookRotation(direction, Vector3.up), 640f * dt);

        Vector3 prevPos = transform.position;
        verticalVelocity = controller.isGrounded ? -2f : verticalVelocity + Physics.gravity.y * dt;
        controller.Move((direction * speed + Vector3.up * verticalVelocity) * dt);

        float moved = Vector3.ProjectOnPlane(transform.position - prevPos, Vector3.up).magnitude;
        if (moved < speed * dt * 0.16f)
        {
            stalledFor += dt;
            if (stalledFor >= 0.35f)
            {
                stalledFor = 0f;
                sidestepSign = -sidestepSign;
                sidestepUntil = Time.time + (hasGridPath ? 0.35f : 0.75f);
                if (hasGridPath && isIntermediateWaypoint && offset.sqrMagnitude < 2.5f)
                {
                    currentWaypointIndex++;
                    destination = pathWaypoints[currentWaypointIndex];
                }
            }
        }
        else
        {
            stalledFor = 0f;
        }

        SetAnimation(1f);
    }

    private void StopAnimationImmediate()
    {
        if (animator == null) return;
        animator.SetFloat("Hor", 0f);
        animator.SetFloat("Vert", 0f);
        animator.SetFloat("State", 0f);
        animator.SetBool("IsJump", false);
    }

    private void SetAnimation(float forward)
    {
        if (animator == null) return;
        animator.SetFloat("Hor", 0f, 0.1f, Time.deltaTime);
        animator.SetFloat("Vert", forward, 0.1f, Time.deltaTime);
        animator.SetFloat("State", forward > 0f ? 1f : 0f, 0.1f, Time.deltaTime);
        animator.SetBool("IsJump", false);
    }
}

internal sealed class FirefighterHoseActor : MonoBehaviour
{
    private Transform upperArmL;
    private Transform forearmL;
    private Transform handL;
    private Transform upperArmR;
    private Transform forearmR;
    private Transform handR;
    private Transform chestSpine;
    private Transform nozzleOrigin;
    private Vector3 aimTarget;
    private Quaternion baseChestLocalRot;
    private bool chestCached;

    private void Awake()
    {
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            switch (t.name)
            {
                case "upper_arm.L": upperArmL = t; break;
                case "forearm.L": forearmL = t; break;
                case "hand.L": handL = t; break;
                case "upper_arm.R": upperArmR = t; break;
                case "forearm.R": forearmR = t; break;
                case "hand.R": handR = t; break;
                case "spine.002": chestSpine = t; break;
            }
        }

        if (chestSpine != null)
        {
            baseChestLocalRot = chestSpine.localRotation;
            chestCached = true;
        }
    }

    internal void SetAim(Transform origin, Vector3 target)
    {
        nozzleOrigin = origin;
        aimTarget = target;
    }

    private void LateUpdate()
    {
        if (nozzleOrigin == null) return;

        // Subtle brace & recoil sway while holding pressurized hose
        if (chestCached && chestSpine != null)
        {
            float recoil = Mathf.Sin(Time.time * 10f) * 2.2f;
            float leanBack = -6f + recoil;
            chestSpine.localRotation = baseChestLocalRot * Quaternion.Euler(leanBack, 0f, 0f);
        }

        // Axis-independent IK-style pose: bring both arms forward from T-pose to firmly grip the hose nozzle!
        Vector3 gripBase = nozzleOrigin.position;
        Vector3 gripFront = nozzleOrigin.position + nozzleOrigin.forward * 0.16f;
        Vector3 elbowL = transform.TransformPoint(new Vector3(-0.24f, 1.06f, 0.24f));
        Vector3 elbowR = transform.TransformPoint(new Vector3(0.24f, 1.04f, 0.22f));

        PoseTwoBoneArm(upperArmL, forearmL, handL, elbowL, gripFront);
        PoseTwoBoneArm(upperArmR, forearmR, handR, elbowR, gripBase);
    }

    private static void PoseTwoBoneArm(Transform upper, Transform fore, Transform hand, Vector3 elbowTarget, Vector3 handTarget)
    {
        if (upper == null || fore == null) return;

        Vector3 curUpperDir = (fore.position - upper.position);
        Vector3 wantUpperDir = (elbowTarget - upper.position);
        if (curUpperDir.sqrMagnitude > 0.0001f && wantUpperDir.sqrMagnitude > 0.0001f)
        {
            upper.rotation = Quaternion.FromToRotation(curUpperDir.normalized, wantUpperDir.normalized) * upper.rotation;
        }

        if (hand == null) return;
        Vector3 curForeDir = (hand.position - fore.position);
        Vector3 wantForeDir = (handTarget - fore.position);
        if (curForeDir.sqrMagnitude > 0.0001f && wantForeDir.sqrMagnitude > 0.0001f)
        {
            fore.rotation = Quaternion.FromToRotation(curForeDir.normalized, wantForeDir.normalized) * fore.rotation;
        }
    }
}
