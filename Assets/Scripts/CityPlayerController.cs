using UnityEngine;
using UnityEngine.UI;

public sealed class CityPlayerController : MonoBehaviour
{
    [SerializeField] private float walkSpeed = 3.2f;
    [SerializeField] private float runSpeed = 5.4f;
    [SerializeField] private float rotationSpeed = 540f;
    [SerializeField] private float jumpHeight = 2.4f;
    [SerializeField] private float gravityMultiplier = 1.85f;

    private const float CoyoteDuration = 0.12f;
    private const float JumpBufferDuration = 0.12f;

    private CharacterController controller;
    private Animator animator;
    private Camera viewCamera;
    private float verticalVelocity;
    private float coyoteTimer;
    private float jumpBufferTimer;
    private float airborneTimer;
    private bool isJumping;
    private bool showControlsHint = true;
    private GameObject controlsBarObj;
    private GameObject controlsShowPillObj;

    internal void Configure(Camera camera)
    {
        viewCamera = camera;
        BuildControlsHud();
    }

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        if (controller != null)
        {
            controller.height = 1.8f;
            controller.radius = 0.26f;
            controller.skinWidth = 0.02f;
            controller.center = new Vector3(0f, 0.92f, 0f);
            controller.stepOffset = 0.35f;
        }

        animator = GetComponentInChildren<Animator>(true);
        if (animator != null)
        {
            animator.enabled = true;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }
    }

    private void Update()
    {
        float deltaTime = Time.deltaTime;
        if (deltaTime <= 0f || controller == null) return;

        if (Input.GetKeyDown(KeyCode.H))
        {
            showControlsHint = !showControlsHint;
            RefreshControlsHud();
        }

        RefreshControlsHud();

        if (CityStartMenuSystem.IsMenuOpen || BuildingFireSystem.IsModalUiOpen || CityCommunityRescueSystem.IsModalUiOpen)
        {
            verticalVelocity = controller.isGrounded
                ? -2f
                : verticalVelocity + Physics.gravity.y * gravityMultiplier * deltaTime;
            controller.Move(Vector3.up * (verticalVelocity * deltaTime));
            SetAnimation(0f, false, false);
            return;
        }

        if (viewCamera == null) viewCamera = Camera.main;
        Vector2 input = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        input = Vector2.ClampMagnitude(input, 1f);

        Vector3 forward = viewCamera == null ? Vector3.forward
            : Vector3.ProjectOnPlane(viewCamera.transform.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.001f)
            forward = Vector3.ProjectOnPlane(viewCamera.transform.up, Vector3.up);
        forward.Normalize();

        Vector3 right = viewCamera == null ? Vector3.right
            : Vector3.ProjectOnPlane(viewCamera.transform.right, Vector3.up).normalized;
        Vector3 direction = forward * input.y + right * input.x;
        float targetSpeed = Input.GetKey(KeyCode.LeftShift) ? runSpeed : walkSpeed;

        if (direction.sqrMagnitude > 0.01f)
        {
            transform.rotation = Quaternion.RotateTowards(transform.rotation,
                Quaternion.LookRotation(direction, Vector3.up), rotationSpeed * deltaTime);
        }

        if (controller.isGrounded)
        {
            coyoteTimer = CoyoteDuration;
            airborneTimer = 0f;
            if (verticalVelocity < 0f)
            {
                verticalVelocity = -2f;
                isJumping = false;
            }
        }
        else
        {
            coyoteTimer = Mathf.Max(0f, coyoteTimer - deltaTime);
            airborneTimer += deltaTime;
        }

        if (Input.GetKeyDown(KeyCode.Space))
        {
            jumpBufferTimer = JumpBufferDuration;
        }
        else
        {
            jumpBufferTimer = Mathf.Max(0f, jumpBufferTimer - deltaTime);
        }

        float gravity = Physics.gravity.y * gravityMultiplier;
        if (jumpBufferTimer > 0f && coyoteTimer > 0f)
        {
            verticalVelocity = Mathf.Sqrt(2f * Mathf.Abs(gravity) * jumpHeight);
            isJumping = true;
            jumpBufferTimer = 0f;
            coyoteTimer = 0f;
            airborneTimer = 0.2f;
        }

        verticalVelocity += gravity * deltaTime;

        Vector3 motion = direction.normalized * (targetSpeed * input.magnitude);
        motion.y = verticalVelocity;
        CollisionFlags flags = controller.Move(motion * deltaTime);
        if ((flags & CollisionFlags.Above) != 0 && verticalVelocity > 0f)
        {
            verticalVelocity = 0f;
        }

        bool showJumpAnim = isJumping || (!controller.isGrounded && airborneTimer > 0.14f);
        SetAnimation(input.magnitude, targetSpeed == runSpeed, showJumpAnim);
    }

    private void SetAnimation(float amount, bool running, bool jumping)
    {
        if (animator == null) return;
        animator.SetFloat("Hor", 0f, 0.1f, Time.deltaTime);
        animator.SetFloat("Vert", amount, 0.1f, Time.deltaTime);
        animator.SetFloat("State", running && amount > 0f ? 1f : 0f, 0.1f, Time.deltaTime);
        animator.SetBool("IsJump", jumping);
    }

    private void BuildControlsHud()
    {
        if (controlsBarObj != null) return;
        Canvas canvas = CityUiKit.GetOrCreateCanvas();

        Image bar = CityUiKit.CreateRoundedImage(
            "ControlsHintBar",
            canvas.transform,
            new Color(0.05f, 0.08f, 0.14f, 0.62f),
            pill: true,
            raycastTarget: false);
        RectTransform barRt = bar.rectTransform;
        barRt.anchorMin = new Vector2(0.5f, 0f);
        barRt.anchorMax = new Vector2(0.5f, 0f);
        barRt.pivot = new Vector2(0.5f, 0f);
        barRt.anchoredPosition = new Vector2(0f, 10f);
        barRt.sizeDelta = new Vector2(690f, 26f);

        Text txt = CityUiKit.CreateText(
            "HintText",
            bar.transform,
            "WASD Di chuyển  ·  Shift Chạy  ·  Space Nhảy  ·  Chuột phải Xoay 360°  ·  Cuộn Zoom  ·  M Bản đồ  ·  H Ẩn",
            12,
            new Color(0.92f, 0.96f, 1f, 0.92f),
            TextAnchor.MiddleCenter);
        RectTransform trt = txt.rectTransform;
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = new Vector2(14f, 0f);
        trt.offsetMax = new Vector2(-14f, 0f);
        controlsBarObj = bar.gameObject;

        Button showPill = CityUiKit.CreateRoundedButton(
            "ShowControlsPill",
            canvas.transform,
            "[H] Phím",
            11,
            new Color(0.06f, 0.09f, 0.15f, 0.72f),
            CityUiKit.TextMuted,
            () => { showControlsHint = true; RefreshControlsHud(); },
            TextAnchor.MiddleCenter,
            pill: true);
        RectTransform pillRt = showPill.GetComponent<RectTransform>();
        pillRt.anchorMin = new Vector2(0f, 0f);
        pillRt.anchorMax = new Vector2(0f, 0f);
        pillRt.pivot = new Vector2(0f, 0f);
        pillRt.anchoredPosition = new Vector2(14f, 12f);
        pillRt.sizeDelta = new Vector2(82f, 24f);
        controlsShowPillObj = showPill.gameObject;

        RefreshControlsHud();
    }

    private void RefreshControlsHud()
    {
        bool hiddenByModal = CityStartMenuSystem.IsMenuOpen
            || BuildingFireSystem.IsModalUiOpen
            || CityCommunityRescueSystem.IsModalUiOpen;
        if (controlsBarObj != null)
            controlsBarObj.SetActive(!hiddenByModal && showControlsHint);
        if (controlsShowPillObj != null)
            controlsShowPillObj.SetActive(!hiddenByModal && !showControlsHint);
    }

    private void OnDestroy()
    {
        if (controlsBarObj != null) Destroy(controlsBarObj);
        if (controlsShowPillObj != null) Destroy(controlsShowPillObj);
    }
}

public sealed class CityThirdPersonCamera : MonoBehaviour
{
    [SerializeField] private float distance = 6.5f;
    [SerializeField] private float minDistance = 2.5f;
    [SerializeField] private float maxDistance = 18f;
    [SerializeField] private float height = 1.65f;
    [SerializeField] private float sensitivity = 3.8f;
    [SerializeField] private float minPitch = -65f;
    [SerializeField] private float maxPitch = 85f;
    [SerializeField] private float smoothSpeed = 16f;
    [SerializeField] private float collisionRadius = 0.28f;

    private Transform target;
    private float yaw;
    private float pitch = 18f;
    private int collisionMask;
    private bool isDraggingCamera;

    internal void Configure(Transform player)
    {
        target = player;
        yaw = player.eulerAngles.y;

        int ignoreMask = 0;
        AddLayerToMask(ref ignoreMask, "Player");
        AddLayerToMask(ref ignoreMask, "NPC");
        AddLayerToMask(ref ignoreMask, "Ignore Raycast");
        AddLayerToMask(ref ignoreMask, "FireZone");
        collisionMask = ~ignoreMask;
    }

    public void SnapBehindTarget(float customPitch = 18f)
    {
        if (target == null) return;
        yaw = target.eulerAngles.y;
        pitch = Mathf.Clamp(customPitch, minPitch, maxPitch);
        Vector3 lookPoint = target.position + Vector3.up * height;
        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 backDirection = -(rotation * Vector3.forward);
        transform.position = lookPoint + backDirection * distance;
        transform.rotation = rotation;
    }

    private static void AddLayerToMask(ref int mask, string layerName)
    {
        int layer = LayerMask.NameToLayer(layerName);
        if (layer >= 0) mask |= (1 << layer);
    }

    private void LateUpdate()
    {
        if (target == null || CityStartMenuSystem.IsMenuOpen) return;

        bool modalOpen = BuildingFireSystem.IsModalUiOpen || CityCommunityRescueSystem.IsModalUiOpen;
        bool pointerOnUi = CityNavigationMap.IsPointerOverMap
            || BuildingFireSystem.IsPointerOverUi
            || CityCommunityRescueSystem.IsPointerOverUi;

        if (modalOpen)
        {
            isDraggingCamera = false;
        }
        else if (Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2)
            || (Input.GetMouseButtonDown(0) && !pointerOnUi && !CityNavigationMap.IsFullMapOpen))
        {
            isDraggingCamera = !pointerOnUi || Input.GetMouseButtonDown(1);
        }

        if (!Input.GetMouseButton(1) && !Input.GetMouseButton(2) && !Input.GetMouseButton(0))
        {
            isDraggingCamera = false;
        }

        if (isDraggingCamera)
        {
            yaw += Input.GetAxis("Mouse X") * sensitivity;
            pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * sensitivity, minPitch, maxPitch);
        }

        if (!modalOpen && !pointerOnUi && !CityNavigationMap.IsFullMapOpen)
        {
            float scroll = Input.GetAxis("Mouse ScrollWheel");
            if (Mathf.Abs(scroll) > 0.0001f)
            {
                distance = Mathf.Clamp(distance - scroll * 5f, minDistance, maxDistance);
            }
        }

        Vector3 lookPoint = target.position + Vector3.up * height;
        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 backDirection = -(rotation * Vector3.forward);

        float targetDistance = distance;
        if (Physics.SphereCast(lookPoint, collisionRadius, backDirection, out RaycastHit hit,
                distance, collisionMask, QueryTriggerInteraction.Ignore))
        {
            targetDistance = Mathf.Max(0.65f, hit.distance - 0.15f);
        }

        Vector3 desired = lookPoint + backDirection * targetDistance;
        float minCameraY = target.position.y + 0.35f;
        if (desired.y < minCameraY)
        {
            desired.y = minCameraY;
        }

        float blend = 1f - Mathf.Exp(-smoothSpeed * Time.deltaTime);
        transform.position = Vector3.Lerp(transform.position, desired, blend);
        transform.rotation = Quaternion.Slerp(transform.rotation, rotation, blend);
    }
}

internal static class CityGameplayBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        BuildingFireSystem fireSystem = Object.FindObjectOfType<BuildingFireSystem>();
        if (fireSystem == null) return;
        Camera camera = Camera.main;
        CityPedestrianNPC[] pedestrians = Object.FindObjectsOfType<CityPedestrianNPC>();
        if (camera == null || pedestrians.Length == 0)
        {
            Debug.LogError("Cannot initialize city gameplay: camera or pedestrian template is missing.");
            return;
        }

        CityPedestrianNPC selected = pedestrians[0];
        selected.enabled = false;
        selected.gameObject.name = "Player";
        CityCharacterAppearance.ApplyToAll(selected.gameObject, pedestrians);
        int playerLayer = LayerMask.NameToLayer("Player");
        int npcLayer = LayerMask.NameToLayer("NPC");
        int vehicleLayer = LayerMask.NameToLayer("EmergencyVehicle");
        if (playerLayer >= 0) selected.gameObject.layer = playerLayer;
        if (playerLayer >= 0 && npcLayer >= 0) Physics.IgnoreLayerCollision(playerLayer, npcLayer, true);
        if (npcLayer >= 0) Physics.IgnoreLayerCollision(npcLayer, npcLayer, true);
        if (vehicleLayer >= 0 && npcLayer >= 0) Physics.IgnoreLayerCollision(vehicleLayer, npcLayer, true);

        CityPlayerController player = selected.GetComponent<CityPlayerController>();
        if (player == null) player = selected.gameObject.AddComponent<CityPlayerController>();
        player.Configure(camera);

        camera.orthographic = false;
        camera.fieldOfView = 55f;
        CityThirdPersonCamera follow = camera.GetComponent<CityThirdPersonCamera>();
        if (follow == null) follow = camera.gameObject.AddComponent<CityThirdPersonCamera>();
        follow.Configure(selected.transform);

        CityAudioSystem audioSystem = fireSystem.GetComponent<CityAudioSystem>();
        if (audioSystem == null) audioSystem = fireSystem.gameObject.AddComponent<CityAudioSystem>();
        audioSystem.Configure();

        CityRescueKitSystem rescueKit = fireSystem.GetComponent<CityRescueKitSystem>();
        if (rescueKit == null) rescueKit = fireSystem.gameObject.AddComponent<CityRescueKitSystem>();
        rescueKit.Configure(selected.transform, camera);

        TrafficAccidentMapBuilder bridgeMap = fireSystem.GetComponent<TrafficAccidentMapBuilder>();
        if (bridgeMap == null) bridgeMap = fireSystem.gameObject.AddComponent<TrafficAccidentMapBuilder>();
        bridgeMap.Configure(camera);

        LostChildParkMapBuilder parkMap = fireSystem.GetComponent<LostChildParkMapBuilder>();
        if (parkMap == null) parkMap = fireSystem.gameObject.AddComponent<LostChildParkMapBuilder>();
        parkMap.Configure();

        ElectricalSubstationMapBuilder substationMap = fireSystem.GetComponent<ElectricalSubstationMapBuilder>();
        if (substationMap == null) substationMap = fireSystem.gameObject.AddComponent<ElectricalSubstationMapBuilder>();
        substationMap.Configure(camera);

        DrowningLakeMapBuilder lakeMap = fireSystem.GetComponent<DrowningLakeMapBuilder>();
        if (lakeMap == null) lakeMap = fireSystem.gameObject.AddComponent<DrowningLakeMapBuilder>();
        lakeMap.Configure();

        FloodZoneMapBuilder floodMap = fireSystem.GetComponent<FloodZoneMapBuilder>();
        if (floodMap == null) floodMap = fireSystem.gameObject.AddComponent<FloodZoneMapBuilder>();
        floodMap.Configure(camera);

        ConstructionSiteMapBuilder constructionMap = fireSystem.GetComponent<ConstructionSiteMapBuilder>();
        if (constructionMap == null) constructionMap = fireSystem.gameObject.AddComponent<ConstructionSiteMapBuilder>();
        constructionMap.Configure();

        CityAmbientNpcSystem ambientNpcs = fireSystem.GetComponent<CityAmbientNpcSystem>();
        if (ambientNpcs == null) ambientNpcs = fireSystem.gameObject.AddComponent<CityAmbientNpcSystem>();
        GameObject npcTemplate = pedestrians.Length > 1 ? pedestrians[1].gameObject : selected.gameObject;
        ambientNpcs.Configure(npcTemplate);
        ambientNpcs.EnsureParkPopulated(parkMap);
        ambientNpcs.EnsureBridgePopulated(bridgeMap);
        ambientNpcs.EnsureSubstationPopulated(substationMap);
        ambientNpcs.EnsureLakePopulated(lakeMap);
        ambientNpcs.EnsureFloodPopulated(floodMap);
        ambientNpcs.EnsureConstructionPopulated(constructionMap);

        CityNavigationMap navigationMap = fireSystem.GetComponent<CityNavigationMap>();
        if (navigationMap == null) navigationMap = fireSystem.gameObject.AddComponent<CityNavigationMap>();
        navigationMap.Configure(selected.transform, camera, fireSystem);

        CityCommunityRescueSystem communityRescue = fireSystem.GetComponent<CityCommunityRescueSystem>();
        if (communityRescue == null) communityRescue = fireSystem.gameObject.AddComponent<CityCommunityRescueSystem>();
        communityRescue.Configure(
            selected.transform, camera, fireSystem,
            bridgeMap, parkMap, substationMap, lakeMap, floodMap, constructionMap,
            navigationMap, follow);

        CityStartMenuSystem startMenu = fireSystem.GetComponent<CityStartMenuSystem>();
        if (startMenu == null) startMenu = fireSystem.gameObject.AddComponent<CityStartMenuSystem>();
        startMenu.Configure(
            camera, communityRescue,
            bridgeMap, parkMap, substationMap, lakeMap, floodMap, constructionMap);
    }
}
