using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Full-featured SlimUI Start Menu & Pause overlay with a swipeable/scrollable horizontal
/// Map Selector Carousel. Swiping between maps updates the live 3D camera preview behind the UI
/// (including switching to the nighttime Collapsed Bridge map for Traffic Accident), and choosing
/// any map immediately enters that exact map & emergency scenario.
/// </summary>
[DisallowMultipleComponent]
public sealed class CityStartMenuSystem : MonoBehaviour
{
    public static bool IsMenuOpen { get; private set; }
    public static bool HasGameStarted { get; private set; }

    private enum ModalPanel { None, Handbook, Settings, QuitConfirm }
    private enum MenuView { TitleLanding, MapCarousel }

    private sealed class MapEntry
    {
        public RescueScenarioKind Kind;
        public string MapTag;
        public string HotlineBadge;
        public string MapTitle;
        public string ScenarioSubtitle;
        public string Description;
        public string MetaInfo;
        public Color AccentColor;
        public bool IsNightBridge;
        public bool IsPublicPark;
        public bool IsStormSubstation;
        public bool IsDrowningLake;
        public bool IsFloodZone;
        public bool IsConstructionSite;
    }

    private sealed class CarouselCardView
    {
        public int Index;
        public RectTransform RootRt;
        public CanvasGroup Group;
        public Image BorderImg;
        public Text RecordText;
        public Button EnterBtn;
        public Text EnterBtnLabel;
        public Color AccentColor;
    }

    private const string SlimBase = "Assets/SlimUI/Modern Menu 1/";
    private const float CardWidth = 472f;
    private const float CardHeight = 256f;
    private const float CardSpacing = 512f;

    private Camera mainCamera;
    private CityCommunityRescueSystem rescueSystem;
    private TrafficAccidentMapBuilder bridgeMap;
    private LostChildParkMapBuilder parkMap;
    private ElectricalSubstationMapBuilder substationMap;
    private DrowningLakeMapBuilder lakeMap;
    private FloodZoneMapBuilder floodMap;
    private ConstructionSiteMapBuilder constructionMap;

    private MapEntry[] mapEntries;
    private CarouselCardView[] cardViews;
    private Image[] dotImages;
    private RectTransform[] dotRects;

    private Canvas menuCanvas;
    private GameObject menuRoot;
    private CanvasGroup mainMenuContentGroup;
    private GameObject titleLandingRoot;
    private GameObject mapCarouselViewRoot;
    private RectTransform titlePlayBtnRt;
    private GameObject titleResumeBtnObj;
    private Text titleCareerProgressText;
    private GameObject modalBackdrop;
    private GameObject resumeTopBtnObj;
    private GameObject backToTitleBtnObj;
    private Text menuModeBadgeText;
    private Text careerProgressPillText;
    private Text carouselCounterText;
    private GameObject handbookModal;
    private Button[] handbookTabButtons;
    private Text handbookHotlineText;
    private Text handbookTitleText;
    private Text handbookRecordText;
    private Text handbookBodyText;
    private int activeHandbookTab;
    private GameObject settingsModal;
    private GameObject quitModal;
    private ModalPanel activeModal = ModalPanel.None;
    private MenuView activeView = MenuView.TitleLanding;

    private int selectedIndex;
    private float visualCarouselPos;
    private bool isDraggingCarousel;
    private float dragOffsetUnits;
    private float previewTime;
    private int lastPreviewedMapIndex = -1;

    private Sprite btnNormalSprite;
    private Sprite btnHoverSprite;
    private Sprite btnPressSprite;
    private Sprite btnHighlightSprite;
    private Sprite panelFrameSprite;
    private Sprite cornerDetailSprite;
    private Sprite detailLineSprite;
    private Sprite handleSprite;
    private Texture2D vignetteTex;
    private Sprite vignetteSprite;

    private AudioSource musicSource;
    private AudioSource sfxSource;
    private AudioClip musicClip;
    private AudioClip hoverClip;
    private AudioClip clickClip;
    private AudioClip startClip;

    private float musicVolume = 0.3f;
    private float sfxVolume = 0.7f;

    internal void Configure(
        Camera worldCamera,
        CityCommunityRescueSystem communityRescue,
        TrafficAccidentMapBuilder bridgeMapBuilder,
        LostChildParkMapBuilder parkMapBuilder,
        ElectricalSubstationMapBuilder substationMapBuilder,
        DrowningLakeMapBuilder lakeMapBuilder,
        FloodZoneMapBuilder floodMapBuilder,
        ConstructionSiteMapBuilder constructionMapBuilder)
    {
        mainCamera = worldCamera;
        rescueSystem = communityRescue;
        bridgeMap = bridgeMapBuilder;
        parkMap = parkMapBuilder;
        substationMap = substationMapBuilder;
        lakeMap = lakeMapBuilder;
        floodMap = floodMapBuilder;
        constructionMap = constructionMapBuilder;

        if (rescueSystem != null)
        {
            rescueSystem.OnRequestOpenMapSelector += HandleRequestOpenMapSelector;
        }

        musicVolume = PlayerPrefs.GetFloat("DuongSong_MusicVol", 0.3f);
        sfxVolume = PlayerPrefs.GetFloat("DuongSong_SfxVol", 0.7f);

        InitMapEntries();
        LoadSlimUiAssets();
        SetupAudio();
        BuildStartMenuUi();

        HasGameStarted = false;
        selectedIndex = 0;
        visualCarouselPos = 0f;
        OpenMenu(isInitialLaunch: true);
    }

    private void InitMapEntries()
    {
        mapEntries = new[]
        {
            new MapEntry
            {
                Kind = RescueScenarioKind.BuildingFire,
                MapTag = "MAP 01  ·  BAN NGÀY",
                HotlineBadge = "PCCC 114",
                MapTitle = "KHU ĐÔ THỊ TRUNG TÂM",
                ScenarioSubtitle = "Tình huống: Cháy nhà cao tầng (Tòa 1 – 3)",
                Description = "Báo động 114, hướng dẫn 4 nạn nhân thoát hiểm thang bộ và phối hợp lính cứu hỏa phun nước dập lửa.",
                MetaInfo = "4 nạn nhân  ·  Đô thị ban ngày",
                AccentColor = new Color(0.92f, 0.28f, 0.16f, 1f),
                IsNightBridge = false
            },
            new MapEntry
            {
                Kind = RescueScenarioKind.TrafficAccident,
                MapTag = "MAP 02  ·  BAN ĐÊM",
                HotlineBadge = "CẤP CỨU 115",
                MapTitle = "CẦU VƯỢT SẬP BAN ĐÊM",
                ScenarioSubtitle = "Tình huống: Tai nạn giao thông đường cầu sập",
                Description = "Hiện trường đêm trước cầu sập. Đặt cọc cảnh báo, sơ cứu chuẩn y tế và gọi xe cấp cứu 115.",
                MetaInfo = "2 nạn nhân  ·  Cầu vượt đêm",
                AccentColor = new Color(0.96f, 0.56f, 0.14f, 1f),
                IsNightBridge = true
            },
            new MapEntry
            {
                Kind = RescueScenarioKind.LostChild,
                MapTag = "MAP 03  ·  CÔNG VIÊN",
                HotlineBadge = "BẢO VỆ TRẺ EM",
                MapTitle = "CÔNG VIÊN CÂY XANH",
                ScenarioSubtitle = "Tình huống: Trẻ em bị lạc trong mê cung công viên",
                Description = "Tìm bé đi lạc trong mê cung cây xanh, trấn an giữ an toàn và xác minh đoàn tụ cùng phụ huynh.",
                MetaInfo = "1 trẻ nhỏ  ·  Mê cung công viên",
                AccentColor = new Color(0.18f, 0.72f, 0.36f, 1f),
                IsNightBridge = false,
                IsPublicPark = true
            },
            new MapEntry
            {
                Kind = RescueScenarioKind.ElectricalHazard,
                MapTag = "MAP 04  ·  MƯA DÔNG",
                HotlineBadge = "ĐIỆN LỰC 114",
                MapTitle = "TRẠM ĐIỆN MƯA DÔNG",
                ScenarioSubtitle = "Tình huống: Tủ điện chập & dây đứt trên đường ướt",
                Description = "Giữ khoảng cách điện áp bước trên đường mưa ướt, cô lập nguồn điện an toàn và bàn giao kỹ thuật.",
                MetaInfo = "2 người dân  ·  Trạm điện mưa",
                AccentColor = new Color(0.18f, 0.62f, 0.94f, 1f),
                IsStormSubstation = true
            },
            new MapEntry
            {
                Kind = RescueScenarioKind.DrowningRescue,
                MapTag = "MAP 05  ·  BỜ HỒ",
                HotlineBadge = "CỨU ĐUỐI 114",
                MapTitle = "HỒ SINH THÁI & CẦU GỖ",
                ScenarioSubtitle = "Tình huống: Cứu người trượt chân đuối nước ngoài cầu gỗ",
                Description = "Hô hoán 114/115, cứu đuối gián tiếp từ trên bờ bằng phao dây kéo nạn nhân lên bờ và sơ cứu đúng cách.",
                MetaInfo = "2 nạn nhân  ·  Hồ sinh thái",
                AccentColor = new Color(0.08f, 0.68f, 0.80f, 1f),
                IsDrowningLake = true
            },
            new MapEntry
            {
                Kind = RescueScenarioKind.FloodEvacuation,
                MapTag = "MAP 06  ·  MƯA LŨ",
                HotlineBadge = "CỨU NẠN 114",
                MapTitle = "KHU DÂN CƯ NGẬP LỤT",
                ScenarioSubtitle = "Tình huống: Sơ tán người dân vùng ngập & hố ga xoáy",
                Description = "Cảnh báo hố ga bật nắp, ngắt điện tầng thấp, mặc áo phao đưa cư dân lên Bãi tập kết khô ráo.",
                MetaInfo = "2 người dân  ·  Phố ngập mùa lũ",
                AccentColor = new Color(0.24f, 0.48f, 0.84f, 1f),
                IsFloodZone = true
            },
            new MapEntry
            {
                Kind = RescueScenarioKind.ConstructionTrapped,
                MapTag = "MAP 07  ·  CÔNG TRƯỜNG",
                HotlineBadge = "CNCH 114 / 115",
                MapTitle = "CÔNG TRƯỜNG XÂY DỰNG",
                ScenarioSubtitle = "Tình huống: Sập giàn giáo & công nhân mắc kẹt dưới dầm",
                Description = "Ngắt máy phát, khoanh vùng tránh sập thứ cấp, chèn chống giữ dầm và phối hợp CNCH 114 dùng cáng cứng.",
                MetaInfo = "2 công nhân  ·  Giàn giáo sập",
                AccentColor = new Color(0.86f, 0.50f, 0.14f, 1f),
                IsConstructionSite = true
            }
        };
    }

    private void LoadSlimUiAssets()
    {
        btnNormalSprite = LoadSprite(SlimBase + "Graphics/Buttons/Button Fram 256px.png") ?? CityUiKit.GetRoundedSprite();
        btnHoverSprite = LoadSprite(SlimBase + "Graphics/Buttons/Button Frame Hover 256px.png") ?? btnNormalSprite;
        btnPressSprite = LoadSprite(SlimBase + "Graphics/Buttons/Button Frame Press 256px.png") ?? btnHoverSprite;
        btnHighlightSprite = LoadSprite(SlimBase + "Graphics/Buttons/Button Highlighted 256px.png") ?? btnHoverSprite;
        panelFrameSprite = LoadSprite(SlimBase + "Graphics/Frames/Panel Frame 512px.png");
        cornerDetailSprite = LoadSprite(SlimBase + "Graphics/Misc/Corner Detail 256px.png");
        detailLineSprite = LoadSprite(SlimBase + "Graphics/Misc/Detail 1 256px.png");
        handleSprite = LoadSprite(SlimBase + "Graphics/Buttons/Handle Solid 128px.png") ?? CityUiKit.GetCircleSprite();

        musicClip = LoadAudio(SlimBase + "Audio/Music/SFX_MusicSample.mp3");
        hoverClip = LoadAudio(SlimBase + "Audio/Clicks/SFX_Click_Mechanical.mp3");
        clickClip = LoadAudio(SlimBase + "Audio/Clicks/SFX_Click_Whoosh.mp3");
        startClip = LoadAudio(SlimBase + "Audio/Clicks/SFX_Click_Punch.ogg");

        vignetteTex = BuildVerticalScrimTexture();
        vignetteSprite = Sprite.Create(vignetteTex, new Rect(0, 0, vignetteTex.width, vignetteTex.height), new Vector2(0.5f, 0.5f));
    }

    private static Sprite LoadSprite(string path)
    {
#if UNITY_EDITOR
        return UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(path);
#else
        return null;
#endif
    }

    private static AudioClip LoadAudio(string path)
    {
#if UNITY_EDITOR
        return UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(path);
#else
        return null;
#endif
    }

    private void SetupAudio()
    {
        GameObject audioObj = new GameObject("SlimUiMenuAudio");
        audioObj.transform.SetParent(transform, false);

        musicSource = audioObj.AddComponent<AudioSource>();
        musicSource.loop = true;
        musicSource.playOnAwake = false;
        musicSource.spatialBlend = 0f;
        musicSource.volume = musicVolume;
        musicSource.clip = musicClip;

        sfxSource = audioObj.AddComponent<AudioSource>();
        sfxSource.loop = false;
        sfxSource.playOnAwake = false;
        sfxSource.spatialBlend = 0f;
        sfxSource.volume = sfxVolume;

        if (musicClip != null) musicSource.Play();
    }

    private void PlayHoverSfx()
    {
        if (sfxSource != null && hoverClip != null && sfxVolume > 0.001f)
            sfxSource.PlayOneShot(hoverClip, sfxVolume * 0.65f);
    }

    private void PlayClickSfx()
    {
        if (sfxSource != null && clickClip != null && sfxVolume > 0.001f)
            sfxSource.PlayOneShot(clickClip, sfxVolume);
    }

    private void PlayStartSfx()
    {
        if (sfxSource != null && startClip != null && sfxVolume > 0.001f)
            sfxSource.PlayOneShot(startClip, sfxVolume);
    }

    private void HandleRequestOpenMapSelector()
    {
        OpenMenu(isInitialLaunch: false);
    }

    private void Update()
    {
        if (IsMenuOpen && activeModal != ModalPanel.None && Input.GetKeyDown(KeyCode.Escape))
        {
            PlayClickSfx();
            SetModal(ModalPanel.None);
            return;
        }

        if (IsMenuOpen && !HasGameStarted && activeView == MenuView.MapCarousel && activeModal == ModalPanel.None && Input.GetKeyDown(KeyCode.Escape))
        {
            PlayClickSfx();
            SetMenuView(MenuView.TitleLanding);
            return;
        }

        if (HasGameStarted && Input.GetKeyDown(KeyCode.Escape))
        {
            if (!CityNavigationMap.IsFullMapOpen
                && !BuildingFireSystem.IsModalUiOpen
                && !CityCommunityRescueSystem.IsModalUiOpen)
            {
                if (IsMenuOpen)
                {
                    CloseMenuAndResumeCurrent();
                }
                else
                {
                    OpenMenu(isInitialLaunch: false);
                }
            }
        }

        if (!IsMenuOpen) return;

        // While Settings or Quit modal is open, background stays dimmed & completely inactive!
        if (activeModal != ModalPanel.None) return;

        if (activeView == MenuView.TitleLanding)
        {
            // Gentle breathing pulse on the SlimUI PLAY button + instant Enter/Space shortcut
            if (titlePlayBtnRt != null)
            {
                float pulse = 1f + Mathf.Sin(Time.unscaledTime * 3.0f) * 0.022f;
                titlePlayBtnRt.localScale = new Vector3(pulse, pulse, 1f);
            }
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space))
            {
                PlayStartSfx();
                SetMenuView(MenuView.MapCarousel);
                return;
            }
            UpdateLiveMapPreviewCamera();
            return;
        }

        // Keyboard carousel navigation
        if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D))
        {
            StepSelection(1);
        }
        else if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A))
        {
            StepSelection(-1);
        }
        else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            LaunchSelectedMap();
            return;
        }

        // Smooth carousel animation
        float targetPos = selectedIndex + (isDraggingCarousel ? dragOffsetUnits : 0f);
        float lerpRate = isDraggingCarousel ? 22f : 11f;
        visualCarouselPos = Mathf.Lerp(visualCarouselPos, targetPos, 1f - Mathf.Exp(-lerpRate * Time.unscaledDeltaTime));
        UpdateCarouselVisuals();

        // Update live 3D map camera & atmosphere behind the carousel!
        UpdateLiveMapPreviewCamera();
    }

    private void StepSelection(int delta)
    {
        int next = Mathf.Clamp(selectedIndex + delta, 0, mapEntries.Length - 1);
        if (next == selectedIndex) return;
        selectedIndex = next;
        PlayClickSfx();
        ApplyPreviewAtmosphereForSelection();
        RefreshCarouselMetadata();
    }

    private void SelectIndex(int idx)
    {
        int clamped = Mathf.Clamp(idx, 0, mapEntries.Length - 1);
        if (clamped == selectedIndex) return;
        selectedIndex = clamped;
        PlayClickSfx();
        ApplyPreviewAtmosphereForSelection();
        RefreshCarouselMetadata();
    }

    private void OpenMenu(bool isInitialLaunch)
    {
        IsMenuOpen = true;
        SetModal(ModalPanel.None);
        if (menuRoot != null) menuRoot.SetActive(true);

        if (resumeTopBtnObj != null)
            resumeTopBtnObj.SetActive(!isInitialLaunch);
        if (titleResumeBtnObj != null)
            titleResumeBtnObj.SetActive(HasGameStarted);

        if (menuModeBadgeText != null)
            menuModeBadgeText.text = isInitialLaunch
                ? "LƯỚT CHỌN 1 TRONG 7 BẢN ĐỒ CỨU HỘ  ·  ENTER ĐỂ VÀO NGAY"
                : "TẠM DỪNG  ·  LƯỚT ĐỂ ĐỔI BẢN ĐỒ  ·  NHẤN ESC ĐỂ TIẾP TỤC";

        if (!isInitialLaunch && rescueSystem != null)
        {
            if (rescueSystem.IsOnBridgeMap) selectedIndex = 1;
            else if (rescueSystem.IsOnParkMap) selectedIndex = 2;
            else if (rescueSystem.IsOnSubstationMap) selectedIndex = 3;
            else if (rescueSystem.IsOnLakeMap) selectedIndex = 4;
            else if (rescueSystem.IsOnFloodMap) selectedIndex = 5;
            else if (rescueSystem.IsOnConstructionMap) selectedIndex = 6;
            else selectedIndex = 0;
        }
        visualCarouselPos = selectedIndex;
        lastPreviewedMapIndex = -1;
        SetMenuView(isInitialLaunch ? MenuView.TitleLanding : MenuView.MapCarousel);
        ApplyPreviewAtmosphereForSelection();
        RefreshSavedProgressUi();
        RefreshCarouselMetadata();
        UpdateCarouselVisuals();

        if (musicSource != null)
        {
            musicSource.volume = musicVolume;
            if (!musicSource.isPlaying && musicClip != null) musicSource.Play();
        }
    }

    private void CloseMenuAndResumeCurrent()
    {
        PlayStartSfx();
        IsMenuOpen = false;
        HasGameStarted = true;
        SetModal(ModalPanel.None);
        if (menuRoot != null) menuRoot.SetActive(false);

        // Restore exact gameplay atmosphere for whichever map the player is currently on!
        if (rescueSystem != null)
        {
            bool onBridge = rescueSystem.IsOnBridgeMap;
            bool onStorm = rescueSystem.IsOnSubstationMap;
            bool onFlood = rescueSystem.IsOnFloodMap;
            substationMap?.SetStormAtmosphere(onStorm);
            floodMap?.SetFloodAtmosphere(onFlood);
            if (bridgeMap != null)
            {
                bridgeMap.SetNightAtmosphere(onBridge);
                bridgeMap.SetPreviewPropsVisible(!onBridge);
            }
        }

        if (musicSource != null) musicSource.volume = musicVolume * 0.45f;
    }

    private void LaunchSelectedMap()
    {
        MapEntry entry = mapEntries[selectedIndex];
        PlayStartSfx();
        IsMenuOpen = false;
        HasGameStarted = true;
        SetModal(ModalPanel.None);
        if (menuRoot != null) menuRoot.SetActive(false);

        if (musicSource != null) musicSource.volume = musicVolume * 0.45f;

        if (rescueSystem != null)
        {
            rescueSystem.EnterMapAndScheduleScenario(entry.Kind, 5.5f);
        }
    }

    private void ApplyPreviewAtmosphereForSelection()
    {
        if (bridgeMap == null || selectedIndex == lastPreviewedMapIndex) return;
        lastPreviewedMapIndex = selectedIndex;

        MapEntry entry = mapEntries[selectedIndex];
        if (entry.IsNightBridge)
        {
            substationMap?.SetStormAtmosphere(false);
            floodMap?.SetFloodAtmosphere(false);
            bridgeMap.EnsureBuilt();
            bool liveBridgeRunning = HasGameStarted && rescueSystem != null && rescueSystem.IsOnBridgeMap;
            bridgeMap.SetPreviewPropsVisible(!liveBridgeRunning);
            bridgeMap.SetNightAtmosphere(true);
        }
        else if (entry.IsStormSubstation)
        {
            bridgeMap.SetNightAtmosphere(false);
            floodMap?.SetFloodAtmosphere(false);
            if (substationMap != null)
            {
                substationMap.EnsureBuilt();
                substationMap.SetStormAtmosphere(true);
            }
        }
        else if (entry.IsFloodZone)
        {
            bridgeMap.SetNightAtmosphere(false);
            substationMap?.SetStormAtmosphere(false);
            if (floodMap != null)
            {
                floodMap.EnsureBuilt();
                floodMap.SetFloodAtmosphere(true);
            }
        }
        else
        {
            substationMap?.SetStormAtmosphere(false);
            floodMap?.SetFloodAtmosphere(false);
            bridgeMap.SetNightAtmosphere(false);
            if (entry.IsPublicPark && parkMap != null) parkMap.EnsureBuilt();
            if (entry.IsDrowningLake && lakeMap != null) lakeMap.EnsureBuilt();
            if (entry.IsConstructionSite && constructionMap != null) constructionMap.EnsureBuilt();
        }
    }

    private void UpdateLiveMapPreviewCamera()
    {
        if (mainCamera == null) return;
        previewTime += Time.unscaledDeltaTime;
        MapEntry entry = mapEntries[selectedIndex];

        if (entry.IsNightBridge && bridgeMap != null)
        {
            // Dramatic cinematic framing matching Image 2 (gentle breathing sway over the collapsed night bridge!)
            float swayX = Mathf.Sin(previewTime * 0.45f) * 2.1f;
            float swayY = Mathf.Cos(previewTime * 0.35f) * 0.65f;
            Vector3 desiredPos = bridgeMap.PreviewCameraPosition + new Vector3(swayX, swayY, 0f);
            Vector3 lookTarget = bridgeMap.PreviewCameraLookTarget;

            mainCamera.transform.position = Vector3.Lerp(mainCamera.transform.position, desiredPos, 1f - Mathf.Exp(-4.5f * Time.unscaledDeltaTime));
            // Snap instantly if switching from 800m away in NewMap so camera never flies across empty void
            if ((mainCamera.transform.position - desiredPos).sqrMagnitude > 120f * 120f)
                mainCamera.transform.position = desiredPos;
            mainCamera.transform.LookAt(lookTarget);
            return;
        }

        if (entry.IsPublicPark && parkMap != null)
        {
            // Sunny isometric aerial orbit showcasing the complete Public Park:
            // Grand Hedge Maze, Second Maze, Sakura Pond, Wooden Bridge Ponds, Oak Plaza & Promenade!
            Vector3 parkPivot = parkMap.PreviewCameraLookTarget;
            float orbitRad = (-125f + Mathf.Sin(previewTime * 0.25f) * 28f) * Mathf.Deg2Rad;
            float orbitDist = 44f;
            float parkHeight = 31f + Mathf.Cos(previewTime * 0.3f) * 2.2f;
            Vector3 desiredPos = parkPivot + new Vector3(Mathf.Cos(orbitRad) * orbitDist, parkHeight, Mathf.Sin(orbitRad) * orbitDist);

            if ((mainCamera.transform.position - desiredPos).sqrMagnitude > 120f * 120f)
                mainCamera.transform.position = desiredPos;
            else
                mainCamera.transform.position = Vector3.Lerp(mainCamera.transform.position, desiredPos, 1f - Mathf.Exp(-4.5f * Time.unscaledDeltaTime));

            mainCamera.transform.LookAt(parkPivot);
            return;
        }

        if (entry.IsStormSubstation && substationMap != null)
        {
            // Atmospheric rainy street preview framing glowing streetlamps, power poles & substation yard!
            float swayX = Mathf.Sin(previewTime * 0.4f) * 2.8f;
            float swayZ = Mathf.Cos(previewTime * 0.35f) * 1.6f;
            Vector3 desiredPos = substationMap.PreviewCameraPosition + new Vector3(swayX, 0f, swayZ);
            if ((mainCamera.transform.position - desiredPos).sqrMagnitude > 120f * 120f)
                mainCamera.transform.position = desiredPos;
            else
                mainCamera.transform.position = Vector3.Lerp(mainCamera.transform.position, desiredPos, 1f - Mathf.Exp(-4.5f * Time.unscaledDeltaTime));
            mainCamera.transform.LookAt(substationMap.PreviewCameraLookTarget);
            return;
        }

        if (entry.IsDrowningLake && lakeMap != null)
        {
            float swayX = Mathf.Sin(previewTime * 0.38f) * 3.5f;
            float swayY = Mathf.Cos(previewTime * 0.32f) * 1.1f;
            Vector3 desiredPos = lakeMap.PreviewCameraPosition + new Vector3(swayX, swayY, 0f);
            if ((mainCamera.transform.position - desiredPos).sqrMagnitude > 120f * 120f)
                mainCamera.transform.position = desiredPos;
            else
                mainCamera.transform.position = Vector3.Lerp(mainCamera.transform.position, desiredPos, 1f - Mathf.Exp(-4.5f * Time.unscaledDeltaTime));
            mainCamera.transform.LookAt(lakeMap.PreviewCameraLookTarget);
            return;
        }

        if (entry.IsFloodZone && floodMap != null)
        {
            float swayX = Mathf.Sin(previewTime * 0.40f) * 2.6f;
            float swayZ = Mathf.Cos(previewTime * 0.34f) * 1.8f;
            Vector3 desiredPos = floodMap.PreviewCameraPosition + new Vector3(swayX, 0f, swayZ);
            if ((mainCamera.transform.position - desiredPos).sqrMagnitude > 120f * 120f)
                mainCamera.transform.position = desiredPos;
            else
                mainCamera.transform.position = Vector3.Lerp(mainCamera.transform.position, desiredPos, 1f - Mathf.Exp(-4.5f * Time.unscaledDeltaTime));
            mainCamera.transform.LookAt(floodMap.PreviewCameraLookTarget);
            return;
        }

        if (entry.IsConstructionSite && constructionMap != null)
        {
            float swayX = Mathf.Sin(previewTime * 0.36f) * 3.2f;
            float swayY = Mathf.Cos(previewTime * 0.30f) * 0.9f;
            Vector3 desiredPos = constructionMap.PreviewCameraPosition + new Vector3(swayX, swayY, 0f);
            if ((mainCamera.transform.position - desiredPos).sqrMagnitude > 120f * 120f)
                mainCamera.transform.position = desiredPos;
            else
                mainCamera.transform.position = Vector3.Lerp(mainCamera.transform.position, desiredPos, 1f - Mathf.Exp(-4.5f * Time.unscaledDeltaTime));
            mainCamera.transform.LookAt(constructionMap.PreviewCameraLookTarget);
            return;
        }

        // Daytime City NewMap focal points per scenario!
        Vector3 pivot;
        float radius;
        float height;
        float speed;
        switch (entry.Kind)
        {
            case RescueScenarioKind.LostChild:
                pivot = new Vector3(9.5f, 3.5f, 24.0f);
                radius = 30f;
                height = 17f;
                speed = 9f;
                break;
            case RescueScenarioKind.ElectricalHazard:
                pivot = new Vector3(6.8f, 3.5f, -12.5f);
                radius = 30f;
                height = 16.5f;
                speed = 9.5f;
                break;
            default: // BuildingFire
                pivot = new Vector3(12f, 8f, 6f);
                radius = 56f;
                height = 31f;
                speed = 7.5f;
                break;
        }

        float rad = previewTime * speed * Mathf.Deg2Rad;
        Vector3 camTarget = pivot + new Vector3(Mathf.Cos(rad) * radius, height + Mathf.Sin(rad * 1.4f) * 2.5f, Mathf.Sin(rad) * radius);
        if ((mainCamera.transform.position - camTarget).sqrMagnitude > 120f * 120f)
            mainCamera.transform.position = camTarget;
        else
            mainCamera.transform.position = Vector3.Lerp(mainCamera.transform.position, camTarget, 1f - Mathf.Exp(-5f * Time.unscaledDeltaTime));

        mainCamera.transform.LookAt(pivot + Vector3.up * 2.5f);
    }

    private void SetModal(ModalPanel panel)
    {
        activeModal = activeModal == panel ? ModalPanel.None : panel;
        bool hasModal = activeModal != ModalPanel.None;

        if (hasModal)
        {
            isDraggingCarousel = false;
            dragOffsetUnits = 0f;
        }

        if (mainMenuContentGroup != null)
        {
            mainMenuContentGroup.alpha = hasModal ? 0.22f : 1f;
            mainMenuContentGroup.interactable = !hasModal;
            mainMenuContentGroup.blocksRaycasts = !hasModal;
        }

        if (modalBackdrop != null) modalBackdrop.SetActive(hasModal);
        if (handbookModal != null) handbookModal.SetActive(activeModal == ModalPanel.Handbook);
        if (settingsModal != null) settingsModal.SetActive(activeModal == ModalPanel.Settings);
        if (quitModal != null) quitModal.SetActive(activeModal == ModalPanel.QuitConfirm);
        if (activeModal == ModalPanel.Handbook) SelectHandbookTab(activeHandbookTab);
    }

    private static void QuitApplication()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ==================== SLIMUI + CAROUSEL UI BUILDER ====================

    private void BuildStartMenuUi()
    {
        CityUiKit.EnsureEventSystem();

        GameObject canvasObj = new GameObject("SlimUiStartMenuCanvas");
        menuCanvas = canvasObj.AddComponent<Canvas>();
        menuCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        menuCanvas.sortingOrder = 100;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        canvasObj.AddComponent<GraphicRaycaster>();

        menuRoot = new GameObject("StartMenuRoot", typeof(RectTransform));
        menuRoot.transform.SetParent(canvasObj.transform, false);
        CityUiKit.Stretch(menuRoot.GetComponent<RectTransform>(), 0f, 0f);

        // Subtle top + bottom vertical scrim so the LIVE 3D map preview stays crystal clear in the center!
        GameObject scrimObj = new GameObject("VerticalScrimBackdrop", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        scrimObj.transform.SetParent(menuRoot.transform, false);
        CityUiKit.Stretch(scrimObj.GetComponent<RectTransform>(), 0f, 0f);
        Image scrimImg = scrimObj.GetComponent<Image>();
        scrimImg.sprite = vignetteSprite;
        scrimImg.color = Color.white;
        scrimImg.raycastTarget = true;

        // Allow swiping anywhere on the background too!
        CarouselDragSurface bgDrag = scrimObj.AddComponent<CarouselDragSurface>();
        bgDrag.Init(OnCarouselDragBegin, OnCarouselDragDelta, OnCarouselDragEnd, OnCarouselWheel);

        // Wrap main menu UI inside a CanvasGroup so opening Settings/Quit dims & locks the entire background!
        GameObject mainContent = new GameObject("MainMenuContent", typeof(RectTransform), typeof(CanvasGroup));
        mainContent.transform.SetParent(menuRoot.transform, false);
        CityUiKit.Stretch(mainContent.GetComponent<RectTransform>(), 0f, 0f);
        mainMenuContentGroup = mainContent.GetComponent<CanvasGroup>();

        // Decorative SlimUI corners
        if (cornerDetailSprite != null)
        {
            CreateCornerOrnament(mainContent.transform, new Vector2(0f, 1f), new Vector2(18f, -18f), new Vector3(1f, 1f, 1f));
            CreateCornerOrnament(mainContent.transform, new Vector2(1f, 1f), new Vector2(-18f, -18f), new Vector3(-1f, 1f, 1f));
            CreateCornerOrnament(mainContent.transform, new Vector2(0f, 0f), new Vector2(18f, 18f), new Vector3(1f, -1f, 1f));
            CreateCornerOrnament(mainContent.transform, new Vector2(1f, 0f), new Vector2(-18f, 18f), new Vector3(-1f, -1f, 1f));
        }

        // View 1: SlimUI Modern Menu 1 Title Landing Screen (with big PLAY button!)
        titleLandingRoot = BuildTitleLandingScreen(mainContent.transform);

        // View 2: 7-Map Swipeable Carousel Selection Screen
        mapCarouselViewRoot = new GameObject("MapCarouselViewRoot", typeof(RectTransform));
        mapCarouselViewRoot.transform.SetParent(mainContent.transform, false);
        CityUiKit.Stretch(mapCarouselViewRoot.GetComponent<RectTransform>(), 0f, 0f);
        BuildTopHeaderBar(mapCarouselViewRoot.transform);
        BuildSwipeableMapCarousel(mapCarouselViewRoot.transform);

        // Full-screen dim/blur scrim behind Settings & Quit modals — blocks ALL background clicks & interactions!
        GameObject backdropObj = new GameObject("ModalDimBackdrop", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        backdropObj.transform.SetParent(menuRoot.transform, false);
        CityUiKit.Stretch(backdropObj.GetComponent<RectTransform>(), 0f, 0f);
        Image backdropImg = backdropObj.GetComponent<Image>();
        backdropImg.color = new Color(0.015f, 0.025f, 0.055f, 0.84f);
        backdropImg.raycastTarget = true;
        Button backdropBtn = backdropObj.GetComponent<Button>();
        backdropBtn.transition = Selectable.Transition.None;
        backdropBtn.onClick.AddListener(() =>
        {
            PlayClickSfx();
            SetModal(ModalPanel.None);
        });
        backdropObj.SetActive(false);
        modalBackdrop = backdropObj;

        handbookModal = BuildHandbookModal(menuRoot.transform);
        settingsModal = BuildSettingsModal(menuRoot.transform);
        quitModal = BuildQuitConfirmModal(menuRoot.transform);
    }

    private void BuildTopHeaderBar(Transform parent)
    {
        // Top-left title block (childForceExpandWidth = false so badge sits snugly beside title with zero overlap!)
        GameObject titleCol = new GameObject("TopTitleBlock", typeof(RectTransform));
        titleCol.transform.SetParent(parent, false);
        RectTransform tcRt = titleCol.GetComponent<RectTransform>();
        tcRt.anchorMin = new Vector2(0f, 1f);
        tcRt.anchorMax = new Vector2(0f, 1f);
        tcRt.pivot = new Vector2(0f, 1f);
        tcRt.anchoredPosition = new Vector2(36f, -18f);
        tcRt.sizeDelta = new Vector2(760f, 96f);

        VerticalLayoutGroup vlg = titleCol.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 6f;
        vlg.childAlignment = TextAnchor.UpperLeft;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandHeight = false;

        GameObject titleRow = new GameObject("TitleRow", typeof(RectTransform));
        titleRow.transform.SetParent(titleCol.transform, false);
        titleRow.AddComponent<LayoutElement>().minHeight = 40f;
        HorizontalLayoutGroup thlg = titleRow.AddComponent<HorizontalLayoutGroup>();
        thlg.spacing = 10f;
        thlg.childAlignment = TextAnchor.MiddleLeft;
        thlg.childControlWidth = false;
        thlg.childControlHeight = false;
        thlg.childForceExpandWidth = false;
        thlg.childForceExpandHeight = false;

        Text titleTxt = CityUiKit.CreateText("GameTitle", titleRow.transform, "ĐƯỜNG SỐNG", 34, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
        titleTxt.rectTransform.sizeDelta = new Vector2(246f, 40f);
        Shadow titleShadow = titleTxt.gameObject.AddComponent<Shadow>();
        titleShadow.effectColor = new Color(0.96f, 0.65f, 0.15f, 0.55f);
        titleShadow.effectDistance = new Vector2(0f, -2f);

        Image tagPill = CityUiKit.CreateRoundedImage("TagPill", titleRow.transform, new Color(0.86f, 0.24f, 0.14f, 0.95f), pill: true, raycastTarget: false);
        tagPill.rectTransform.sizeDelta = new Vector2(166f, 22f);
        Text tagTxt = CityUiKit.CreateText("Txt", tagPill.transform, "COMMUNITY RESCUE 3D", 10, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
        CityUiKit.Stretch(tagTxt.rectTransform, 6f, 0f);

        // Second row: Career Progress Pill + concise single-line mode subtitle!
        GameObject subRow = new GameObject("SubRow", typeof(RectTransform));
        subRow.transform.SetParent(titleCol.transform, false);
        subRow.AddComponent<LayoutElement>().minHeight = 24f;
        HorizontalLayoutGroup shlg = subRow.AddComponent<HorizontalLayoutGroup>();
        shlg.spacing = 12f;
        shlg.childAlignment = TextAnchor.MiddleLeft;
        shlg.childControlWidth = false;
        shlg.childControlHeight = false;
        shlg.childForceExpandWidth = false;
        shlg.childForceExpandHeight = false;

        Image progPill = CityUiKit.CreateRoundedImage("CareerProgPill", subRow.transform, new Color(0.08f, 0.14f, 0.26f, 0.94f), pill: true, raycastTarget: false);
        progPill.rectTransform.sizeDelta = new Vector2(256f, 24f);
        careerProgressPillText = CityUiKit.CreateText("Txt", progPill.transform, "★ 0/21  ·  TÌNH NGUYỆN VIÊN TẬP SỰ", 10, CityUiKit.TextGold, TextAnchor.MiddleCenter, FontStyle.Bold);
        CityUiKit.Stretch(careerProgressPillText.rectTransform, 8f, 0f);

        menuModeBadgeText = CityUiKit.CreateText(
            "Subtitle", subRow.transform,
            "LƯỚT CHỌN 1 TRONG 7 BẢN ĐỒ CỨU HỘ",
            11, CityUiKit.TextGold, TextAnchor.MiddleLeft, FontStyle.Bold);
        menuModeBadgeText.rectTransform.sizeDelta = new Vector2(460f, 22f);

        // Top-right compact utility buttons (total 5-button width = 622px <= 680px: 164px gap from badge, 34px safe right margin!)
        GameObject topBtns = new GameObject("TopUtilityButtons", typeof(RectTransform));
        topBtns.transform.SetParent(parent, false);
        RectTransform tbRt = topBtns.GetComponent<RectTransform>();
        tbRt.anchorMin = new Vector2(1f, 1f);
        tbRt.anchorMax = new Vector2(1f, 1f);
        tbRt.pivot = new Vector2(1f, 1f);
        tbRt.anchoredPosition = new Vector2(-34f, -22f);
        tbRt.sizeDelta = new Vector2(680f, 38f);

        HorizontalLayoutGroup bhlg = topBtns.AddComponent<HorizontalLayoutGroup>();
        bhlg.spacing = 8f;
        bhlg.childAlignment = TextAnchor.MiddleRight;
        bhlg.childControlWidth = true;
        bhlg.childControlHeight = true;
        bhlg.childForceExpandWidth = false;
        bhlg.childForceExpandHeight = false;

        Button backHomeBtn = CreateCompactSlimButton(topBtns.transform, "◀ TRANG CHỦ", 118f, new Color(0.76f, 0.84f, 0.96f, 0.92f), () =>
        {
            PlayClickSfx();
            SetMenuView(MenuView.TitleLanding);
        });
        backToTitleBtnObj = backHomeBtn.gameObject;

        Button resumeBtn = CreateCompactSlimButton(topBtns.transform, "▶ TIẾP TỤC", 114f, new Color(0.22f, 0.85f, 0.52f, 1f), CloseMenuAndResumeCurrent);
        resumeTopBtnObj = resumeBtn.gameObject;
        resumeTopBtnObj.SetActive(false);

        CreateCompactSlimButton(topBtns.transform, "SỔ TAY KỸ NĂNG", 136f, CityUiKit.BorderGold, () =>
        {
            PlayClickSfx();
            SetModal(ModalPanel.Handbook);
        });

        CreateCompactSlimButton(topBtns.transform, "CÀI ĐẶT & PHÍM", 136f, new Color(0.45f, 0.76f, 0.98f, 0.95f), () =>
        {
            PlayClickSfx();
            SetModal(ModalPanel.Settings);
        });

        CreateCompactSlimButton(topBtns.transform, "THOÁT", 86f, new Color(0.92f, 0.34f, 0.28f, 0.95f), () =>
        {
            PlayClickSfx();
            SetModal(ModalPanel.QuitConfirm);
        });
    }

    private void BuildSwipeableMapCarousel(Transform parent)
    {
        // Bottom-anchored Carousel Container so upper half showcases the LIVE 3D map!
        GameObject container = new GameObject("MapCarouselSection", typeof(RectTransform));
        container.transform.SetParent(parent, false);
        RectTransform cRt = container.GetComponent<RectTransform>();
        cRt.anchorMin = new Vector2(0.5f, 0f);
        cRt.anchorMax = new Vector2(0.5f, 0f);
        cRt.pivot = new Vector2(0.5f, 0f);
        cRt.anchoredPosition = new Vector2(0f, 14f);
        cRt.sizeDelta = new Vector2(1240f, 324f);

        // Swipeable viewport area
        GameObject viewport = new GameObject("CarouselViewport", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(RectMask2D));
        viewport.transform.SetParent(container.transform, false);
        RectTransform vpRt = viewport.GetComponent<RectTransform>();
        vpRt.anchorMin = new Vector2(0.5f, 1f);
        vpRt.anchorMax = new Vector2(0.5f, 1f);
        vpRt.pivot = new Vector2(0.5f, 1f);
        vpRt.anchoredPosition = new Vector2(0f, 0f);
        vpRt.sizeDelta = new Vector2(1100f, 274f);
        Image vpBg = viewport.GetComponent<Image>();
        vpBg.color = new Color(0f, 0f, 0f, 0.001f); // Transparent raycast catcher for smooth mouse swipe
        vpBg.raycastTarget = true;

        CarouselDragSurface dragSurface = viewport.AddComponent<CarouselDragSurface>();
        dragSurface.Init(OnCarouselDragBegin, OnCarouselDragDelta, OnCarouselDragEnd, OnCarouselWheel);

        // Build all 4 Map Cards inside viewport
        cardViews = new CarouselCardView[mapEntries.Length];
        for (int i = 0; i < mapEntries.Length; i++)
        {
            cardViews[i] = BuildMapCard(viewport.transform, mapEntries[i], i);
        }

        // Left & Right Arrow Buttons (◀ / ▶)
        CreateCarouselArrowButton(container.transform, "◀", new Vector2(-582f, 188f), () => StepSelection(-1));
        CreateCarouselArrowButton(container.transform, "▶", new Vector2(582f, 188f), () => StepSelection(1));

        // Bottom Pagination Dots + Hint Row
        GameObject footerBar = new GameObject("CarouselFooter", typeof(RectTransform));
        footerBar.transform.SetParent(container.transform, false);
        RectTransform fbRt = footerBar.GetComponent<RectTransform>();
        fbRt.anchorMin = new Vector2(0.5f, 0f);
        fbRt.anchorMax = new Vector2(0.5f, 0f);
        fbRt.pivot = new Vector2(0.5f, 0f);
        fbRt.anchoredPosition = new Vector2(0f, 2f);
        fbRt.sizeDelta = new Vector2(960f, 44f);

        // Dots row
        GameObject dotsRow = new GameObject("DotsRow", typeof(RectTransform));
        dotsRow.transform.SetParent(footerBar.transform, false);
        RectTransform drRt = dotsRow.GetComponent<RectTransform>();
        drRt.anchorMin = new Vector2(0.5f, 1f);
        drRt.anchorMax = new Vector2(0.5f, 1f);
        drRt.pivot = new Vector2(0.5f, 1f);
        drRt.anchoredPosition = new Vector2(0f, 0f);
        drRt.sizeDelta = new Vector2(200f, 16f);

        HorizontalLayoutGroup dhlg = dotsRow.AddComponent<HorizontalLayoutGroup>();
        dhlg.spacing = 10f;
        dhlg.childAlignment = TextAnchor.MiddleCenter;
        dhlg.childControlWidth = false;
        dhlg.childControlHeight = false;

        dotImages = new Image[mapEntries.Length];
        dotRects = new RectTransform[mapEntries.Length];
        for (int i = 0; i < mapEntries.Length; i++)
        {
            int idx = i;
            GameObject dotObj = new GameObject("Dot_" + i, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            dotObj.transform.SetParent(dotsRow.transform, false);
            Image dImg = dotObj.GetComponent<Image>();
            dImg.sprite = CityUiKit.GetPillSprite();
            dImg.type = Image.Type.Sliced;
            dImg.color = Color.white;
            dImg.rectTransform.sizeDelta = new Vector2(10f, 8f);
            Button dBtn = dotObj.GetComponent<Button>();
            dBtn.targetGraphic = dImg;
            dBtn.onClick.AddListener(() => SelectIndex(idx));
            dotImages[i] = dImg;
            dotRects[i] = dImg.rectTransform;
        }

        carouselCounterText = CityUiKit.CreateText(
            "CounterHint", footerBar.transform,
            "1 / 4   ·   Kéo chuột ngang, cuộn hoặc bấm ◀ ▶ để lướt chọn bản đồ   ·   Enter để vào ngay",
            11, new Color(0.84f, 0.9f, 0.98f, 0.85f), TextAnchor.MiddleCenter);
        RectTransform ctRt = carouselCounterText.rectTransform;
        ctRt.anchorMin = new Vector2(0f, 0f);
        ctRt.anchorMax = new Vector2(1f, 0f);
        ctRt.pivot = new Vector2(0.5f, 0f);
        ctRt.anchoredPosition = new Vector2(0f, 2f);
        ctRt.sizeDelta = new Vector2(0f, 20f);
    }

    private CarouselCardView BuildMapCard(Transform parent, MapEntry entry, int index)
    {
        Image card = CityUiKit.CreateBorderedCard("MapCard_" + index, parent, CityUiKit.CardBgDeep, entry.AccentColor, 2f);
        RectTransform rt = card.rectTransform;
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(CardWidth, CardHeight);

        CanvasGroup cg = card.gameObject.AddComponent<CanvasGroup>();

        // Clicking an unselected side card slides straight to it; dragging still slides smoothly!
        CarouselCardClickHelper clickHelper = card.gameObject.AddComponent<CarouselCardClickHelper>();
        clickHelper.Init(
            () => { if (selectedIndex != index) SelectIndex(index); },
            OnCarouselDragBegin, OnCarouselDragDelta, OnCarouselDragEnd, OnCarouselWheel);

        // Content container inside the card with generous spacing & zero vertical overflow overlap!
        GameObject body = new GameObject("CardBody", typeof(RectTransform));
        body.transform.SetParent(card.transform, false);
        CityUiKit.Stretch(body.GetComponent<RectTransform>(), 18f, 14f);

        VerticalLayoutGroup vlg = body.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 7f;
        vlg.childAlignment = TextAnchor.UpperLeft;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        // Row 1: Map Tag Pill + Emergency Hotline Pill
        GameObject topRow = new GameObject("TopBadges", typeof(RectTransform));
        topRow.transform.SetParent(body.transform, false);
        topRow.AddComponent<LayoutElement>().minHeight = 24f;
        HorizontalLayoutGroup topHlg = topRow.AddComponent<HorizontalLayoutGroup>();
        topHlg.spacing = 8f;
        topHlg.childAlignment = TextAnchor.MiddleLeft;
        topHlg.childControlWidth = false;
        topHlg.childControlHeight = false;
        topHlg.childForceExpandWidth = false;
        topHlg.childForceExpandHeight = false;

        Image mapPill = CityUiKit.CreateRoundedImage("MapPill", topRow.transform, entry.AccentColor, pill: true, raycastTarget: false);
        mapPill.rectTransform.sizeDelta = new Vector2(174f, 22f);
        Text mapPillTxt = CityUiKit.CreateText("Txt", mapPill.transform, entry.MapTag, 11, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
        CityUiKit.Stretch(mapPillTxt.rectTransform, 6f, 0f);

        Image hotPill = CityUiKit.CreateRoundedImage("HotPill", topRow.transform, new Color(0.13f, 0.20f, 0.33f, 1f), pill: true, raycastTarget: false);
        hotPill.rectTransform.sizeDelta = new Vector2(130f, 22f);
        Text hotTxt = CityUiKit.CreateText("Txt", hotPill.transform, entry.HotlineBadge, 11, CityUiKit.TextGold, TextAnchor.MiddleCenter, FontStyle.Bold);
        CityUiKit.Stretch(hotTxt.rectTransform, 6f, 0f);

        // Row 2: Map Title (strict single line)
        Text titleTxt = CityUiKit.CreateText("MapTitle", body.transform, entry.MapTitle, 20, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
        titleTxt.verticalOverflow = VerticalWrapMode.Truncate;
        titleTxt.gameObject.AddComponent<LayoutElement>().minHeight = 26f;

        // Row 3: Scenario Subtitle (strict single line)
        Text subTxt = CityUiKit.CreateText("ScenarioSub", body.transform, entry.ScenarioSubtitle, 12, CityUiKit.TextGold, TextAnchor.MiddleLeft, FontStyle.Bold);
        subTxt.verticalOverflow = VerticalWrapMode.Truncate;
        subTxt.gameObject.AddComponent<LayoutElement>().minHeight = 18f;

        // Row 4: Description (clean 2-line height with guaranteed clearance)
        Text descTxt = CityUiKit.CreateText("Desc", body.transform, entry.Description, 12, CityUiKit.TextPrimary, TextAnchor.UpperLeft);
        descTxt.lineSpacing = 1.25f;
        descTxt.verticalOverflow = VerticalWrapMode.Truncate;
        LayoutElement descLe = descTxt.gameObject.AddComponent<LayoutElement>();
        descLe.minHeight = 42f;
        descLe.preferredHeight = 44f;

        // Row 5: Meta info + Live saved stars/high-score badge (single line, never collides with button!)
        Text metaTxt = CityUiKit.CreateText("Meta", body.transform, entry.MetaInfo, 11, CityUiKit.TextMuted, TextAnchor.MiddleLeft);
        metaTxt.verticalOverflow = VerticalWrapMode.Truncate;
        metaTxt.gameObject.AddComponent<LayoutElement>().minHeight = 18f;

        // Row 6: Unified Rounded Action Button
        Button enterBtn = CreateCardLaunchButton(body.transform, "▶  VÀO BẢN ĐỒ NÀY", entry.AccentColor, () =>
        {
            if (selectedIndex != index)
            {
                SelectIndex(index);
                return;
            }
            LaunchSelectedMap();
        });

        return new CarouselCardView
        {
            Index = index,
            RootRt = rt,
            Group = cg,
            BorderImg = card,
            RecordText = metaTxt,
            EnterBtn = enterBtn,
            EnterBtnLabel = enterBtn.GetComponentInChildren<Text>(),
            AccentColor = entry.AccentColor
        };
    }

    private Button CreateCardLaunchButton(Transform parent, string label, Color accent, UnityEngine.Events.UnityAction onClick)
    {
        Color normalBg = new Color(accent.r * 0.84f, accent.g * 0.84f, accent.b * 0.84f, 1f);
        Button btn = CityUiKit.CreateRoundedButton(
            "EnterMapBtn", parent, label, 14, normalBg, Color.white, onClick, TextAnchor.MiddleCenter, pill: true);
        btn.gameObject.AddComponent<LayoutElement>().minHeight = 40f;
        btn.gameObject.AddComponent<SlimButtonHoverSfx>().Init(PlayHoverSfx);

        Text lbl = btn.GetComponentInChildren<Text>();
        if (lbl != null)
        {
            lbl.horizontalOverflow = HorizontalWrapMode.Overflow;
            lbl.rectTransform.offsetMin = Vector2.zero;
            lbl.rectTransform.offsetMax = Vector2.zero;
        }
        return btn;
    }

    private void CreateCarouselArrowButton(Transform parent, string symbol, Vector2 pos, UnityEngine.Events.UnityAction onClick)
    {
        Button btn = CityUiKit.CreateRoundedButton(
            "CarouselArrow_" + symbol, parent, symbol, 22,
            new Color(0.08f, 0.12f, 0.22f, 0.94f), CityUiKit.TextGold, onClick, TextAnchor.MiddleCenter, pill: true);
        RectTransform rt = btn.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0f);
        rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(54f, 54f);
        btn.gameObject.AddComponent<SlimButtonHoverSfx>().Init(PlayHoverSfx);
    }

    private Button CreateCompactSlimButton(Transform parent, string label, float width, Color borderTint, UnityEngine.Events.UnityAction onClick)
    {
        // Clean unified rounded bordered button (single-line text with generous padding!)
        Image border = CityUiKit.CreateBorderedCard("TopBtn_" + label, parent, new Color(0.07f, 0.105f, 0.18f, 0.96f), borderTint, 1.5f, pill: true);
        border.rectTransform.sizeDelta = new Vector2(width, 38f);
        LayoutElement le = border.gameObject.AddComponent<LayoutElement>();
        le.minWidth = width;
        le.preferredWidth = width;
        le.minHeight = 38f;
        le.preferredHeight = 38f;

        Image fillImg = border.transform.Find("Fill")?.GetComponent<Image>();
        Button btn = border.gameObject.AddComponent<Button>();
        btn.targetGraphic = fillImg != null ? fillImg : border;

        Color baseCol = new Color(0.07f, 0.105f, 0.18f, 0.96f);
        ColorBlock cb = btn.colors;
        cb.normalColor = baseCol;
        cb.highlightedColor = Color.Lerp(baseCol, borderTint, 0.28f);
        cb.pressedColor = Color.Lerp(baseCol, borderTint, 0.45f);
        cb.selectedColor = cb.highlightedColor;
        cb.fadeDuration = 0.08f;
        btn.colors = cb;

        if (onClick != null) btn.onClick.AddListener(onClick);
        border.gameObject.AddComponent<SlimButtonHoverSfx>().Init(PlayHoverSfx);

        Text txt = CityUiKit.CreateText("Lbl", border.transform, label, 13, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
        txt.horizontalOverflow = HorizontalWrapMode.Overflow;
        CityUiKit.Stretch(txt.rectTransform, 8f, 0f);
        return btn;
    }

    private void CreateCornerOrnament(Transform parent, Vector2 anchor, Vector2 pos, Vector3 scale)
    {
        GameObject obj = new GameObject("CornerDetail", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        obj.transform.SetParent(parent, false);
        Image img = obj.GetComponent<Image>();
        img.sprite = cornerDetailSprite;
        img.color = new Color(0.96f, 0.76f, 0.28f, 0.55f);
        img.raycastTarget = false;
        RectTransform rt = img.rectTransform;
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(36f, 36f);
        rt.localScale = scale;
    }

    private void SetMenuView(MenuView view)
    {
        activeView = view;
        isDraggingCarousel = false;
        dragOffsetUnits = 0f;
        if (titleLandingRoot != null) titleLandingRoot.SetActive(view == MenuView.TitleLanding);
        if (mapCarouselViewRoot != null) mapCarouselViewRoot.SetActive(view == MenuView.MapCarousel);
        if (titleResumeBtnObj != null) titleResumeBtnObj.SetActive(HasGameStarted);
        if (view == MenuView.TitleLanding && titlePlayBtnRt != null)
            titlePlayBtnRt.localScale = Vector3.one;
    }

    private GameObject BuildTitleLandingScreen(Transform parent)
    {
        GameObject root = new GameObject("SlimUiTitleLandingScreen", typeof(RectTransform));
        root.transform.SetParent(parent, false);
        CityUiKit.Stretch(root.GetComponent<RectTransform>(), 0f, 0f);

        // Left cinematic SlimUI Modern Menu 1 vertical panel (leaves right 60% crystal clear for live 3D city!)
        GameObject leftPanel = new GameObject("SlimUiLeftMenuPanel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        leftPanel.transform.SetParent(root.transform, false);
        RectTransform lpRt = leftPanel.GetComponent<RectTransform>();
        lpRt.anchorMin = new Vector2(0f, 0f);
        lpRt.anchorMax = new Vector2(0f, 1f);
        lpRt.pivot = new Vector2(0f, 0.5f);
        lpRt.anchoredPosition = new Vector2(0f, 0f);
        lpRt.sizeDelta = new Vector2(490f, 0f);
        Image lpImg = leftPanel.GetComponent<Image>();
        lpImg.color = new Color(0.03f, 0.06f, 0.12f, 0.82f);
        lpImg.raycastTarget = false;

        // Vertical gold SlimUI accent rail along right border of the left menu column
        GameObject rail = new GameObject("SlimGoldRail", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        rail.transform.SetParent(leftPanel.transform, false);
        RectTransform rRt = rail.GetComponent<RectTransform>();
        rRt.anchorMin = new Vector2(1f, 0f);
        rRt.anchorMax = new Vector2(1f, 1f);
        rRt.pivot = new Vector2(1f, 0.5f);
        rRt.sizeDelta = new Vector2(3f, 0f);
        rail.GetComponent<Image>().color = new Color(0.96f, 0.72f, 0.18f, 0.78f);

        // Centered vertical content stack inside left panel
        GameObject col = new GameObject("TitleMenuColumn", typeof(RectTransform));
        col.transform.SetParent(leftPanel.transform, false);
        RectTransform colRt = col.GetComponent<RectTransform>();
        colRt.anchorMin = new Vector2(0.5f, 0.5f);
        colRt.anchorMax = new Vector2(0.5f, 0.5f);
        colRt.pivot = new Vector2(0.5f, 0.5f);
        colRt.anchoredPosition = new Vector2(-4f, 6f);
        colRt.sizeDelta = new Vector2(396f, 560f);

        VerticalLayoutGroup vlg = col.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 12f;
        vlg.childAlignment = TextAnchor.UpperLeft;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        // Top rescue badge pill
        Image badge = CityUiKit.CreateRoundedImage("LandingBadge", col.transform, new Color(0.84f, 0.22f, 0.14f, 0.96f), pill: true, raycastTarget: false);
        badge.gameObject.AddComponent<LayoutElement>().minHeight = 26f;
        Text badgeTxt = CityUiKit.CreateText("Txt", badge.transform, "CỨU HỘ CỘNG ĐỒNG 3D  ·  07 BẢN ĐỒ THỰC TẾ", 11, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
        CityUiKit.Stretch(badgeTxt.rectTransform, 10f, 0f);

        // Hero Game Title
        Text heroTitle = CityUiKit.CreateText("HeroTitle", col.transform, "ĐƯỜNG SỐNG", 50, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
        heroTitle.gameObject.AddComponent<LayoutElement>().minHeight = 60f;
        Shadow heroShadow = heroTitle.gameObject.AddComponent<Shadow>();
        heroShadow.effectColor = new Color(0.96f, 0.66f, 0.14f, 0.65f);
        heroShadow.effectDistance = new Vector2(0f, -3f);

        Text heroSub = CityUiKit.CreateText("HeroSub", col.transform, "COMMUNITY RESCUE  ·  MÔ PHỎNG HỖ TRỢ QUYẾT ĐỊNH", 12, CityUiKit.TextGold, TextAnchor.MiddleLeft, FontStyle.Bold);
        heroSub.gameObject.AddComponent<LayoutElement>().minHeight = 20f;

        // SlimUI decorative line separator
        GameObject lineObj = new GameObject("SlimDetailDivider", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        lineObj.transform.SetParent(col.transform, false);
        lineObj.AddComponent<LayoutElement>().minHeight = 8f;
        Image lineImg = lineObj.GetComponent<Image>();
        lineImg.sprite = detailLineSprite != null ? detailLineSprite : CityUiKit.GetRoundedSprite();
        lineImg.color = new Color(0.96f, 0.74f, 0.22f, 0.85f);
        lineImg.raycastTarget = false;

        // Live Career Progress Pill on Title Screen
        Image progCard = CityUiKit.CreateRoundedImage("TitleCareerPill", col.transform, new Color(0.08f, 0.14f, 0.26f, 0.94f), pill: true, raycastTarget: false);
        progCard.gameObject.AddComponent<LayoutElement>().minHeight = 30f;
        titleCareerProgressText = CityUiKit.CreateText("Txt", progCard.transform, "★ 0/21  ·  TÌNH NGUYỆN VIÊN TẬP SỰ", 11, CityUiKit.TextGold, TextAnchor.MiddleCenter, FontStyle.Bold);
        CityUiKit.Stretch(titleCareerProgressText.rectTransform, 10f, 0f);

        // Small spacer before buttons
        GameObject sp = new GameObject("Spacer", typeof(RectTransform));
        sp.transform.SetParent(col.transform, false);
        sp.AddComponent<LayoutElement>().minHeight = 10f;

        // PRIMARY HERO BUTTON: PLAY (SlimUI Modern Menu 1 style!)
        Button playBtn = CreateLandingSlimButton(
            col.transform,
            "▶   PLAY  ·  BẮT ĐẦU CHƠI",
            60f,
            19,
            new Color(0.94f, 0.56f, 0.10f, 1f),
            new Color(1f, 0.72f, 0.22f, 1f),
            Color.white,
            isPrimary: true,
            () =>
            {
                PlayStartSfx();
                SetMenuView(MenuView.MapCarousel);
            });
        titlePlayBtnRt = playBtn.GetComponent<RectTransform>();

        // Resume button (only visible if player already entered a map and returned to Title)
        Button resumeTitleBtn = CreateLandingSlimButton(
            col.transform,
            "▶   TIẾP TỤC MÀN ĐANG CHƠI",
            46f,
            14,
            new Color(0.14f, 0.56f, 0.34f, 0.96f),
            new Color(0.20f, 0.72f, 0.44f, 1f),
            Color.white,
            isPrimary: false,
            CloseMenuAndResumeCurrent);
        titleResumeBtnObj = resumeTitleBtn.gameObject;
        titleResumeBtnObj.SetActive(false);

        // Secondary SlimUI Buttons: Sổ tay, Cài đặt, Thoát
        CreateLandingSlimButton(
            col.transform,
            "SỔ TAY KỸ NĂNG  &  CHỨNG NHẬN",
            46f,
            14,
            new Color(0.10f, 0.17f, 0.30f, 0.94f),
            new Color(0.18f, 0.28f, 0.46f, 1f),
            CityUiKit.TextGold,
            isPrimary: false,
            () =>
            {
                PlayClickSfx();
                SetModal(ModalPanel.Handbook);
            });

        CreateLandingSlimButton(
            col.transform,
            "CÀI ĐẶT  &  HƯỚNG DẪN PHÍM",
            46f,
            14,
            new Color(0.10f, 0.17f, 0.30f, 0.94f),
            new Color(0.18f, 0.28f, 0.46f, 1f),
            Color.white,
            isPrimary: false,
            () =>
            {
                PlayClickSfx();
                SetModal(ModalPanel.Settings);
            });

        CreateLandingSlimButton(
            col.transform,
            "THOÁT TRÒ CHƠI",
            44f,
            13,
            new Color(0.32f, 0.12f, 0.14f, 0.92f),
            new Color(0.56f, 0.18f, 0.18f, 1f),
            new Color(1f, 0.86f, 0.84f, 1f),
            isPrimary: false,
            () =>
            {
                PlayClickSfx();
                SetModal(ModalPanel.QuitConfirm);
            });

        // Bottom-right sleek prompt badge over live 3D city view
        Image hintPill = CityUiKit.CreateBorderedCard("LandingBottomHint", root.transform, new Color(0.04f, 0.08f, 0.16f, 0.86f), CityUiKit.BorderGold, 1.2f, pill: true);
        RectTransform hpRt = hintPill.rectTransform;
        hpRt.anchorMin = new Vector2(1f, 0f);
        hpRt.anchorMax = new Vector2(1f, 0f);
        hpRt.pivot = new Vector2(1f, 0f);
        hpRt.anchoredPosition = new Vector2(-34f, 26f);
        hpRt.sizeDelta = new Vector2(468f, 34f);
        Text hpTxt = CityUiKit.CreateText("Txt", hintPill.transform, "Nhấn PLAY hoặc phím Enter để vào chọn 07 bản đồ cứu hộ", 12, CityUiKit.TextPrimary, TextAnchor.MiddleCenter, FontStyle.Bold);
        CityUiKit.Stretch(hpTxt.rectTransform, 14f, 0f);

        return root;
    }

    private Button CreateLandingSlimButton(
        Transform parent, string label, float height, int fontSize,
        Color normalBg, Color hoverBg, Color textColor, bool isPrimary, UnityEngine.Events.UnityAction onClick)
    {
        GameObject obj = new GameObject("SlimLandingBtn_" + label, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        obj.transform.SetParent(parent, false);
        LayoutElement le = obj.AddComponent<LayoutElement>();
        le.minHeight = height;
        le.preferredHeight = height;

        Image img = obj.GetComponent<Image>();
        img.sprite = CityUiKit.GetRoundedSprite();
        img.type = Image.Type.Sliced;
        img.color = Color.white;

        // Layer authentic SlimUI Modern Menu 1 decorative frame cleanly over the solid readable fill
        if (btnNormalSprite != null)
        {
            GameObject frameObj = new GameObject("SlimUiFrameOverlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            frameObj.transform.SetParent(obj.transform, false);
            CityUiKit.Stretch(frameObj.GetComponent<RectTransform>(), 0f, 0f);
            Image fImg = frameObj.GetComponent<Image>();
            fImg.sprite = isPrimary && btnHoverSprite != null ? btnHoverSprite : btnNormalSprite;
            fImg.type = Image.Type.Simple;
            fImg.preserveAspect = false;
            fImg.color = isPrimary
                ? new Color(1f, 0.94f, 0.65f, 0.72f)
                : new Color(0.75f, 0.88f, 1f, 0.45f);
            fImg.raycastTarget = false;
        }

        Outline outline = obj.AddComponent<Outline>();
        outline.effectColor = isPrimary
            ? new Color(1f, 0.90f, 0.45f, 0.95f)
            : new Color(0.36f, 0.54f, 0.82f, 0.55f);
        outline.effectDistance = isPrimary ? new Vector2(2.0f, -2.0f) : new Vector2(1.2f, -1.2f);

        Button btn = obj.GetComponent<Button>();
        btn.targetGraphic = img;
        btn.transition = Selectable.Transition.ColorTint;
        ColorBlock cb = btn.colors;
        cb.normalColor = normalBg;
        cb.highlightedColor = hoverBg;
        cb.pressedColor = Color.Lerp(normalBg, Color.black, 0.16f);
        cb.selectedColor = hoverBg;
        cb.colorMultiplier = 1f;
        btn.colors = cb;
        btn.onClick.AddListener(onClick);

        Text txt = CityUiKit.CreateText("Label", obj.transform, label, fontSize, textColor, TextAnchor.MiddleCenter, FontStyle.Bold);
        CityUiKit.Stretch(txt.rectTransform, 14f, 0f);

        obj.AddComponent<SlimButtonHoverSfx>().Init(PlayHoverSfx);
        return btn;
    }

    // ==================== CAROUSEL INTERACTION & ANIMATION ====================

    private void OnCarouselDragBegin()
    {
        if (activeModal != ModalPanel.None || activeView != MenuView.MapCarousel) return;
        isDraggingCarousel = true;
        dragOffsetUnits = 0f;
    }

    private void OnCarouselDragDelta(float pixelDeltaX)
    {
        if (activeModal != ModalPanel.None || activeView != MenuView.MapCarousel || !isDraggingCarousel) return;
        dragOffsetUnits -= pixelDeltaX / CardSpacing;
        float minDrag = -selectedIndex - 0.35f;
        float maxDrag = (mapEntries.Length - 1 - selectedIndex) + 0.35f;
        dragOffsetUnits = Mathf.Clamp(dragOffsetUnits, minDrag, maxDrag);
    }

    private void OnCarouselDragEnd()
    {
        if (activeModal != ModalPanel.None || activeView != MenuView.MapCarousel || !isDraggingCarousel) return;
        isDraggingCarousel = false;
        int targetIdx = selectedIndex;
        if (dragOffsetUnits > 0.16f) targetIdx = selectedIndex + 1;
        else if (dragOffsetUnits < -0.16f) targetIdx = selectedIndex - 1;
        else targetIdx = Mathf.RoundToInt(selectedIndex + dragOffsetUnits);

        dragOffsetUnits = 0f;
        SelectIndex(targetIdx);
    }

    private void OnCarouselWheel(float scrollDeltaY)
    {
        if (activeModal != ModalPanel.None || activeView != MenuView.MapCarousel) return;
        if (scrollDeltaY < -0.05f) StepSelection(1);
        else if (scrollDeltaY > 0.05f) StepSelection(-1);
    }

    private void UpdateCarouselVisuals()
    {
        if (cardViews == null) return;

        for (int i = 0; i < cardViews.Length; i++)
        {
            CarouselCardView cv = cardViews[i];
            float rel = i - visualCarouselPos;
            float absRel = Mathf.Abs(rel);

            float x = rel * CardSpacing;
            float y = -Mathf.Min(absRel, 1.5f) * 14f;
            float scale = Mathf.Lerp(1.0f, 0.84f, Mathf.Clamp01(absRel));
            float alpha = Mathf.Clamp01(1.18f - absRel * 0.56f);

            cv.RootRt.anchoredPosition = new Vector2(x, y);
            cv.RootRt.localScale = Vector3.one * scale;
            cv.Group.alpha = alpha;

            bool isFocused = i == selectedIndex;
            cv.BorderImg.color = isFocused
                ? Color.Lerp(cv.AccentColor, CityUiKit.BorderGold, 0.35f)
                : new Color(0.28f, 0.38f, 0.56f, 0.8f);
            if (cv.EnterBtnLabel != null)
            {
                cv.EnterBtnLabel.text = isFocused ? "▶   VÀO BẢN ĐỒ NÀY" : "BẤM ĐỂ CHỌN BẢN ĐỒ";
            }
        }

        // Bring focused card to front so its glow/shadow sits cleanly above side cards
        if (selectedIndex >= 0 && selectedIndex < cardViews.Length)
        {
            cardViews[selectedIndex].RootRt.SetAsLastSibling();
        }
    }

    private void RefreshCarouselMetadata()
    {
        if (dotImages != null)
        {
            for (int i = 0; i < dotImages.Length; i++)
            {
                bool active = i == selectedIndex;
                dotImages[i].color = active ? mapEntries[selectedIndex].AccentColor : new Color(0.75f, 0.82f, 0.94f, 0.38f);
                dotRects[i].sizeDelta = active ? new Vector2(28f, 8f) : new Vector2(10f, 8f);
            }
        }

        if (carouselCounterText != null)
        {
            carouselCounterText.text =
                $"{selectedIndex + 1} / {mapEntries.Length}   ·   Kéo chuột ngang, cuộn hoặc bấm ◀ ▶ để lướt chọn bản đồ   ·   Enter để vào ngay";
        }
    }

    // ==================== SỔ TAY KỸ NĂNG SỐNG (HANDBOOK MODAL) ====================

    private void RefreshSavedProgressUi()
    {
        int stars = CityRescueProgress.GetTotalStarsEarned();
        string rank = CityRescueProgress.GetVolunteerRankTitle();
        string progressStr = $"★ {stars}/{CityRescueProgress.MaxTotalStars}  ·  {rank}";

        if (careerProgressPillText != null)
            careerProgressPillText.text = progressStr;
        if (titleCareerProgressText != null)
            titleCareerProgressText.text = progressStr;

        if (cardViews == null || mapEntries == null) return;
        for (int i = 0; i < cardViews.Length && i < mapEntries.Length; i++)
        {
            Text recTxt = cardViews[i].RecordText;
            if (recTxt == null) continue;
            CityRescueProgress.MissionRecord rec = CityRescueProgress.GetRecord(mapEntries[i].Kind);
            if (rec.HasCompleted)
            {
                string starsStr = FireMissionSession.FormatStars(rec.BestStars, 3);
                recTxt.text = $"<color=#FFD961>{starsStr}</color>  <color=#5EE89B>✓ Kỷ lục {rec.BestScore}/100</color>  ·  {mapEntries[i].MetaInfo}";
            }
            else
            {
                recTxt.text = $"☆☆☆ Chưa hoàn thành  ·  {mapEntries[i].MetaInfo}";
            }
        }
    }

    private GameObject BuildHandbookModal(Transform parent)
    {
        Image card = CreateCenteredModalCard("HandbookModal", parent, 620f);
        Transform content = card.transform;

        CreateModalHeader(content, "SỔ TAY KỸ NĂNG SỐNG · ĐƯỜNG SỐNG",
            "Tổng hợp kiến thức sinh tồn, PCCC & sơ cứu khẩn cấp áp dụng ngoài đời thực",
            () => SetModal(ModalPanel.None));

        // 8 Category Tabs arranged neatly in 2 rows of 4 (7 Life-Skills Topics + ★ Certificate!)
        GameObject tabGridObj = new GameObject("HandbookTabsGrid", typeof(RectTransform));
        tabGridObj.transform.SetParent(content, false);
        tabGridObj.AddComponent<LayoutElement>().minHeight = 76f;
        GridLayoutGroup tgrid = tabGridObj.AddComponent<GridLayoutGroup>();
        tgrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        tgrid.constraintCount = 4;
        tgrid.cellSize = new Vector2(140f, 34f);
        tgrid.spacing = new Vector2(6f, 6f);
        tgrid.childAlignment = TextAnchor.MiddleCenter;

        var entries = CityRescueProgress.HandbookEntries;
        handbookTabButtons = new Button[entries.Length + 1];
        for (int i = 0; i < entries.Length; i++)
        {
            int idx = i;
            Button tabBtn = CityUiKit.CreateRoundedButton(
                "Tab_" + i, tabGridObj.transform, entries[i].TabLabel, 11,
                Color.white, CityUiKit.TextPrimary, () =>
                {
                    PlayClickSfx();
                    SelectHandbookTab(idx);
                }, TextAnchor.MiddleCenter, pill: true);
            Outline tabOutline = tabBtn.gameObject.AddComponent<Outline>();
            tabOutline.effectColor = new Color(1f, 0.92f, 0.55f, 0f);
            tabOutline.effectDistance = new Vector2(1.8f, -1.8f);
            tabBtn.gameObject.AddComponent<SlimButtonHoverSfx>().Init(PlayHoverSfx);
            handbookTabButtons[i] = tabBtn;
        }

        int certIdx = entries.Length;
        Button certTabBtn = CityUiKit.CreateRoundedButton(
            "Tab_Certificate", tabGridObj.transform, "★ CHỨNG NHẬN", 11,
            Color.white, CityUiKit.TextGold, () =>
            {
                PlayClickSfx();
                SelectHandbookTab(certIdx);
            }, TextAnchor.MiddleCenter, pill: true);
        Outline certOutline = certTabBtn.gameObject.AddComponent<Outline>();
        certOutline.effectColor = new Color(1f, 0.92f, 0.55f, 0f);
        certOutline.effectDistance = new Vector2(1.8f, -1.8f);
        certTabBtn.gameObject.AddComponent<SlimButtonHoverSfx>().Init(PlayHoverSfx);
        handbookTabButtons[certIdx] = certTabBtn;

        // Info box
        Image infoBox = CityUiKit.CreateRoundedImage("HandbookContentBox", content, new Color(0.06f, 0.13f, 0.17f, 1f), false, false);
        VerticalLayoutGroup ivlg = infoBox.gameObject.AddComponent<VerticalLayoutGroup>();
        ivlg.padding = new RectOffset(16, 16, 14, 14);
        ivlg.spacing = 8f;
        ivlg.childControlWidth = true;
        ivlg.childControlHeight = true;

        // Top meta row: Hotline + Saved stars
        GameObject metaRow = new GameObject("MetaRow", typeof(RectTransform));
        metaRow.transform.SetParent(infoBox.transform, false);
        metaRow.AddComponent<LayoutElement>().minHeight = 20f;
        HorizontalLayoutGroup mhlg = metaRow.AddComponent<HorizontalLayoutGroup>();
        mhlg.childControlWidth = true;
        mhlg.childControlHeight = true;
        mhlg.childForceExpandWidth = false;

        handbookHotlineText = CityUiKit.CreateText("Hotline", metaRow.transform, "", 12, CityUiKit.TextGold, TextAnchor.MiddleLeft, FontStyle.Bold);
        handbookHotlineText.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

        handbookRecordText = CityUiKit.CreateText("Record", metaRow.transform, "", 12, new Color(0.45f, 0.96f, 0.68f, 1f), TextAnchor.MiddleRight, FontStyle.Bold);
        handbookRecordText.gameObject.AddComponent<LayoutElement>().preferredWidth = 240f;

        handbookTitleText = CityUiKit.CreateText("TopicTitle", infoBox.transform, "", 14, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
        handbookTitleText.gameObject.AddComponent<LayoutElement>().minHeight = 22f;

        CityUiKit.CreateDivider("TopicDiv", infoBox.transform);

        handbookBodyText = CityUiKit.CreateText("TipsBody", infoBox.transform, "", 13, CityUiKit.TextPrimary, TextAnchor.UpperLeft);
        handbookBodyText.lineSpacing = 1.42f;
        handbookBodyText.gameObject.AddComponent<LayoutElement>().minHeight = 145f;

        // Footer action row: Reset Progress + Back
        GameObject footRow = new GameObject("HandbookFooter", typeof(RectTransform));
        footRow.transform.SetParent(content, false);
        footRow.AddComponent<LayoutElement>().minHeight = 40f;
        HorizontalLayoutGroup fhlg = footRow.AddComponent<HorizontalLayoutGroup>();
        fhlg.spacing = 12f;
        fhlg.childControlWidth = true;
        fhlg.childControlHeight = true;
        fhlg.childForceExpandWidth = false;

        Button resetBtn = CityUiKit.CreateRoundedButton("ResetProgBtn", footRow.transform, "ĐẶT LẠI TIẾN ĐỘ", 12,
            new Color(0.32f, 0.14f, 0.16f, 0.95f), CityUiKit.TextPrimary, () =>
            {
                PlayClickSfx();
                CityRescueProgress.ResetAllProgress();
                RefreshSavedProgressUi();
                SelectHandbookTab(activeHandbookTab);
            }, TextAnchor.MiddleCenter, pill: true);
        LayoutElement rle = resetBtn.gameObject.AddComponent<LayoutElement>();
        rle.minWidth = 165f;
        rle.preferredWidth = 165f;
        resetBtn.gameObject.AddComponent<SlimButtonHoverSfx>().Init(PlayHoverSfx);

        Button closeBtn = CityUiKit.CreateRoundedButton("CloseHandbookBtn", footRow.transform, "QUAY LẠI MÀN HÌNH CHÍNH", 13,
            CityUiKit.SubCardBg, Color.white, () =>
            {
                PlayClickSfx();
                SetModal(ModalPanel.None);
            }, TextAnchor.MiddleCenter, pill: true);
        closeBtn.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        closeBtn.gameObject.AddComponent<SlimButtonHoverSfx>().Init(PlayHoverSfx);

        card.gameObject.SetActive(false);
        return card.gameObject;
    }

    private void SelectHandbookTab(int index)
    {
        var entries = CityRescueProgress.HandbookEntries;
        int certTabIndex = entries.Length;
        activeHandbookTab = Mathf.Clamp(index, 0, certTabIndex);

        if (handbookTabButtons != null)
        {
            Color inactiveBg = new Color(0.10f, 0.14f, 0.22f, 0.96f);
            Color inactiveHover = new Color(0.18f, 0.24f, 0.36f, 1f);
            for (int i = 0; i < handbookTabButtons.Length; i++)
            {
                Button btn = handbookTabButtons[i];
                if (btn == null) continue;
                bool active = i == activeHandbookTab;
                bool isCert = i == certTabIndex;
                Color activeCol = i < entries.Length
                    ? Color.Lerp(entries[i].AccentColor, Color.white, 0.08f)
                    : new Color(0.86f, 0.62f, 0.12f, 1f);

                // Keep Graphic base color pure white so ColorBlock tints directly (no dark-navy multiplication!)
                Image tabImg = btn.GetComponent<Image>();
                if (tabImg != null) tabImg.color = Color.white;

                ColorBlock cb = btn.colors;
                cb.normalColor = active ? activeCol : inactiveBg;
                cb.highlightedColor = active ? Color.Lerp(activeCol, Color.white, 0.14f) : inactiveHover;
                cb.pressedColor = active ? Color.Lerp(activeCol, Color.black, 0.12f) : new Color(0.14f, 0.19f, 0.29f, 1f);
                cb.selectedColor = cb.normalColor;
                cb.colorMultiplier = 1f;
                btn.colors = cb;

                Text lbl = btn.GetComponentInChildren<Text>(true);
                if (lbl != null)
                {
                    lbl.fontStyle = active ? FontStyle.Bold : FontStyle.Normal;
                    lbl.color = active
                        ? Color.white
                        : (isCert ? CityUiKit.TextGold : new Color(0.76f, 0.82f, 0.92f, 0.92f));
                }

                Outline outline = btn.GetComponent<Outline>();
                if (outline != null)
                {
                    outline.effectColor = active
                        ? new Color(1f, 0.94f, 0.62f, 0.95f)
                        : new Color(0f, 0f, 0f, 0f);
                }
            }
        }

        if (activeHandbookTab == certTabIndex)
        {
            int done = CityRescueProgress.GetCompletedScenarioTypesCount();
            int stars = CityRescueProgress.GetTotalStarsEarned();
            int avg = CityRescueProgress.GetAverageBestScore();
            string rank = CityRescueProgress.GetVolunteerRankTitle();

            if (handbookHotlineText != null)
                handbookHotlineText.text = $"CẤP BẬC: {rank}";
            if (handbookRecordText != null)
                handbookRecordText.text = done >= CityRescueProgress.TotalScenarioCount
                    ? "★ ĐÃ ĐẠT CHỨNG NHẬN"
                    : $"Tiến độ: {done}/{CityRescueProgress.TotalScenarioCount} bản đồ";
            if (handbookTitleText != null)
                handbookTitleText.text = "CHỨNG NHẬN TÌNH NGUYỆN VIÊN CỨU HỘ · ĐƯỜNG SỐNG";

            if (handbookBodyText != null)
            {
                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                sb.AppendLine($"<color=#FFD961><b>Tổng sao tích lũy:</b></color>  {stars} / {CityRescueProgress.MaxTotalStars} ★     ·     <color=#FFD961><b>Điểm TB:</b></color>  {avg} / 100");
                for (int i = 0; i < entries.Length; i++)
                {
                    var rec = CityRescueProgress.GetRecord(entries[i].Kind);
                    string mark = rec.HasCompleted
                        ? $"<color=#5EE89B>✓ {FireMissionSession.FormatStars(rec.BestStars, 3)} ({rec.BestScore}/100)</color>"
                        : "<color=#94A8C4>○ Chưa hoàn thành</color>";
                    sb.AppendLine($"  ·  <b>{entries[i].TabLabel}:</b>  {mark}");
                }
                sb.Append(done >= CityRescueProgress.TotalScenarioCount
                    ? "<color=#5EE89B><b>Chúc mừng! Bạn đã hoàn thành trọn bộ 7 chuyên đề ĐƯỜNG SỐNG!</b></color>"
                    : "<color=#F5B841>Hoàn thành đủ 7 bản đồ cứu hộ để mở khóa danh hiệu ANH HÙNG ĐƯỜNG SỐNG!</color>");
                handbookBodyText.text = sb.ToString();
            }
            return;
        }

        var entry = entries[activeHandbookTab];
        if (handbookHotlineText != null) handbookHotlineText.text = entry.Hotline;
        if (handbookTitleText != null) handbookTitleText.text = entry.FullTitle;

        if (handbookRecordText != null)
        {
            var rec = CityRescueProgress.GetRecord(entry.Kind);
            handbookRecordText.text = rec.HasCompleted
                ? $"{FireMissionSession.FormatStars(rec.BestStars, 3)}  ·  Kỷ lục {rec.BestScore}/100 ({rec.CompletedCount} lần)"
                : "☆☆☆  Chưa hoàn thành";
        }

        if (handbookBodyText != null && entry.Tips != null)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            for (int i = 0; i < entry.Tips.Length; i++)
            {
                if (i > 0) sb.Append('\n');
                sb.Append($"<color=#F5B841><b>0{i + 1}.</b></color>  {entry.Tips[i]}");
            }
            handbookBodyText.text = sb.ToString();
        }
    }

    // ==================== MODAL POPUPS (SETTINGS & QUIT) ====================

    private GameObject BuildSettingsModal(Transform parent)
    {
        Image card = CreateCenteredModalCard("SettingsModal", parent, 600f);
        Transform content = card.transform;

        CreateModalHeader(content, "HƯỚNG DẪN & CÀI ĐẶT", "Điều chỉnh âm thanh và xem nhanh các phím điều khiển", () => SetModal(ModalPanel.None));

        Image audioBox = CityUiKit.CreateRoundedImage("AudioBox", content, CityUiKit.SubCardBg, false, false);
        VerticalLayoutGroup aVlg = audioBox.gameObject.AddComponent<VerticalLayoutGroup>();
        aVlg.padding = new RectOffset(14, 14, 12, 12);
        aVlg.spacing = 10f;
        aVlg.childControlWidth = true;
        aVlg.childControlHeight = true;

        CreateVolumeSliderRow(audioBox.transform, "Âm lượng nhạc nền", musicVolume, val =>
        {
            musicVolume = val;
            PlayerPrefs.SetFloat("DuongSong_MusicVol", val);
            if (musicSource != null) musicSource.volume = IsMenuOpen ? val : val * 0.45f;
        });

        CreateVolumeSliderRow(audioBox.transform, "Âm lượng hiệu ứng", sfxVolume, val =>
        {
            sfxVolume = val;
            PlayerPrefs.SetFloat("DuongSong_SfxVol", val);
            if (sfxSource != null) sfxSource.volume = val;
            CityAudioSystem.SetSfxVolume(val);
        });

        Image guideBox = CityUiKit.CreateRoundedImage("GuideBox", content, new Color(0.06f, 0.14f, 0.16f, 1f), false, false);
        VerticalLayoutGroup gVlg = guideBox.gameObject.AddComponent<VerticalLayoutGroup>();
        gVlg.padding = new RectOffset(14, 14, 12, 12);
        gVlg.spacing = 6f;
        gVlg.childControlWidth = true;
        gVlg.childControlHeight = true;

        Text gTitle = CityUiKit.CreateText("GTitle", guideBox.transform, "PHÍM ĐIỀU KHIỂN & QUY TRÌNH CỨU HỘ", 12, new Color(0.45f, 0.96f, 0.68f, 1f), TextAnchor.MiddleLeft, FontStyle.Bold);
        gTitle.gameObject.AddComponent<LayoutElement>().minHeight = 18f;

        string guideBody =
            "<color=#F5B841><b>W A S D / Shift / Space</b></color>  —  Di chuyển, chạy nhanh & nhảy lên nơi cao\n" +
            "<color=#F5B841><b>Chuột phải / Cuộn</b></color>  —  Xoay camera 360° mọi góc nhìn & phóng to/thu nhỏ\n" +
            "<color=#F5B841><b>Phím M</b></color>  —  Mở/đóng bản đồ, bấm chọn điểm đến hiện mũi tên 3D dẫn đường\n" +
            "<color=#F5B841><b>Phím F</b></color>  —  Nhặt trang bị cứu hộ / manh mối (+5đ chuẩn bị & mở gợi ý)\n" +
            "<color=#F5B841><b>Phím E & 1 / 2 / 3</b></color>  —  Tiếp cận hiện trường, đánh giá & chọn phương án cứu hộ\n" +
            "<color=#F5B841><b>Phím Esc / F1–F7</b></color>  —  Mở lại menu 7 bản đồ / Chuyển nhanh 7 tình huống";

        Text gBody = CityUiKit.CreateText("GBody", guideBox.transform, guideBody, 12, CityUiKit.TextPrimary, TextAnchor.UpperLeft);
        gBody.lineSpacing = 1.4f;

        Button backBtn = CityUiKit.CreateRoundedButton(
            "BackFromSettings", content, "QUAY LẠI MÀN HÌNH CHÍNH", 13,
            CityUiKit.SubCardBg, CityUiKit.TextPrimary, () =>
            {
                PlayClickSfx();
                SetModal(ModalPanel.None);
            }, TextAnchor.MiddleCenter, pill: true);
        backBtn.gameObject.AddComponent<LayoutElement>().minHeight = 40f;
        backBtn.gameObject.AddComponent<SlimButtonHoverSfx>().Init(PlayHoverSfx);

        card.gameObject.SetActive(false);
        return card.gameObject;
    }

    private void CreateVolumeSliderRow(Transform parent, string label, float initialValue, UnityEngine.Events.UnityAction<float> onChanged)
    {
        GameObject row = new GameObject("SliderRow_" + label, typeof(RectTransform));
        row.transform.SetParent(parent, false);
        row.AddComponent<LayoutElement>().minHeight = 26f;

        HorizontalLayoutGroup hlg = row.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 12f;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;

        Text lbl = CityUiKit.CreateText("Lbl", row.transform, label, 13, CityUiKit.TextPrimary, TextAnchor.MiddleLeft, FontStyle.Bold);
        lbl.gameObject.AddComponent<LayoutElement>().preferredWidth = 155f;

        GameObject sliderObj = new GameObject("Slider", typeof(RectTransform), typeof(Slider));
        sliderObj.transform.SetParent(row.transform, false);
        sliderObj.AddComponent<LayoutElement>().flexibleWidth = 1f;

        Slider slider = sliderObj.GetComponent<Slider>();
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.value = initialValue;

        Image track = CityUiKit.CreateBarImage("Track", sliderObj.transform, new Color(0.05f, 0.08f, 0.14f, 1f));
        RectTransform trt = track.rectTransform;
        trt.anchorMin = new Vector2(0f, 0.5f);
        trt.anchorMax = new Vector2(1f, 0.5f);
        trt.sizeDelta = new Vector2(0f, 7f);

        GameObject fillArea = new GameObject("FillArea", typeof(RectTransform));
        fillArea.transform.SetParent(sliderObj.transform, false);
        RectTransform faRt = fillArea.GetComponent<RectTransform>();
        faRt.anchorMin = new Vector2(0f, 0.5f);
        faRt.anchorMax = new Vector2(1f, 0.5f);
        faRt.sizeDelta = new Vector2(-10f, 7f);

        Image fillImg = CityUiKit.CreateBarImage("Fill", fillArea.transform, CityUiKit.BorderGold);
        CityUiKit.Stretch(fillImg.rectTransform, 0f, 0f);

        GameObject handleArea = new GameObject("HandleArea", typeof(RectTransform));
        handleArea.transform.SetParent(sliderObj.transform, false);
        CityUiKit.Stretch(handleArea.GetComponent<RectTransform>(), 8f, 0f);

        GameObject handleObj = new GameObject("Handle", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        handleObj.transform.SetParent(handleArea.transform, false);
        Image handleImg = handleObj.GetComponent<Image>();
        handleImg.sprite = handleSprite;
        handleImg.color = Color.white;
        handleImg.rectTransform.sizeDelta = new Vector2(18f, 18f);

        slider.fillRect = fillImg.rectTransform;
        slider.handleRect = handleImg.rectTransform;
        slider.targetGraphic = handleImg;

        Text pctTxt = CityUiKit.CreateText("Pct", row.transform, Mathf.RoundToInt(initialValue * 100f) + "%", 12, CityUiKit.TextGold, TextAnchor.MiddleRight, FontStyle.Bold);
        pctTxt.gameObject.AddComponent<LayoutElement>().preferredWidth = 42f;

        slider.onValueChanged.AddListener(v =>
        {
            pctTxt.text = Mathf.RoundToInt(v * 100f) + "%";
            onChanged?.Invoke(v);
        });
    }

    private GameObject BuildQuitConfirmModal(Transform parent)
    {
        Image card = CreateCenteredModalCard("QuitConfirmModal", parent, 400f);
        Transform content = card.transform;

        CreateModalHeader(content, "THOÁT TRÒ CHƠI?", "Bạn có chắc chắn muốn rời khỏi ĐƯỜNG SỐNG không?", () => SetModal(ModalPanel.None));

        GameObject row = new GameObject("ConfirmRow", typeof(RectTransform));
        row.transform.SetParent(content, false);
        row.AddComponent<LayoutElement>().minHeight = 40f;
        HorizontalLayoutGroup hlg = row.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 12f;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = true;

        Button yesBtn = CityUiKit.CreateRoundedButton("YesQuit", row.transform, "XÁC NHẬN THOÁT", 13, CityUiKit.AccentDanger, Color.white, QuitApplication, TextAnchor.MiddleCenter, pill: true);
        yesBtn.gameObject.AddComponent<SlimButtonHoverSfx>().Init(PlayHoverSfx);

        Button noBtn = CityUiKit.CreateRoundedButton("NoCancel", row.transform, "QUAY LẠI", 13, CityUiKit.SubCardBg, CityUiKit.TextPrimary, () =>
        {
            PlayClickSfx();
            SetModal(ModalPanel.None);
        }, TextAnchor.MiddleCenter, pill: true);
        noBtn.gameObject.AddComponent<SlimButtonHoverSfx>().Init(PlayHoverSfx);

        card.gameObject.SetActive(false);
        return card.gameObject;
    }

    private static Image CreateCenteredModalCard(string name, Transform parent, float width)
    {
        Image card = CityUiKit.CreateBorderedCard(name, parent, CityUiKit.CardBgDeep, CityUiKit.BorderGold, 2f);
        RectTransform rt = card.rectTransform;
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(width, 0f);

        VerticalLayoutGroup vlg = card.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(24, 24, 20, 20);
        vlg.spacing = 12f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        Transform fill = card.transform.Find("Fill");
        if (fill != null) fill.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        return card;
    }

    private void CreateModalHeader(Transform parent, string title, string subtitle, UnityEngine.Events.UnityAction onClose)
    {
        GameObject row = new GameObject("HeaderRow", typeof(RectTransform));
        row.transform.SetParent(parent, false);
        row.AddComponent<LayoutElement>().minHeight = 32f;

        HorizontalLayoutGroup hlg = row.AddComponent<HorizontalLayoutGroup>();
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;

        Text t1 = CityUiKit.CreateText("SubTitle", row.transform, title, 18, CityUiKit.TextGold, TextAnchor.MiddleLeft, FontStyle.Bold);
        t1.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

        Button closeBtn = CityUiKit.CreateRoundedButton("CloseModalBtn", row.transform, "×", 18, CityUiKit.SubCardBg, CityUiKit.TextPrimary, () =>
        {
            PlayClickSfx();
            onClose?.Invoke();
        }, TextAnchor.MiddleCenter, pill: true);
        LayoutElement cle = closeBtn.gameObject.AddComponent<LayoutElement>();
        cle.minWidth = 30f;
        cle.preferredWidth = 30f;
        cle.minHeight = 30f;
        cle.preferredHeight = 30f;
        closeBtn.gameObject.AddComponent<SlimButtonHoverSfx>().Init(PlayHoverSfx);

        Text t2 = CityUiKit.CreateText("SubDesc", parent, subtitle, 13, CityUiKit.TextMuted, TextAnchor.UpperLeft);
        t2.gameObject.AddComponent<LayoutElement>().minHeight = 20f;
        CityUiKit.CreateDivider("HeaderDiv", parent);
    }

    private static Texture2D BuildVerticalScrimTexture()
    {
        const int W = 4;
        const int H = 128;
        Texture2D tex = new Texture2D(W, H, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        Color[] pixels = new Color[W * H];
        for (int y = 0; y < H; y++)
        {
            float t = y / (float)(H - 1); // 0 = bottom, 1 = top
            // Keep the middle window bright & crystal clear so the live 3D map preview shines,
            // while darkening top header and bottom carousel strip softly for crisp readability!
            float bottomFade = Mathf.Lerp(0.84f, 0.06f, Mathf.SmoothStep(0.0f, 0.45f, t));
            float topFade = Mathf.Lerp(0.06f, 0.72f, Mathf.SmoothStep(0.74f, 1.0f, t));
            float alpha = Mathf.Max(bottomFade, topFade);
            Color c = new Color(0.03f, 0.048f, 0.095f, alpha);
            for (int x = 0; x < W; x++)
                pixels[y * W + x] = c;
        }

        tex.SetPixels(pixels);
        tex.Apply();
        return tex;
    }

    private void OnDestroy()
    {
        IsMenuOpen = false;
        HasGameStarted = false;
        if (rescueSystem != null)
            rescueSystem.OnRequestOpenMapSelector -= HandleRequestOpenMapSelector;
        if (menuCanvas != null) Destroy(menuCanvas.gameObject);
        if (vignetteTex != null) Destroy(vignetteTex);
    }

    // ==================== POINTER / DRAG / SCROLL HELPERS ====================

    private sealed class SlimButtonHoverSfx : MonoBehaviour, IPointerEnterHandler
    {
        private Action onHover;

        public void Init(Action callback) => onHover = callback;

        public void OnPointerEnter(PointerEventData eventData) => onHover?.Invoke();
    }

    private sealed class CarouselDragSurface : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler
    {
        private Action onBegin;
        private Action<float> onDelta;
        private Action onEnd;
        private Action<float> onScroll;

        public void Init(Action begin, Action<float> delta, Action end, Action<float> scroll)
        {
            onBegin = begin;
            onDelta = delta;
            onEnd = end;
            onScroll = scroll;
        }

        public void OnBeginDrag(PointerEventData eventData) => onBegin?.Invoke();
        public void OnDrag(PointerEventData eventData) => onDelta?.Invoke(eventData.delta.x);
        public void OnEndDrag(PointerEventData eventData) => onEnd?.Invoke();
        public void OnScroll(PointerEventData eventData) => onScroll?.Invoke(eventData.scrollDelta.y);
    }

    private sealed class CarouselCardClickHelper : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler
    {
        private Action onClick;
        private Action onBegin;
        private Action<float> onDelta;
        private Action onEnd;
        private Action<float> onScroll;
        private bool dragged;

        public void Init(Action click, Action begin, Action<float> delta, Action end, Action<float> scroll)
        {
            onClick = click;
            onBegin = begin;
            onDelta = delta;
            onEnd = end;
            onScroll = scroll;
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            dragged = true;
            onBegin?.Invoke();
        }

        public void OnDrag(PointerEventData eventData) => onDelta?.Invoke(eventData.delta.x);

        public void OnEndDrag(PointerEventData eventData) => onEnd?.Invoke();

        public void OnPointerClick(PointerEventData eventData)
        {
            if (dragged)
            {
                dragged = false;
                return;
            }
            onClick?.Invoke();
        }

        public void OnScroll(PointerEventData eventData) => onScroll?.Invoke(eventData.scrollDelta.y);
    }
}
