using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class CityCommunityRescueSystem : MonoBehaviour
{
    public readonly struct ExternalIncidentInfo
    {
        public readonly bool HasActive;
        public readonly Vector3 Position;
        public readonly string MapBadge;
        public readonly string NavLabel;
        public readonly Color BadgeColor;

        public ExternalIncidentInfo(bool hasActive, Vector3 position, string mapBadge, string navLabel, Color badgeColor)
        {
            HasActive = hasActive;
            Position = position;
            MapBadge = mapBadge;
            NavLabel = navLabel;
            BadgeColor = badgeColor;
        }
    }

    private enum Phase { Idle, AwaitingPlayer, Decision, Resolving, Summary }

    public static bool IsModalUiOpen { get; private set; }
    public static bool IsPointerOverUi { get; private set; }
    public static ExternalIncidentInfo ActiveIncident { get; private set; }
    public bool IsOnBridgeMap { get; private set; }
    public bool IsOnParkMap { get; private set; }
    public bool IsOnSubstationMap { get; private set; }
    public bool IsOnLakeMap { get; private set; }
    public bool IsOnFloodMap { get; private set; }
    public bool IsOnConstructionMap { get; private set; }
    public event Action OnRequestOpenMapSelector;

    private Transform player;
    private Camera mainCamera;
    private BuildingFireSystem fireSystem;
    private TrafficAccidentMapBuilder bridgeMap;
    private LostChildParkMapBuilder parkMap;
    private ElectricalSubstationMapBuilder substationMap;
    private DrowningLakeMapBuilder lakeMap;
    private FloodZoneMapBuilder floodMap;
    private ConstructionSiteMapBuilder constructionMap;
    private CityNavigationMap navigationMap;
    private CityThirdPersonCamera thirdPersonCamera;
    private GameObject ambulancePrefab;
    private Vector3 cityHomePosition;
    private Quaternion cityHomeRotation;

    private Phase phase = Phase.Idle;
    private RescueMissionSession currentMission;
    private RescueScenarioKind nextRotationKind = RescueScenarioKind.BuildingFire;
    private float nextIncidentAt;
    private bool hasPendingEntryScenario;
    private RescueScenarioKind pendingEntryKind;
    private float pendingEntryAt;
    private int totalCompletedScenarios;

    private Transform scenarioRoot;
    private Vector3 incidentPosition;
    private float resolveTimer;
    private bool electricHazardLive;
    private float nextShockPenaltyTime;
    private float shockWarningUntil;

    private readonly List<GameObject> spawnedProps = new List<GameObject>();
    private readonly List<GameObject> scenarioNpcs = new List<GameObject>();
    private readonly List<Vector3> originalNpcScales = new List<Vector3>();
    private readonly List<Vector3> originalNpcPositions = new List<Vector3>();
    private readonly List<Quaternion> originalNpcRotations = new List<Quaternion>();
    private readonly List<Material> runtimeMaterials = new List<Material>();
    private readonly Dictionary<GameObject, string> npcTagOverrides = new Dictionary<GameObject, string>();
    private readonly Dictionary<GameObject, Color> npcTagColors = new Dictionary<GameObject, Color>();

    private GameObject supportVehicle;
    private Vector3 vehicleTarget;
    private bool vehicleEnRoute;
    private bool vehicleArrived;
    private bool supportVehicleIsBoat;
    private float supportBoatBaseY;
    private ParticleSystem supportBoatWakeFx;
    private ParticleSystem electricSparks;
    private Light electricLight;
    private LineRenderer downedWire;
    private GameObject childNpc;
    private GameObject parentNpc;
    private bool waitingForParentReunion;
    private bool parentReunionCompleted;
    private float parentReunionWaitElapsed;
    private GameObject drowningSwimmerNpc;
    private bool swimmerBeingPulled;
    private bool swimmerSafeOnShore;
    private float swimmerPullProgress;
    private Vector3 swimmerPullStartPos;
    private GameObject thrownLifebuoyObj;
    private LineRenderer rescueRopeLine;
    private ParticleSystem drowningSplashFx;
    private bool manholeHazardLive;
    private bool collapseHazardLive;

    // uGUI
    private RectTransform uiRootRt;
    private RectTransform patrolBarRt;
    private Text patrolCountText;

    private RectTransform topAlertRt;
    private Image topAlertBadgeBg;
    private Text topAlertBadgeText;
    private Text topAlertMainText;
    private Text topAlertSubText;

    private RectTransform promptPillRt;
    private Text promptPillText;
    private RectTransform shockWarningPillRt;
    private Text shockWarningText;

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

    private readonly List<FloatingTagUi> npcTags = new List<FloatingTagUi>();

    internal void Configure(
        Transform playerTransform,
        Camera worldCamera,
        BuildingFireSystem buildingFireSystem,
        TrafficAccidentMapBuilder bridgeMapBuilder,
        LostChildParkMapBuilder parkMapBuilder,
        ElectricalSubstationMapBuilder substationMapBuilder,
        DrowningLakeMapBuilder lakeMapBuilder,
        FloodZoneMapBuilder floodMapBuilder,
        ConstructionSiteMapBuilder constructionMapBuilder,
        CityNavigationMap navMap,
        CityThirdPersonCamera followCamera)
    {
        player = playerTransform;
        mainCamera = worldCamera;
        fireSystem = buildingFireSystem;
        bridgeMap = bridgeMapBuilder;
        parkMap = parkMapBuilder;
        substationMap = substationMapBuilder;
        lakeMap = lakeMapBuilder;
        floodMap = floodMapBuilder;
        constructionMap = constructionMapBuilder;
        navigationMap = navMap;
        thirdPersonCamera = followCamera;

        if (player != null)
        {
            cityHomePosition = player.position;
            cityHomeRotation = player.rotation;
        }

        if (fireSystem != null)
        {
            fireSystem.AutoIgnitionManagedExternally = true;
            fireSystem.OnFireIncidentClosed += HandleBuildingFireClosed;
        }

        EmergencyScenarioSystem emergency = FindObjectOfType<EmergencyScenarioSystem>(true);
        if (emergency != null) ambulancePrefab = emergency.SharedAmbulancePrefab;

        scenarioRoot = new GameObject("CommunityRescueScenarioRoot").transform;
        scenarioRoot.SetParent(transform, false);

        BuildUi();
        nextRotationKind = RescueScenarioKind.BuildingFire;
        nextIncidentAt = Time.time + 3.5f;
    }

    private void HandleBuildingFireClosed()
    {
        totalCompletedScenarios++;
        // Each of the 4 scenarios now has its own dedicated map; auto-patrol inside NewMap stays on BuildingFire
        nextRotationKind = RescueScenarioKind.BuildingFire;
        nextIncidentAt = Time.time + 6.5f;
    }

    private static RescueScenarioKind NextCityRotation(RescueScenarioKind current)
    {
        return RescueScenarioKind.BuildingFire;
    }

    private void Update()
    {
        if (CityStartMenuSystem.IsMenuOpen)
        {
            IsPointerOverUi = false;
            if (!CityStartMenuSystem.HasGameStarted)
            {
                nextIncidentAt = Time.time + 3.0f;
            }
            RefreshHud(false);
            return;
        }

        HandleQuickTriggerHotkeys();

        bool fireActive = fireSystem != null && fireSystem.ActiveIncidentId > 0;
        if (hasPendingEntryScenario && phase == Phase.Idle && !fireActive)
        {
            if (Time.time >= pendingEntryAt)
            {
                hasPendingEntryScenario = false;
                StartScenario(pendingEntryKind, keepCurrentPlayerPos: true);
                nextRotationKind = NextCityRotation(pendingEntryKind);
            }
        }
        else if (phase == Phase.Idle && !fireActive && !IsOnBridgeMap && !IsOnParkMap && !IsOnSubstationMap && !IsOnLakeMap && !IsOnFloodMap && !IsOnConstructionMap && Time.time >= nextIncidentAt)
        {
            StartScenario(nextRotationKind, keepCurrentPlayerPos: false);
            nextRotationKind = NextCityRotation(nextRotationKind);
        }

        if (phase != Phase.Idle)
        {
            UpdateActiveScenario(Time.deltaTime);
        }
        else
        {
            IsModalUiOpen = false;
            IsPointerOverUi = CityUiKit.IsPointerOverRect(patrolBarRt);
            ActiveIncident = default;
        }

        RefreshHud(fireActive);
    }

    private void LateUpdate()
    {
        UpdateFloatingNpcTags();
    }

    private void HandleQuickTriggerHotkeys()
    {
        if (BuildingFireSystem.IsModalUiOpen || IsModalUiOpen) return;
        if (Input.GetKeyDown(KeyCode.F1)) StartScenarioNow(RescueScenarioKind.BuildingFire);
        else if (Input.GetKeyDown(KeyCode.F2)) StartScenarioNow(RescueScenarioKind.TrafficAccident);
        else if (Input.GetKeyDown(KeyCode.F3)) StartScenarioNow(RescueScenarioKind.LostChild);
        else if (Input.GetKeyDown(KeyCode.F4)) StartScenarioNow(RescueScenarioKind.ElectricalHazard);
        else if (Input.GetKeyDown(KeyCode.F5)) StartScenarioNow(RescueScenarioKind.DrowningRescue);
        else if (Input.GetKeyDown(KeyCode.F6)) StartScenarioNow(RescueScenarioKind.FloodEvacuation);
        else if (Input.GetKeyDown(KeyCode.F7)) StartScenarioNow(RescueScenarioKind.ConstructionTrapped);
    }

    public void StartScenarioNow(RescueScenarioKind kind)
    {
        hasPendingEntryScenario = false;
        // Cleanly cancel whatever is running so the user can demo any scenario immediately
        if (phase != Phase.Idle)
        {
            CleanupScenario();
            phase = Phase.Idle;
        }
        if (fireSystem != null && fireSystem.ActiveIncidentId > 0)
        {
            fireSystem.CancelActiveFireIfAny();
        }

        StartScenario(kind, keepCurrentPlayerPos: false);
        nextRotationKind = NextCityRotation(kind);
    }

    /// <summary>
    /// Enters the selected map immediately so the player can walk around calmly for ~5.5 seconds
    /// among ambient citizens/police before the map's emergency incident erupts naturally.
    /// </summary>
    public void EnterMapAndScheduleScenario(RescueScenarioKind kind, float delaySeconds = 5.5f)
    {
        hasPendingEntryScenario = false;
        if (phase != Phase.Idle)
        {
            CleanupScenario();
            phase = Phase.Idle;
        }
        if (fireSystem != null && fireSystem.ActiveIncidentId > 0)
        {
            fireSystem.CancelActiveFireIfAny();
        }

        switch (kind)
        {
            case RescueScenarioKind.TrafficAccident:
                EnterBridgeMap();
                break;
            case RescueScenarioKind.LostChild:
                EnterParkMap();
                break;
            case RescueScenarioKind.ElectricalHazard:
                EnterSubstationMap();
                break;
            case RescueScenarioKind.DrowningRescue:
                EnterLakeMap();
                break;
            case RescueScenarioKind.FloodEvacuation:
                EnterFloodMap();
                break;
            case RescueScenarioKind.ConstructionTrapped:
                EnterConstructionMap();
                break;
            default:
                ExitExternalMapsIfNeeded(alwaysTeleport: false);
                break;
        }

        pendingEntryKind = kind;
        pendingEntryAt = Time.time + Mathf.Max(0.5f, delaySeconds);
        hasPendingEntryScenario = true;
    }

    private void ResetAllExternalMapFlagsAndAtmospheres()
    {
        IsOnBridgeMap = false;
        IsOnParkMap = false;
        IsOnSubstationMap = false;
        IsOnLakeMap = false;
        IsOnFloodMap = false;
        IsOnConstructionMap = false;
        CityAudioSystem.SetParkAmbience(false);
        CityAudioSystem.SetRainAmbience(false);
        substationMap?.SetStormAtmosphere(false);
        floodMap?.SetFloodAtmosphere(false);
        constructionMap?.PulseCollapseDust(false);
        if (bridgeMap != null)
        {
            bridgeMap.SetNightAtmosphere(false);
            bridgeMap.SetPreviewPropsVisible(true);
        }
    }

    private void EnterBridgeMap()
    {
        ResetAllExternalMapFlagsAndAtmospheres();
        IsOnBridgeMap = true;
        if (bridgeMap != null)
        {
            bridgeMap.EnsureBuilt();
            bridgeMap.SetPreviewPropsVisible(false);
            bridgeMap.SetNightAtmosphere(true);
            if (player != null)
                TeleportCharacter(player.gameObject, bridgeMap.PlayerSpawnPosition, bridgeMap.PlayerSpawnRotation);
            navigationMap?.SetCustomMapView(
                bridgeMap.MinimapCenter,
                bridgeMap.MinimapHalfExtent,
                hideBuildingPins: true,
                bgColor: new Color(0.065f, 0.075f, 0.12f, 1f));
        }
        thirdPersonCamera?.SnapBehindTarget(17f);
    }

    private void EnterParkMap()
    {
        ResetAllExternalMapFlagsAndAtmospheres();
        IsOnParkMap = true;
        CityAudioSystem.SetParkAmbience(true);
        if (parkMap != null)
        {
            parkMap.EnsureBuilt();
            if (player != null)
                TeleportCharacter(player.gameObject, parkMap.PlayerSpawnPosition, parkMap.PlayerSpawnRotation);
            navigationMap?.SetCustomMapView(
                parkMap.MinimapCenter,
                parkMap.MinimapHalfExtent,
                hideBuildingPins: true,
                bgColor: new Color(0.24f, 0.44f, 0.22f, 1f));
        }
        thirdPersonCamera?.SnapBehindTarget(18f);
    }

    private void EnterSubstationMap()
    {
        ResetAllExternalMapFlagsAndAtmospheres();
        IsOnSubstationMap = true;
        CityAudioSystem.SetRainAmbience(true);
        if (substationMap != null)
        {
            substationMap.EnsureBuilt();
            substationMap.SetStormAtmosphere(true);
            if (player != null)
                TeleportCharacter(player.gameObject, substationMap.PlayerSpawnPosition, substationMap.PlayerSpawnRotation);
            navigationMap?.SetCustomMapView(
                substationMap.MinimapCenter,
                substationMap.MinimapHalfExtent,
                hideBuildingPins: true,
                bgColor: new Color(0.11f, 0.145f, 0.215f, 1f));
        }
        thirdPersonCamera?.SnapBehindTarget(18f);
    }

    private void EnterLakeMap()
    {
        ResetAllExternalMapFlagsAndAtmospheres();
        IsOnLakeMap = true;
        CityAudioSystem.SetParkAmbience(true);
        if (lakeMap != null)
        {
            lakeMap.EnsureBuilt();
            if (player != null)
                TeleportCharacter(player.gameObject, lakeMap.PlayerSpawnPosition, lakeMap.PlayerSpawnRotation);
            navigationMap?.SetCustomMapView(
                lakeMap.MinimapCenter,
                lakeMap.MinimapHalfExtent,
                hideBuildingPins: true,
                bgColor: new Color(0.12f, 0.46f, 0.62f, 1f));
        }
        thirdPersonCamera?.SnapBehindTarget(18f);
    }

    private void EnterFloodMap()
    {
        ResetAllExternalMapFlagsAndAtmospheres();
        IsOnFloodMap = true;
        CityAudioSystem.SetRainAmbience(true);
        if (floodMap != null)
        {
            floodMap.EnsureBuilt();
            floodMap.SetFloodAtmosphere(true);
            if (player != null)
                TeleportCharacter(player.gameObject, floodMap.PlayerSpawnPosition, floodMap.PlayerSpawnRotation);
            navigationMap?.SetCustomMapView(
                floodMap.MinimapCenter,
                floodMap.MinimapHalfExtent,
                hideBuildingPins: true,
                bgColor: new Color(0.16f, 0.24f, 0.30f, 1f));
        }
        thirdPersonCamera?.SnapBehindTarget(18f);
    }

    private void EnterConstructionMap()
    {
        ResetAllExternalMapFlagsAndAtmospheres();
        IsOnConstructionMap = true;
        if (constructionMap != null)
        {
            constructionMap.EnsureBuilt();
            if (player != null)
                TeleportCharacter(player.gameObject, constructionMap.PlayerSpawnPosition, constructionMap.PlayerSpawnRotation);
            navigationMap?.SetCustomMapView(
                constructionMap.MinimapCenter,
                constructionMap.MinimapHalfExtent,
                hideBuildingPins: true,
                bgColor: new Color(0.46f, 0.40f, 0.32f, 1f));
        }
        thirdPersonCamera?.SnapBehindTarget(18f);
    }

    private void ExitExternalMapsIfNeeded(Vector3? customCityPos = null, Quaternion? customCityRot = null, bool alwaysTeleport = false)
    {
        bool wasExternal = IsOnBridgeMap || IsOnParkMap || IsOnSubstationMap || IsOnLakeMap || IsOnFloodMap || IsOnConstructionMap;
        ResetAllExternalMapFlagsAndAtmospheres();
        navigationMap?.ResetToCityMapView();

        if ((wasExternal || alwaysTeleport) && player != null)
        {
            Vector3 targetPos = customCityPos ?? cityHomePosition;
            Quaternion targetRot = customCityRot ?? cityHomeRotation;
            TeleportCharacter(player.gameObject, targetPos, targetRot);
            thirdPersonCamera?.SnapBehindTarget(18f);
        }
    }

    private void StartScenario(RescueScenarioKind kind, bool keepCurrentPlayerPos = false)
    {
        if (kind == RescueScenarioKind.BuildingFire)
        {
            if (!keepCurrentPlayerPos) ExitExternalMapsIfNeeded();
            if (fireSystem != null) fireSystem.TriggerRandomFireNow();
            return;
        }

        CleanupScenario();

        RescueScenarioDefinition def;
        Color badgeColor;
        switch (kind)
        {
            case RescueScenarioKind.TrafficAccident:
                def = RescueScenarioLibrary.TrafficAccident;
                if (!keepCurrentPlayerPos || !IsOnBridgeMap) EnterBridgeMap();
                incidentPosition = bridgeMap != null ? bridgeMap.IncidentPosition : new Vector3(-16.0f, 1.05f, 4.0f);
                badgeColor = new Color(0.92f, 0.32f, 0.14f, 0.96f);
                SpawnTrafficAccidentScene(incidentPosition);
                break;
            case RescueScenarioKind.LostChild:
                def = RescueScenarioLibrary.LostChild;
                if (!keepCurrentPlayerPos || !IsOnParkMap) EnterParkMap();
                incidentPosition = parkMap != null ? parkMap.ChildIncidentPosition : new Vector3(9.5f, 1.05f, 25.5f);
                badgeColor = new Color(0.18f, 0.72f, 0.36f, 0.96f);
                SpawnLostChildScene(incidentPosition);
                break;
            case RescueScenarioKind.ElectricalHazard:
                def = RescueScenarioLibrary.ElectricalHazard;
                if (!keepCurrentPlayerPos || !IsOnSubstationMap) EnterSubstationMap();
                incidentPosition = substationMap != null ? substationMap.IncidentPosition : new Vector3(6.8f, 1.05f, -12.5f);
                badgeColor = new Color(0.18f, 0.62f, 0.94f, 0.96f);
                SpawnElectricalHazardScene(incidentPosition);
                break;
            case RescueScenarioKind.DrowningRescue:
                def = RescueScenarioLibrary.DrowningRescue;
                if (!keepCurrentPlayerPos || !IsOnLakeMap) EnterLakeMap();
                incidentPosition = lakeMap != null ? lakeMap.PierTipPosition : new Vector3(0f, 0.2f, -795f);
                badgeColor = new Color(0.08f, 0.68f, 0.80f, 0.96f);
                SpawnDrowningRescueScene();
                break;
            case RescueScenarioKind.FloodEvacuation:
                def = RescueScenarioLibrary.FloodEvacuation;
                if (!keepCurrentPlayerPos || !IsOnFloodMap) EnterFloodMap();
                incidentPosition = floodMap != null ? floodMap.IncidentPosition : new Vector3(802.4f, 0.35f, 801.5f);
                badgeColor = new Color(0.24f, 0.48f, 0.84f, 0.96f);
                SpawnFloodEvacuationScene(incidentPosition);
                break;
            default:
                def = RescueScenarioLibrary.ConstructionTrapped;
                if (!keepCurrentPlayerPos || !IsOnConstructionMap) EnterConstructionMap();
                incidentPosition = constructionMap != null ? constructionMap.IncidentPosition : new Vector3(-798.2f, 0.1f, 802.2f);
                badgeColor = new Color(0.86f, 0.50f, 0.14f, 0.96f);
                SpawnConstructionTrappedScene(incidentPosition);
                break;
        }

        currentMission = new RescueMissionSession(def);
        phase = Phase.AwaitingPlayer;
        lastRenderedDecisionStep = -1;
        ActiveIncident = new ExternalIncidentInfo(true, incidentPosition, "! " + def.ShortBadge, def.DisplayTitle, badgeColor);

        if (kind == RescueScenarioKind.ElectricalHazard)
            CityAudioSystem.SetElectricLoop(true, incidentPosition);
        else if (kind == RescueScenarioKind.DrowningRescue && lakeMap != null)
            CityAudioSystem.SetWaterSprayLoop(true, lakeMap.DrowningVictimPosition);

        string dispatchSub;
        switch (kind)
        {
            case RescueScenarioKind.LostChild:
                dispatchSub = "Bé bị lạc vào mê cung cây! Mở bản đồ [M] để tìm đường tới sân đài phun nước.";
                break;
            case RescueScenarioKind.TrafficAccident:
                dispatchSub = "Có xe gặp nạn trước đoạn cầu sập! Tới gần hiện trường và bấm [E] sơ cứu.";
                break;
            case RescueScenarioKind.ElectricalHazard:
                dispatchSub = "Phát hiện tủ điện chập tia lửa! Giữ khoảng cách an toàn và bấm [E] xử lý.";
                break;
            case RescueScenarioKind.DrowningRescue:
                dispatchSub = "Có người trượt chân đuối nước ngoài cầu gỗ! Nhặt Phao [F] và ra cầu gỗ bấm [E] cứu hộ.";
                break;
            case RescueScenarioKind.FloodEvacuation:
                dispatchSub = "Nước lũ dâng ngập phố, có người mắc kẹt gần hố ga xoáy! Nhặt Áo phao [F] và bấm [E] sơ tán.";
                break;
            default:
                dispatchSub = "Giàn giáo công trình vừa đổ sập có người mắc kẹt! Nhặt Mũ bảo hộ [F] và bấm [E] ứng cứu.";
                break;
        }

        CityAudioSystem.PlayDispatchAlert("! " + def.ShortBadge, "TIN BÁO KHẨN CẤP · " + def.DisplayTitle.ToUpperInvariant(), dispatchSub, badgeColor);

        // Spawn scenario-specific interactive 3D Rescue Kit / Clue pickup!
        Vector3 kitPos;
        if (kind == RescueScenarioKind.TrafficAccident && bridgeMap != null)
            kitPos = bridgeMap.IncidentPosition + new Vector3(-2.6f, 0f, -9.2f);
        else if (kind == RescueScenarioKind.LostChild && parkMap != null)
            kitPos = parkMap.ZoneOrigin + new Vector3(-9.5f, parkMap.GroundY, 8.5f);
        else if (kind == RescueScenarioKind.ElectricalHazard && substationMap != null)
            kitPos = substationMap.ZoneOrigin + new Vector3(-6.2f, substationMap.GroundY, -10.5f);
        else if (kind == RescueScenarioKind.DrowningRescue && lakeMap != null)
            kitPos = lakeMap.ZoneOrigin + new Vector3(-4.5f, lakeMap.GroundY + 0.05f, -0.5f);
        else if (kind == RescueScenarioKind.FloodEvacuation && floodMap != null)
            kitPos = floodMap.ZoneOrigin + new Vector3(-7.6f, floodMap.GroundY + 0.34f, -8.5f);
        else if (kind == RescueScenarioKind.ConstructionTrapped && constructionMap != null)
            kitPos = constructionMap.ZoneOrigin + new Vector3(-4.2f, constructionMap.GroundY + 0.05f, -7.8f);
        else
            kitPos = incidentPosition + new Vector3(-4.0f, 0f, -4.0f);

        CityRescueKitSystem.Instance?.SpawnKitForScenario(kind, kitPos, incidentPosition);
    }

    // ==================== 3D SCENARIO SPAWNERS ====================

    private void SpawnTrafficAccidentScene(Vector3 center)
    {
        // Crashed tilted car + light smoke + warm emergency tail/hazard glow on the night bridge
        GameObject car = LoadOptionalPrefab("Assets/Toon Vehicles Free/Prefabs/Flat/Sedan.prefab")
            ?? LoadOptionalPrefab("Assets/Toon Vehicles Free/Prefabs/Gradient/Sedan.prefab");
        if (car != null)
        {
            car = Instantiate(car, center + new Vector3(-0.3f, 0.04f, 0.8f), Quaternion.Euler(0f, 34f, 4f), scenarioRoot);
            ConvertStandardMaterialsToUrp(car);
        }
        else
        {
            car = CreateFallbackCar(center + new Vector3(-0.3f, 0.65f, 0.8f), Quaternion.Euler(0f, 34f, 4f), new Color(0.82f, 0.22f, 0.18f));
        }
        car.name = "AccidentCar";
        EnsureSolidBoxCollider(car);
        spawnedProps.Add(car);

        // Warm orange-red hazard glow beside the crashed car so victims & vehicle pop clearly at night
        GameObject hazardLightObj = new GameObject("AccidentHazardLight");
        hazardLightObj.transform.SetParent(scenarioRoot, false);
        hazardLightObj.transform.position = center + new Vector3(0.1f, 1.85f, -0.4f);
        Light hLight = hazardLightObj.AddComponent<Light>();
        hLight.type = LightType.Point;
        hLight.color = new Color(1f, 0.48f, 0.22f, 1f);
        hLight.range = 14f;
        hLight.intensity = 2.6f;
        spawnedProps.Add(hazardLightObj);

        // Real Vefects engine smoke/small fire VFX on the crashed car hood (no blocky square quads!)
        GameObject smallSmoke = LoadOptionalPrefab("Assets/Vefects/Free Fire VFX URP/Particles/VFX_Fire_01_Small_Smoke.prefab");
        if (smallSmoke != null)
        {
            GameObject vfx = Instantiate(smallSmoke, center + new Vector3(0.35f, 1.12f, 1.65f), Quaternion.identity, scenarioRoot);
            vfx.transform.localScale *= 0.68f;
            foreach (ParticleSystem ps in vfx.GetComponentsInChildren<ParticleSystem>(true))
            {
                ps.Clear(true);
                ps.Play(true);
            }
            spawnedProps.Add(vfx);
        }
        else
        {
            SpawnSimpleSmoke(center + new Vector3(0.35f, 1.35f, 1.65f), new Color(0.72f, 0.75f, 0.8f, 0.45f), 1.0f);
        }

        // 2 realistic accident victims (NO dancing/hopping!):
        // Victim 0: Sitting on asphalt hugging injured leg ("ĐAU QUÁ! CỨU!")
        // Victim 1: Standing close to the crashed car inspecting the damage/smoke ("CÓ TAI NẠN!")
        List<GameObject> victims = ClaimAvailablePedestrians(2);
        Vector3 carWorldPos = center + new Vector3(-0.3f, 0.04f, 0.8f);
        if (victims.Count >= 1)
        {
            GameObject hurtNpc = victims[0];
            Vector3 sitPos = center + new Vector3(-2.55f, 0f, -0.85f);
            Quaternion sitRot = Quaternion.LookRotation(Vector3.ProjectOnPlane(new Vector3(0.55f, 0f, -1f), Vector3.up).normalized, Vector3.up);
            TeleportCharacter(hurtNpc, sitPos, sitRot);
            AccidentVictimBehaviour pose = hurtNpc.AddComponent<AccidentVictimBehaviour>();
            pose.Configure(AccidentVictimBehaviour.PoseKind.SittingHurtLeg, carWorldPos);
            npcTagOverrides[hurtNpc] = "ĐAU QUÁ! CỨU!";
            npcTagColors[hurtNpc] = CityUiKit.AccentDanger;
        }
        if (victims.Count >= 2)
        {
            GameObject inspectorNpc = victims[1];
            Vector3 inspectPos = center + new Vector3(2.25f, 0f, 0.15f);
            Vector3 towardCar = Vector3.ProjectOnPlane(carWorldPos - inspectPos, Vector3.up);
            Quaternion inspectRot = towardCar.sqrMagnitude > 0.01f
                ? Quaternion.LookRotation(towardCar.normalized, Vector3.up)
                : Quaternion.LookRotation(Vector3.left, Vector3.up);
            TeleportCharacter(inspectorNpc, inspectPos, inspectRot);
            AccidentVictimBehaviour pose = inspectorNpc.AddComponent<AccidentVictimBehaviour>();
            pose.Configure(AccidentVictimBehaviour.PoseKind.InspectingCar, carWorldPos);
            npcTagOverrides[inspectorNpc] = "CÓ TAI NẠN!";
            npcTagColors[inspectorNpc] = CityUiKit.AccentDanger;
        }
    }

    private void SpawnLostChildScene(Vector3 center)
    {
        List<GameObject> npcs = ClaimAvailablePedestrians(2);
        if (npcs.Count >= 1)
        {
            childNpc = npcs[0];
            CityCharacterAppearance.ApplyLostChildLook(childNpc);
            childNpc.transform.localScale = Vector3.one * 0.66f;
            Quaternion childRot = IsOnParkMap
                ? Quaternion.LookRotation(Vector3.back, Vector3.up)
                : Quaternion.LookRotation(Vector3.left, Vector3.up);
            TeleportCharacter(childNpc, center, childRot);
            TrappedVictimBehaviour panic = childNpc.AddComponent<TrappedVictimBehaviour>();
            panic.Configure(center + (IsOnParkMap ? Vector3.back * 3f : Vector3.right * 3f), 0.3f);
            npcTagOverrides[childNpc] = "BÉ BỊ LẠC! MẸ ƠI!";
            npcTagColors[childNpc] = new Color(0.92f, 0.52f, 0.08f, 0.96f);
        }

        if (npcs.Count >= 2)
        {
            parentNpc = npcs[1];
            Vector3 parentPos = (IsOnParkMap && parkMap != null)
                ? parkMap.ParentStartPosition
                : center + new Vector3(0f, 0f, -14.5f);
            TeleportCharacter(parentNpc, parentPos, Quaternion.LookRotation(Vector3.forward, Vector3.up));
            TrappedVictimBehaviour search = parentNpc.AddComponent<TrappedVictimBehaviour>();
            search.Configure(parentPos + Vector3.forward * 2f, 1.7f);
            npcTagOverrides[parentNpc] = "Phụ huynh tìm con";
            npcTagColors[parentNpc] = CityUiKit.AccentBlue;
        }
    }

    private void SpawnElectricalHazardScene(Vector3 center)
    {
        electricHazardLive = true;

        // Power cabinet / generator
        GameObject cabinet = LoadOptionalPrefab("Assets/Jucho/FirefightersPack/Models/Prefabs/Equipment/ElectricGenerator.prefab");
        if (cabinet != null)
        {
            cabinet = Instantiate(cabinet, center, Quaternion.Euler(0f, -90f, 0f), scenarioRoot);
            cabinet.transform.localScale *= 1.35f;
            ConvertStandardMaterialsToUrp(cabinet);
        }
        else
        {
            cabinet = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cabinet.transform.SetParent(scenarioRoot, false);
            cabinet.transform.position = center + Vector3.up * 0.85f;
            cabinet.transform.localScale = new Vector3(1.1f, 1.7f, 0.85f);
            cabinet.GetComponent<Renderer>().sharedMaterial = CreateUrpUnlitMaterial(new Color(0.28f, 0.32f, 0.38f, 1f));
        }
        cabinet.name = "FaultyPowerCabinet";
        EnsureSolidBoxCollider(cabinet);
        spawnedProps.Add(cabinet);

        // Warning yellow stripe on cabinet
        GameObject sign = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(sign.GetComponent<Collider>());
        sign.transform.SetParent(scenarioRoot, false);
        sign.transform.position = center + new Vector3(-0.62f, 1.15f, 0f);
        sign.transform.localScale = new Vector3(0.08f, 0.42f, 0.42f);
        sign.GetComponent<Renderer>().sharedMaterial = CreateUrpUnlitMaterial(new Color(1f, 0.82f, 0.12f, 1f));
        spawnedProps.Add(sign);

        // Downed live cable on ground
        GameObject wireObj = new GameObject("DownedElectricWire");
        wireObj.transform.SetParent(scenarioRoot, false);
        downedWire = wireObj.AddComponent<LineRenderer>();
        downedWire.positionCount = 8;
        downedWire.useWorldSpace = true;
        downedWire.startWidth = 0.07f;
        downedWire.endWidth = 0.06f;
        downedWire.material = CreateUrpUnlitMaterial(new Color(0.12f, 0.12f, 0.14f, 1f));
        for (int i = 0; i < 8; i++)
        {
            float t = i / 7f;
            Vector3 p = Vector3.Lerp(center + Vector3.up * 1.1f, center + new Vector3(-2.3f, 0.08f, 1.1f), t);
            p.y = Mathf.Lerp(p.y, center.y + 0.06f, Mathf.Pow(t, 0.65f));
            p.z += Mathf.Sin(t * Mathf.PI * 2f) * 0.25f;
            downedWire.SetPosition(i, p);
        }
        spawnedProps.Add(wireObj);

        // Crackling electric spark streaks (StretchedBillboard + soft glow texture — zero blocky squares!)
        GameObject sparkObj = new GameObject("ElectricSparks");
        sparkObj.transform.SetParent(scenarioRoot, false);
        sparkObj.transform.position = center + new Vector3(-1.4f, 0.55f, 0.6f);
        electricSparks = sparkObj.AddComponent<ParticleSystem>();
        var main = electricSparks.main;
        main.loop = true;
        main.startLifetime = 0.3f;
        main.startSpeed = 5.2f;
        main.startSize = 0.14f;
        main.gravityModifier = 0.85f;
        main.startColor = new Color(0.55f, 0.92f, 1f, 1f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 140;
        var colLife = electricSparks.colorOverLifetime;
        colLife.enabled = true;
        Gradient sparkGrad = new Gradient();
        sparkGrad.SetKeys(
            new[] { new GradientColorKey(new Color(0.9f, 0.98f, 1f), 0f), new GradientColorKey(new Color(0.2f, 0.72f, 1f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        colLife.color = sparkGrad;
        var emit = electricSparks.emission;
        emit.rateOverTime = 85f;
        var shape = electricSparks.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.35f;
        var psr = sparkObj.GetComponent<ParticleSystemRenderer>();
        psr.renderMode = ParticleSystemRenderMode.Stretch;
        psr.lengthScale = 3.2f;
        psr.velocityScale = 0.25f;
        psr.material = CreateUrpParticleMaterial(new Color(0.7f, 0.95f, 1f, 1f));
        electricSparks.Play();
        spawnedProps.Add(sparkObj);

        GameObject lightObj = new GameObject("ElectricArcLight");
        lightObj.transform.SetParent(scenarioRoot, false);
        lightObj.transform.position = center + new Vector3(-1.3f, 1.5f, 0.4f);
        electricLight = lightObj.AddComponent<Light>();
        electricLight.type = LightType.Point;
        electricLight.color = new Color(0.35f, 0.82f, 1f, 1f);
        electricLight.range = 16f;
        electricLight.intensity = 4.5f;
        spawnedProps.Add(lightObj);

        // 2 panicked citizens nearby
        List<GameObject> citizens = ClaimAvailablePedestrians(2);
        Vector3[] offsets = { new Vector3(-3.8f, 0f, -2.0f), new Vector3(-3.5f, 0f, 2.8f) };
        for (int i = 0; i < citizens.Count; i++)
        {
            GameObject npc = citizens[i];
            TeleportCharacter(npc, center + offsets[i], Quaternion.LookRotation(Vector3.left, Vector3.up));
            TrappedVictimBehaviour panic = npc.AddComponent<TrappedVictimBehaviour>();
            panic.Configure(center, i * 1.3f);
            npcTagOverrides[npc] = "CHẬP ĐIỆN! NGUY HIỂM!";
            npcTagColors[npc] = new Color(0.92f, 0.42f, 0.08f, 0.96f);
        }
    }

    private void SpawnDrowningRescueScene()
    {
        swimmerBeingPulled = false;
        swimmerSafeOnShore = false;
        swimmerPullProgress = 0f;
        thrownLifebuoyObj = null;
        rescueRopeLine = null;
        drowningSplashFx = null;

        Vector3 waterPos = lakeMap != null ? lakeMap.DrowningVictimPosition : incidentPosition + new Vector3(0f, -0.6f, 6.5f);
        Vector3 helperPos = lakeMap != null ? lakeMap.ShoreHelperPosition : incidentPosition + new Vector3(1.4f, 0f, -1.0f);
        float waterSurfaceY = lakeMap != null ? lakeMap.WaterY : waterPos.y;

        // Soft animated 3D water splash particles following the struggling swimmer (replaces flat opaque white disc!)
        GameObject splashObj = new GameObject("DrowningSplashVfx");
        splashObj.transform.SetParent(scenarioRoot, false);
        splashObj.transform.position = new Vector3(waterPos.x, waterSurfaceY + 0.06f, waterPos.z);
        drowningSplashFx = splashObj.AddComponent<ParticleSystem>();
        var main = drowningSplashFx.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.36f);
        main.gravityModifier = 0.9f;
        main.startColor = new Color(0.86f, 0.96f, 1f, 0.72f);
        main.maxParticles = 60;
        var emit = drowningSplashFx.emission;
        emit.rateOverTime = 28f;
        var shape = drowningSplashFx.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.55f;
        var psr = splashObj.GetComponent<ParticleSystemRenderer>();
        psr.material = CreateUrpParticleMaterial(new Color(0.88f, 0.97f, 1f, 0.75f));
        drowningSplashFx.Play();
        spawnedProps.Add(splashObj);

        List<GameObject> npcs = ClaimAvailablePedestrians(2);
        if (npcs.Count >= 1)
        {
            drowningSwimmerNpc = npcs[0];
            // Position chest-deep in water waving arms above surface calling for help
            TeleportCharacter(drowningSwimmerNpc, new Vector3(waterPos.x, waterSurfaceY - 0.58f, waterPos.z), Quaternion.LookRotation(Vector3.back, Vector3.up));
            DrowningSwimmerBehaviour swimPose = drowningSwimmerNpc.AddComponent<DrowningSwimmerBehaviour>();
            swimPose.SetBeingPulled(false);
            npcTagOverrides[drowningSwimmerNpc] = "CỨU TÔI! ĐUỐI NƯỚC!";
            npcTagColors[drowningSwimmerNpc] = CityUiKit.AccentDanger;
            CityCharacterAppearance.SetExpression(drowningSwimmerNpc, CityFaceEmotion.Distressed);
        }
        if (npcs.Count >= 2)
        {
            GameObject friend = npcs[1];
            TeleportCharacter(friend, helperPos, Quaternion.LookRotation(Vector3.forward, Vector3.up));
            TrappedVictimBehaviour panic = friend.AddComponent<TrappedVictimBehaviour>();
            panic.Configure(waterPos, 1.1f);
            npcTagOverrides[friend] = "BẠN TÔI RƠI XUỐNG HỒ!";
            npcTagColors[friend] = new Color(0.92f, 0.42f, 0.08f, 0.96f);
        }
    }

    private void SpawnFloodEvacuationScene(Vector3 center)
    {
        manholeHazardLive = true;

        List<GameObject> residents = ClaimAvailablePedestrians(2);
        Vector3[] spots = { center + new Vector3(1.1f, 0.05f, -0.8f), center + new Vector3(2.6f, 0.05f, 1.2f) };
        for (int i = 0; i < residents.Count; i++)
        {
            GameObject npc = residents[i];
            TeleportCharacter(npc, spots[i], Quaternion.LookRotation(Vector3.left, Vector3.up));
            TrappedVictimBehaviour panic = npc.AddComponent<TrappedVictimBehaviour>();
            panic.Configure(spots[i] + Vector3.left * 3f, i * 1.1f);
            npcTagOverrides[npc] = i == 0 ? "NƯỚC DÂNG NHANH QUÁ!" : "KẸT NGẬP LỤT! CỨU!";
            npcTagColors[npc] = CityUiKit.AccentDanger;
            CityCharacterAppearance.SetExpression(npc, CityFaceEmotion.Distressed);
        }
    }

    private void SpawnConstructionTrappedScene(Vector3 center)
    {
        collapseHazardLive = true;
        constructionMap?.PulseCollapseDust(true);

        List<GameObject> workers = ClaimAvailablePedestrians(2);
        Vector3 hazardPos = constructionMap != null ? constructionMap.CollapseHazardCenter : center + Vector3.forward * 3.5f;
        if (workers.Count >= 1)
        {
            GameObject pinned = workers[0];
            Vector3 sitPos = center + new Vector3(0.4f, 0f, 1.35f);
            TeleportCharacter(pinned, sitPos, Quaternion.LookRotation(Vector3.back, Vector3.up));
            AccidentVictimBehaviour pose = pinned.AddComponent<AccidentVictimBehaviour>();
            pose.Configure(AccidentVictimBehaviour.PoseKind.SittingHurtLeg, hazardPos);
            npcTagOverrides[pinned] = "CHÂN TÔI BỊ DẦM ĐÈ!";
            npcTagColors[pinned] = CityUiKit.AccentDanger;
            CityCharacterAppearance.SetExpression(pinned, CityFaceEmotion.Distressed);
        }
        if (workers.Count >= 2)
        {
            GameObject coworker = workers[1];
            Vector3 standPos = center + new Vector3(-1.85f, 0f, -0.55f);
            TeleportCharacter(coworker, standPos, Quaternion.LookRotation(Vector3.forward, Vector3.up));
            AccidentVictimBehaviour pose = coworker.AddComponent<AccidentVictimBehaviour>();
            pose.Configure(AccidentVictimBehaviour.PoseKind.InspectingCar, hazardPos);
            npcTagOverrides[coworker] = "SẬP GIÀN GIÁO! CỨU!";
            npcTagColors[coworker] = new Color(0.92f, 0.42f, 0.08f, 0.96f);
        }
    }

    private void SpawnSimpleSmoke(Vector3 pos, Color color, float size)
    {
        GameObject obj = new GameObject("ScenarioSmoke");
        obj.transform.SetParent(scenarioRoot, false);
        obj.transform.position = pos;
        ParticleSystem ps = obj.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true;
        main.startLifetime = 1.6f;
        main.startSpeed = 1.1f;
        main.startSize = size;
        main.startColor = color;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 40;
        var colLife = ps.colorOverLifetime;
        colLife.enabled = true;
        Gradient smokeGrad = new Gradient();
        smokeGrad.SetKeys(
            new[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
            new[] { new GradientAlphaKey(color.a, 0f), new GradientAlphaKey(0f, 1f) });
        colLife.color = smokeGrad;
        var emit = ps.emission;
        emit.rateOverTime = 16f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 18f;
        shape.radius = 0.25f;
        var psr = obj.GetComponent<ParticleSystemRenderer>();
        psr.renderMode = ParticleSystemRenderMode.Billboard;
        psr.material = CreateUrpParticleMaterial(Color.white);
        ps.Play();
        spawnedProps.Add(obj);
    }

    private void SpawnSafetyCones(Vector3 center, float radius, int count)
    {
        GameObject conePrefab = LoadOptionalPrefab("Assets/Jucho/FirefightersPack/Models/Prefabs/Equipment/TrafficCone.prefab");
        Material fallbackMat = conePrefab == null ? CreateUrpUnlitMaterial(new Color(1f, 0.42f, 0.08f, 1f)) : null;

        for (int i = 0; i < count; i++)
        {
            float angle = (i / (float)count) * Mathf.PI * 2f;
            Vector3 p = center + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
            GameObject cone;
            if (conePrefab != null)
            {
                cone = Instantiate(conePrefab, p, Quaternion.identity, scenarioRoot);
                ConvertStandardMaterialsToUrp(cone);
            }
            else
            {
                cone = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(cone.GetComponent<Collider>());
                cone.transform.SetParent(scenarioRoot, false);
                cone.transform.position = p + Vector3.up * 0.22f;
                cone.transform.localScale = new Vector3(0.24f, 0.24f, 0.24f);
                cone.GetComponent<Renderer>().sharedMaterial = fallbackMat;
            }
            spawnedProps.Add(cone);
        }
    }

    private void DispatchSupportVehicle(Vector3 targetPos, bool isAmbulance, Vector3? customStartPos = null, bool useRescueBoat = false)
    {
        if (supportVehicle != null) return;
        vehicleTarget = targetPos;
        Vector3 startPos = customStartPos ?? (targetPos + new Vector3(0f, 0f, targetPos.z > 0f ? -26f : 26f));
        Vector3 flatDir = Vector3.ProjectOnPlane(targetPos - startPos, Vector3.up);
        Quaternion rot = flatDir.sqrMagnitude > 0.001f
            ? Quaternion.LookRotation(flatDir.normalized, Vector3.up)
            : Quaternion.identity;

        supportVehicleIsBoat = useRescueBoat;
        supportBoatWakeFx = null;

        if (useRescueBoat)
        {
            supportBoatBaseY = startPos.y;
            supportVehicle = BuildRescueBoat(startPos, rot);
            supportVehicle.name = "RescueBoat_114";
            spawnedProps.Add(supportVehicle);
            vehicleEnRoute = true;
            vehicleArrived = false;
            CityAudioSystem.SetSirenLoop(true, supportVehicle.transform, false);
            return;
        }

        GameObject prefab = isAmbulance ? ambulancePrefab : null;
        if (prefab == null && isAmbulance)
        {
            prefab = LoadOptionalPrefab("Assets/Toon Vehicles Free/Prefabs/Flat/Ambulance.prefab");
        }
        if (prefab == null && !isAmbulance)
        {
            prefab = LoadOptionalPrefab("Assets/Toon Vehicles Free/Prefabs/Flat/Police.prefab") ?? ambulancePrefab;
        }

        if (prefab != null)
        {
            supportVehicle = Instantiate(prefab, startPos, rot, scenarioRoot);
            ConvertStandardMaterialsToUrp(supportVehicle);
        }
        else
        {
            supportVehicle = CreateFallbackCar(startPos + Vector3.up * 0.8f, rot, isAmbulance ? Color.white : new Color(0.18f, 0.42f, 0.85f));
        }
        supportVehicle.name = isAmbulance ? "Ambulance_115" : "RescueSupportVehicle";
        EnsureSolidBoxCollider(supportVehicle);
        spawnedProps.Add(supportVehicle);

        // Roof light beacon + real point light glow at night
        GameObject beacon = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(beacon.GetComponent<Collider>());
        beacon.transform.SetParent(supportVehicle.transform, false);
        beacon.transform.localPosition = new Vector3(0f, 2.15f, 0.2f);
        beacon.transform.localScale = new Vector3(0.9f, 0.2f, 0.35f);
        beacon.GetComponent<Renderer>().sharedMaterial = CreateUrpUnlitMaterial(
            isAmbulance ? new Color(0.15f, 0.72f, 1f, 1f) : new Color(1f, 0.75f, 0.1f, 1f));

        if (IsOnBridgeMap)
        {
            Light sirenGlow = beacon.AddComponent<Light>();
            sirenGlow.type = LightType.Point;
            sirenGlow.color = isAmbulance ? new Color(0.2f, 0.72f, 1f, 1f) : new Color(1f, 0.75f, 0.1f, 1f);
            sirenGlow.range = 14f;
            sirenGlow.intensity = 3.2f;
        }

        vehicleEnRoute = true;
        vehicleArrived = false;
        CityAudioSystem.SetSirenLoop(true, supportVehicle.transform, isAmbulance);
    }

    private GameObject BuildRescueBoat(Vector3 pos, Quaternion rot)
    {
        GameObject boat = new GameObject("RescueBoat_114");
        boat.transform.SetParent(scenarioRoot, false);
        boat.transform.SetPositionAndRotation(pos, rot);

        Material orangeMat = CreateUrpLitColorMaterial(new Color(0.95f, 0.34f, 0.08f, 1f), 0.32f);
        Material whiteMat = CreateUrpLitColorMaterial(new Color(0.96f, 0.98f, 1f, 1f), 0.35f);
        Material darkDeckMat = CreateUrpLitColorMaterial(new Color(0.16f, 0.19f, 0.23f, 1f), 0.22f);
        Material benchMat = CreateUrpLitColorMaterial(new Color(0.26f, 0.30f, 0.36f, 1f), 0.25f);
        Material glassMat = CreateUrpLitColorMaterial(new Color(0.32f, 0.72f, 0.92f, 0.95f), 0.78f);
        Material motorMat = CreateUrpLitColorMaterial(new Color(0.10f, 0.11f, 0.13f, 1f), 0.45f);
        Material beaconMat = CreateUrpUnlitMaterial(new Color(1f, 0.68f, 0.10f, 1f));

        // Twin cylindrical inflatable side pontoons (left & right)
        CreateBoatPart(boat.transform, PrimitiveType.Capsule, new Vector3(-0.78f, 0.26f, -0.08f), new Vector3(0.56f, 1.85f, 0.56f), Quaternion.Euler(90f, 0f, 0f), orangeMat);
        CreateBoatPart(boat.transform, PrimitiveType.Capsule, new Vector3(0.78f, 0.26f, -0.08f), new Vector3(0.56f, 1.85f, 0.56f), Quaternion.Euler(90f, 0f, 0f), orangeMat);

        // Tapered V-shaped bow pontoons meeting cleanly at front (+Z)
        CreateBoatPart(boat.transform, PrimitiveType.Capsule, new Vector3(-0.40f, 0.30f, 1.62f), new Vector3(0.50f, 0.76f, 0.50f), Quaternion.Euler(86f, 34f, 0f), orangeMat);
        CreateBoatPart(boat.transform, PrimitiveType.Capsule, new Vector3(0.40f, 0.30f, 1.62f), new Vector3(0.50f, 0.76f, 0.50f), Quaternion.Euler(86f, -34f, 0f), orangeMat);
        CreateBoatPart(boat.transform, PrimitiveType.Sphere, new Vector3(0f, 0.33f, 2.08f), new Vector3(0.56f, 0.48f, 0.62f), Quaternion.identity, orangeMat);

        // White reflective rescue stripes along both pontoons
        CreateBoatPart(boat.transform, PrimitiveType.Cube, new Vector3(-1.05f, 0.30f, 0.05f), new Vector3(0.05f, 0.14f, 2.55f), Quaternion.identity, whiteMat);
        CreateBoatPart(boat.transform, PrimitiveType.Cube, new Vector3(1.05f, 0.30f, 0.05f), new Vector3(0.05f, 0.14f, 2.55f), Quaternion.identity, whiteMat);

        // Hull floor deck & stern transom wall
        CreateBoatPart(boat.transform, PrimitiveType.Cube, new Vector3(0f, 0.12f, 0.05f), new Vector3(1.36f, 0.16f, 3.45f), Quaternion.identity, darkDeckMat);
        CreateBoatPart(boat.transform, PrimitiveType.Cube, new Vector3(0f, 0.34f, -1.78f), new Vector3(1.38f, 0.48f, 0.16f), Quaternion.identity, whiteMat);

        // Two cross-benches for rescued residents
        CreateBoatPart(boat.transform, PrimitiveType.Cube, new Vector3(0f, 0.36f, 0.82f), new Vector3(1.26f, 0.10f, 0.34f), Quaternion.identity, benchMat);
        CreateBoatPart(boat.transform, PrimitiveType.Cube, new Vector3(0f, 0.36f, -0.78f), new Vector3(1.26f, 0.10f, 0.34f), Quaternion.identity, benchMat);

        // Helm console & angled windshield
        CreateBoatPart(boat.transform, PrimitiveType.Cube, new Vector3(0f, 0.58f, -0.02f), new Vector3(0.76f, 0.72f, 0.48f), Quaternion.identity, whiteMat);
        CreateBoatPart(boat.transform, PrimitiveType.Cube, new Vector3(0f, 1.06f, 0.06f), new Vector3(0.72f, 0.34f, 0.08f), Quaternion.Euler(-24f, 0f, 0f), glassMat);

        // Rear rescue roll-bar arch + flashing amber beacon + PointLight
        CreateBoatPart(boat.transform, PrimitiveType.Cylinder, new Vector3(-0.68f, 0.88f, -1.55f), new Vector3(0.09f, 0.54f, 0.09f), Quaternion.identity, whiteMat);
        CreateBoatPart(boat.transform, PrimitiveType.Cylinder, new Vector3(0.68f, 0.88f, -1.55f), new Vector3(0.09f, 0.54f, 0.09f), Quaternion.identity, whiteMat);
        CreateBoatPart(boat.transform, PrimitiveType.Cube, new Vector3(0f, 1.40f, -1.55f), new Vector3(1.46f, 0.10f, 0.12f), Quaternion.identity, whiteMat);
        GameObject beacon = CreateBoatPart(boat.transform, PrimitiveType.Cube, new Vector3(0f, 1.54f, -1.55f), new Vector3(0.56f, 0.18f, 0.22f), Quaternion.identity, beaconMat);
        Light glow = beacon.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = new Color(1f, 0.68f, 0.12f, 1f);
        glow.range = 12f;
        glow.intensity = 2.8f;

        // Outboard motor mounted at stern (-Z)
        CreateBoatPart(boat.transform, PrimitiveType.Cube, new Vector3(0f, 0.58f, -2.02f), new Vector3(0.38f, 0.42f, 0.44f), Quaternion.identity, motorMat);
        CreateBoatPart(boat.transform, PrimitiveType.Cube, new Vector3(0f, 0.12f, -2.06f), new Vector3(0.14f, 0.58f, 0.20f), Quaternion.identity, motorMat);

        // Mounted orange-white lifebuoy ring on starboard side
        GameObject buoyMount = new GameObject("BoatLifebuoy");
        buoyMount.transform.SetParent(boat.transform, false);
        buoyMount.transform.localPosition = new Vector3(1.06f, 0.52f, -0.58f);
        buoyMount.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
        for (int i = 0; i < 8; i++)
        {
            float ang = i * 45f * Mathf.Deg2Rad;
            CreateBoatPart(buoyMount.transform, PrimitiveType.Cube,
                new Vector3(Mathf.Cos(ang) * 0.22f, Mathf.Sin(ang) * 0.22f, 0f),
                new Vector3(0.11f, 0.18f, 0.10f),
                Quaternion.Euler(0f, 0f, i * 45f),
                (i % 2 == 0) ? orangeMat : whiteMat);
        }

        // Trailing white foamy water-wake particles behind the stern
        GameObject wakeObj = new GameObject("BoatWakeFoam");
        wakeObj.transform.SetParent(boat.transform, false);
        wakeObj.transform.localPosition = new Vector3(0f, 0.04f, -2.25f);
        wakeObj.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        supportBoatWakeFx = wakeObj.AddComponent<ParticleSystem>();
        var main = supportBoatWakeFx.main;
        main.loop = true;
        main.startLifetime = 0.85f;
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 2.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.62f);
        main.startColor = new Color(0.86f, 0.94f, 0.98f, 0.68f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 90;
        var emit = supportBoatWakeFx.emission;
        emit.rateOverTime = 42f;
        var shape = supportBoatWakeFx.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 26f;
        shape.radius = 0.35f;
        ParticleSystemRenderer psr = wakeObj.GetComponent<ParticleSystemRenderer>();
        psr.renderMode = ParticleSystemRenderMode.Billboard;
        Shader pShader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
        Material wakeMat = new Material(pShader)
        {
            color = new Color(0.90f, 0.96f, 1f, 0.68f),
            mainTexture = BuildingFireSystem.BuildSoftParticleTexture()
        };
        runtimeMaterials.Add(wakeMat);
        psr.material = wakeMat;
        supportBoatWakeFx.Play();

        // Single solid BoxCollider covering the entire boat hull so Player & NPCs NEVER pass through!
        BoxCollider hullCol = boat.AddComponent<BoxCollider>();
        hullCol.center = new Vector3(0f, 0.56f, 0.02f);
        hullCol.size = new Vector3(2.14f, 1.05f, 4.42f);

        return boat;
    }

    private static GameObject CreateBoatPart(Transform parent, PrimitiveType type, Vector3 localPos, Vector3 localScale, Quaternion localRot, Material mat)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        Collider col = part.GetComponent<Collider>();
        if (col != null) Destroy(col);
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPos;
        part.transform.localRotation = localRot;
        part.transform.localScale = localScale;
        if (mat != null) part.GetComponent<Renderer>().sharedMaterial = mat;
        return part;
    }

    private Material CreateUrpLitColorMaterial(Color color, float smoothness)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Unlit");
        Material mat = new Material(shader) { color = color };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
        runtimeMaterials.Add(mat);
        return mat;
    }

    private bool IsSupportVehicleStepClear(Vector3 nextWorldPos, Quaternion nextRot)
    {
        if (supportVehicle == null) return true;
        Vector3 halfExtents = supportVehicleIsBoat
            ? new Vector3(1.02f, 0.42f, 2.15f)
            : new Vector3(0.92f, 0.65f, 2.05f);
        Vector3 checkCenter = nextWorldPos + Vector3.up * (supportVehicleIsBoat ? 0.62f : 0.95f);
        Collider[] hits = Physics.OverlapBox(checkCenter, halfExtents, nextRot, ~0, QueryTriggerInteraction.Ignore);
        int playerLayer = player != null ? player.gameObject.layer : -1;
        int npcLayer = LayerMask.NameToLayer("NPC");

        for (int i = 0; i < hits.Length; i++)
        {
            Collider h = hits[i];
            if (h == null) continue;
            if (h.transform == supportVehicle.transform || h.transform.IsChildOf(supportVehicle.transform)) continue;
            if (player != null && (h.transform == player || h.transform.IsChildOf(player))) continue;
            if (h.gameObject.layer == npcLayer && npcLayer >= 0) continue;
            if (h is CharacterController) continue;
            // Ignore ground/road floor slabs strictly beneath the vehicle/boat keel
            if (h.bounds.max.y <= nextWorldPos.y + 0.14f) continue;
            // Ignore invisible perimeter boundary walls near spawn entry
            if (h.name.IndexOf("Wall", StringComparison.OrdinalIgnoreCase) >= 0
                || h.name.IndexOf("Boundary", StringComparison.OrdinalIgnoreCase) >= 0) continue;

            return false;
        }
        return true;
    }

    private GameObject CreateFallbackCar(Vector3 pos, Quaternion rot, Color color)
    {
        GameObject car = GameObject.CreatePrimitive(PrimitiveType.Cube);
        car.transform.SetParent(scenarioRoot, false);
        car.transform.SetPositionAndRotation(pos, rot);
        car.transform.localScale = new Vector3(1.9f, 1.2f, 3.8f);
        car.GetComponent<Renderer>().sharedMaterial = CreateUrpUnlitMaterial(color);
        return car;
    }

    private static void EnsureSolidBoxCollider(GameObject root)
    {
        if (root == null) return;
        if (root.GetComponentInChildren<Collider>(true) != null) return;

        MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
        Bounds localBounds = new Bounds();
        bool hasBounds = false;
        Matrix4x4 rootInv = root.transform.worldToLocalMatrix;

        for (int i = 0; i < filters.Length; i++)
        {
            MeshFilter mf = filters[i];
            if (mf == null || mf.sharedMesh == null) continue;
            Bounds mb = mf.sharedMesh.bounds;
            Matrix4x4 toRoot = rootInv * mf.transform.localToWorldMatrix;

            Vector3 min = mb.min;
            Vector3 max = mb.max;
            for (int x = 0; x <= 1; x++)
            for (int y = 0; y <= 1; y++)
            for (int z = 0; z <= 1; z++)
            {
                Vector3 corner = new Vector3(x == 0 ? min.x : max.x, y == 0 ? min.y : max.y, z == 0 ? min.z : max.z);
                Vector3 p = toRoot.MultiplyPoint3x4(corner);
                if (!hasBounds) { localBounds = new Bounds(p, Vector3.zero); hasBounds = true; }
                else localBounds.Encapsulate(p);
            }
        }

        if (!hasBounds) return;
        BoxCollider bc = root.AddComponent<BoxCollider>();
        bc.center = localBounds.center;
        bc.size = localBounds.size;
    }

    private static GameObject LoadOptionalPrefab(string assetPath)
    {
#if UNITY_EDITOR
        return UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
#else
        return null;
#endif
    }

    private List<GameObject> ClaimAvailablePedestrians(int count)
    {
        var result = new List<GameObject>(count);
        CityPedestrianNPC[] all = FindObjectsOfType<CityPedestrianNPC>();
        for (int i = 0; i < all.Length && result.Count < count; i++)
        {
            CityPedestrianNPC ped = all[i];
            if (ped == null || !ped.enabled || ped.GetComponent<CityPlayerController>() != null) continue;
            if (scenarioNpcs.Contains(ped.gameObject)) continue;

            ped.enabled = false;
            scenarioNpcs.Add(ped.gameObject);
            originalNpcScales.Add(ped.transform.localScale);
            originalNpcPositions.Add(ped.transform.position);
            originalNpcRotations.Add(ped.transform.rotation);
            result.Add(ped.gameObject);
        }
        return result;
    }

    private static void TeleportCharacter(GameObject npc, Vector3 position, Quaternion rotation)
    {
        CharacterController cc = npc.GetComponent<CharacterController>();
        bool wasEnabled = cc != null && cc.enabled;
        if (cc != null) cc.enabled = false;
        npc.transform.SetPositionAndRotation(position, rotation);
        if (cc != null) cc.enabled = wasEnabled;
    }

    // ==================== UPDATE & DECISION ACTIONS ====================

    private void UpdateActiveScenario(float dt)
    {
        IsModalUiOpen = phase == Phase.Summary;
        IsPointerOverUi = CityUiKit.IsPointerOverRect(decisionCardRt) || CityUiKit.IsPointerOverRect(topAlertRt);

        if (electricHazardLive)
        {
            if (electricLight != null)
            {
                electricLight.intensity = 2.5f + Mathf.PerlinNoise(Time.time * 26f, 0.7f) * 5.5f;
            }
            EnforceElectricHazardBarrier();
        }
        if (manholeHazardLive && floodMap != null)
        {
            EnforceRadialHazardBarrier(floodMap.ManholeHazardPosition, 2.25f, 5);
        }
        if (collapseHazardLive && constructionMap != null)
        {
            EnforceRadialHazardBarrier(constructionMap.CollapseHazardCenter, 2.45f, 4);
        }
        if (drowningSwimmerNpc != null && lakeMap != null && !swimmerSafeOnShore)
        {
            if (swimmerBeingPulled)
            {
                // 2-Stage Rescue Pull:
                // Stage 1 (0.00 -> 0.72): Pull smoothly across open water up to the wooden pier edge (z = +6.75)
                // Stage 2 (0.72 -> 1.00): Lift smoothly UP & OVER the pier edge onto dry wooden deck (y = GroundY + 0.16)
                swimmerPullProgress = Mathf.MoveTowards(swimmerPullProgress, 1f, dt / 3.4f);
                Vector3 waterEdgePos = new Vector3(lakeMap.SafeShoreLandingPosition.x, lakeMap.WaterY - 0.56f, lakeMap.ZoneOrigin.z + 6.75f);
                Vector3 deckLanding = new Vector3(lakeMap.SafeShoreLandingPosition.x, lakeMap.GroundY + 0.16f, lakeMap.ZoneOrigin.z + 4.15f);

                Vector3 nextPos;
                if (swimmerPullProgress < 0.72f)
                {
                    float u = swimmerPullProgress / 0.72f;
                    nextPos = Vector3.Lerp(swimmerPullStartPos, waterEdgePos, Mathf.SmoothStep(0f, 1f, u));
                    nextPos.y = lakeMap.WaterY - 0.56f + Mathf.Sin(Time.time * 5.2f) * 0.06f;
                }
                else
                {
                    float u = (swimmerPullProgress - 0.72f) / 0.28f;
                    float su = Mathf.SmoothStep(0f, 1f, u);
                    nextPos = Vector3.Lerp(waterEdgePos, deckLanding, su);
                    // Climb cleanly OVER the pier wood edge so victim never clips underneath the pier!
                    nextPos.y = Mathf.Lerp(lakeMap.WaterY - 0.15f, deckLanding.y, Mathf.Pow(su, 0.45f))
                        + Mathf.Sin(su * Mathf.PI) * 0.28f;
                }

                TeleportCharacter(drowningSwimmerNpc, nextPos, Quaternion.LookRotation(Vector3.back, Vector3.up));

                if (drowningSplashFx != null)
                {
                    drowningSplashFx.transform.position = new Vector3(nextPos.x, lakeMap.WaterY + 0.06f, Mathf.Max(nextPos.z, lakeMap.ZoneOrigin.z + 6.5f));
                    if (swimmerPullProgress >= 0.76f && drowningSplashFx.isPlaying)
                        drowningSplashFx.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }

                Vector3 buoyPos = nextPos + new Vector3(0f, 0.88f, -0.32f);
                if (thrownLifebuoyObj != null)
                {
                    thrownLifebuoyObj.transform.position = buoyPos;
                    thrownLifebuoyObj.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                }

                // Update visible taut 3D rescue rope from Player's pulling hands directly to the lifebuoy!
                if (rescueRopeLine != null && player != null)
                {
                    PlayerPullRopeBehaviour pullBeh = player.GetComponent<PlayerPullRopeBehaviour>();
                    Vector3 handPos = pullBeh != null ? pullBeh.GetRopeGripWorldPos() : (player.position + Vector3.up * 1.05f + player.forward * 0.45f);
                    for (int k = 0; k < 6; k++)
                    {
                        float tRope = k / 5f;
                        Vector3 rp = Vector3.Lerp(handPos, buoyPos, tRope);
                        rp.y -= Mathf.Sin(tRope * Mathf.PI) * 0.14f;
                        rescueRopeLine.SetPosition(k, rp);
                    }
                }

                if (swimmerPullProgress >= 1f)
                {
                    swimmerSafeOnShore = true;
                    swimmerBeingPulled = false;
                    CityAudioSystem.SetWaterSprayLoop(false);
                    TeleportCharacter(drowningSwimmerNpc, deckLanding, Quaternion.LookRotation(Vector3.back, Vector3.up));

                    DrowningSwimmerBehaviour swimPose = drowningSwimmerNpc.GetComponent<DrowningSwimmerBehaviour>();
                    if (swimPose != null) Destroy(swimPose);
                    if (player != null)
                    {
                        PlayerPullRopeBehaviour pullBeh = player.GetComponent<PlayerPullRopeBehaviour>();
                        if (pullBeh != null) Destroy(pullBeh);
                    }
                    if (rescueRopeLine != null) rescueRopeLine.enabled = false;
                    if (thrownLifebuoyObj != null)
                        thrownLifebuoyObj.transform.position = deckLanding + new Vector3(0.65f, 0.10f, 0.25f);

                    npcTagOverrides[drowningSwimmerNpc] = "✓ Đã lên cầu gỗ an toàn!";
                    npcTagColors[drowningSwimmerNpc] = CityUiKit.AccentSuccess;
                    CityCharacterAppearance.SetExpression(drowningSwimmerNpc, CityFaceEmotion.Usual);
                }
            }
            else
            {
                // Gentle bobbing in water while waving arms calling for help
                Vector3 baseP = new Vector3(lakeMap.DrowningVictimPosition.x, lakeMap.WaterY - 0.58f, lakeMap.DrowningVictimPosition.z);
                baseP.y += Mathf.Sin(Time.time * 3.8f) * 0.11f;
                TeleportCharacter(drowningSwimmerNpc, baseP, Quaternion.LookRotation(Vector3.back, Vector3.up));
            }
        }

        if (supportVehicle != null)
        {
            if (vehicleEnRoute && !vehicleArrived)
            {
                Vector3 diff = Vector3.ProjectOnPlane(vehicleTarget - supportVehicle.transform.position, Vector3.up);
                if (diff.sqrMagnitude <= 0.45f)
                {
                    supportVehicle.transform.position = new Vector3(vehicleTarget.x, supportVehicle.transform.position.y, vehicleTarget.z);
                    vehicleArrived = true;
                    CityAudioSystem.SetSirenLoop(false);
                    if (supportBoatWakeFx != null)
                        supportBoatWakeFx.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
                else
                {
                    Vector3 dir = diff.normalized;
                    Quaternion nextRot = Quaternion.RotateTowards(
                        supportVehicle.transform.rotation, Quaternion.LookRotation(dir, Vector3.up), 260f * dt);
                    float moveSpd = supportVehicleIsBoat ? 6.4f : 8.5f;
                    Vector3 nextPos = Vector3.MoveTowards(
                        supportVehicle.transform.position,
                        new Vector3(vehicleTarget.x, supportVehicle.transform.position.y, vehicleTarget.z),
                        moveSpd * dt);

                    // Anti-clipping physics check: NEVER allow support boat/vehicle to clip into solid structures or props!
                    if (IsSupportVehicleStepClear(nextPos, nextRot))
                    {
                        supportVehicle.transform.rotation = nextRot;
                        supportVehicle.transform.position = nextPos;
                    }
                    else
                    {
                        vehicleArrived = true;
                        CityAudioSystem.SetSirenLoop(false);
                        if (supportBoatWakeFx != null)
                            supportBoatWakeFx.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                    }
                }
            }

            if (supportVehicleIsBoat)
            {
                float t = Time.time;
                Vector3 bp = supportVehicle.transform.position;
                bp.y = supportBoatBaseY + Mathf.Sin(t * 2.6f) * 0.035f;
                supportVehicle.transform.position = bp;
                Vector3 euler = supportVehicle.transform.eulerAngles;
                float roll = Mathf.Sin(t * 2.1f) * 1.8f;
                float pitch = Mathf.Cos(t * 2.6f) * 1.2f;
                supportVehicle.transform.rotation = Quaternion.Euler(pitch, euler.y, roll);
            }
        }

        if (currentMission != null)
        {
            CityRescueKitSystem.Instance?.UpdateObjectiveState(
                incidentPosition,
                phase != Phase.AwaitingPlayer,
                currentMission.IsDecisionComplete ? 3 : currentMission.CurrentStepIndex,
                phase == Phase.Decision);
        }

        switch (phase)
        {
            case Phase.AwaitingPlayer:
                if (currentMission != null && currentMission.TickTimer(dt))
                {
                    FinishToSummary(false);
                    return;
                }
                if (PlayerNearIncident() && Input.GetKeyDown(KeyCode.E))
                {
                    phase = Phase.Decision;
                    lastRenderedDecisionStep = -1;
                }
                break;

            case Phase.Decision:
                if (currentMission != null && currentMission.TickTimer(dt))
                {
                    FinishToSummary(false);
                    return;
                }
                UpdateConversationFacing(dt);
                if (Input.GetKeyDown(KeyCode.Alpha1)) HandleDecisionChoice(0);
                else if (Input.GetKeyDown(KeyCode.Alpha2)) HandleDecisionChoice(1);
                else if (Input.GetKeyDown(KeyCode.Alpha3)) HandleDecisionChoice(2);
                break;

            case Phase.Resolving:
                if (waitingForParentReunion && parentNpc != null && childNpc != null)
                {
                    if (!parentReunionCompleted)
                    {
                        parentReunionWaitElapsed += dt;
                        EvacuationRunner pRun = parentNpc.GetComponent<EvacuationRunner>();
                        float distToChild = Vector3.ProjectOnPlane(parentNpc.transform.position - childNpc.transform.position, Vector3.up).magnitude;
                        bool arrived = (pRun == null || pRun.HasArrived) || distToChild <= 2.15f || parentReunionWaitElapsed >= 22f;

                        if (arrived)
                        {
                            parentReunionCompleted = true;
                            if (pRun != null) Destroy(pRun);

                            // If fallback timeout triggered while still far, bring parent neatly beside child
                            if (distToChild > 2.4f)
                            {
                                Vector3 besideChild = childNpc.transform.position + new Vector3(0f, 0f, -1.35f);
                                TeleportCharacter(parentNpc, besideChild, Quaternion.LookRotation(childNpc.transform.position - besideChild, Vector3.up));
                            }

                            // Parent & Child warmly face each other and reunite!
                            FaceTargetHorizontal(parentNpc.transform, childNpc.transform.position, 360f);
                            FaceTargetHorizontal(childNpc.transform, parentNpc.transform.position, 360f);

                            EvacuationRunner childStep = childNpc.GetComponent<EvacuationRunner>();
                            if (childStep == null) childStep = childNpc.AddComponent<EvacuationRunner>();
                            Vector3 dirToParent = Vector3.ProjectOnPlane(parentNpc.transform.position - childNpc.transform.position, Vector3.up);
                            if (dirToParent.sqrMagnitude > 0.9f * 0.9f)
                            {
                                Vector3 hugSpot = parentNpc.transform.position - dirToParent.normalized * 0.9f;
                                childStep.Configure(hugSpot, 3.0f);
                            }

                            npcTagOverrides[childNpc] = "✓ Bố/Mẹ ơi! Đã đoàn tụ!";
                            npcTagColors[childNpc] = CityUiKit.AccentSuccess;
                            npcTagOverrides[parentNpc] = "✓ Cảm ơn bạn đã tìm giúp bé!";
                            npcTagColors[parentNpc] = CityUiKit.AccentSuccess;
                            CityCharacterAppearance.SetExpression(childNpc, CityFaceEmotion.Happy);
                            CityCharacterAppearance.SetExpression(parentNpc, CityFaceEmotion.Happy);
                            CityAudioSystem.PlayDecisionFeedback(true);

                            // Pause 1.8s so player clearly sees the parent & child reunited before Summary opens
                            resolveTimer = 1.8f;
                        }
                        break;
                    }

                    // Keep parent & child facing each other warmly during the reunion celebration beat
                    FaceTargetHorizontal(parentNpc.transform, childNpc.transform.position, 360f * dt);
                    FaceTargetHorizontal(childNpc.transform, parentNpc.transform.position, 360f * dt);
                    resolveTimer -= dt;
                    if (resolveTimer <= 0f)
                    {
                        waitingForParentReunion = false;
                        FinishToSummary(true);
                    }
                    break;
                }

                UpdateConversationFacing(dt);
                resolveTimer -= dt;
                if (resolveTimer <= 0f && (!vehicleEnRoute || vehicleArrived))
                {
                    FinishToSummary(true);
                }
                break;

            case Phase.Summary:
                break;
        }
    }

    private void UpdateConversationFacing(float dt)
    {
        if (player == null || scenarioNpcs.Count == 0) return;

        bool isLostChild = currentMission != null && currentMission.Definition.Kind == RescueScenarioKind.LostChild;
        GameObject primaryNpc = null;
        float nearestSqr = float.MaxValue;

        for (int i = 0; i < scenarioNpcs.Count; i++)
        {
            GameObject npc = scenarioNpcs[i];
            if (npc == null) continue;

            // Skip NPCs currently running to a destination (let EvacuationRunner steer them!)
            EvacuationRunner runner = npc.GetComponent<EvacuationRunner>();
            if (runner != null && !runner.HasArrived) continue;

            // In LostChild, don't force the distant waiting parent (10m+ away) to lock onto player until they arrive near
            if (isLostChild && npc == parentNpc)
            {
                float distToChildSqr = childNpc != null
                    ? Vector3.ProjectOnPlane(npc.transform.position - childNpc.transform.position, Vector3.up).sqrMagnitude
                    : float.MaxValue;
                if (distToChildSqr > 6.5f * 6.5f) continue;
            }

            TrappedVictimBehaviour panic = npc.GetComponent<TrappedVictimBehaviour>();
            AccidentVictimBehaviour accidentPose = npc.GetComponent<AccidentVictimBehaviour>();
            if (panic != null)
            {
                panic.SetConversationTarget(player);
            }
            else if (accidentPose != null)
            {
                accidentPose.SetConversationTarget(player);
            }
            else
            {
                FaceTargetHorizontal(npc.transform, player.position, 540f * dt);
                // Keep calm idle pose while listening/talking to the player
                Animator anim = npc.GetComponentInChildren<Animator>(true);
                if (anim != null)
                {
                    anim.SetFloat("Hor", 0f, 0.1f, dt);
                    anim.SetFloat("Vert", 0f, 0.1f, dt);
                    anim.SetFloat("State", 0f, 0.1f, dt);
                    anim.SetBool("IsJump", false);
                }
            }

            float sqr = Vector3.ProjectOnPlane(npc.transform.position - player.position, Vector3.up).sqrMagnitude;
            if (isLostChild && npc == childNpc)
            {
                primaryNpc = childNpc;
            }
            else if (primaryNpc == null || (!isLostChild && sqr < nearestSqr))
            {
                nearestSqr = sqr;
                primaryNpc = npc;
            }
        }

        // Smoothly rotate Player to face the talking NPC whenever Player isn't actively walking
        bool playerMoving = Mathf.Abs(Input.GetAxisRaw("Horizontal")) > 0.05f
            || Mathf.Abs(Input.GetAxisRaw("Vertical")) > 0.05f;
        if (primaryNpc != null && !playerMoving)
        {
            FaceTargetHorizontal(player, primaryNpc.transform.position, 540f * dt);
        }
    }

    private static void FaceTargetHorizontal(Transform subject, Vector3 targetPos, float maxDegreesDelta)
    {
        Vector3 dir = Vector3.ProjectOnPlane(targetPos - subject.position, Vector3.up);
        if (dir.sqrMagnitude < 0.001f) return;
        Quaternion targetRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
        subject.rotation = Quaternion.RotateTowards(subject.rotation, targetRot, maxDegreesDelta);
    }

    private void EnforceElectricHazardBarrier()
    {
        if (player == null || phase == Phase.Summary) return;
        CharacterController cc = player.GetComponent<CharacterController>();
        if (cc == null || !cc.enabled) return;

        Vector3 sparkPos = incidentPosition + new Vector3(-1.4f, 0f, 0.6f);
        Vector3 diff = Vector3.ProjectOnPlane(player.position - sparkPos, Vector3.up);
        const float BlockRadius = 2.65f;
        float dist = diff.magnitude;
        if (dist < BlockRadius)
        {
            Vector3 outDir = dist > 0.01f ? diff / dist : Vector3.left;
            cc.Move(outDir * (BlockRadius - dist + 0.3f));
            shockWarningUntil = Time.time + 2.0f;
            CityCharacterAppearance.SetExpression(player.gameObject, CityFaceEmotion.Distressed, 2.0f);
            if (Time.time >= nextShockPenaltyTime)
            {
                nextShockPenaltyTime = Time.time + 1.8f;
                currentMission?.ApplyHazardPenalty(5);
                CityAudioSystem.PlayHazardWarning();
            }
        }
    }

    private void EnforceRadialHazardBarrier(Vector3 hazardPos, float radius, int penaltyPoints)
    {
        if (player == null || phase == Phase.Summary) return;
        CharacterController cc = player.GetComponent<CharacterController>();
        if (cc == null || !cc.enabled) return;

        Vector3 diff = Vector3.ProjectOnPlane(player.position - hazardPos, Vector3.up);
        float dist = diff.magnitude;
        if (dist < radius)
        {
            Vector3 outDir = dist > 0.01f ? diff / dist : Vector3.back;
            cc.Move(outDir * (radius - dist + 0.25f));
            shockWarningUntil = Time.time + 2.0f;
            CityCharacterAppearance.SetExpression(player.gameObject, CityFaceEmotion.Distressed, 2.0f);
            if (Time.time >= nextShockPenaltyTime)
            {
                nextShockPenaltyTime = Time.time + 1.8f;
                currentMission?.ApplyHazardPenalty(penaltyPoints);
                CityAudioSystem.PlayHazardWarning();
            }
        }
    }

    private bool PlayerNearIncident()
    {
        if (player == null) return false;
        bool isMazeChild = IsOnParkMap && currentMission != null && currentMission.Definition.Kind == RescueScenarioKind.LostChild;
        float maxRadius = isMazeChild ? 5.2f : 11f;
        Vector3 diff = Vector3.ProjectOnPlane(player.position - incidentPosition, Vector3.up);
        if (diff.sqrMagnitude > maxRadius * maxRadius) return false;

        // Inside the hedge maze, ensure Player has actually entered the courtyard (not talking through a hedge wall!)
        if (isMazeChild)
        {
            Vector3 eyeA = player.position + Vector3.up * 1.0f;
            Vector3 eyeB = incidentPosition + Vector3.up * 0.9f;
            Vector3 ray = eyeB - eyeA;
            int ignore = 0;
            int pLayer = LayerMask.NameToLayer("Player");
            int nLayer = LayerMask.NameToLayer("NPC");
            int iLayer = LayerMask.NameToLayer("Ignore Raycast");
            if (pLayer >= 0) ignore |= (1 << pLayer);
            if (nLayer >= 0) ignore |= (1 << nLayer);
            if (iLayer >= 0) ignore |= (1 << iLayer);
            if (Physics.Raycast(eyeA, ray.normalized, ray.magnitude - 0.35f, ~ignore, QueryTriggerInteraction.Ignore))
                return false;
        }
        return true;
    }

    private void HandleDecisionChoice(int optionIndex)
    {
        if (phase != Phase.Decision || currentMission == null) return;
        int stepBefore = currentMission.CurrentStepIndex;
        bool correct = currentMission.SubmitOption(optionIndex);
        CityAudioSystem.PlayDecisionFeedback(correct);
        lastRenderedDecisionStep = -1;

        if (currentMission.IsTimedOut)
        {
            FinishToSummary(false);
            return;
        }
        if (!correct) return;

        TriggerLiveStepAction(currentMission.Definition.Kind, stepBefore);

        if (currentMission.IsDecisionComplete)
        {
            phase = Phase.Resolving;
            resolveTimer = 3.2f;
        }
    }

    private void TriggerLiveStepAction(RescueScenarioKind kind, int completedStep)
    {
        switch (kind)
        {
            case RescueScenarioKind.TrafficAccident:
                if (completedStep == 0)
                {
                    if (IsOnBridgeMap && bridgeMap != null)
                    {
                        // Line safety cones across the bridge approach behind the crashed car
                        SpawnBridgeSafetyCones(incidentPosition + new Vector3(0f, 0f, -4.4f));
                        DispatchSupportVehicle(bridgeMap.AmbulanceStopPosition, true, bridgeMap.AmbulanceSpawnPosition);
                    }
                    else
                    {
                        SpawnSafetyCones(incidentPosition, 3.6f, 5);
                        DispatchSupportVehicle(incidentPosition + new Vector3(4.2f, 0f, -2.5f), true);
                    }
                }
                else if (completedStep == 1)
                {
                    foreach (GameObject npc in scenarioNpcs)
                    {
                        TrappedVictimBehaviour panic = npc.GetComponent<TrappedVictimBehaviour>();
                        if (panic != null) Destroy(panic);
                        AccidentVictimBehaviour accidentPose = npc.GetComponent<AccidentVictimBehaviour>();
                        if (accidentPose != null) accidentPose.SetFirstAidActive();
                        npcTagOverrides[npc] = "Đang sơ cứu";
                        npcTagColors[npc] = CityUiKit.AccentBlue;
                    }
                    GameObject stretcher = LoadOptionalPrefab("Assets/Jucho/FirefightersPack/Models/Prefabs/Equipment/Stretcher.prefab");
                    if (stretcher != null)
                    {
                        stretcher = Instantiate(stretcher, incidentPosition + new Vector3(0.4f, 0.05f, -2.1f), Quaternion.identity, scenarioRoot);
                        ConvertStandardMaterialsToUrp(stretcher);
                        spawnedProps.Add(stretcher);
                    }
                }
                else if (completedStep == 2)
                {
                    foreach (GameObject npc in scenarioNpcs)
                    {
                        AccidentVictimBehaviour accidentPose = npc.GetComponent<AccidentVictimBehaviour>();
                        if (accidentPose != null) accidentPose.SetRecovered();
                        npcTagOverrides[npc] = "✓ Đã cấp cứu";
                        npcTagColors[npc] = CityUiKit.AccentSuccess;
                        CityCharacterAppearance.SetExpression(npc, CityFaceEmotion.Happy);
                    }
                }
                break;

            case RescueScenarioKind.LostChild:
                if (completedStep == 0 && childNpc != null)
                {
                    TrappedVictimBehaviour panic = childNpc.GetComponent<TrappedVictimBehaviour>();
                    if (panic != null) Destroy(panic);
                    CityCharacterAppearance.SetExpression(childNpc, CityFaceEmotion.Usual);
                    npcTagOverrides[childNpc] = "Bé đã bình tĩnh";
                    npcTagColors[childNpc] = CityUiKit.AccentBlue;
                }
                else if (completedStep == 1)
                {
                    if (parentNpc != null)
                    {
                        TrappedVictimBehaviour pPanic = parentNpc.GetComponent<TrappedVictimBehaviour>();
                        if (pPanic != null) Destroy(pPanic);
                        EvacuationRunner parentRun = parentNpc.GetComponent<EvacuationRunner>();
                        if (parentRun == null) parentRun = parentNpc.AddComponent<EvacuationRunner>();
                        Vector3 reunionSpot = childNpc != null
                            ? (childNpc.transform.position + new Vector3(1.25f, 0f, 0f))
                            : (incidentPosition + new Vector3(1.25f, 0f, 0f));
                        if (IsOnParkMap && parkMap != null)
                        {
                            List<Vector3> mazePath = ComputeParkMazeWaypoints(parentNpc.transform.position, reunionSpot);
                            if (mazePath != null && mazePath.Count > 1)
                            {
                                parentRun.ConfigurePath(mazePath, 6.8f);
                            }
                            else
                            {
                                parentRun.Configure(reunionSpot, 5.8f);
                            }
                        }
                        else
                        {
                            parentRun.Configure(reunionSpot, 4.6f);
                        }
                        npcTagOverrides[parentNpc] = "Phụ huynh đang tới!";
                        npcTagColors[parentNpc] = CityUiKit.AccentBlue;
                    }
                }
                else if (completedStep == 2)
                {
                    if (childNpc != null && parentNpc != null)
                    {
                        // Wait until parent actually runs through the maze and arrives to receive the child before showing Summary!
                        waitingForParentReunion = true;
                        parentReunionCompleted = false;
                        parentReunionWaitElapsed = 0f;

                        EvacuationRunner existingRun = parentNpc.GetComponent<EvacuationRunner>();
                        if (existingRun == null || existingRun.HasArrived)
                        {
                            float dNow = Vector3.ProjectOnPlane(parentNpc.transform.position - childNpc.transform.position, Vector3.up).magnitude;
                            if (dNow > 2.2f)
                            {
                                Vector3 reunionSpot = childNpc.transform.position + new Vector3(1.25f, 0f, 0f);
                                EvacuationRunner parentRun = existingRun != null ? existingRun : parentNpc.AddComponent<EvacuationRunner>();
                                parentRun.enabled = true;
                                if (IsOnParkMap && parkMap != null)
                                {
                                    List<Vector3> mazePath = ComputeParkMazeWaypoints(parentNpc.transform.position, reunionSpot);
                                    if (mazePath != null && mazePath.Count > 1) parentRun.ConfigurePath(mazePath, 6.8f);
                                    else parentRun.Configure(reunionSpot, 5.8f);
                                }
                                else
                                {
                                    parentRun.Configure(reunionSpot, 4.8f);
                                }
                            }
                        }

                        npcTagOverrides[childNpc] = "Đang chờ bố/mẹ tới đón...";
                        npcTagColors[childNpc] = CityUiKit.AccentBlue;
                        npcTagOverrides[parentNpc] = "Phụ huynh đang chạy tới đón bé!";
                        npcTagColors[parentNpc] = CityUiKit.AccentBlue;
                    }
                }
                break;

            case RescueScenarioKind.ElectricalHazard:
                if (completedStep == 0)
                {
                    SpawnSafetyCones(incidentPosition + new Vector3(-0.8f, 0f, 0.3f), 3.4f, 5);
                    for (int i = 0; i < scenarioNpcs.Count; i++)
                    {
                        GameObject npc = scenarioNpcs[i];
                        TrappedVictimBehaviour panic = npc.GetComponent<TrappedVictimBehaviour>();
                        if (panic != null) Destroy(panic);
                        EvacuationRunner run = npc.AddComponent<EvacuationRunner>();
                        run.Configure(incidentPosition + new Vector3(-7.5f, 0f, (i == 0 ? -3f : 3f)), 3.8f);
                        npcTagOverrides[npc] = "✓ Đã lùi xa";
                        npcTagColors[npc] = CityUiKit.AccentSuccess;
                    }
                }
                else if (completedStep == 1)
                {
                    // Power shut off! Sparks and live hazard stop immediately!
                    electricHazardLive = false;
                    CityAudioSystem.SetElectricLoop(false);
                    if (electricSparks != null) electricSparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    if (electricLight != null) electricLight.enabled = false;
                    if (IsOnSubstationMap && substationMap != null)
                        DispatchSupportVehicle(substationMap.SupportVehicleStopPosition, false, substationMap.SupportVehicleSpawnPosition);
                    else
                        DispatchSupportVehicle(incidentPosition + new Vector3(-6.2f, 0f, -4.5f), false);
                }
                else if (completedStep == 2)
                {
                    foreach (GameObject npc in scenarioNpcs)
                    {
                        npcTagOverrides[npc] = "✓ An toàn";
                        npcTagColors[npc] = CityUiKit.AccentSuccess;
                    }
                }
                break;

            case RescueScenarioKind.DrowningRescue:
                if (completedStep == 0)
                {
                    SpawnSafetyCones(incidentPosition + new Vector3(0f, 0f, -1.6f), 2.1f, 3);
                    if (scenarioNpcs.Count >= 2 && scenarioNpcs[1] != null)
                    {
                        TrappedVictimBehaviour p = scenarioNpcs[1].GetComponent<TrappedVictimBehaviour>();
                        if (p != null) Destroy(p);
                        npcTagOverrides[scenarioNpcs[1]] = "Đang gọi 114/115!";
                        npcTagColors[scenarioNpcs[1]] = CityUiKit.AccentBlue;
                    }
                }
                else if (completedStep == 1)
                {
                    // Throw hollow orange-white 3D lifebuoy ring + attach visible rope & Player hand-over-hand pulling IK!
                    if (drowningSwimmerNpc != null)
                    {
                        GameObject buoy = new GameObject("ThrownLifebuoyRing");
                        buoy.transform.SetParent(scenarioRoot, false);
                        buoy.transform.position = drowningSwimmerNpc.transform.position + Vector3.up * 0.88f;
                        Material orangeMat = CreateUrpUnlitMaterial(new Color(0.98f, 0.36f, 0.10f, 1f));
                        Material whiteMat = CreateUrpUnlitMaterial(new Color(0.97f, 0.98f, 1f, 1f));
                        for (int seg = 0; seg < 8; seg++)
                        {
                            float ang = seg * 45f * Mathf.Deg2Rad;
                            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
                            Destroy(part.GetComponent<Collider>());
                            part.transform.SetParent(buoy.transform, false);
                            part.transform.localPosition = new Vector3(Mathf.Cos(ang) * 0.38f, Mathf.Sin(ang) * 0.38f, 0f);
                            part.transform.localRotation = Quaternion.Euler(0f, 0f, seg * 45f);
                            part.transform.localScale = new Vector3(0.16f, 0.30f, 0.16f);
                            part.GetComponent<Renderer>().sharedMaterial = (seg % 2 == 0) ? orangeMat : whiteMat;
                        }
                        spawnedProps.Add(buoy);
                        thrownLifebuoyObj = buoy;

                        // Visible rescue rope from Player's hands to the lifebuoy
                        GameObject ropeObj = new GameObject("RescuePullRope");
                        ropeObj.transform.SetParent(scenarioRoot, false);
                        rescueRopeLine = ropeObj.AddComponent<LineRenderer>();
                        rescueRopeLine.positionCount = 6;
                        rescueRopeLine.useWorldSpace = true;
                        rescueRopeLine.startWidth = 0.055f;
                        rescueRopeLine.endWidth = 0.055f;
                        rescueRopeLine.material = CreateUrpUnlitMaterial(new Color(0.98f, 0.84f, 0.24f, 1f));
                        spawnedProps.Add(ropeObj);

                        // Active Player hand-over-hand pulling IK animation facing the swimmer!
                        if (player != null)
                        {
                            PlayerPullRopeBehaviour pullBeh = player.GetComponent<PlayerPullRopeBehaviour>();
                            if (pullBeh == null) pullBeh = player.gameObject.AddComponent<PlayerPullRopeBehaviour>();
                            pullBeh.Configure(drowningSwimmerNpc.transform);
                        }

                        DrowningSwimmerBehaviour swimPose = drowningSwimmerNpc.GetComponent<DrowningSwimmerBehaviour>();
                        if (swimPose != null) swimPose.SetBeingPulled(true);

                        swimmerPullStartPos = drowningSwimmerNpc.transform.position;
                        swimmerPullProgress = 0f;
                        swimmerBeingPulled = true;
                        npcTagOverrides[drowningSwimmerNpc] = "Đang kéo phao lên cầu gỗ...";
                        npcTagColors[drowningSwimmerNpc] = CityUiKit.AccentBlue;
                    }
                }
                else if (completedStep == 2)
                {
                    if (lakeMap != null)
                        DispatchSupportVehicle(lakeMap.SupportVehicleStopPosition, true, lakeMap.SupportVehicleSpawnPosition);
                    foreach (GameObject npc in scenarioNpcs)
                    {
                        if (npc == null) continue;
                        npcTagOverrides[npc] = "✓ Đã sơ cứu an toàn!";
                        npcTagColors[npc] = CityUiKit.AccentSuccess;
                        CityCharacterAppearance.SetExpression(npc, CityFaceEmotion.Happy);
                    }
                }
                break;

            case RescueScenarioKind.FloodEvacuation:
                if (completedStep == 0)
                {
                    manholeHazardLive = false;
                    if (floodMap != null)
                        SpawnSafetyCones(floodMap.ManholeHazardPosition, 1.9f, 5);
                }
                else if (completedStep == 1)
                {
                    // Evacuate both stranded residents along the high walkway to the Dry Refuge platform!
                    Vector3 refuge = floodMap != null ? floodMap.DryRefugePosition : incidentPosition + new Vector3(-8f, 0.4f, 10f);
                    for (int i = 0; i < scenarioNpcs.Count; i++)
                    {
                        GameObject npc = scenarioNpcs[i];
                        if (npc == null) continue;
                        TrappedVictimBehaviour p = npc.GetComponent<TrappedVictimBehaviour>();
                        if (p != null) Destroy(p);
                        EvacuationRunner run = npc.AddComponent<EvacuationRunner>();
                        run.Configure(refuge + new Vector3(i == 0 ? -1.0f : 1.0f, 0f, -1.5f), 3.4f);
                        npcTagOverrides[npc] = "Đang lên Bãi cao ráo!";
                        npcTagColors[npc] = CityUiKit.AccentBlue;
                    }
                }
                else if (completedStep == 2)
                {
                    if (floodMap != null)
                        DispatchSupportVehicle(floodMap.SupportVehicleStopPosition, false, floodMap.SupportVehicleSpawnPosition, useRescueBoat: true);
                    foreach (GameObject npc in scenarioNpcs)
                    {
                        if (npc == null) continue;
                        npcTagOverrides[npc] = "✓ Đã sơ tán an toàn!";
                        npcTagColors[npc] = CityUiKit.AccentSuccess;
                        CityCharacterAppearance.SetExpression(npc, CityFaceEmotion.Happy);
                    }
                }
                break;

            case RescueScenarioKind.ConstructionTrapped:
                if (completedStep == 0)
                {
                    collapseHazardLive = false;
                    constructionMap?.PulseCollapseDust(false);
                    SpawnSafetyCones(incidentPosition + new Vector3(0.5f, 0f, 2.2f), 3.6f, 5);
                }
                else if (completedStep == 1)
                {
                    // Place wooden shoring blocks stabilizing the fallen beam & calm victim
                    GameObject shoreBlock = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    shoreBlock.name = "ShoringSupportBlock";
                    shoreBlock.transform.SetParent(scenarioRoot, false);
                    shoreBlock.transform.position = incidentPosition + new Vector3(0.6f, 0.30f, 1.85f);
                    shoreBlock.transform.localScale = new Vector3(0.75f, 0.60f, 0.45f);
                    shoreBlock.GetComponent<Renderer>().sharedMaterial = CreateUrpUnlitMaterial(new Color(0.88f, 0.66f, 0.16f, 1f));
                    spawnedProps.Add(shoreBlock);
                    if (scenarioNpcs.Count >= 1 && scenarioNpcs[0] != null)
                    {
                        npcTagOverrides[scenarioNpcs[0]] = "✓ Đã chèn chống ổn định";
                        npcTagColors[scenarioNpcs[0]] = CityUiKit.AccentBlue;
                        CityCharacterAppearance.SetExpression(scenarioNpcs[0], CityFaceEmotion.Usual);
                    }
                }
                else if (completedStep == 2)
                {
                    if (constructionMap != null)
                        DispatchSupportVehicle(constructionMap.SupportVehicleStopPosition, true, constructionMap.SupportVehicleSpawnPosition);
                    for (int i = 0; i < scenarioNpcs.Count; i++)
                    {
                        GameObject npc = scenarioNpcs[i];
                        if (npc == null) continue;
                        npcTagOverrides[npc] = "✓ Đã bàn giao 114/115!";
                        npcTagColors[npc] = CityUiKit.AccentSuccess;
                        CityCharacterAppearance.SetExpression(npc, CityFaceEmotion.Happy);
                    }
                }
                break;
        }
    }

    /// <summary>
    /// High-resolution 0.5m 2D corridor-centered pathfinder over the Public Park & Grand Hedge Maze
    /// using live physics checks + wall-clearance preference so the Parent runs cleanly through the
    /// exact center of every hedge corridor and NEVER gets stuck on outer hedge walls!
    /// </summary>
    private List<Vector3> ComputeParkMazeWaypoints(Vector3 startWorld, Vector3 goalWorld)
    {
        if (parkMap == null) return null;

        const float CellSize = 0.5f;
        const int GridW = 144;
        const int GridH = 144;
        Vector3 origin = parkMap.ZoneOrigin;
        float minX = origin.x - GridW * 0.5f * CellSize;
        float minZ = origin.z - GridH * 0.5f * CellSize;
        float y = parkMap.GroundY;

        int ignore = 0;
        int pLayer = LayerMask.NameToLayer("Player");
        int nLayer = LayerMask.NameToLayer("NPC");
        int iLayer = LayerMask.NameToLayer("Ignore Raycast");
        if (pLayer >= 0) ignore |= (1 << pLayer);
        if (nLayer >= 0) ignore |= (1 << nLayer);
        if (iLayer >= 0) ignore |= (1 << iLayer);
        int wallMask = ~ignore;

        bool[,] blocked = new bool[GridW, GridH];
        Vector3 halfExtents = new Vector3(0.24f, 0.44f, 0.24f);
        for (int x = 0; x < GridW; x++)
        {
            for (int z = 0; z < GridH; z++)
            {
                float wx = minX + x * CellSize;
                float wz = minZ + z * CellSize;

                // 1. Downward raycast detects the flat top of thick hollow non-convex MeshCollider hedge walls & benches!
                bool topBlocked = Physics.Raycast(
                    new Vector3(wx, y + 3.2f, wz), Vector3.down, out RaycastHit downHit, 3.6f, wallMask, QueryTriggerInteraction.Ignore)
                    && downHit.point.y > y + 0.34f;

                // 2. Body-height overlap detects vertical walls, poles, trees & fountains
                bool bodyBlocked = topBlocked || Physics.CheckBox(
                    new Vector3(wx, y + 0.92f, wz), halfExtents, Quaternion.identity, wallMask, QueryTriggerInteraction.Ignore);

                blocked[x, z] = bodyBlocked;
            }
        }

        // Compute 1-cell wall adjacency so path strongly prefers corridor centers (zero hedge-wall scraping!)
        bool[,] nearWall = new bool[GridW, GridH];
        for (int x = 1; x < GridW - 1; x++)
        {
            for (int z = 1; z < GridH - 1; z++)
            {
                if (blocked[x, z]) continue;
                nearWall[x, z] = blocked[x - 1, z] || blocked[x + 1, z] || blocked[x, z - 1] || blocked[x, z + 1]
                    || blocked[x - 1, z - 1] || blocked[x + 1, z - 1] || blocked[x - 1, z + 1] || blocked[x + 1, z + 1];
            }
        }

        int sx = Mathf.Clamp(Mathf.RoundToInt((startWorld.x - minX) / CellSize), 2, GridW - 3);
        int sz = Mathf.Clamp(Mathf.RoundToInt((startWorld.z - minZ) / CellSize), 2, GridH - 3);
        int gx = Mathf.Clamp(Mathf.RoundToInt((goalWorld.x - minX) / CellSize), 2, GridW - 3);
        int gz = Mathf.Clamp(Mathf.RoundToInt((goalWorld.z - minZ) / CellSize), 2, GridH - 3);

        SnapToNearestWalkableCell(blocked, GridW, GridH, ref sx, ref sz);
        SnapToNearestWalkableCell(blocked, GridW, GridH, ref gx, ref gz);
        blocked[sx, sz] = false;
        blocked[gx, gz] = false;

        int total = GridW * GridH;
        int[] parentIdx = new int[total];
        int[] distCost = new int[total];
        for (int i = 0; i < total; i++)
        {
            parentIdx[i] = -1;
            distCost[i] = int.MaxValue;
        }

        // Dial's bucketed Dijkstra (O(V) speed, < 1.5ms): step cost 1 in corridor center, cost 4 hugging wall
        const int MaxBuckets = 2048;
        var buckets = new List<int>[MaxBuckets];
        int startIdx = sz * GridW + sx;
        int goalIdx = gz * GridW + gx;
        parentIdx[startIdx] = startIdx;
        distCost[startIdx] = 0;
        buckets[0] = new List<int> { startIdx };

        int[] dx = { 1, -1, 0, 0 };
        int[] dz = { 0, 0, 1, -1 };
        bool found = false;

        for (int cost = 0; cost < MaxBuckets; cost++)
        {
            List<int> bucket = buckets[cost];
            if (bucket == null || bucket.Count == 0) continue;

            for (int bi = 0; bi < bucket.Count; bi++)
            {
                int cur = bucket[bi];
                if (cost > distCost[cur]) continue;
                if (cur == goalIdx) { found = true; break; }

                int cx = cur % GridW;
                int cz = cur / GridW;

                for (int d = 0; d < 4; d++)
                {
                    int nx = cx + dx[d];
                    int nz = cz + dz[d];
                    if (nx < 1 || nx >= GridW - 1 || nz < 1 || nz >= GridH - 1) continue;
                    if (blocked[nx, nz]) continue;

                    // Prevent stepping across any thin wall seam between adjacent walkable cells
                    Vector3 fromPt = new Vector3(minX + cx * CellSize, y + 0.85f, minZ + cz * CellSize);
                    Vector3 stepDir = new Vector3(dx[d], 0f, dz[d]);
                    if (Physics.Raycast(fromPt, stepDir, CellSize, wallMask, QueryTriggerInteraction.Ignore)) continue;

                    int stepW = nearWall[nx, nz] ? 4 : 1;
                    int nextCost = cost + stepW;
                    if (nextCost >= MaxBuckets) continue;

                    int nIdx = nz * GridW + nx;
                    if (nextCost < distCost[nIdx])
                    {
                        distCost[nIdx] = nextCost;
                        parentIdx[nIdx] = cur;
                        if (buckets[nextCost] == null) buckets[nextCost] = new List<int>(16);
                        buckets[nextCost].Add(nIdx);
                    }
                }
            }
            if (found) break;
        }

        if (!found) return null;

        // Reconstruct and simplify straight-line runs into clean corridor-center corner waypoints
        var raw = new List<Vector3>();
        int trace = goalIdx;
        while (trace != startIdx && trace >= 0)
        {
            int tx = trace % GridW;
            int tz = trace / GridW;
            raw.Add(new Vector3(minX + tx * CellSize, y + 0.06f, minZ + tz * CellSize));
            trace = parentIdx[trace];
        }
        raw.Reverse();

        var simplified = new List<Vector3>();
        for (int i = 0; i < raw.Count; i++)
        {
            if (i == 0 || i == raw.Count - 1)
            {
                simplified.Add(raw[i]);
                continue;
            }
            Vector3 d1 = (raw[i] - raw[i - 1]).normalized;
            Vector3 d2 = (raw[i + 1] - raw[i]).normalized;
            if (Vector3.Dot(d1, d2) < 0.99f)
            {
                simplified.Add(raw[i]);
            }
        }
        if (simplified.Count > 0)
        {
            Vector3 lastCell = simplified[simplified.Count - 1];
            if (Vector3.ProjectOnPlane(goalWorld - lastCell, Vector3.up).sqrMagnitude < 2.25f)
                simplified[simplified.Count - 1] = goalWorld;
        }
        return simplified;
    }

    private static void SnapToNearestWalkableCell(bool[,] blocked, int w, int h, ref int cx, ref int cz)
    {
        if (!blocked[cx, cz]) return;
        for (int r = 1; r <= 8; r++)
        {
            for (int dx = -r; dx <= r; dx++)
            {
                for (int dz = -r; dz <= r; dz++)
                {
                    if (Mathf.Abs(dx) != r && Mathf.Abs(dz) != r) continue;
                    int nx = cx + dx;
                    int nz = cz + dz;
                    if (nx >= 1 && nx < w - 1 && nz >= 1 && nz < h - 1 && !blocked[nx, nz])
                    {
                        cx = nx;
                        cz = nz;
                        return;
                    }
                }
            }
        }
    }

    private void FinishToSummary(bool succeeded)
    {
        if (currentMission != null)
        {
            if (succeeded)
            {
                if (CityRescueKitSystem.Instance != null && CityRescueKitSystem.Instance.IsCollected)
                    currentMission.ApplyPreparationBonus(5);
                currentMission.CompleteSuccess();
                totalCompletedScenarios++;
                CityRescueProgress.RecordMission(
                    currentMission.Definition.Kind, true, currentMission.TotalScore, currentMission.OverallStars);
                if (player != null)
                    CityCharacterAppearance.SetExpression(player.gameObject, CityFaceEmotion.Happy, 5f);
            }
            else
            {
                currentMission.FailTimedOut();
            }
        }

        electricHazardLive = false;
        manholeHazardLive = false;
        collapseHazardLive = false;
        swimmerBeingPulled = false;
        swimmerSafeOnShore = false;
        swimmerPullProgress = 0f;
        drowningSwimmerNpc = null;
        thrownLifebuoyObj = null;
        rescueRopeLine = null;
        drowningSplashFx = null;
        if (player != null)
        {
            PlayerPullRopeBehaviour pullBeh = player.GetComponent<PlayerPullRopeBehaviour>();
            if (pullBeh != null) Destroy(pullBeh);
        }
        constructionMap?.PulseCollapseDust(false);
        CityAudioSystem.StopAllWorldLoops();
        CityAudioSystem.PlayMissionSummary(succeeded);
        ActiveIncident = default;
        phase = Phase.Summary;
        IsModalUiOpen = true;
        PopulateSummaryUi();
    }

    private void SpawnBridgeSafetyCones(Vector3 lineCenter)
    {
        GameObject conePrefab = LoadOptionalPrefab("Assets/Jucho/FirefightersPack/Models/Prefabs/Equipment/TrafficCone.prefab");
        Material fallbackMat = conePrefab == null ? CreateUrpUnlitMaterial(new Color(1f, 0.42f, 0.08f, 1f)) : null;

        float[] xOffsets = { -3.2f, -1.6f, 0f, 1.6f, 3.2f };
        for (int i = 0; i < xOffsets.Length; i++)
        {
            Vector3 p = lineCenter + new Vector3(xOffsets[i], 0f, -Mathf.Abs(xOffsets[i]) * 0.25f);
            GameObject cone;
            if (conePrefab != null)
            {
                cone = Instantiate(conePrefab, p, Quaternion.identity, scenarioRoot);
                ConvertStandardMaterialsToUrp(cone);
            }
            else
            {
                cone = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(cone.GetComponent<Collider>());
                cone.transform.SetParent(scenarioRoot, false);
                cone.transform.position = p + Vector3.up * 0.22f;
                cone.transform.localScale = new Vector3(0.24f, 0.24f, 0.24f);
                cone.GetComponent<Renderer>().sharedMaterial = fallbackMat;
            }
            spawnedProps.Add(cone);
        }
    }

    private void DismissSummaryAndResume()
    {
        bool wasStandaloneMap = IsOnBridgeMap || IsOnParkMap || IsOnSubstationMap || IsOnLakeMap || IsOnFloodMap || IsOnConstructionMap;
        CleanupScenario();
        currentMission = null;
        phase = Phase.Idle;
        IsModalUiOpen = false;
        IsPointerOverUi = false;
        nextIncidentAt = Time.time + 5.5f;

        if (wasStandaloneMap)
        {
            // After completing a standalone map (Night Bridge / Public Park), open the swipeable Map Selector!
            OnRequestOpenMapSelector?.Invoke();
        }
    }

    private void CleanupScenario()
    {
        electricHazardLive = false;
        manholeHazardLive = false;
        collapseHazardLive = false;
        swimmerBeingPulled = false;
        swimmerSafeOnShore = false;
        swimmerPullProgress = 0f;
        drowningSwimmerNpc = null;
        thrownLifebuoyObj = null;
        rescueRopeLine = null;
        drowningSplashFx = null;
        if (player != null)
        {
            PlayerPullRopeBehaviour pullBeh = player.GetComponent<PlayerPullRopeBehaviour>();
            if (pullBeh != null) Destroy(pullBeh);
        }
        constructionMap?.PulseCollapseDust(false);
        CityAudioSystem.StopAllWorldLoops();
        CityRescueKitSystem.Instance?.ClearActiveKit();
        ActiveIncident = default;

        foreach (GameObject prop in spawnedProps)
        {
            if (prop != null) Destroy(prop);
        }
        spawnedProps.Clear();

        for (int i = 0; i < scenarioNpcs.Count; i++)
        {
            GameObject npc = scenarioNpcs[i];
            if (npc == null) continue;
            if (npc == childNpc) CityCharacterAppearance.RestoreCitizenLook(npc, npc.GetInstanceID());
            if (i < originalNpcScales.Count) npc.transform.localScale = originalNpcScales[i];
            TrappedVictimBehaviour panic = npc.GetComponent<TrappedVictimBehaviour>();
            if (panic != null) Destroy(panic);
            AccidentVictimBehaviour accidentPose = npc.GetComponent<AccidentVictimBehaviour>();
            if (accidentPose != null) Destroy(accidentPose);
            DrowningSwimmerBehaviour swimPose = npc.GetComponent<DrowningSwimmerBehaviour>();
            if (swimPose != null) Destroy(swimPose);
            EvacuationRunner run = npc.GetComponent<EvacuationRunner>();
            if (run != null) Destroy(run);
            if (i < originalNpcPositions.Count && i < originalNpcRotations.Count)
            {
                TeleportCharacter(npc, originalNpcPositions[i], originalNpcRotations[i]);
            }
            CityPedestrianNPC ped = npc.GetComponent<CityPedestrianNPC>();
            if (ped != null) ped.enabled = true;
            CityCharacterAppearance.ReleaseExpression(npc);
        }
        scenarioNpcs.Clear();
        originalNpcScales.Clear();
        originalNpcPositions.Clear();
        originalNpcRotations.Clear();
        npcTagOverrides.Clear();
        npcTagColors.Clear();

        supportVehicle = null;
        vehicleEnRoute = false;
        vehicleArrived = false;
        supportVehicleIsBoat = false;
        supportBoatWakeFx = null;
        electricSparks = null;
        electricLight = null;
        downedWire = null;
        childNpc = null;
        parentNpc = null;
        waitingForParentReunion = false;
        parentReunionCompleted = false;
        parentReunionWaitElapsed = 0f;
    }

    private Material CreateUrpUnlitMaterial(Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        Material mat = new Material(shader) { color = color };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        runtimeMaterials.Add(mat);
        return mat;
    }

    private Material CreateUrpParticleMaterial(Color color)
    {
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        Material mat = new Material(shader)
        {
            color = color,
            mainTexture = BuildingFireSystem.BuildSoftParticleTexture()
        };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", mat.mainTexture);
        runtimeMaterials.Add(mat);
        return mat;
    }

    private void ConvertStandardMaterialsToUrp(GameObject root)
    {
        if (root == null) return;
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
        if (urpLit == null) return;

        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            Material[] mats = renderer.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                Material src = mats[i];
                if (src == null) continue;
                string sname = src.shader != null ? src.shader.name : string.Empty;
                if (sname.StartsWith("Universal Render Pipeline/", StringComparison.Ordinal)
                    || sname.StartsWith("Shader Graphs/", StringComparison.Ordinal)
                    || sname == "Sprites/Default") continue;

                Material conv = new Material(urpLit);
                Color col = src.HasProperty("_Color") ? src.color : Color.white;
                conv.color = col;
                if (conv.HasProperty("_BaseColor")) conv.SetColor("_BaseColor", col);
                if (src.HasProperty("_MainTex") && src.mainTexture != null)
                {
                    conv.mainTexture = src.mainTexture;
                    if (conv.HasProperty("_BaseMap")) conv.SetTexture("_BaseMap", src.mainTexture);
                }
                runtimeMaterials.Add(conv);
                mats[i] = conv;
                changed = true;
            }
            if (changed) renderer.sharedMaterials = mats;
        }
    }

    // ==================== uGUI BUILDER ====================

    private void BuildUi()
    {
        if (uiRootRt != null) return;
        Canvas canvas = CityUiKit.GetOrCreateCanvas();

        GameObject root = new GameObject("CommunityRescueUiRoot", typeof(RectTransform));
        root.transform.SetParent(canvas.transform, false);
        uiRootRt = root.GetComponent<RectTransform>();
        uiRootRt.anchorMin = Vector2.zero;
        uiRootRt.anchorMax = Vector2.one;
        uiRootRt.offsetMin = Vector2.zero;
        uiRootRt.offsetMax = Vector2.zero;

        // Floating NPC tags layer
        GameObject tagsLayer = new GameObject("ScenarioNpcTags", typeof(RectTransform));
        tagsLayer.transform.SetParent(uiRootRt, false);
        Stretch(tagsLayer.GetComponent<RectTransform>(), 0f, 0f);
        for (int i = 0; i < 3; i++)
        {
            Image bg = CityUiKit.CreateRoundedImage("SNpcTag_" + i, tagsLayer.transform, CityUiKit.AccentDanger, pill: true, raycastTarget: false);
            RectTransform rt = bg.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(126f, 22f);
            Text lbl = CityUiKit.CreateText("Lbl", bg.transform, "", 11, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(lbl.rectTransform, 6f, 0f);
            bg.gameObject.SetActive(false);
            npcTags.Add(new FloatingTagUi { RootRt = rt, Bg = bg, Label = lbl });
        }

        // Top-right unified Patrol & Gameplay Hint Bar (clean 2-row layout, zero text overlap, all 7 maps!)
        Image patrolCard = CityUiKit.CreateBorderedCard("UnifiedPatrolBar", uiRootRt, CityUiKit.CardBg, CityUiKit.BorderGold, 1.5f);
        patrolBarRt = patrolCard.rectTransform;
        patrolBarRt.anchorMin = new Vector2(1f, 1f);
        patrolBarRt.anchorMax = new Vector2(1f, 1f);
        patrolBarRt.pivot = new Vector2(1f, 1f);
        patrolBarRt.anchoredPosition = new Vector2(-18f, -18f);
        patrolBarRt.sizeDelta = new Vector2(548f, 0f);

        VerticalLayoutGroup pvlg = patrolCard.gameObject.AddComponent<VerticalLayoutGroup>();
        pvlg.padding = new RectOffset(14, 14, 10, 10);
        pvlg.spacing = 7f;
        pvlg.childControlWidth = true;
        pvlg.childControlHeight = true;
        pvlg.childForceExpandWidth = true;
        pvlg.childForceExpandHeight = false;
        patrolCard.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        Transform pFill = patrolCard.transform.Find("Fill");
        if (pFill != null) pFill.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

        patrolCountText = CityUiKit.CreateText(
            "CountTxt",
            patrolCard.transform,
            "★ TUẦN TRA · Đã cứu 0 ca  |  Esc: 7 Bản đồ  ·  M: Bản đồ  ·  F/E: Cứu hộ  ·  F1–F7",
            11,
            CityUiKit.TextGold,
            TextAnchor.MiddleCenter,
            FontStyle.Bold);
        patrolCountText.horizontalOverflow = HorizontalWrapMode.Wrap;
        LayoutElement ctLe = patrolCountText.gameObject.AddComponent<LayoutElement>();
        ctLe.minHeight = 20f;
        ctLe.preferredHeight = 20f;

        GameObject btnRow = new GameObject("ScenarioBtns", typeof(RectTransform));
        btnRow.transform.SetParent(patrolCard.transform, false);
        LayoutElement brLe = btnRow.AddComponent<LayoutElement>();
        brLe.minHeight = 26f;
        brLe.preferredHeight = 26f;

        HorizontalLayoutGroup bhlg = btnRow.AddComponent<HorizontalLayoutGroup>();
        bhlg.spacing = 5f;
        bhlg.childControlWidth = true;
        bhlg.childControlHeight = true;
        bhlg.childForceExpandWidth = true;

        AddQuickScenarioBtn(btnRow.transform, "Cháy", new Color(0.82f, 0.24f, 0.14f, 0.96f), () => StartScenarioNow(RescueScenarioKind.BuildingFire));
        AddQuickScenarioBtn(btnRow.transform, "Tai nạn", new Color(0.84f, 0.38f, 0.12f, 0.96f), () => StartScenarioNow(RescueScenarioKind.TrafficAccident));
        AddQuickScenarioBtn(btnRow.transform, "Trẻ lạc", new Color(0.82f, 0.56f, 0.10f, 0.96f), () => StartScenarioNow(RescueScenarioKind.LostChild));
        AddQuickScenarioBtn(btnRow.transform, "Điện", new Color(0.16f, 0.50f, 0.78f, 0.96f), () => StartScenarioNow(RescueScenarioKind.ElectricalHazard));
        AddQuickScenarioBtn(btnRow.transform, "Đuối nước", new Color(0.10f, 0.58f, 0.68f, 0.96f), () => StartScenarioNow(RescueScenarioKind.DrowningRescue));
        AddQuickScenarioBtn(btnRow.transform, "Ngập lụt", new Color(0.24f, 0.44f, 0.72f, 0.96f), () => StartScenarioNow(RescueScenarioKind.FloodEvacuation));
        AddQuickScenarioBtn(btnRow.transform, "Công trình", new Color(0.76f, 0.44f, 0.12f, 0.96f), () => StartScenarioNow(RescueScenarioKind.ConstructionTrapped));

        // Top-center active scenario alert pill (safe top margin so never clipped)
        Image alert = CityUiKit.CreateBorderedCard("ScenarioAlertBar", uiRootRt, CityUiKit.CardBg, CityUiKit.BorderGold, 1.5f, pill: true);
        topAlertRt = alert.rectTransform;
        topAlertRt.anchorMin = new Vector2(0.5f, 1f);
        topAlertRt.anchorMax = new Vector2(0.5f, 1f);
        topAlertRt.pivot = new Vector2(0.5f, 1f);
        topAlertRt.anchoredPosition = new Vector2(0f, -18f);
        topAlertRt.sizeDelta = new Vector2(468f, 50f);

        topAlertBadgeBg = CityUiKit.CreateRoundedImage("Badge", alert.transform, CityUiKit.AccentDanger, pill: true, raycastTarget: false);
        RectTransform brt = topAlertBadgeBg.rectTransform;
        brt.anchorMin = new Vector2(0f, 0.5f);
        brt.anchorMax = new Vector2(0f, 0.5f);
        brt.pivot = new Vector2(0f, 0.5f);
        brt.anchoredPosition = new Vector2(8f, 0f);
        brt.sizeDelta = new Vector2(102f, 30f);
        topAlertBadgeText = CityUiKit.CreateText("BadgeTxt", topAlertBadgeBg.transform, "", 11, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
        Stretch(topAlertBadgeText.rectTransform, 4f, 0f);

        topAlertMainText = CityUiKit.CreateText("MainTxt", alert.transform, "", 13, CityUiKit.TextGold, TextAnchor.MiddleLeft, FontStyle.Bold);
        RectTransform mrt = topAlertMainText.rectTransform;
        mrt.anchorMin = new Vector2(0f, 0.5f);
        mrt.anchorMax = new Vector2(1f, 1f);
        mrt.offsetMin = new Vector2(120f, 0f);
        mrt.offsetMax = new Vector2(-14f, -3f);

        topAlertSubText = CityUiKit.CreateText("SubTxt", alert.transform, "", 11, CityUiKit.TextMuted, TextAnchor.MiddleLeft);
        RectTransform srt = topAlertSubText.rectTransform;
        srt.anchorMin = new Vector2(0f, 0f);
        srt.anchorMax = new Vector2(1f, 0.5f);
        srt.offsetMin = new Vector2(120f, 3f);
        srt.offsetMax = new Vector2(-14f, 0f);
        topAlertRt.gameObject.SetActive(false);

        // Prompt pill + Electric shock warning pill
        Image prompt = CityUiKit.CreateBorderedCard("ScenarioPromptPill", uiRootRt, CityUiKit.AccentDanger, CityUiKit.BorderGold, 1.8f, pill: true);
        promptPillRt = prompt.rectTransform;
        promptPillRt.anchorMin = new Vector2(0.5f, 0f);
        promptPillRt.anchorMax = new Vector2(0.5f, 0f);
        promptPillRt.pivot = new Vector2(0.5f, 0f);
        promptPillRt.anchoredPosition = new Vector2(0f, 48f);
        promptPillRt.sizeDelta = new Vector2(340f, 38f);
        promptPillText = CityUiKit.CreateText("Txt", prompt.transform, "", 13, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
        Stretch(promptPillText.rectTransform, 14f, 0f);
        promptPillRt.gameObject.SetActive(false);

        Image shock = CityUiKit.CreateBorderedCard("ShockWarningPill", uiRootRt, new Color(0.68f, 0.14f, 0.08f, 0.95f), CityUiKit.BorderGold, 1.5f, pill: true);
        shockWarningPillRt = shock.rectTransform;
        shockWarningPillRt.anchorMin = new Vector2(0.5f, 0f);
        shockWarningPillRt.anchorMax = new Vector2(0.5f, 0f);
        shockWarningPillRt.pivot = new Vector2(0.5f, 0f);
        shockWarningPillRt.anchoredPosition = new Vector2(0f, 94f);
        shockWarningPillRt.sizeDelta = new Vector2(420f, 34f);
        shockWarningText = CityUiKit.CreateText("Txt", shock.transform, "NGUY HIỂM! Giữ khoảng cách an toàn (-5 An toàn)", 12, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
        Stretch(shockWarningText.rectTransform, 12f, 0f);
        shockWarningPillRt.gameObject.SetActive(false);

        BuildSideDecisionCard();
        BuildSummaryModal();
    }

    private static void AddQuickScenarioBtn(Transform parent, string label, Color color, UnityEngine.Events.UnityAction onClick)
    {
        Button btn = CityUiKit.CreateRoundedButton("Quick_" + label, parent, label, 10, color, Color.white, onClick, TextAnchor.MiddleCenter, pill: true);
        Text txt = btn.GetComponentInChildren<Text>();
        txt.rectTransform.offsetMin = new Vector2(2f, 0f);
        txt.rectTransform.offsetMax = new Vector2(-2f, 0f);
    }

    private void BuildSideDecisionCard()
    {
        Image card = CityUiKit.CreateBorderedCard("ScenarioDecisionCard", uiRootRt, CityUiKit.CardBgDeep, CityUiKit.BorderGold, 1.5f);
        decisionCardRt = card.rectTransform;
        decisionCardRt.anchorMin = new Vector2(1f, 0.5f);
        decisionCardRt.anchorMax = new Vector2(1f, 0.5f);
        decisionCardRt.pivot = new Vector2(1f, 0.5f);
        decisionCardRt.anchoredPosition = new Vector2(-16f, -10f);
        decisionCardRt.sizeDelta = new Vector2(382f, 0f);

        VerticalLayoutGroup vlg = card.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(14, 14, 14, 14);
        vlg.spacing = 8f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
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
        decisionFeedbackBg.gameObject.AddComponent<LayoutElement>().minHeight = 38f;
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
        summaryModal = CityUiKit.BuildMissionSummaryModal(uiRootRt, "Scenario", DismissSummaryAndResume);
    }

    private void PopulateSummaryUi()
    {
        if (currentMission == null || summaryModal == null) return;
        RescueScenarioDefinition def = currentMission.Definition;
        string mistake = currentMission.MistakeLessons.Count > 0 ? currentMission.MistakeLessons[0] : null;
        summaryModal.Populate(
            currentMission.Succeeded,
            totalCompletedScenarios,
            def.DisplayTitle,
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
            def.KnowledgeHeader,
            mistake,
            def.KnowledgeTips);
    }

    private void RefreshHud(bool fireActive)
    {
        if (uiRootRt == null) return;

        if (CityStartMenuSystem.IsMenuOpen)
        {
            if (patrolBarRt != null) patrolBarRt.gameObject.SetActive(false);
            if (topAlertRt != null) topAlertRt.gameObject.SetActive(false);
            if (promptPillRt != null) promptPillRt.gameObject.SetActive(false);
            if (shockWarningPillRt != null) shockWarningPillRt.gameObject.SetActive(false);
            if (decisionCardRt != null) decisionCardRt.gameObject.SetActive(false);
            summaryModal?.SetActive(false);
            return;
        }

        bool anyModal = BuildingFireSystem.IsModalUiOpen || IsModalUiOpen;
        bool showPatrol = phase == Phase.Idle && !fireActive && !anyModal;
        if (patrolBarRt != null)
        {
            patrolBarRt.gameObject.SetActive(showPatrol);
            if (showPatrol)
            {
                patrolCountText.text = hasPendingEntryScenario
                    ? "★ QUAN SÁT KHU VỰC · Đi bộ khám phá xung quanh (sự cố sắp phát sinh)  ·  [M] Bản đồ"
                    : $"★ TUẦN TRA · Đã cứu {totalCompletedScenarios} ca  |  Esc: 7 Bản đồ  ·  M: Bản đồ  ·  F/E: Cứu hộ  ·  F1–F7";
            }
        }

        bool showTop = phase != Phase.Idle && phase != Phase.Summary && currentMission != null;
        if (topAlertRt != null)
        {
            topAlertRt.gameObject.SetActive(showTop);
            if (showTop)
            {
                topAlertBadgeBg.color = ActiveIncident.HasActive ? ActiveIncident.BadgeColor : CityUiKit.AccentDanger;
                topAlertBadgeText.text = currentMission.Definition.ShortBadge;
                topAlertMainText.text = $"Còn {Mathf.CeilToInt(currentMission.TimeRemaining)}s  ·  An toàn {currentMission.SafetyScore}/30  ·  Xử lý {currentMission.DecisionScore}/30";
                topAlertSubText.text = phase == Phase.AwaitingPlayer
                    ? "Mở bản đồ [M] bấm vào điểm báo để dẫn đường tới hiện trường"
                    : (phase == Phase.Decision
                        ? "Chọn phương án xử lý ở bảng bên phải (1 / 2 / 3)"
                        : (waitingForParentReunion
                            ? (parentReunionCompleted
                                ? "✓ Phụ huynh đã nhận bé an toàn! Đang tổng kết nhiệm vụ..."
                                : "Đang chờ phụ huynh chạy qua mê cung tới nhận bé...")
                            : "Đang hoàn tất bàn giao hiện trường an toàn..."));
            }
        }

        if (promptPillRt != null)
        {
            bool showPrompt = phase == Phase.AwaitingPlayer && PlayerNearIncident() && currentMission != null;
            promptPillRt.gameObject.SetActive(showPrompt);
            if (showPrompt) promptPillText.text = currentMission.Definition.PromptText;
        }

        if (shockWarningPillRt != null)
        {
            bool showWarn = phase != Phase.Summary && Time.time < shockWarningUntil;
            shockWarningPillRt.gameObject.SetActive(showWarn);
            if (showWarn && shockWarningText != null && currentMission != null)
            {
                if (currentMission.Definition.Kind == RescueScenarioKind.FloodEvacuation)
                    shockWarningText.text = "NGUY HIỂM HỐ GA XOÁY NƯỚC! Tránh xa khu vực ngập sâu (-5 An toàn)";
                else if (currentMission.Definition.Kind == RescueScenarioKind.ConstructionTrapped)
                    shockWarningText.text = "NGUY HIỂM VẬT RƠI GIÀN GIÁO! Không đứng dưới dầm sập (-4 An toàn)";
                else
                    shockWarningText.text = "NGUY HIỂM ĐIỆN GIẬT! Giữ khoảng cách an toàn (-5 An toàn)";
            }
        }

        if (decisionCardRt != null)
        {
            bool showDec = phase == Phase.Decision && currentMission != null && currentMission.CurrentStep != null;
            decisionCardRt.gameObject.SetActive(showDec);
            if (showDec && lastRenderedDecisionStep != currentMission.CurrentStepIndex)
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
                    else decisionOptionButtons[i].gameObject.SetActive(false);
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

        summaryModal?.SetActive(phase == Phase.Summary);
    }

    private void UpdateFloatingNpcTags()
    {
        if (mainCamera == null || uiRootRt == null) return;
        bool hide = CityStartMenuSystem.IsMenuOpen || phase == Phase.Idle || phase == Phase.Summary || CityNavigationMap.IsFullMapOpen;
        Rect mapRect = CityNavigationMap.MapScreenRect;
        Rect topRect = CityUiKit.GetScreenRect(topAlertRt);
        Rect decRect = CityUiKit.GetScreenRect(decisionCardRt);
        Canvas canvas = CityUiKit.GetOrCreateCanvas();
        float scale = canvas != null && canvas.scaleFactor > 0.01f ? canvas.scaleFactor : 1f;

        for (int i = 0; i < npcTags.Count; i++)
        {
            FloatingTagUi tag = npcTags[i];
            if (hide || i >= scenarioNpcs.Count || scenarioNpcs[i] == null)
            {
                tag.RootRt.gameObject.SetActive(false);
                continue;
            }

            GameObject npc = scenarioNpcs[i];
            AccidentVictimBehaviour accPose = npc.GetComponent<AccidentVictimBehaviour>();
            float yOff = npc == childNpc ? 1.65f : (accPose != null && accPose.IsSitting ? 1.52f : 2.25f);
            Vector3 sp = mainCamera.WorldToScreenPoint(npc.transform.position + Vector3.up * yOff);
            if (sp.z <= 0.5f || sp.z > 55f || sp.x < 24f || sp.x > Screen.width - 24f || sp.y < 36f || sp.y > Screen.height - 24f)
            {
                tag.RootRt.gameObject.SetActive(false);
                continue;
            }

            Vector2 pt = new Vector2(sp.x, sp.y);
            if ((mapRect.width > 0f && ExpandRect(mapRect, 34f).Contains(pt))
                || (topRect.width > 0f && ExpandRect(topRect, 14f).Contains(pt))
                || (decRect.width > 0f && ExpandRect(decRect, 14f).Contains(pt)))
            {
                tag.RootRt.gameObject.SetActive(false);
                continue;
            }

            tag.RootRt.gameObject.SetActive(true);
            tag.RootRt.anchoredPosition = new Vector2(sp.x / scale, sp.y / scale);
            tag.Label.text = npcTagOverrides.TryGetValue(npc, out string txt) ? txt : "CỨU TÔI!";
            tag.Bg.color = npcTagColors.TryGetValue(npc, out Color col) ? col : CityUiKit.AccentDanger;
        }
    }

    private static Rect ExpandRect(Rect r, float pad) => new Rect(r.x - pad, r.y - pad, r.width + pad * 2f, r.height + pad * 2f);

    private static void Stretch(RectTransform rt, float padX, float padY)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(padX, padY);
        rt.offsetMax = new Vector2(-padX, -padY);
    }

    private void OnDestroy()
    {
        if (fireSystem != null) fireSystem.OnFireIncidentClosed -= HandleBuildingFireClosed;
        IsModalUiOpen = false;
        IsPointerOverUi = false;
        ActiveIncident = default;
        CleanupScenario();
        foreach (Material m in runtimeMaterials)
        {
            if (m != null) Destroy(m);
        }
        runtimeMaterials.Clear();
        if (scenarioRoot != null) Destroy(scenarioRoot.gameObject);
        if (uiRootRt != null) Destroy(uiRootRt.gameObject);
    }
}

/// <summary>
/// Realistic procedural poses for Traffic Accident victims using world-space two-bone aiming:
/// - SittingHurtLeg: sits on the asphalt clutching an injured bent knee/shin in pain.
/// - InspectingCar: stands close to the crashed car leaning forward worriedly to check the damage,
///   then turns smoothly to face the Player during conversation.
/// </summary>
internal sealed class AccidentVictimBehaviour : MonoBehaviour
{
    internal enum PoseKind { SittingHurtLeg, InspectingCar }

    private PoseKind poseKind;
    private Vector3 carFocusPosition;
    private Transform conversationTarget;
    private CharacterController controller;
    private Animator animator;
    private float verticalVelocity;
    private bool firstAidActive;
    private bool recovered;

    private Transform hips;
    private Transform spine;
    private Transform chest;
    private Transform head;
    private Transform leftUpLeg, leftLeg, leftFoot;
    private Transform rightUpLeg, rightLeg, rightFoot;
    private Transform leftArm, leftForeArm, leftHand;
    private Transform rightArm, rightForeArm, rightHand;

    internal bool IsSitting => poseKind == PoseKind.SittingHurtLeg;

    internal void Configure(PoseKind kind, Vector3 carWorldPos)
    {
        poseKind = kind;
        carFocusPosition = carWorldPos;
        firstAidActive = false;
        recovered = false;

        CityCharacterAppearance.SetExpression(gameObject, CityFaceEmotion.Distressed);

        controller = GetComponent<CharacterController>();
        animator = GetComponentInChildren<Animator>(true);
        if (animator != null)
        {
            animator.enabled = true;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.SetFloat("Hor", 0f);
            animator.SetFloat("Vert", 0f);
            animator.SetFloat("State", 0f);
            animator.SetBool("IsJump", false);
        }

        CacheBones();
    }

    internal void SetConversationTarget(Transform target) => conversationTarget = target;

    internal void SetFirstAidActive()
    {
        firstAidActive = true;
        CityCharacterAppearance.SetExpression(gameObject, CityFaceEmotion.Usual);
    }

    internal void SetRecovered()
    {
        recovered = true;
        CityCharacterAppearance.SetExpression(gameObject, CityFaceEmotion.Happy);
    }

    private void CacheBones()
    {
        if (animator != null && animator.isHuman)
        {
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            spine = animator.GetBoneTransform(HumanBodyBones.Spine);
            chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            head = animator.GetBoneTransform(HumanBodyBones.Head);
            leftUpLeg = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            leftLeg = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            rightUpLeg = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            rightLeg = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            leftArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            leftForeArm = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            rightArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            rightForeArm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        }

        if (hips != null) return;

        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            switch (t.name)
            {
                case "Hips": hips = t; break;
                case "Spine": spine = t; break;
                case "Spine1": chest = t; break;
                case "Head": head = t; break;
                case "LeftUpLeg": leftUpLeg = t; break;
                case "LeftLeg": leftLeg = t; break;
                case "LeftFoot": leftFoot = t; break;
                case "RightUpLeg": rightUpLeg = t; break;
                case "RightLeg": rightLeg = t; break;
                case "RightFoot": rightFoot = t; break;
                case "LeftArm": leftArm = t; break;
                case "LeftForeArm": leftForeArm = t; break;
                case "LeftHand": leftHand = t; break;
                case "RightArm": rightArm = t; break;
                case "RightForeArm": rightForeArm = t; break;
                case "RightHand": rightHand = t; break;
            }
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        // Keep animator strictly in calm idle — ZERO hopping/dancing!
        if (animator != null)
        {
            animator.SetFloat("Hor", 0f, 0.1f, dt);
            animator.SetFloat("Vert", 0f, 0.1f, dt);
            animator.SetFloat("State", 0f, 0.1f, dt);
            animator.SetBool("IsJump", false);
        }

        if (controller != null && controller.enabled)
        {
            verticalVelocity = controller.isGrounded ? -2f : verticalVelocity + Physics.gravity.y * dt;
            controller.Move(Vector3.up * (verticalVelocity * dt));
        }

        // Standing car inspector rotates cleanly to face the car when idle, or straight at the Player when talking!
        if (poseKind == PoseKind.InspectingCar)
        {
            Vector3 lookPos = conversationTarget != null ? conversationTarget.position : carFocusPosition;
            Vector3 dir = Vector3.ProjectOnPlane(lookPos - transform.position, Vector3.up);
            if (dir.sqrMagnitude > 0.001f)
            {
                float turnSpeed = conversationTarget != null ? 540f : 220f;
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation, Quaternion.LookRotation(dir.normalized, Vector3.up), turnSpeed * dt);
            }
        }
    }

    private void LateUpdate()
    {
        if (hips == null) return;

        if (poseKind == PoseKind.SittingHurtLeg)
        {
            ApplySittingHurtLegPose();
        }
        else
        {
            ApplyInspectingCarPose();
        }
    }

    private void ApplySittingHurtLegPose()
    {
        // 1. Seat pelvis naturally onto the asphalt
        hips.position -= Vector3.up * 0.60f;
        Vector3 hipsPos = hips.position;
        Vector3 fwd = transform.forward;
        Vector3 right = transform.right;

        // 2. Slight forward hunch with subtle pain breathing
        float painAmp = (firstAidActive || recovered) ? 0.6f : 2.2f;
        float wince = Mathf.Sin(Time.time * 3.6f) * painAmp;
        if (spine != null) spine.rotation = Quaternion.AngleAxis(12f + wince * 0.5f, right) * spine.rotation;
        if (chest != null) chest.rotation = Quaternion.AngleAxis(10f + wince * 0.5f, right) * chest.rotation;

        // 3. Support left leg stretched forward-left along the road
        Vector3 leftKnee = hipsPos + fwd * 0.42f - right * 0.24f + Vector3.up * 0.05f;
        Vector3 leftAnkle = hipsPos + fwd * 0.80f - right * 0.30f - Vector3.up * 0.08f;
        PoseTwoBone(leftUpLeg, leftLeg, leftFoot, leftKnee, leftAnkle);

        // 4. Injured right leg bent sharply upward (knee raised so victim clutches it in pain!)
        Vector3 rightKnee = hipsPos + fwd * 0.35f + right * 0.14f + Vector3.up * 0.36f;
        Vector3 rightAnkle = hipsPos + fwd * 0.58f + right * 0.13f - Vector3.up * 0.05f;
        PoseTwoBone(rightUpLeg, rightLeg, rightFoot, rightKnee, rightAnkle);

        // 5. Both arms reaching forward & gripping the injured knee/upper shin
        Vector3 hurtGrip = (rightLeg != null && rightFoot != null)
            ? Vector3.Lerp(rightLeg.position, rightFoot.position, 0.24f)
            : rightKnee;
        float shiver = (firstAidActive || recovered) ? 0f : Mathf.Sin(Time.time * 14f) * 0.008f;
        hurtGrip += right * shiver;

        Vector3 elbowL = hipsPos - right * 0.26f + Vector3.up * 0.22f + fwd * 0.18f;
        Vector3 elbowR = hipsPos + right * 0.28f + Vector3.up * 0.20f + fwd * 0.20f;
        PoseTwoBone(leftArm, leftForeArm, leftHand, elbowL, hurtGrip - right * 0.055f);
        PoseTwoBone(rightArm, rightForeArm, rightHand, elbowR, hurtGrip + right * 0.055f);

        // 6. Head looks down at hurt leg, or turns smoothly up toward Player when speaking!
        if (head != null)
        {
            if (conversationTarget != null)
            {
                Vector3 toPlayer = (conversationTarget.position + Vector3.up * 1.35f) - head.position;
                if (toPlayer.sqrMagnitude > 0.01f)
                {
                    Vector3 curFwd = head.TransformDirection(Vector3.forward);
                    Vector3 clampedDir = Vector3.RotateTowards(fwd, toPlayer.normalized, 65f * Mathf.Deg2Rad, 0f);
                    head.rotation = Quaternion.FromToRotation(curFwd, clampedDir.normalized) * head.rotation;
                }
            }
            else
            {
                head.rotation = Quaternion.AngleAxis(16f + wince * 0.6f, right) * head.rotation;
            }
        }
    }

    private void ApplyInspectingCarPose()
    {
        Vector3 fwd = transform.forward;
        Vector3 right = transform.right;
        bool talking = conversationTarget != null;

        if (!talking && !recovered)
        {
            // Lean slightly forward inspecting the crashed car & smoke
            if (spine != null) spine.rotation = Quaternion.AngleAxis(9f, right) * spine.rotation;
            if (chest != null) chest.rotation = Quaternion.AngleAxis(6f, right) * chest.rotation;

            // Right hand raised near chin/forehead (worried inspection), left hand on hip
            Vector3 shoulderOrigin = transform.position;
            Vector3 rElbow = shoulderOrigin + right * 0.34f + Vector3.up * 1.10f + fwd * 0.14f;
            Vector3 rHandTarget = shoulderOrigin + right * 0.10f + Vector3.up * 1.44f + fwd * 0.22f;
            PoseTwoBone(rightArm, rightForeArm, rightHand, rElbow, rHandTarget);

            Vector3 lElbow = shoulderOrigin - right * 0.34f + Vector3.up * 1.04f - fwd * 0.04f;
            Vector3 lHandTarget = shoulderOrigin - right * 0.20f + Vector3.up * 0.94f + fwd * 0.06f;
            PoseTwoBone(leftArm, leftForeArm, leftHand, lElbow, lHandTarget);

            // Subtle slow scanning glance toward the smoking car hood & injured victim
            if (head != null)
            {
                float scanYaw = Mathf.Sin(Time.time * 1.15f) * 14f;
                head.rotation = Quaternion.AngleAxis(scanYaw, Vector3.up)
                    * Quaternion.AngleAxis(10f, right)
                    * head.rotation;
            }
        }
        else if (talking && !recovered)
        {
            // Attentive worried gesture while talking face-to-face with Player
            Vector3 origin = transform.position;
            Vector3 rElbow = origin + right * 0.28f + Vector3.up * 1.02f + fwd * 0.12f;
            Vector3 rHandTarget = origin + right * 0.18f + Vector3.up * 1.08f + fwd * 0.32f;
            PoseTwoBone(rightArm, rightForeArm, rightHand, rElbow, rHandTarget);
        }
    }

    private static void PoseTwoBone(Transform upper, Transform mid, Transform end, Vector3 midTarget, Vector3 endTarget)
    {
        if (upper == null || mid == null) return;

        Vector3 curUpper = mid.position - upper.position;
        Vector3 wantUpper = midTarget - upper.position;
        if (curUpper.sqrMagnitude > 0.0001f && wantUpper.sqrMagnitude > 0.0001f)
        {
            upper.rotation = Quaternion.FromToRotation(curUpper.normalized, wantUpper.normalized) * upper.rotation;
        }

        if (end == null) return;
        Vector3 curMid = end.position - mid.position;
        Vector3 wantMid = endTarget - mid.position;
        if (curMid.sqrMagnitude > 0.0001f && wantMid.sqrMagnitude > 0.0001f)
        {
            mid.rotation = Quaternion.FromToRotation(curMid.normalized, wantMid.normalized) * mid.rotation;
        }
    }
}

/// <summary>
/// Drives realistic drowning swimmer arm-waving distress in water, then switches to holding the lifebuoy
/// while being pulled smoothly up onto the wooden pier.
/// </summary>
public sealed class DrowningSwimmerBehaviour : MonoBehaviour
{
    private Animator anim;
    private Transform leftArm, leftForeArm, leftHand;
    private Transform rightArm, rightForeArm, rightHand;
    private bool beingPulled;

    public void SetBeingPulled(bool pulling)
    {
        beingPulled = pulling;
    }

    private void Awake()
    {
        anim = GetComponentInChildren<Animator>(true);
        if (anim != null && anim.isHuman)
        {
            leftArm = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            leftForeArm = anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            leftHand = anim.GetBoneTransform(HumanBodyBones.LeftHand);
            rightArm = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            rightForeArm = anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
            rightHand = anim.GetBoneTransform(HumanBodyBones.RightHand);
        }
    }

    private void LateUpdate()
    {
        Vector3 o = transform.position;
        Vector3 f = transform.forward;
        Vector3 r = transform.right;

        if (!beingPulled)
        {
            // Frantic arm-waving above water surface calling for help!
            float wL = Mathf.Sin(Time.time * 7.2f);
            float wR = Mathf.Sin(Time.time * 7.2f + 1.9f);
            PoseTwoBone(leftArm, leftForeArm, leftHand,
                o - r * 0.42f + Vector3.up * (1.42f + wL * 0.14f) + f * 0.18f,
                o - r * 0.36f + Vector3.up * (1.76f + wL * 0.22f) + f * 0.28f);
            PoseTwoBone(rightArm, rightForeArm, rightHand,
                o + r * 0.42f + Vector3.up * (1.42f + wR * 0.14f) + f * 0.18f,
                o + r * 0.36f + Vector3.up * (1.76f + wR * 0.22f) + f * 0.28f);
        }
        else
        {
            // Both arms gripping the lifebuoy ring tightly in front while being pulled to shore!
            PoseTwoBone(leftArm, leftForeArm, leftHand,
                o - r * 0.32f + Vector3.up * 1.05f + f * 0.22f,
                o - r * 0.22f + Vector3.up * 0.96f + f * 0.42f);
            PoseTwoBone(rightArm, rightForeArm, rightHand,
                o + r * 0.32f + Vector3.up * 1.05f + f * 0.22f,
                o + r * 0.22f + Vector3.up * 0.96f + f * 0.42f);
        }
    }

    private static void PoseTwoBone(Transform upper, Transform mid, Transform end, Vector3 midTarget, Vector3 endTarget)
    {
        if (upper == null || mid == null) return;
        Vector3 curUpper = mid.position - upper.position;
        Vector3 wantUpper = midTarget - upper.position;
        if (curUpper.sqrMagnitude > 0.0001f && wantUpper.sqrMagnitude > 0.0001f)
            upper.rotation = Quaternion.FromToRotation(curUpper.normalized, wantUpper.normalized) * upper.rotation;
        if (end == null) return;
        Vector3 curMid = end.position - mid.position;
        Vector3 wantMid = endTarget - mid.position;
        if (curMid.sqrMagnitude > 0.0001f && wantMid.sqrMagnitude > 0.0001f)
            mid.rotation = Quaternion.FromToRotation(curMid.normalized, wantMid.normalized) * mid.rotation;
    }
}

/// <summary>
/// Animates the Player actively leaning back and pulling a rescue rope hand-over-hand using
/// world-space Quaternion two-bone IK while reeling in the drowning victim!
/// </summary>
public sealed class PlayerPullRopeBehaviour : MonoBehaviour
{
    private Transform ropeTarget;
    private Animator anim;
    private Transform spine, chest;
    private Transform leftArm, leftForeArm, leftHand;
    private Transform rightArm, rightForeArm, rightHand;

    public void Configure(Transform targetInWater)
    {
        ropeTarget = targetInWater;
        anim = GetComponentInChildren<Animator>(true);
        if (anim != null && anim.isHuman)
        {
            spine = anim.GetBoneTransform(HumanBodyBones.Spine);
            chest = anim.GetBoneTransform(HumanBodyBones.Chest);
            leftArm = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            leftForeArm = anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            leftHand = anim.GetBoneTransform(HumanBodyBones.LeftHand);
            rightArm = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            rightForeArm = anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
            rightHand = anim.GetBoneTransform(HumanBodyBones.RightHand);
        }
    }

    public Vector3 GetRopeGripWorldPos()
    {
        if (rightHand != null && leftHand != null)
            return (rightHand.position + leftHand.position) * 0.5f;
        return transform.position + Vector3.up * 1.08f + transform.forward * 0.48f;
    }

    private void LateUpdate()
    {
        if (ropeTarget != null)
        {
            Vector3 dir = Vector3.ProjectOnPlane(ropeTarget.position - transform.position, Vector3.up);
            if (dir.sqrMagnitude > 0.01f)
            {
                Quaternion want = Quaternion.LookRotation(dir.normalized, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, want, 480f * Time.deltaTime);
            }
        }

        Vector3 o = transform.position;
        Vector3 f = transform.forward;
        Vector3 r = transform.right;

        // Rhythmic hand-over-hand rope pulling cycle!
        float pullPhase = Time.time * 6.2f;
        float lean = -10f - Mathf.Sin(pullPhase) * 6f;
        if (spine != null) spine.rotation = Quaternion.AngleAxis(lean, r) * spine.rotation;
        if (chest != null) chest.rotation = Quaternion.AngleAxis(lean * 0.5f, r) * chest.rotation;

        float lReach = 0.42f + Mathf.Sin(pullPhase) * 0.24f;
        float rReach = 0.42f - Mathf.Sin(pullPhase) * 0.24f;
        float lLift = 1.06f + Mathf.Cos(pullPhase) * 0.08f;
        float rLift = 1.06f - Mathf.Cos(pullPhase) * 0.08f;

        PoseTwoBone(leftArm, leftForeArm, leftHand,
            o - r * 0.28f + Vector3.up * 1.02f + f * (lReach * 0.45f),
            o - r * 0.06f + Vector3.up * lLift + f * lReach);

        PoseTwoBone(rightArm, rightForeArm, rightHand,
            o + r * 0.28f + Vector3.up * 1.02f + f * (rReach * 0.45f),
            o + r * 0.06f + Vector3.up * rLift + f * rReach);
    }

    private static void PoseTwoBone(Transform upper, Transform mid, Transform end, Vector3 midTarget, Vector3 endTarget)
    {
        if (upper == null || mid == null) return;
        Vector3 curUpper = mid.position - upper.position;
        Vector3 wantUpper = midTarget - upper.position;
        if (curUpper.sqrMagnitude > 0.0001f && wantUpper.sqrMagnitude > 0.0001f)
            upper.rotation = Quaternion.FromToRotation(curUpper.normalized, wantUpper.normalized) * upper.rotation;
        if (end == null) return;
        Vector3 curMid = end.position - mid.position;
        Vector3 wantMid = endTarget - mid.position;
        if (curMid.sqrMagnitude > 0.0001f && wantMid.sqrMagnitude > 0.0001f)
            mid.rotation = Quaternion.FromToRotation(curMid.normalized, wantMid.normalized) * mid.rotation;
    }
}
