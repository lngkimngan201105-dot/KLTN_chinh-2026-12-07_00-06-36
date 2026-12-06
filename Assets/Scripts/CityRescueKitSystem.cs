using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Manages interactive 3D Rescue Equipment & Clue pickups per emergency scenario,
/// equips a miniature 3D prop on the Player when collected, displays a clean top-right
/// live Objective Checklist (auto-hides during modals/decision card), and grants a
/// preparedness bonus + expert hint status to the active mission.
/// </summary>
[DisallowMultipleComponent]
public sealed class CityRescueKitSystem : MonoBehaviour
{
    private const string FireCanisterPath = "Assets/Jucho/FirefightersPack/Models/Prefabs/Equipment/Canister.prefab";
    private const string ParkBagPath = "Assets/Palmov Island/Low Poly Environment Park/Prefabs/Environment/picnic bag.prefab";

    public static CityRescueKitSystem Instance { get; private set; }

    public bool HasActiveKit { get; private set; }
    public bool IsCollected { get; private set; }
    public RescueScenarioKind ActiveKind { get; private set; }
    public string ActiveKitName { get; private set; } = string.Empty;
    public string ActiveExpertHint { get; private set; } = string.Empty;

    private Transform player;
    private Camera mainCamera;
    private GameObject kitWorldRoot;
    private GameObject kitVisualObj;
    private GameObject equippedPropOnPlayer;
    private Vector3 kitWorldPos;
    private Vector3 currentIncidentPos;
    private bool currentIncidentReached;
    private int currentDecisionStepsDone;
    private bool decisionCardShowing;

    private readonly List<Material> runtimeMaterials = new List<Material>();

    // Floating world tag over the 3D kit
    private RectTransform kitTagRt;
    private Image kitTagBg;
    private Text kitTagLabel;

    // Compact bottom-left Equipped Kit badge
    private RectTransform equippedPillRt;
    private Text equippedPillText;

    // Sleek top-right Objective Tracker (auto-hides when Decision Card or Modal is open!)
    private RectTransform trackerCardRt;
    private Text trackerLine1;
    private Text trackerLine2;
    private Text trackerLine3;

    // Pickup confirmation toast
    private RectTransform pickupToastRt;
    private Text pickupToastText;
    private float pickupToastUntil;

    internal void Configure(Transform playerTransform, Camera worldCamera)
    {
        Instance = this;
        player = playerTransform;
        mainCamera = worldCamera;
        BuildUi();
    }

    public void SpawnKitForScenario(RescueScenarioKind kind, Vector3 kitPosition, Vector3 incidentPosition)
    {
        ClearActiveKit();

        ActiveKind = kind;
        kitWorldPos = kitPosition;
        currentIncidentPos = incidentPosition;
        currentIncidentReached = false;
        currentDecisionStepsDone = 0;
        decisionCardShowing = false;
        HasActiveKit = true;
        IsCollected = false;

        Color glowColor;
        switch (kind)
        {
            case RescueScenarioKind.BuildingFire:
                ActiveKitName = "Bình PCCC & Khăn ướt";
                ActiveExpertHint = "Mẹo PCCC: Gọi 114 trước, hướng dẫn dùng thang bộ + khăn ẩm che mũi, tuyệt đối không tạt nước vào tủ điện!";
                glowColor = new Color(1f, 0.36f, 0.16f, 1f);
                break;
            case RescueScenarioKind.TrafficAccident:
                ActiveKitName = "Túi sơ cứu y tế 115";
                ActiveExpertHint = "Mẹo Sơ cứu: Đặt cảnh báo & gọi 115 trước, KHÔNG tự ý kéo/di chuyển nạn nhân nghi chấn thương cổ!";
                glowColor = new Color(0.96f, 0.24f, 0.22f, 1f);
                break;
            case RescueScenarioKind.LostChild:
                ActiveKitName = "Balo & Thẻ tên của bé";
                ActiveExpertHint = "Manh mối: Bé làm rơi balo hướng về Mê cung cây! Hãy trấn an bé, chờ tại chỗ sáng và xác minh kỹ phụ huynh.";
                glowColor = new Color(0.22f, 0.84f, 0.44f, 1f);
                break;
            case RescueScenarioKind.ElectricalHazard:
                ActiveKitName = "Bộ găng & Gậy cách điện";
                ActiveExpertHint = "Mẹo An toàn điện: Giữ khoảng cách điện áp bước trên đường ướt, ngắt nguồn điện trước rồi mới tiếp cận!";
                glowColor = new Color(0.24f, 0.72f, 1f, 1f);
                break;
            case RescueScenarioKind.DrowningRescue:
                ActiveKitName = "Phao cứu sinh & Sào dài";
                ActiveExpertHint = "Mẹo Cứu đuối: KHÔNG nhảy xuống nước sâu cứu trực tiếp! Hô hoán 114/115, ném phao có dây kéo vào bờ và KHÔNG dốc ngược xóc nước!";
                glowColor = new Color(0.10f, 0.78f, 0.88f, 1f);
                break;
            case RescueScenarioKind.FloodEvacuation:
                ActiveKitName = "Áo phao & Đèn pin chống nước";
                ActiveExpertHint = "Mẹo Mùa lũ: Tránh xa hố ga xoáy nước & cột điện ngập! Mặc áo phao, dùng gậy dò đi theo vỉa hè cao lên Bãi tập kết khô ráo!";
                glowColor = new Color(0.28f, 0.56f, 0.96f, 1f);
                break;
            default:
                ActiveKitName = "Mũ bảo hộ & Kích chống công trình";
                ActiveExpertHint = "Mẹo Công trình: Tắt máy phát, gọi 114/115, KHÔNG tự kéo giật dầm nặng khi chưa chèn chống để tránh sập thứ cấp!";
                glowColor = new Color(0.98f, 0.68f, 0.14f, 1f);
                break;
        }

        kitWorldRoot = new GameObject("InteractiveRescueKit_" + kind);
        kitWorldRoot.transform.position = kitWorldPos;

        // Pulsing luminous ground ring so kit is easy to spot in any lighting (day, night, rain!)
        GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(ring.GetComponent<Collider>());
        ring.name = "KitBeaconRing";
        ring.transform.SetParent(kitWorldRoot.transform, false);
        ring.transform.localPosition = new Vector3(0f, 0.04f, 0f);
        ring.transform.localScale = new Vector3(1.55f, 0.03f, 1.55f);
        ring.GetComponent<Renderer>().sharedMaterial = CreateUnlitMat(new Color(glowColor.r, glowColor.g, glowColor.b, 0.65f));

        GameObject lightObj = new GameObject("KitBeaconLight");
        lightObj.transform.SetParent(kitWorldRoot.transform, false);
        lightObj.transform.localPosition = new Vector3(0f, 1.0f, 0f);
        Light l = lightObj.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = glowColor;
        l.range = 7.5f;
        l.intensity = 2.6f;
        l.shadows = LightShadows.None;

        kitVisualObj = BuildKitVisualMesh(kind, kitWorldRoot.transform);
        kitVisualObj.transform.localPosition = new Vector3(0f, 0.65f, 0f);
    }

    public void UpdateObjectiveState(Vector3 incidentPosition, bool reachedIncident, int decisionStepsCompleted, bool isDecisionUiOpen)
    {
        currentIncidentPos = incidentPosition;
        currentIncidentReached = reachedIncident;
        currentDecisionStepsDone = decisionStepsCompleted;
        decisionCardShowing = isDecisionUiOpen;
    }

    public void ClearActiveKit()
    {
        HasActiveKit = false;
        IsCollected = false;
        ActiveKitName = string.Empty;
        ActiveExpertHint = string.Empty;
        currentIncidentReached = false;
        currentDecisionStepsDone = 0;
        decisionCardShowing = false;

        if (kitWorldRoot != null) Destroy(kitWorldRoot);
        kitWorldRoot = null;
        kitVisualObj = null;

        if (equippedPropOnPlayer != null) Destroy(equippedPropOnPlayer);
        equippedPropOnPlayer = null;
    }

    private void Update()
    {
        if (CityStartMenuSystem.IsMenuOpen || BuildingFireSystem.IsModalUiOpen || CityCommunityRescueSystem.IsModalUiOpen)
        {
            SetAllUiVisible(false);
            return;
        }

        if (HasActiveKit && !IsCollected && kitVisualObj != null)
        {
            // Gentle floating bob + rotation
            float bob = Mathf.Sin(Time.time * 3.0f) * 0.14f;
            kitVisualObj.transform.localPosition = new Vector3(0f, 0.68f + bob, 0f);
            kitVisualObj.transform.Rotate(Vector3.up, 72f * Time.deltaTime, Space.World);

            if (player != null)
            {
                float dist = Vector3.ProjectOnPlane(player.position - kitWorldPos, Vector3.up).magnitude;
                bool pressedF = dist <= 4.6f && Input.GetKeyDown(KeyCode.F);
                bool walkedOver = dist <= 1.85f;
                if (pressedF || walkedOver)
                {
                    CollectKit();
                }
            }
        }

        RefreshHud();
    }

    private void LateUpdate()
    {
        UpdateWorldKitTag();
    }

    private void CollectKit()
    {
        IsCollected = true;
        if (kitWorldRoot != null) Destroy(kitWorldRoot);
        kitWorldRoot = null;
        kitVisualObj = null;

        AttachEquippedPropToPlayer();
        CityAudioSystem.PlayDecisionFeedback(true);
        if (player != null)
            CityCharacterAppearance.SetExpression(player.gameObject, CityFaceEmotion.Happy, 2.5f);

        if (pickupToastText != null)
            pickupToastText.text = $"✓ ĐÃ NHẬN: {ActiveKitName.ToUpperInvariant()}  (+5 điểm chuẩn bị)";
        pickupToastUntil = Time.unscaledTime + 4.2f;
    }

    private void AttachEquippedPropToPlayer()
    {
        if (player == null) return;
        if (equippedPropOnPlayer != null) Destroy(equippedPropOnPlayer);

        Animator anim = player.GetComponentInChildren<Animator>(true);
        Transform mount = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Chest) : null;
        if (mount == null) mount = player;

        equippedPropOnPlayer = BuildKitVisualMesh(ActiveKind, mount);
        equippedPropOnPlayer.name = "EquippedRescueProp";
        // Mount neatly as a compact rescue pack on the Player's back!
        equippedPropOnPlayer.transform.localPosition = mount == player
            ? new Vector3(0f, 1.15f, -0.26f)
            : new Vector3(0f, 0.04f, -0.20f);
        equippedPropOnPlayer.transform.localRotation = Quaternion.identity;
        equippedPropOnPlayer.transform.localScale *= 0.55f;
    }

    // ==================== 3D KIT MESH BUILDERS ====================

    private GameObject BuildKitVisualMesh(RescueScenarioKind kind, Transform parent)
    {
        GameObject holder = new GameObject("KitVisual");
        holder.transform.SetParent(parent, false);

        if (kind == RescueScenarioKind.BuildingFire)
        {
            GameObject prefab = LoadPrefab(FireCanisterPath);
            if (prefab != null)
            {
                GameObject inst = Instantiate(prefab, holder.transform);
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localScale = prefab.transform.localScale * 1.45f;
                StripCollidersAndConvertUrp(inst);
                return holder;
            }
            BuildProceduralExtinguisher(holder.transform);
            return holder;
        }

        if (kind == RescueScenarioKind.TrafficAccident)
        {
            BuildProceduralFirstAidBox(holder.transform);
            return holder;
        }

        if (kind == RescueScenarioKind.LostChild)
        {
            GameObject bag = LoadPrefab(ParkBagPath);
            if (bag != null)
            {
                GameObject inst = Instantiate(bag, holder.transform);
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localScale = bag.transform.localScale * 1.65f;
                StripCollidersAndConvertUrp(inst);
                return holder;
            }
            BuildProceduralFirstAidBox(holder.transform);
            return holder;
        }

        if (kind == RescueScenarioKind.ElectricalHazard)
        {
            BuildProceduralElectricSafetyKit(holder.transform);
            return holder;
        }

        if (kind == RescueScenarioKind.DrowningRescue)
        {
            BuildProceduralLifebuoyKit(holder.transform);
            return holder;
        }

        if (kind == RescueScenarioKind.FloodEvacuation)
        {
            BuildProceduralLifeVestKit(holder.transform);
            return holder;
        }

        BuildProceduralHardHatKit(holder.transform);
        return holder;
    }

    private void BuildProceduralLifebuoyKit(Transform parent)
    {
        Material orange = CreateLitMat(new Color(0.98f, 0.36f, 0.10f, 1f));
        Material white = CreateUnlitMat(new Color(0.97f, 0.98f, 1f, 1f));
        for (int i = 0; i < 8; i++)
        {
            float ang = i * 45f * Mathf.Deg2Rad;
            Vector3 p = new Vector3(Mathf.Cos(ang) * 0.25f, Mathf.Sin(ang) * 0.25f, 0f);
            GameObject seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(seg.GetComponent<Collider>());
            seg.transform.SetParent(parent, false);
            seg.transform.localPosition = p;
            seg.transform.localRotation = Quaternion.Euler(0f, 0f, i * 45f);
            seg.transform.localScale = new Vector3(0.13f, 0.22f, 0.13f);
            seg.GetComponent<Renderer>().sharedMaterial = (i % 2 == 0) ? orange : white;
        }
    }

    private void BuildProceduralLifeVestKit(Transform parent)
    {
        Material orange = CreateLitMat(new Color(0.98f, 0.44f, 0.08f, 1f));
        Material strap = CreateLitMat(new Color(0.14f, 0.16f, 0.20f, 1f));
        Material reflect = CreateUnlitMat(new Color(0.96f, 0.98f, 0.72f, 1f));
        CreatePart(parent, PrimitiveType.Cube, Vector3.zero, new Vector3(0.46f, 0.50f, 0.22f), orange);
        CreatePart(parent, PrimitiveType.Cube, new Vector3(0f, -0.06f, 0f), new Vector3(0.50f, 0.07f, 0.25f), strap);
        CreatePart(parent, PrimitiveType.Cube, new Vector3(0f, 0.12f, 0.12f), new Vector3(0.36f, 0.06f, 0.02f), reflect);
        CreatePart(parent, PrimitiveType.Cube, new Vector3(0f, 0.12f, -0.12f), new Vector3(0.36f, 0.06f, 0.02f), reflect);
    }

    private void BuildProceduralHardHatKit(Transform parent)
    {
        Material yellow = CreateLitMat(new Color(0.98f, 0.78f, 0.10f, 1f));
        Material dark = CreateLitMat(new Color(0.18f, 0.20f, 0.24f, 1f));
        CreatePart(parent, PrimitiveType.Sphere, new Vector3(0f, 0.08f, 0f), new Vector3(0.46f, 0.36f, 0.50f), yellow);
        CreatePart(parent, PrimitiveType.Cylinder, new Vector3(0f, -0.04f, 0.04f), new Vector3(0.54f, 0.04f, 0.58f), yellow);
        CreatePart(parent, PrimitiveType.Cube, new Vector3(0f, -0.18f, 0f), new Vector3(0.40f, 0.18f, 0.24f), dark);
    }

    private void BuildProceduralExtinguisher(Transform parent)
    {
        Material red = CreateLitMat(new Color(0.88f, 0.16f, 0.12f, 1f));
        Material dark = CreateLitMat(new Color(0.15f, 0.17f, 0.2f, 1f));
        CreatePart(parent, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.24f, 0.34f, 0.24f), red);
        CreatePart(parent, PrimitiveType.Cube, new Vector3(0f, 0.38f, 0f), new Vector3(0.16f, 0.08f, 0.08f), dark);
    }

    private void BuildProceduralFirstAidBox(Transform parent)
    {
        Material white = CreateLitMat(new Color(0.96f, 0.98f, 1f, 1f));
        Material red = CreateUnlitMat(new Color(0.92f, 0.16f, 0.14f, 1f));
        Material handle = CreateLitMat(new Color(0.22f, 0.26f, 0.32f, 1f));

        CreatePart(parent, PrimitiveType.Cube, Vector3.zero, new Vector3(0.54f, 0.38f, 0.26f), white);
        CreatePart(parent, PrimitiveType.Cube, new Vector3(0f, 0.24f, 0f), new Vector3(0.24f, 0.06f, 0.06f), handle);
        // Red cross on both front & back faces
        CreatePart(parent, PrimitiveType.Cube, new Vector3(0f, 0f, 0.14f), new Vector3(0.22f, 0.07f, 0.02f), red);
        CreatePart(parent, PrimitiveType.Cube, new Vector3(0f, 0f, 0.14f), new Vector3(0.07f, 0.22f, 0.02f), red);
        CreatePart(parent, PrimitiveType.Cube, new Vector3(0f, 0f, -0.14f), new Vector3(0.22f, 0.07f, 0.02f), red);
        CreatePart(parent, PrimitiveType.Cube, new Vector3(0f, 0f, -0.14f), new Vector3(0.07f, 0.22f, 0.02f), red);
    }

    private void BuildProceduralElectricSafetyKit(Transform parent)
    {
        Material yellow = CreateLitMat(new Color(0.98f, 0.78f, 0.14f, 1f));
        Material dark = CreateLitMat(new Color(0.14f, 0.18f, 0.24f, 1f));
        Material cyan = CreateUnlitMat(new Color(0.25f, 0.82f, 1f, 1f));

        CreatePart(parent, PrimitiveType.Cube, Vector3.zero, new Vector3(0.56f, 0.36f, 0.28f), yellow);
        CreatePart(parent, PrimitiveType.Cube, new Vector3(0f, 0.22f, 0f), new Vector3(0.26f, 0.07f, 0.07f), dark);
        CreatePart(parent, PrimitiveType.Cube, new Vector3(0f, 0f, 0.15f), new Vector3(0.18f, 0.18f, 0.02f), dark);
        CreatePart(parent, PrimitiveType.Cube, new Vector3(0f, 0f, 0.165f), new Vector3(0.07f, 0.14f, 0.02f), cyan);
    }

    private static void CreatePart(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat)
    {
        GameObject g = GameObject.CreatePrimitive(type);
        Destroy(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localScale = scale;
        g.GetComponent<Renderer>().sharedMaterial = mat;
    }

    // ==================== HUD & WORLD TAGS ====================

    private void BuildUi()
    {
        Canvas canvas = CityUiKit.GetOrCreateCanvas();

        // 1. Floating world tag over the 3D kit
        kitTagBg = CityUiKit.CreateRoundedImage("RescueKitWorldTag", canvas.transform, new Color(0.10f, 0.56f, 0.34f, 0.95f), pill: true, raycastTarget: false);
        kitTagRt = kitTagBg.rectTransform;
        kitTagRt.anchorMin = Vector2.zero;
        kitTagRt.anchorMax = Vector2.zero;
        kitTagRt.pivot = new Vector2(0.5f, 0.5f);
        kitTagRt.sizeDelta = new Vector2(210f, 26f);
        kitTagLabel = CityUiKit.CreateText("Txt", kitTagBg.transform, "", 11, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
        CityUiKit.Stretch(kitTagLabel.rectTransform, 8f, 0f);
        kitTagRt.gameObject.SetActive(false);

        // 2. Top-Right Sleek Objective Mini-Checklist (kept comfortably inside right safe-margin)
        Image card = CityUiKit.CreateBorderedCard("ObjectiveTrackerCard", canvas.transform, CityUiKit.CardBg, CityUiKit.BorderGold, 1.5f);
        trackerCardRt = card.rectTransform;
        trackerCardRt.anchorMin = new Vector2(1f, 1f);
        trackerCardRt.anchorMax = new Vector2(1f, 1f);
        trackerCardRt.pivot = new Vector2(1f, 1f);
        trackerCardRt.anchoredPosition = new Vector2(-18f, -18f);
        trackerCardRt.sizeDelta = new Vector2(316f, 0f);

        VerticalLayoutGroup vlg = card.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(14, 14, 10, 10);
        vlg.spacing = 5f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
        card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        Transform fill = card.transform.Find("Fill");
        if (fill != null) fill.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

        Text hdr = CityUiKit.CreateText("Hdr", card.transform, "MỤC TIÊU NHIỆM VỤ", 11, CityUiKit.TextGold, TextAnchor.MiddleLeft, FontStyle.Bold);
        hdr.gameObject.AddComponent<LayoutElement>().minHeight = 16f;
        CityUiKit.CreateDivider("Div", card.transform);

        trackerLine1 = CityUiKit.CreateText("Step1", card.transform, "", 12, CityUiKit.TextPrimary, TextAnchor.MiddleLeft);
        trackerLine1.gameObject.AddComponent<LayoutElement>().minHeight = 18f;
        trackerLine2 = CityUiKit.CreateText("Step2", card.transform, "", 12, CityUiKit.TextPrimary, TextAnchor.MiddleLeft);
        trackerLine2.gameObject.AddComponent<LayoutElement>().minHeight = 18f;
        trackerLine3 = CityUiKit.CreateText("Step3", card.transform, "", 12, CityUiKit.TextMuted, TextAnchor.MiddleLeft);
        trackerLine3.gameObject.AddComponent<LayoutElement>().minHeight = 18f;
        trackerCardRt.gameObject.SetActive(false);

        // 3. Bottom-left Equipped Kit Pill
        Image eqBg = CityUiKit.CreateRoundedImage("EquippedKitPill", canvas.transform, new Color(0.08f, 0.34f, 0.24f, 0.92f), pill: true, raycastTarget: false);
        equippedPillRt = eqBg.rectTransform;
        equippedPillRt.anchorMin = new Vector2(0f, 0f);
        equippedPillRt.anchorMax = new Vector2(0f, 0f);
        equippedPillRt.pivot = new Vector2(0f, 0f);
        equippedPillRt.anchoredPosition = new Vector2(14f, 44f);
        equippedPillRt.sizeDelta = new Vector2(268f, 28f);
        equippedPillText = CityUiKit.CreateText("Txt", eqBg.transform, "", 11, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
        CityUiKit.Stretch(equippedPillText.rectTransform, 10f, 0f);
        equippedPillRt.gameObject.SetActive(false);

        // 4. Center-bottom Pickup Confirmation Banner
        Image toast = CityUiKit.CreateBorderedCard("KitPickupToast", canvas.transform, new Color(0.06f, 0.26f, 0.16f, 0.96f), CityUiKit.AccentSuccessBorder, 1.5f, pill: true);
        pickupToastRt = toast.rectTransform;
        pickupToastRt.anchorMin = new Vector2(0.5f, 0f);
        pickupToastRt.anchorMax = new Vector2(0.5f, 0f);
        pickupToastRt.pivot = new Vector2(0.5f, 0f);
        pickupToastRt.anchoredPosition = new Vector2(0f, 94f);
        pickupToastRt.sizeDelta = new Vector2(460f, 34f);
        pickupToastText = CityUiKit.CreateText("Txt", toast.transform, "", 12, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
        CityUiKit.Stretch(pickupToastText.rectTransform, 12f, 0f);
        pickupToastRt.gameObject.SetActive(false);
    }

    private void SetAllUiVisible(bool visible)
    {
        if (kitTagRt != null) kitTagRt.gameObject.SetActive(visible);
        if (trackerCardRt != null) trackerCardRt.gameObject.SetActive(visible);
        if (equippedPillRt != null) equippedPillRt.gameObject.SetActive(visible);
        if (pickupToastRt != null) pickupToastRt.gameObject.SetActive(visible);
    }

    private void RefreshHud()
    {
        if (pickupToastRt != null)
            pickupToastRt.gameObject.SetActive(Time.unscaledTime < pickupToastUntil);

        if (equippedPillRt != null)
        {
            bool showEq = HasActiveKit && IsCollected;
            equippedPillRt.gameObject.SetActive(showEq);
            if (showEq) equippedPillText.text = $"✓ Đang mang: {ActiveKitName} (+5đ)";
        }

        if (trackerCardRt != null)
        {
            // Hide checklist while Decision Card or Full Map is open so right side stays 100% uncluttered
            bool showTracker = HasActiveKit && !decisionCardShowing && !CityNavigationMap.IsFullMapOpen;
            trackerCardRt.gameObject.SetActive(showTracker);
            if (showTracker)
            {
                trackerLine1.text = IsCollected
                    ? $"<color=#5EE89B>✓ Đã lấy {ActiveKitName} (+5đ)</color>"
                    : $"○ [F] Lấy {ActiveKitName} (thưởng +5đ)";

                float dist = player != null
                    ? Vector3.ProjectOnPlane(currentIncidentPos - player.position, Vector3.up).magnitude
                    : 0f;
                trackerLine2.text = currentIncidentReached
                    ? "<color=#5EE89B>✓ Đã tiếp cận hiện trường</color>"
                    : $"○ Tới hiện trường ({Mathf.RoundToInt(dist)}m) & bấm [E]";

                trackerLine3.text = currentDecisionStepsDone >= 3
                    ? "<color=#5EE89B>✓ Hoàn tất 3/3 bước xử lý</color>"
                    : $"○ Xử lý tình huống an toàn ({currentDecisionStepsDone}/3)";
            }
        }
    }

    private void UpdateWorldKitTag()
    {
        if (kitTagRt == null || mainCamera == null) return;
        if (!HasActiveKit || IsCollected || CityStartMenuSystem.IsMenuOpen || CityNavigationMap.IsFullMapOpen
            || BuildingFireSystem.IsModalUiOpen || CityCommunityRescueSystem.IsModalUiOpen)
        {
            kitTagRt.gameObject.SetActive(false);
            return;
        }

        Vector3 sp = mainCamera.WorldToScreenPoint(kitWorldPos + Vector3.up * 1.65f);
        if (sp.z <= 0.5f || sp.z > 48f || sp.x < 30f || sp.x > Screen.width - 30f || sp.y < 36f || sp.y > Screen.height - 30f)
        {
            kitTagRt.gameObject.SetActive(false);
            return;
        }

        Canvas canvas = CityUiKit.GetOrCreateCanvas();
        float scale = canvas != null && canvas.scaleFactor > 0.01f ? canvas.scaleFactor : 1f;
        kitTagRt.gameObject.SetActive(true);
        kitTagRt.anchoredPosition = new Vector2(sp.x / scale, sp.y / scale);
        kitTagLabel.text = $"[F] {ActiveKitName}";
    }

    private void StripCollidersAndConvertUrp(GameObject root)
    {
        foreach (Collider c in root.GetComponentsInChildren<Collider>(true)) Destroy(c);
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null) return;
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
        {
            Material[] mats = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                Material src = mats[i];
                if (src == null) continue;
                if (src.shader != null && src.shader.name.StartsWith("Universal Render Pipeline/")) continue;
                Material conv = new Material(urpLit);
                Color col = src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor")
                    : (src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white);
                conv.color = col;
                if (conv.HasProperty("_BaseColor")) conv.SetColor("_BaseColor", col);
                Texture tex = src.HasProperty("_BaseMap") ? src.GetTexture("_BaseMap")
                    : (src.HasProperty("_MainTex") ? src.GetTexture("_MainTex") : null);
                if (tex != null && conv.HasProperty("_BaseMap")) conv.SetTexture("_BaseMap", tex);
                if (conv.HasProperty("_Smoothness")) conv.SetFloat("_Smoothness", 0.15f);
                runtimeMaterials.Add(conv);
                mats[i] = conv;
                changed = true;
            }
            if (changed) r.sharedMaterials = mats;
        }
    }

    private Material CreateLitMat(Color color)
    {
        Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material m = new Material(s) { color = color };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.25f);
        runtimeMaterials.Add(m);
        return m;
    }

    private Material CreateUnlitMat(Color color)
    {
        Shader s = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
        Material m = new Material(s) { color = color };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        runtimeMaterials.Add(m);
        return m;
    }

    private static GameObject LoadPrefab(string path)
    {
#if UNITY_EDITOR
        return UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
#else
        return null;
#endif
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        ClearActiveKit();
        if (kitTagRt != null) Destroy(kitTagRt.gameObject);
        if (trackerCardRt != null) Destroy(trackerCardRt.gameObject);
        if (equippedPillRt != null) Destroy(equippedPillRt.gameObject);
        if (pickupToastRt != null) Destroy(pickupToastRt.gameObject);
        for (int i = 0; i < runtimeMaterials.Count; i++)
        {
            if (runtimeMaterials[i] != null) Destroy(runtimeMaterials[i]);
        }
        runtimeMaterials.Clear();
    }
}
