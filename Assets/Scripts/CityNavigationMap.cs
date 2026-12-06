using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class CityNavigationMap : MonoBehaviour
{
    public static bool IsPointerOverMap { get; private set; }
    public static bool IsFullMapOpen { get; private set; }
    public static Rect MapScreenRect { get; private set; }

    private const float CustomArrivalRadius = 3.5f;
    private const float BuildingHelpArrivalRadius = 10.5f;
    private const float BuildingCenterArrivalRadius = 18.5f;

    private Transform player;
    private Camera mainCamera;
    private BuildingFireSystem fireSystem;

    private Camera minimapCamera;
    private RenderTexture minimapTexture;
    private Vector2 mapCenter = Vector2.zero;
    private float mapHalfExtent = 78f;
    private Vector2 defaultMapCenter = Vector2.zero;
    private float defaultMapHalfExtent = 78f;
    private bool hideCityBuildingPins;

    private bool isMapVisible = true;
    private bool isExpanded;

    private bool hasDestination;
    private Vector3 destinationDisplayPos;
    private Vector3 destinationNavPos;
    private string destinationLabel = string.Empty;
    private int destinationBuildingId;
    private float arrivalNoticeUntil;
    private string arrivalNoticeText = string.Empty;

    // 3D world guide visuals
    private GameObject guideArrowRoot;
    private GameObject targetBeaconRoot;
    private Mesh arrowMesh;
    private Mesh beaconRingMesh;
    private Material arrowMaterial;
    private Material beaconMaterial;
    private Material beaconPillarMaterial;

    // uGUI elements
    private RectTransform mapCardRt;
    private RectTransform mapViewportRt;
    private Text mapHeaderText;
    private Text expandBtnLabel;
    private Button collapsedToggleBtn;
    private Text collapsedToggleLabel;
    private Image collapsedToggleBg;

    private RectTransform navPillRt;
    private Text navPillText;
    private Button navCancelBtn;
    private Image navPillBorder;
    private Image navPillFill;

    private RectTransform playerDotRt;
    private RectTransform playerFacingRt;
    private RectTransform destDotRt;
    private RectTransform destPulseRt;
    private RectTransform routeLineRt;

    private sealed class BuildingPinUi
    {
        public int SiteIndex;
        public RectTransform RootRt;
        public Button Button;
        public Image Bg;
        public Text Label;
        public RectTransform FireRingRt;
    }

    private readonly List<BuildingPinUi> buildingPins = new List<BuildingPinUi>();
    private BuildingPinUi externalIncidentPin;

    internal void Configure(Transform playerTransform, Camera worldCamera, BuildingFireSystem buildingFireSystem)
    {
        player = playerTransform;
        mainCamera = worldCamera;
        fireSystem = buildingFireSystem;

        ComputeMapBounds();
        SetupMinimapCamera();
        CreateGuideVisuals();
        BuildMapUi();
    }

    private void Update()
    {
        bool hiddenBySummary = CityStartMenuSystem.IsMenuOpen
            || BuildingFireSystem.IsModalUiOpen
            || CityCommunityRescueSystem.IsModalUiOpen;
        if (hiddenBySummary)
        {
            IsPointerOverMap = false;
            IsFullMapOpen = false;
            MapScreenRect = Rect.zero;
            if (minimapCamera != null) minimapCamera.enabled = false;
            SetMapUiVisibility(false);
            if (navPillRt != null) navPillRt.gameObject.SetActive(false);
            return;
        }

        if (Input.GetKeyDown(KeyCode.M))
        {
            isMapVisible = !isMapVisible;
            if (!isMapVisible) isExpanded = false;
            ApplyMapLayout();
        }

        if (isExpanded && Input.GetKeyDown(KeyCode.Escape))
        {
            isExpanded = false;
            ApplyMapLayout();
        }

        IsFullMapOpen = isMapVisible && isExpanded;

        if (minimapCamera != null)
        {
            minimapCamera.enabled = isMapVisible;
        }

        SetMapUiVisibility(true);
        UpdatePointerState();
        UpdateNavigationState();
        UpdateMapMarkers();
        UpdateNavBanner();
    }

    private void LateUpdate()
    {
        UpdateGuideVisuals();
    }

    private void ComputeMapBounds()
    {
        Vector2 min = new Vector2(-62f, -74f);
        Vector2 max = new Vector2(62f, 74f);

        if (fireSystem != null)
        {
            for (int i = 0; i < fireSystem.SiteCount; i++)
            {
                if (!fireSystem.TryGetSiteInfo(i, out BuildingFireSystem.BuildingSiteInfo info)) continue;
                ExpandBounds(ref min, ref max, info.BuildingPosition, 20f);
                ExpandBounds(ref min, ref max, info.HelpPoint, 12f);
            }
        }

        if (player != null)
        {
            ExpandBounds(ref min, ref max, player.position, 15f);
        }

        mapCenter = (min + max) * 0.5f;
        float spanX = max.x - min.x;
        float spanZ = max.y - min.y;
        mapHalfExtent = Mathf.Max(65f, Mathf.Max(spanX, spanZ) * 0.5f + 6f);
        defaultMapCenter = mapCenter;
        defaultMapHalfExtent = mapHalfExtent;
    }

    public void SetCustomMapView(Vector2 center, float halfExtent, bool hideBuildingPins, Color? bgColor = null)
    {
        mapCenter = center;
        mapHalfExtent = Mathf.Max(18f, halfExtent);
        hideCityBuildingPins = hideBuildingPins;
        hasDestination = false;

        if (minimapCamera != null)
        {
            minimapCamera.transform.position = new Vector3(mapCenter.x, 150f, mapCenter.y);
            minimapCamera.orthographicSize = mapHalfExtent;
            if (bgColor.HasValue) minimapCamera.backgroundColor = bgColor.Value;
        }
    }

    public void ResetToCityMapView()
    {
        mapCenter = defaultMapCenter;
        mapHalfExtent = defaultMapHalfExtent;
        hideCityBuildingPins = false;
        hasDestination = false;

        if (minimapCamera != null)
        {
            minimapCamera.transform.position = new Vector3(mapCenter.x, 150f, mapCenter.y);
            minimapCamera.orthographicSize = mapHalfExtent;
            minimapCamera.backgroundColor = new Color(0.14f, 0.2f, 0.27f, 1f);
        }
    }

    private static void ExpandBounds(ref Vector2 min, ref Vector2 max, Vector3 point, float margin)
    {
        min.x = Mathf.Min(min.x, point.x - margin);
        min.y = Mathf.Min(min.y, point.z - margin);
        max.x = Mathf.Max(max.x, point.x + margin);
        max.y = Mathf.Max(max.y, point.z + margin);
    }

    private void SetupMinimapCamera()
    {
        if (minimapCamera != null) return;

        minimapTexture = new RenderTexture(512, 512, 16, RenderTextureFormat.ARGB32)
        {
            name = "CityMinimapRT",
            filterMode = FilterMode.Bilinear
        };
        minimapTexture.Create();

        GameObject camObj = new GameObject("CityMinimapCamera");
        camObj.transform.SetParent(transform, false);
        camObj.transform.position = new Vector3(mapCenter.x, 150f, mapCenter.y);
        camObj.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

        minimapCamera = camObj.AddComponent<Camera>();
        minimapCamera.orthographic = true;
        minimapCamera.orthographicSize = mapHalfExtent;
        minimapCamera.nearClipPlane = 1f;
        minimapCamera.farClipPlane = 260f;
        minimapCamera.depth = -10f;
        minimapCamera.clearFlags = CameraClearFlags.SolidColor;
        minimapCamera.backgroundColor = new Color(0.14f, 0.2f, 0.27f, 1f);
        minimapCamera.allowHDR = false;
        minimapCamera.allowMSAA = false;
        minimapCamera.targetTexture = minimapTexture;

        int ignoreLayer = LayerMask.NameToLayer("Ignore Raycast");
        minimapCamera.cullingMask = ignoreLayer >= 0 ? ~(1 << ignoreLayer) : ~0;
        minimapCamera.enabled = isMapVisible;
    }

    private void BuildMapUi()
    {
        if (mapCardRt != null) return;
        Canvas canvas = CityUiKit.GetOrCreateCanvas();

        // 1. Main rounded minimap card (top-left compact or center expanded)
        Image card = CityUiKit.CreateBorderedCard("MinimapCard", canvas.transform, CityUiKit.CardBg, CityUiKit.BorderBlue, 1.5f);
        mapCardRt = card.rectTransform;

        // Header bar
        GameObject header = new GameObject("Header", typeof(RectTransform));
        header.transform.SetParent(mapCardRt, false);
        RectTransform headerRt = header.GetComponent<RectTransform>();
        headerRt.anchorMin = new Vector2(0f, 1f);
        headerRt.anchorMax = new Vector2(1f, 1f);
        headerRt.pivot = new Vector2(0.5f, 1f);
        headerRt.anchoredPosition = new Vector2(0f, -6f);
        headerRt.sizeDelta = new Vector2(-16f, 22f);

        mapHeaderText = CityUiKit.CreateText("Title", header.transform, "BẢN ĐỒ  [M]", 12, CityUiKit.TextPrimary, TextAnchor.MiddleLeft, FontStyle.Bold);
        RectTransform titleRt = mapHeaderText.rectTransform;
        titleRt.anchorMin = new Vector2(0f, 0f);
        titleRt.anchorMax = new Vector2(1f, 1f);
        titleRt.offsetMin = new Vector2(2f, 0f);
        titleRt.offsetMax = new Vector2(-50f, 0f);

        Button expandBtn = CityUiKit.CreateRoundedButton(
            "ExpandBtn", header.transform, "+", 13, CityUiKit.SubCardBg, CityUiKit.TextPrimary,
            () => { isExpanded = !isExpanded; ApplyMapLayout(); }, TextAnchor.MiddleCenter);
        RectTransform expRt = expandBtn.GetComponent<RectTransform>();
        expRt.anchorMin = new Vector2(1f, 0.5f);
        expRt.anchorMax = new Vector2(1f, 0.5f);
        expRt.pivot = new Vector2(1f, 0.5f);
        expRt.anchoredPosition = new Vector2(-24f, 0f);
        expRt.sizeDelta = new Vector2(22f, 20f);
        expandBtnLabel = expandBtn.GetComponentInChildren<Text>();
        expandBtnLabel.rectTransform.offsetMin = Vector2.zero;
        expandBtnLabel.rectTransform.offsetMax = Vector2.zero;

        Button closeBtn = CityUiKit.CreateRoundedButton(
            "CloseBtn", header.transform, "×", 14, new Color(0.32f, 0.14f, 0.16f, 0.9f), CityUiKit.TextPrimary,
            () => { isMapVisible = false; isExpanded = false; ApplyMapLayout(); }, TextAnchor.MiddleCenter);
        RectTransform closeRt = closeBtn.GetComponent<RectTransform>();
        closeRt.anchorMin = new Vector2(1f, 0.5f);
        closeRt.anchorMax = new Vector2(1f, 0.5f);
        closeRt.pivot = new Vector2(1f, 0.5f);
        closeRt.anchoredPosition = Vector2.zero;
        closeRt.sizeDelta = new Vector2(22f, 20f);
        Text closeLbl = closeBtn.GetComponentInChildren<Text>();
        closeLbl.rectTransform.offsetMin = Vector2.zero;
        closeLbl.rectTransform.offsetMax = Vector2.zero;

        // Rounded masked map viewport
        Image maskContainer = CityUiKit.CreateRoundedImage("MapViewportMask", mapCardRt, Color.white, false, true);
        maskContainer.gameObject.AddComponent<Mask>().showMaskGraphic = false;
        mapViewportRt = maskContainer.rectTransform;
        mapViewportRt.anchorMin = new Vector2(0f, 0f);
        mapViewportRt.anchorMax = new Vector2(1f, 1f);
        mapViewportRt.offsetMin = new Vector2(8f, 24f);
        mapViewportRt.offsetMax = new Vector2(-8f, -32f);

        MapClickReceiver clicker = maskContainer.gameObject.AddComponent<MapClickReceiver>();
        clicker.Init(OnMapSurfaceClicked);

        GameObject rawObj = new GameObject("MapTexture", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
        rawObj.transform.SetParent(mapViewportRt, false);
        RawImage rawImg = rawObj.GetComponent<RawImage>();
        rawImg.texture = minimapTexture;
        rawImg.raycastTarget = false;
        RectTransform rawRt = rawImg.rectTransform;
        rawRt.anchorMin = Vector2.zero;
        rawRt.anchorMax = Vector2.one;
        rawRt.offsetMin = Vector2.zero;
        rawRt.offsetMax = Vector2.zero;

        // Route line between player & destination
        Image lineImg = CityUiKit.CreateRoundedImage("RouteLine", mapViewportRt, new Color(1f, 0.36f, 0.24f, 0.88f), pill: true, raycastTarget: false);
        routeLineRt = lineImg.rectTransform;
        routeLineRt.anchorMin = Vector2.zero;
        routeLineRt.anchorMax = Vector2.zero;
        routeLineRt.pivot = new Vector2(0f, 0.5f);
        routeLineRt.gameObject.SetActive(false);

        // Building pins (T1, T2, T3)
        if (fireSystem != null)
        {
            for (int i = 0; i < fireSystem.SiteCount; i++)
            {
                int idx = i;
                GameObject pinRoot = new GameObject("BuildingPin_" + (i + 1), typeof(RectTransform));
                pinRoot.transform.SetParent(mapViewportRt, false);
                RectTransform pinRt = pinRoot.GetComponent<RectTransform>();
                pinRt.anchorMin = Vector2.zero;
                pinRt.anchorMax = Vector2.zero;
                pinRt.pivot = new Vector2(0.5f, 0.5f);
                pinRt.sizeDelta = new Vector2(36f, 18f);

                Image ring = CreateCircleImage("FireRing", pinRoot.transform, new Color(1f, 0.45f, 0.1f, 0.92f), true);
                ring.rectTransform.sizeDelta = new Vector2(28f, 28f);
                ring.gameObject.SetActive(false);

                Button btn = CityUiKit.CreateRoundedButton(
                    "Badge", pinRoot.transform, "T" + (i + 1), 11,
                    new Color(0.12f, 0.18f, 0.28f, 0.92f), CityUiKit.TextPrimary,
                    () => SelectSiteByIndex(idx), TextAnchor.MiddleCenter, pill: true);
                RectTransform btnRt = btn.GetComponent<RectTransform>();
                btnRt.anchorMin = Vector2.zero;
                btnRt.anchorMax = Vector2.one;
                btnRt.offsetMin = Vector2.zero;
                btnRt.offsetMax = Vector2.zero;

                Text pinLbl = btn.GetComponentInChildren<Text>();
                pinLbl.rectTransform.offsetMin = new Vector2(2f, 0f);
                pinLbl.rectTransform.offsetMax = new Vector2(-2f, 0f);
                pinLbl.horizontalOverflow = HorizontalWrapMode.Overflow;

                buildingPins.Add(new BuildingPinUi
                {
                    SiteIndex = idx,
                    RootRt = pinRt,
                    Button = btn,
                    Bg = btn.GetComponent<Image>(),
                    Label = pinLbl,
                    FireRingRt = ring.rectTransform
                });
            }
        }

        // Dynamic pin for community scenarios (Traffic Accident, Lost Child, Electrical Hazard)
        {
            GameObject extRoot = new GameObject("ExternalIncidentPin", typeof(RectTransform));
            extRoot.transform.SetParent(mapViewportRt, false);
            RectTransform extRt = extRoot.GetComponent<RectTransform>();
            extRt.anchorMin = Vector2.zero;
            extRt.anchorMax = Vector2.zero;
            extRt.pivot = new Vector2(0.5f, 0.5f);
            extRt.sizeDelta = new Vector2(64f, 18f);

            Image extRing = CreateCircleImage("IncidentRing", extRoot.transform, new Color(1f, 0.55f, 0.1f, 0.95f), true);
            extRing.rectTransform.sizeDelta = new Vector2(28f, 28f);

            Button extBtn = CityUiKit.CreateRoundedButton(
                "Badge", extRoot.transform, "! SỰ CỐ", 10,
                CityUiKit.AccentDanger, CityUiKit.TextPrimary,
                SelectExternalIncident, TextAnchor.MiddleCenter, pill: true);
            RectTransform eBtnRt = extBtn.GetComponent<RectTransform>();
            eBtnRt.anchorMin = Vector2.zero;
            eBtnRt.anchorMax = Vector2.one;
            eBtnRt.offsetMin = Vector2.zero;
            eBtnRt.offsetMax = Vector2.zero;
            Text extLbl = extBtn.GetComponentInChildren<Text>();
            extLbl.rectTransform.offsetMin = new Vector2(3f, 0f);
            extLbl.rectTransform.offsetMax = new Vector2(-3f, 0f);
            extLbl.horizontalOverflow = HorizontalWrapMode.Overflow;

            externalIncidentPin = new BuildingPinUi
            {
                SiteIndex = -1,
                RootRt = extRt,
                Button = extBtn,
                Bg = extBtn.GetComponent<Image>(),
                Label = extLbl,
                FireRingRt = extRing.rectTransform
            };
            extRoot.SetActive(false);
        }

        // Destination red dot + pulse ring
        Image destPulse = CreateCircleImage("DestPulse", mapViewportRt, new Color(1f, 0.25f, 0.2f, 0.85f), true);
        destPulseRt = destPulse.rectTransform;
        destPulseRt.anchorMin = Vector2.zero;
        destPulseRt.anchorMax = Vector2.zero;
        destPulseRt.sizeDelta = new Vector2(22f, 22f);
        destPulseRt.gameObject.SetActive(false);

        Image destWhite = CreateCircleImage("DestDot", mapViewportRt, Color.white, false);
        destDotRt = destWhite.rectTransform;
        destDotRt.anchorMin = Vector2.zero;
        destDotRt.anchorMax = Vector2.zero;
        destDotRt.sizeDelta = new Vector2(13f, 13f);
        Image destInner = CreateCircleImage("Inner", destWhite.transform, new Color(0.95f, 0.14f, 0.14f, 1f), false);
        destInner.rectTransform.sizeDelta = new Vector2(9f, 9f);
        destDotRt.gameObject.SetActive(false);

        // Player blue dot + facing tip
        Image faceTip = CreateCircleImage("PlayerFacing", mapViewportRt, new Color(0.55f, 0.86f, 1f, 0.95f), false);
        playerFacingRt = faceTip.rectTransform;
        playerFacingRt.anchorMin = Vector2.zero;
        playerFacingRt.anchorMax = Vector2.zero;
        playerFacingRt.sizeDelta = new Vector2(6f, 6f);

        Image playerWhite = CreateCircleImage("PlayerDot", mapViewportRt, Color.white, false);
        playerDotRt = playerWhite.rectTransform;
        playerDotRt.anchorMin = Vector2.zero;
        playerDotRt.anchorMax = Vector2.zero;
        playerDotRt.sizeDelta = new Vector2(13f, 13f);
        Image playerInner = CreateCircleImage("Inner", playerWhite.transform, new Color(0.12f, 0.56f, 1f, 1f), false);
        playerInner.rectTransform.sizeDelta = new Vector2(9f, 9f);

        // Slim legend footer
        GameObject legend = new GameObject("Legend", typeof(RectTransform));
        legend.transform.SetParent(mapCardRt, false);
        RectTransform legRt = legend.GetComponent<RectTransform>();
        legRt.anchorMin = new Vector2(0f, 0f);
        legRt.anchorMax = new Vector2(1f, 0f);
        legRt.pivot = new Vector2(0.5f, 0f);
        legRt.anchoredPosition = new Vector2(0f, 4f);
        legRt.sizeDelta = new Vector2(-16f, 18f);

        HorizontalLayoutGroup hlg = legend.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 6f;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = false;
        hlg.childControlHeight = false;

        AddLegendItem(legend.transform, new Color(0.12f, 0.56f, 1f, 1f), "Bạn");
        AddLegendItem(legend.transform, new Color(0.95f, 0.14f, 0.14f, 1f), "Đích");

        // 2. Collapsed compact pill button (when user presses M to close map)
        collapsedToggleBtn = CityUiKit.CreateRoundedButton(
            "CollapsedMapBtn", canvas.transform, "[M] Bản đồ", 12,
            CityUiKit.CardBg, CityUiKit.TextPrimary,
            () => { isMapVisible = true; ApplyMapLayout(); },
            TextAnchor.MiddleCenter, pill: true);
        RectTransform colRt = collapsedToggleBtn.GetComponent<RectTransform>();
        colRt.anchorMin = new Vector2(0f, 1f);
        colRt.anchorMax = new Vector2(0f, 1f);
        colRt.pivot = new Vector2(0f, 1f);
        colRt.anchoredPosition = new Vector2(14f, -14f);
        colRt.sizeDelta = new Vector2(118f, 30f);
        collapsedToggleBg = collapsedToggleBtn.GetComponent<Image>();
        collapsedToggleLabel = collapsedToggleBtn.GetComponentInChildren<Text>();

        // 3. Slim navigation distance pill (below top status bar)
        navPillBorder = CityUiKit.CreateBorderedCard("NavBannerPill", canvas.transform, CityUiKit.CardBg, CityUiKit.BorderDanger, 1.2f, pill: true);
        navPillRt = navPillBorder.rectTransform;
        navPillRt.anchorMin = new Vector2(0.5f, 1f);
        navPillRt.anchorMax = new Vector2(0.5f, 1f);
        navPillRt.pivot = new Vector2(0.5f, 1f);
        navPillRt.anchoredPosition = new Vector2(0f, -66f);
        navPillRt.sizeDelta = new Vector2(236f, 28f);
        navPillFill = navPillBorder.transform.Find("Fill").GetComponent<Image>();

        navPillText = CityUiKit.CreateText("Text", navPillBorder.transform, "", 12, CityUiKit.TextPrimary, TextAnchor.MiddleCenter, FontStyle.Bold);
        RectTransform ntRt = navPillText.rectTransform;
        ntRt.anchorMin = Vector2.zero;
        ntRt.anchorMax = Vector2.one;
        ntRt.offsetMin = new Vector2(12f, 0f);
        ntRt.offsetMax = new Vector2(-34f, 0f);

        navCancelBtn = CityUiKit.CreateRoundedButton(
            "CancelNavBtn", navPillBorder.transform, "×", 13,
            new Color(0.32f, 0.14f, 0.16f, 0.9f), CityUiKit.TextPrimary,
            ClearDestination, TextAnchor.MiddleCenter, pill: true);
        RectTransform ncRt = navCancelBtn.GetComponent<RectTransform>();
        ncRt.anchorMin = new Vector2(1f, 0.5f);
        ncRt.anchorMax = new Vector2(1f, 0.5f);
        ncRt.pivot = new Vector2(1f, 0.5f);
        ncRt.anchoredPosition = new Vector2(-5f, 0f);
        ncRt.sizeDelta = new Vector2(22f, 20f);
        navPillRt.gameObject.SetActive(false);

        ApplyMapLayout();
    }

    private static Image CreateCircleImage(string name, Transform parent, Color color, bool hollow)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        Image img = go.GetComponent<Image>();
        img.sprite = hollow ? CityUiKit.GetRingSprite() : CityUiKit.GetCircleSprite();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static void AddLegendItem(Transform parent, Color dotColor, string text)
    {
        GameObject item = new GameObject("Leg_" + text, typeof(RectTransform));
        item.transform.SetParent(parent, false);
        RectTransform rt = item.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(54f, 16f);

        Image dot = CreateCircleImage("Dot", item.transform, dotColor, false);
        RectTransform drt = dot.rectTransform;
        drt.anchorMin = new Vector2(0f, 0.5f);
        drt.anchorMax = new Vector2(0f, 0.5f);
        drt.pivot = new Vector2(0f, 0.5f);
        drt.anchoredPosition = Vector2.zero;
        drt.sizeDelta = new Vector2(8f, 8f);

        Text lbl = CityUiKit.CreateText("Lbl", item.transform, text, 11, CityUiKit.TextMuted, TextAnchor.MiddleLeft);
        RectTransform lrt = lbl.rectTransform;
        lrt.anchorMin = Vector2.zero;
        lrt.anchorMax = Vector2.one;
        lrt.offsetMin = new Vector2(12f, 0f);
        lrt.offsetMax = Vector2.zero;
    }

    private void ApplyMapLayout()
    {
        if (mapCardRt == null) return;

        if (isExpanded)
        {
            mapCardRt.anchorMin = new Vector2(0.5f, 0.5f);
            mapCardRt.anchorMax = new Vector2(0.5f, 0.5f);
            mapCardRt.pivot = new Vector2(0.5f, 0.5f);
            mapCardRt.anchoredPosition = Vector2.zero;
            mapCardRt.sizeDelta = new Vector2(460f, 504f);
            if (mapHeaderText != null) mapHeaderText.text = "BẢN ĐỒ THÀNH PHỐ  [M]  ·  Bấm để chọn điểm đến";
            if (expandBtnLabel != null) expandBtnLabel.text = "−";
        }
        else
        {
            mapCardRt.anchorMin = new Vector2(0f, 1f);
            mapCardRt.anchorMax = new Vector2(0f, 1f);
            mapCardRt.pivot = new Vector2(0f, 1f);
            mapCardRt.anchoredPosition = new Vector2(14f, -14f);
            mapCardRt.sizeDelta = new Vector2(174f, 212f);
            if (mapHeaderText != null) mapHeaderText.text = "BẢN ĐỒ [M]";
            if (expandBtnLabel != null) expandBtnLabel.text = "+";
        }
    }

    private void SetMapUiVisibility(bool allowed)
    {
        if (mapCardRt != null) mapCardRt.gameObject.SetActive(allowed && isMapVisible);
        if (collapsedToggleBtn != null)
        {
            bool showCollapsed = allowed && !isMapVisible;
            collapsedToggleBtn.gameObject.SetActive(showCollapsed);
            if (showCollapsed)
            {
                bool hasFire = fireSystem != null && fireSystem.ActiveIncidentId > 0;
                var ext = CityCommunityRescueSystem.ActiveIncident;
                if (hasFire)
                {
                    collapsedToggleLabel.text = $"[M] Cháy Tòa {fireSystem.ActiveIncidentId}!";
                }
                else if (ext.HasActive)
                {
                    collapsedToggleLabel.text = $"[M] {ext.MapBadge}";
                }
                else
                {
                    collapsedToggleLabel.text = "[M] Bản đồ";
                }

                ColorBlock cb = collapsedToggleBtn.colors;
                cb.normalColor = hasFire ? CityUiKit.AccentDanger : (ext.HasActive ? ext.BadgeColor : CityUiKit.CardBg);
                collapsedToggleBtn.colors = cb;
            }
        }
    }

    private void UpdatePointerState()
    {
        RectTransform activeRect = isMapVisible ? mapCardRt : (collapsedToggleBtn != null ? collapsedToggleBtn.GetComponent<RectTransform>() : null);
        IsPointerOverMap = CityUiKit.IsPointerOverRect(activeRect) || CityUiKit.IsPointerOverRect(navPillRt);
        MapScreenRect = CityUiKit.GetScreenRect(activeRect);
    }

    private void SelectSiteByIndex(int index)
    {
        if (fireSystem == null) return;
        if (fireSystem.TryGetSiteInfo(index, out BuildingFireSystem.BuildingSiteInfo info))
        {
            SetBuildingDestination(info);
        }
    }

    private void SelectExternalIncident()
    {
        var ext = CityCommunityRescueSystem.ActiveIncident;
        if (!ext.HasActive) return;
        hasDestination = true;
        destinationBuildingId = 0;
        destinationDisplayPos = ext.Position;
        destinationNavPos = ext.Position;
        destinationLabel = ext.NavLabel;
        arrivalNoticeUntil = 0f;
    }

    private void OnMapSurfaceClicked(PointerEventData eventData)
    {
        if (mapViewportRt == null) return;

        if (eventData.button == PointerEventData.InputButton.Right)
        {
            if (hasDestination) ClearDestination();
            return;
        }

        if (eventData.button != PointerEventData.InputButton.Left) return;

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                mapViewportRt, eventData.position, eventData.pressEventCamera, out Vector2 localPt))
        {
            return;
        }

        Rect r = mapViewportRt.rect;
        float u = Mathf.Clamp01((localPt.x - r.xMin) / r.width);
        float v = Mathf.Clamp01((localPt.y - r.yMin) / r.height);

        // Snap to building if clicked close to one
        if (fireSystem != null)
        {
            float snapRadiusUv = isExpanded ? 0.08f : 0.11f;
            float bestDist = snapRadiusUv;
            bool found = false;
            BuildingFireSystem.BuildingSiteInfo bestInfo = default;

            for (int i = 0; i < fireSystem.SiteCount; i++)
            {
                if (!fireSystem.TryGetSiteInfo(i, out BuildingFireSystem.BuildingSiteInfo info)) continue;
                Vector2 bUv = WorldToUv(info.BuildingPosition);
                float d = Vector2.Distance(new Vector2(u, v), bUv);
                if (d <= bestDist)
                {
                    bestDist = d;
                    bestInfo = info;
                    found = true;
                }
            }

            if (found)
            {
                SetBuildingDestination(bestInfo);
                return;
            }
        }

        Vector3 worldPos = UvToWorld(u, v);
        SetCustomDestination(worldPos);
    }

    private void UpdateMapMarkers()
    {
        if (!isMapVisible || mapViewportRt == null || player == null) return;

        Rect r = mapViewportRt.rect;
        Vector2 playerPx = UvToViewportPos(WorldToUv(player.position), r);

        if (playerDotRt != null)
        {
            playerDotRt.anchoredPosition = playerPx;
        }

        if (playerFacingRt != null)
        {
            Vector3 fwd = Vector3.ProjectOnPlane(player.forward, Vector3.up);
            if (fwd.sqrMagnitude > 0.001f)
            {
                fwd.Normalize();
                playerFacingRt.anchoredPosition = playerPx + new Vector2(fwd.x, fwd.z) * (isExpanded ? 11f : 8f);
                playerFacingRt.gameObject.SetActive(true);
            }
        }

        if (hasDestination)
        {
            Vector2 destPx = UvToViewportPos(WorldToUv(destinationDisplayPos), r);
            if (destDotRt != null)
            {
                destDotRt.gameObject.SetActive(true);
                destDotRt.anchoredPosition = destPx;
            }
            if (destPulseRt != null)
            {
                destPulseRt.gameObject.SetActive(true);
                destPulseRt.anchoredPosition = destPx;
                float size = (isExpanded ? 24f : 18f) + Mathf.Sin(Time.time * 6f) * 5f;
                destPulseRt.sizeDelta = new Vector2(size, size);
            }
            if (routeLineRt != null)
            {
                Vector2 delta = destPx - playerPx;
                float len = delta.magnitude;
                if (len > 4f)
                {
                    routeLineRt.gameObject.SetActive(true);
                    routeLineRt.anchoredPosition = playerPx;
                    routeLineRt.sizeDelta = new Vector2(len, isExpanded ? 3f : 2f);
                    float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
                    routeLineRt.localRotation = Quaternion.Euler(0f, 0f, angle);
                }
                else
                {
                    routeLineRt.gameObject.SetActive(false);
                }
            }
        }
        else
        {
            if (destDotRt != null) destDotRt.gameObject.SetActive(false);
            if (destPulseRt != null) destPulseRt.gameObject.SetActive(false);
            if (routeLineRt != null) routeLineRt.gameObject.SetActive(false);
        }

        // Building pins
        if (fireSystem != null)
        {
            for (int i = 0; i < buildingPins.Count; i++)
            {
                BuildingPinUi pin = buildingPins[i];
                if (hideCityBuildingPins)
                {
                    pin.RootRt.gameObject.SetActive(false);
                    continue;
                }
                pin.RootRt.gameObject.SetActive(true);
                if (!fireSystem.TryGetSiteInfo(pin.SiteIndex, out BuildingFireSystem.BuildingSiteInfo info)) continue;

                Vector2 bPx = UvToViewportPos(WorldToUv(info.BuildingPosition), r);
                pin.RootRt.anchoredPosition = new Vector2(
                    Mathf.Clamp(bPx.x, 20f, r.width - 20f),
                    Mathf.Clamp(bPx.y + (isExpanded ? 14f : 9f), 12f, r.height - 12f));

                float w = info.IsBurning ? (isExpanded ? 68f : 44f) : (isExpanded ? 48f : 34f);
                float h = isExpanded ? 20f : 16f;
                pin.RootRt.sizeDelta = new Vector2(w, h);
                pin.Label.fontSize = isExpanded ? 11 : 10;
                pin.Label.text = info.IsBurning
                    ? (isExpanded ? $"CHÁY T{info.Id}" : $"! T{info.Id}")
                    : (isExpanded ? $"Tòa {info.Id}" : $"T{info.Id}");

                ColorBlock cb = pin.Button.colors;
                cb.normalColor = info.IsBurning ? CityUiKit.AccentDanger : new Color(0.11f, 0.17f, 0.27f, 0.9f);
                pin.Button.colors = cb;

                pin.FireRingRt.gameObject.SetActive(info.IsBurning);
                if (info.IsBurning)
                {
                    float ringSize = (isExpanded ? 36f : 24f) + Mathf.Sin(Time.time * 6f) * 6f;
                    pin.FireRingRt.sizeDelta = new Vector2(ringSize, ringSize);
                    pin.FireRingRt.anchoredPosition = new Vector2(0f, isExpanded ? -14f : -9f);
                }
            }
        }

        // Dynamic community incident pin (Traffic Accident / Lost Child / Electrical Hazard)
        if (externalIncidentPin != null)
        {
            var ext = CityCommunityRescueSystem.ActiveIncident;
            externalIncidentPin.RootRt.gameObject.SetActive(ext.HasActive);
            if (ext.HasActive)
            {
                Vector2 ePx = UvToViewportPos(WorldToUv(ext.Position), r);
                float w = isExpanded ? 88f : 62f;
                float h = isExpanded ? 20f : 16f;
                externalIncidentPin.RootRt.sizeDelta = new Vector2(w, h);
                externalIncidentPin.RootRt.anchoredPosition = new Vector2(
                    Mathf.Clamp(ePx.x, w * 0.5f + 4f, r.width - w * 0.5f - 4f),
                    Mathf.Clamp(ePx.y + (isExpanded ? 14f : 10f), 12f, r.height - 12f));
                externalIncidentPin.Label.fontSize = isExpanded ? 11 : 9;
                externalIncidentPin.Label.text = ext.MapBadge;

                ColorBlock cb = externalIncidentPin.Button.colors;
                cb.normalColor = ext.BadgeColor;
                externalIncidentPin.Button.colors = cb;

                float ringSize = (isExpanded ? 36f : 24f) + Mathf.Sin(Time.time * 6f) * 6f;
                externalIncidentPin.FireRingRt.sizeDelta = new Vector2(ringSize, ringSize);
                externalIncidentPin.FireRingRt.anchoredPosition = new Vector2(0f, isExpanded ? -14f : -10f);
            }
        }
    }

    private void UpdateNavBanner()
    {
        if (navPillRt == null || player == null) return;

        bool anyIncidentActive = (fireSystem != null && fireSystem.ActiveIncidentId > 0)
            || CityCommunityRescueSystem.ActiveIncident.HasActive;
        navPillRt.anchoredPosition = new Vector2(0f, anyIncidentActive ? -66f : -16f);

        if (hasDestination)
        {
            float dist = Vector3.ProjectOnPlane(destinationNavPos - player.position, Vector3.up).magnitude;
            navPillRt.gameObject.SetActive(true);
            navPillBorder.color = CityUiKit.BorderDanger;
            navPillFill.color = CityUiKit.CardBg;
            navPillText.text = $"➤ {destinationLabel}  ·  {Mathf.RoundToInt(dist)} m";
            navCancelBtn.gameObject.SetActive(true);
        }
        else if (Time.time < arrivalNoticeUntil && !string.IsNullOrEmpty(arrivalNoticeText))
        {
            navPillRt.gameObject.SetActive(true);
            navPillBorder.color = CityUiKit.AccentSuccess;
            navPillFill.color = new Color(0.06f, 0.24f, 0.14f, 0.92f);
            navPillText.text = "✓ " + arrivalNoticeText;
            navCancelBtn.gameObject.SetActive(false);
        }
        else
        {
            navPillRt.gameObject.SetActive(false);
        }
    }

    private Vector2 WorldToUv(Vector3 worldPos)
    {
        float u = Mathf.Clamp01((worldPos.x - mapCenter.x) / (mapHalfExtent * 2f) + 0.5f);
        float v = Mathf.Clamp01((worldPos.z - mapCenter.y) / (mapHalfExtent * 2f) + 0.5f);
        return new Vector2(u, v);
    }

    private static Vector2 UvToViewportPos(Vector2 uv, Rect viewportRect)
    {
        return new Vector2(uv.x * viewportRect.width, uv.y * viewportRect.height);
    }

    private Vector3 UvToWorld(float u, float v)
    {
        float worldX = mapCenter.x + (u - 0.5f) * (mapHalfExtent * 2f);
        float worldZ = mapCenter.y + (v - 0.5f) * (mapHalfExtent * 2f);
        float worldY = player != null ? player.position.y : 1.05f;

        int ignoreMask = 0;
        AddLayer(ref ignoreMask, "Player");
        AddLayer(ref ignoreMask, "NPC");
        AddLayer(ref ignoreMask, "Ignore Raycast");
        AddLayer(ref ignoreMask, "FireZone");

        if (Physics.Raycast(new Vector3(worldX, 120f, worldZ), Vector3.down, out RaycastHit hit,
                160f, ~ignoreMask, QueryTriggerInteraction.Ignore))
        {
            worldY = hit.point.y;
        }

        return new Vector3(worldX, worldY, worldZ);
    }

    private static void AddLayer(ref int mask, string layerName)
    {
        int layer = LayerMask.NameToLayer(layerName);
        if (layer >= 0) mask |= (1 << layer);
    }

    private void CreateGuideVisuals()
    {
        if (guideArrowRoot != null) return;

        int ignoreLayer = LayerMask.NameToLayer("Ignore Raycast");

        guideArrowRoot = new GameObject("NavigationGuideArrow");
        arrowMesh = BuildArrowMesh();
        arrowMaterial = CreateUnlitMaterial(new Color(1f, 0.24f, 0.14f, 1f));

        MeshFilter arrowFilter = guideArrowRoot.AddComponent<MeshFilter>();
        arrowFilter.sharedMesh = arrowMesh;
        MeshRenderer arrowRenderer = guideArrowRoot.AddComponent<MeshRenderer>();
        arrowRenderer.sharedMaterial = arrowMaterial;
        arrowRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        arrowRenderer.receiveShadows = false;
        if (ignoreLayer >= 0) guideArrowRoot.layer = ignoreLayer;
        guideArrowRoot.SetActive(false);

        targetBeaconRoot = new GameObject("NavigationTargetBeacon");
        beaconRingMesh = BuildRingMesh(1.4f, 1.95f, 32);
        beaconMaterial = CreateUnlitMaterial(new Color(1f, 0.2f, 0.14f, 0.95f));

        MeshFilter ringFilter = targetBeaconRoot.AddComponent<MeshFilter>();
        ringFilter.sharedMesh = beaconRingMesh;
        MeshRenderer ringRenderer = targetBeaconRoot.AddComponent<MeshRenderer>();
        ringRenderer.sharedMaterial = beaconMaterial;
        ringRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ringRenderer.receiveShadows = false;
        if (ignoreLayer >= 0) targetBeaconRoot.layer = ignoreLayer;

        GameObject pillar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pillar.name = "BeaconPillar";
        Collider pillarCol = pillar.GetComponent<Collider>();
        if (pillarCol != null) Destroy(pillarCol);
        pillar.transform.SetParent(targetBeaconRoot.transform, false);
        pillar.transform.localPosition = new Vector3(0f, 3.2f, 0f);
        pillar.transform.localScale = new Vector3(0.22f, 3.2f, 0.22f);

        beaconPillarMaterial = CreateUnlitMaterial(new Color(1f, 0.28f, 0.16f, 0.55f));
        MeshRenderer pillarRenderer = pillar.GetComponent<MeshRenderer>();
        if (pillarRenderer != null)
        {
            pillarRenderer.sharedMaterial = beaconPillarMaterial;
            pillarRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pillarRenderer.receiveShadows = false;
        }
        if (ignoreLayer >= 0) pillar.layer = ignoreLayer;

        targetBeaconRoot.SetActive(false);
    }

    private void UpdateNavigationState()
    {
        if (!hasDestination || player == null) return;

        float distToNav = Vector3.ProjectOnPlane(destinationNavPos - player.position, Vector3.up).magnitude;
        bool arrived;
        if (destinationBuildingId > 0)
        {
            float distToCenter = Vector3.ProjectOnPlane(destinationDisplayPos - player.position, Vector3.up).magnitude;
            float helpThreshold = fireSystem != null
                ? Mathf.Min(BuildingHelpArrivalRadius, fireSystem.PlayerHelpRadius)
                : BuildingHelpArrivalRadius;
            arrived = distToNav <= helpThreshold || distToCenter <= BuildingCenterArrivalRadius;
        }
        else
        {
            arrived = distToNav <= CustomArrivalRadius;
        }

        if (arrived)
        {
            arrivalNoticeText = "Đã đến " + destinationLabel + "!";
            arrivalNoticeUntil = Time.time + 2.5f;
            ClearDestination();
        }
    }

    private void UpdateGuideVisuals()
    {
        bool show = hasDestination && player != null;

        if (guideArrowRoot != null)
        {
            if (guideArrowRoot.activeSelf != show) guideArrowRoot.SetActive(show);
            if (show)
            {
                Vector3 toTarget = Vector3.ProjectOnPlane(destinationNavPos - player.position, Vector3.up);
                if (toTarget.sqrMagnitude > 0.01f)
                {
                    Vector3 dir = toTarget.normalized;
                    float bob = Mathf.Sin(Time.time * 4.5f) * 0.08f;
                    guideArrowRoot.transform.position =
                        player.position + Vector3.up * (2.4f + bob) + dir * 0.55f;
                    Quaternion targetRot = Quaternion.LookRotation(dir, Vector3.up);
                    guideArrowRoot.transform.rotation = Quaternion.Slerp(
                        guideArrowRoot.transform.rotation, targetRot,
                        1f - Mathf.Exp(-14f * Time.deltaTime));
                }
            }
        }

        if (targetBeaconRoot != null)
        {
            if (targetBeaconRoot.activeSelf != show) targetBeaconRoot.SetActive(show);
            if (show)
            {
                float pulse = 1f + Mathf.Sin(Time.time * 4f) * 0.12f;
                targetBeaconRoot.transform.position = destinationNavPos + Vector3.up * 0.14f;
                targetBeaconRoot.transform.localScale = new Vector3(pulse, 1f, pulse);
            }
        }
    }

    private void SetBuildingDestination(BuildingFireSystem.BuildingSiteInfo site)
    {
        hasDestination = true;
        destinationBuildingId = site.Id;
        destinationDisplayPos = site.BuildingPosition;
        destinationNavPos = site.HelpPoint;
        destinationLabel = "Tòa " + site.Id;
        arrivalNoticeUntil = 0f;
    }

    private void SetCustomDestination(Vector3 worldPos)
    {
        hasDestination = true;
        destinationBuildingId = 0;
        destinationDisplayPos = worldPos;
        destinationNavPos = worldPos;
        destinationLabel = "Điểm đã chọn";
        arrivalNoticeUntil = 0f;
    }

    private void ClearDestination()
    {
        hasDestination = false;
        destinationBuildingId = 0;
        destinationLabel = string.Empty;
        if (guideArrowRoot != null) guideArrowRoot.SetActive(false);
        if (targetBeaconRoot != null) targetBeaconRoot.SetActive(false);
    }

    private static Material CreateUnlitMaterial(Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Unlit/Color");

        Material mat = new Material(shader) { color = color };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);

        if (color.a < 0.99f && mat.HasProperty("_Surface"))
        {
            mat.SetFloat("_Surface", 1f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.renderQueue = 3000;
        }

        return mat;
    }

    private static Mesh BuildArrowMesh()
    {
        Vector2[] outline =
        {
            new Vector2(-0.14f, -0.58f),
            new Vector2( 0.14f, -0.58f),
            new Vector2( 0.14f,  0.05f),
            new Vector2( 0.42f,  0.05f),
            new Vector2( 0.00f,  0.66f),
            new Vector2(-0.42f,  0.05f),
            new Vector2(-0.14f,  0.05f)
        };

        const float HalfThick = 0.085f;
        int n = outline.Length;
        Vector3[] verts = new Vector3[n * 2];
        for (int i = 0; i < n; i++)
        {
            verts[i] = new Vector3(outline[i].x, HalfThick, outline[i].y);
            verts[i + n] = new Vector3(outline[i].x, -HalfThick, outline[i].y);
        }

        int[] topTris = { 0, 6, 2, 0, 2, 1, 5, 4, 3 };
        var tris = new List<int>(topTris.Length * 2 + n * 6);
        tris.AddRange(topTris);
        for (int i = 0; i < topTris.Length; i += 3)
        {
            tris.Add(topTris[i] + n);
            tris.Add(topTris[i + 2] + n);
            tris.Add(topTris[i + 1] + n);
        }
        for (int i = 0; i < n; i++)
        {
            int next = (i + 1) % n;
            tris.Add(i);
            tris.Add(next);
            tris.Add(next + n);
            tris.Add(i);
            tris.Add(next + n);
            tris.Add(i + n);
        }

        Mesh mesh = new Mesh { name = "NavigationArrow3D" };
        mesh.vertices = verts;
        mesh.triangles = tris.ToArray();
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static Mesh BuildRingMesh(float innerRadius, float outerRadius, int segments)
    {
        Vector3[] verts = new Vector3[segments * 2];
        int[] tris = new int[segments * 12];

        for (int i = 0; i < segments; i++)
        {
            float angle = i / (float)segments * Mathf.PI * 2f;
            float c = Mathf.Cos(angle);
            float s = Mathf.Sin(angle);
            verts[i * 2] = new Vector3(c * innerRadius, 0f, s * innerRadius);
            verts[i * 2 + 1] = new Vector3(c * outerRadius, 0f, s * outerRadius);

            int next = (i + 1) % segments;
            int idx = i * 12;
            tris[idx] = i * 2;
            tris[idx + 1] = next * 2 + 1;
            tris[idx + 2] = i * 2 + 1;
            tris[idx + 3] = i * 2;
            tris[idx + 4] = next * 2;
            tris[idx + 5] = next * 2 + 1;
            tris[idx + 6] = i * 2;
            tris[idx + 7] = i * 2 + 1;
            tris[idx + 8] = next * 2 + 1;
            tris[idx + 9] = i * 2;
            tris[idx + 10] = next * 2 + 1;
            tris[idx + 11] = next * 2;
        }

        Mesh mesh = new Mesh { name = "NavigationBeaconRing" };
        mesh.vertices = verts;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private void OnDestroy()
    {
        IsPointerOverMap = false;
        IsFullMapOpen = false;
        MapScreenRect = Rect.zero;

        if (minimapCamera != null) Destroy(minimapCamera.gameObject);
        if (minimapTexture != null)
        {
            minimapTexture.Release();
            Destroy(minimapTexture);
        }

        if (mapCardRt != null) Destroy(mapCardRt.gameObject);
        if (collapsedToggleBtn != null) Destroy(collapsedToggleBtn.gameObject);
        if (navPillRt != null) Destroy(navPillRt.gameObject);
        if (guideArrowRoot != null) Destroy(guideArrowRoot);
        if (targetBeaconRoot != null) Destroy(targetBeaconRoot);
        if (arrowMesh != null) Destroy(arrowMesh);
        if (beaconRingMesh != null) Destroy(beaconRingMesh);
        if (arrowMaterial != null) Destroy(arrowMaterial);
        if (beaconMaterial != null) Destroy(beaconMaterial);
        if (beaconPillarMaterial != null) Destroy(beaconPillarMaterial);
    }

    private sealed class MapClickReceiver : MonoBehaviour, IPointerClickHandler
    {
        private System.Action<PointerEventData> callback;

        public void Init(System.Action<PointerEventData> onClick)
        {
            callback = onClick;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            callback?.Invoke(eventData);
        }
    }
}
