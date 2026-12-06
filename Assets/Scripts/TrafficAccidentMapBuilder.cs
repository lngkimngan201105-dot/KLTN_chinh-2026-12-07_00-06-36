using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Builds and manages the dedicated nighttime Collapsed Bridge map for the Traffic Accident scenario
/// using Assets/LowpolyStreetPack prefabs, isolated in world space from NewMap so both maps can be
/// previewed live in the Start Menu carousel and entered seamlessly without scene reload stalls.
/// </summary>
[DisallowMultipleComponent]
public sealed class TrafficAccidentMapBuilder : MonoBehaviour
{
    private const string BridgeDamagePath = "Assets/LowpolyStreetPack/Prefabs/Roads/Bridges/QuickBuilds/Bridge_Damage.prefab";
    private const string BridgeStraightPath = "Assets/LowpolyStreetPack/Prefabs/Roads/Bridges/QuickBuilds/Bridge_Simple_Straight.prefab";
    private const string LampPostJPath = "Assets/LowpolyStreetPack/Prefabs/StreetProps/TraficLights/LampPost_J.prefab";
    private const string RoadBlockAPath = "Assets/LowpolyStreetPack/Prefabs/StreetProps/RoadBlocks/RoadBlock_A.prefab";
    private const string RoadConeDPath = "Assets/LowpolyStreetPack/Prefabs/StreetProps/RoadBlocks/RoadCone_D.prefab";
    private const string SedanFlatPath = "Assets/Toon Vehicles Free/Prefabs/Flat/Sedan.prefab";
    private const string SedanGradPath = "Assets/Toon Vehicles Free/Prefabs/Gradient/Sedan.prefab";
    private const string SmokeVfxPath = "Assets/Vefects/Free Fire VFX URP/Particles/VFX_Fire_01_Small_Smoke.prefab";

    private readonly Vector3 zoneOrigin = new Vector3(800f, 0f, 0f);
    private readonly List<Material> runtimeMaterials = new List<Material>();
    private readonly List<Light> daytimeDirectionalLights = new List<Light>();
    private readonly List<bool> daytimeLightEnabled = new List<bool>();
    private readonly List<float> daytimeLightIntensity = new List<float>();

    private Camera mainCamera;
    private GameObject mapRoot;
    private GameObject previewAccidentGroup;
    private Light nightMoonLight;

    // Saved daytime atmosphere for lossless restoration
    private bool atmosphereSaved;
    private Material savedSkybox;
    private AmbientMode savedAmbientMode;
    private Color savedAmbientLight;
    private Color savedAmbientSky;
    private Color savedAmbientEquator;
    private Color savedAmbientGround;
    private bool savedFog;
    private Color savedFogColor;
    private FogMode savedFogMode;
    private float savedFogDensity;
    private CameraClearFlags savedCamClearFlags;
    private Color savedCamBgColor;

    public bool IsBuilt { get; private set; }
    public bool IsNightAtmosphereActive { get; private set; }
    public float DeckY { get; private set; } = 10.58f;
    public Vector3 ZoneOrigin => zoneOrigin;
    public Vector3 PlayerSpawnPosition { get; private set; }
    public Quaternion PlayerSpawnRotation => Quaternion.LookRotation(Vector3.forward, Vector3.up);
    public Vector3 IncidentPosition { get; private set; }
    public Vector3 AmbulanceSpawnPosition { get; private set; }
    public Vector3 AmbulanceStopPosition { get; private set; }
    public Vector3 PreviewCameraPosition { get; private set; }
    public Vector3 PreviewCameraLookTarget { get; private set; }
    public Vector2 MinimapCenter { get; private set; }
    public float MinimapHalfExtent => 36f;

    internal void Configure(Camera worldCamera)
    {
        mainCamera = worldCamera;
        CaptureDaytimeAtmosphere();
        EnsureBuilt();
    }

    public void EnsureBuilt()
    {
        if (IsBuilt) return;
        IsBuilt = true;

        mapRoot = new GameObject("TrafficAccidentNightBridgeMap");
        mapRoot.transform.position = zoneOrigin;

        // 1. Central damaged/collapsed bridge centerpiece (already includes crater, yellow broken guardrails,
        //    green chain-link fences, red-white RoadBlock_A barriers, far-end orange cones & streetlamps!)
        GameObject damagePrefab = LoadPrefab(BridgeDamagePath);
        float nearDeckMinZ = zoneOrigin.z - 28f;
        float farDeckMaxZ = zoneOrigin.z + 28f;
        float nearCraterEdgeZ = zoneOrigin.z - 12.2f;

        if (damagePrefab != null)
        {
            GameObject centerBridge = Instantiate(damagePrefab, mapRoot.transform);
            centerBridge.name = "Bridge_Damage_Center";
            centerBridge.transform.position = zoneOrigin;

            // Remove the rear-side cones/blocks on the near approach end (Bridge_Damage_B, Z < zoneOrigin.z - 21)
            // so the approach highway extends smoothly like the foreground of Image 2 and Ambulance 115 can drive in!
            DisableNearEndBlockers(centerBridge.transform);
            ConvertStreetPackMaterialsToUrp(centerBridge);
            ConfigureBridgeLights(centerBridge);

            // Compute exact deck height and world Z extents from actual instantiated geometry
            MeasureDamagedBridge(centerBridge.transform, out float measuredDeckY, out nearDeckMinZ, out farDeckMaxZ, out nearCraterEdgeZ);
            DeckY = measuredDeckY;
        }
        else
        {
            BuildProceduralFallbackBridge();
            DeckY = zoneOrigin.y + 10.58f;
        }

        // 2. Snap straight bridge extensions on both ends (approach highway on -Z, continuation road on +Z)
        GameObject straightPrefab = LoadPrefab(BridgeStraightPath);
        if (straightPrefab != null)
        {
            GameObject approachBridge = Instantiate(straightPrefab, mapRoot.transform);
            approachBridge.name = "Bridge_Approach_Near";
            approachBridge.transform.position = zoneOrigin;
            Bounds sb = ComputeHorizontalBounds(approachBridge.transform);
            float straightLen = Mathf.Max(20f, sb.size.z);
            // Align approach bridge +Z edge cleanly with damaged bridge -Z edge (small overlap hides seams)
            float deltaNearZ = (nearDeckMinZ + 0.6f) - sb.max.z;
            approachBridge.transform.position += new Vector3(0f, 0f, deltaNearZ);
            ConvertStreetPackMaterialsToUrp(approachBridge);
            ConfigureBridgeLights(approachBridge);

            GameObject farBridge = Instantiate(straightPrefab, mapRoot.transform);
            farBridge.name = "Bridge_Continuation_Far";
            farBridge.transform.position = zoneOrigin;
            float deltaFarZ = (farDeckMaxZ - 0.6f) - sb.min.z;
            farBridge.transform.position += new Vector3(0f, 0f, deltaFarZ);
            ConvertStreetPackMaterialsToUrp(farBridge);
            ConfigureBridgeLights(farBridge);
        }

        // 3. Add dramatic signature streetlamp(s) on the left & right sides near the crater matching Image 2
        SpawnSignatureStreetLamps(nearCraterEdgeZ);

        // 4. Add warm night illumination pools + subtle cool moonlight directional light (active only in night mode)
        SetupNightLighting(nearCraterEdgeZ);

        // 5. Add clean walkable safety colliders (smooth road floor, guardrails, and crater edge barrier
        //    so Player & Ambulance move effortlessly without snagging or falling into the void)
        BuildWalkableAndSafetyColliders(nearCraterEdgeZ);

        // 6. Compute exact gameplay & camera coordinates
        IncidentPosition = new Vector3(zoneOrigin.x - 0.35f, DeckY + 0.04f, nearCraterEdgeZ - 5.2f);
        PlayerSpawnPosition = new Vector3(zoneOrigin.x - 0.8f, DeckY + 0.08f, nearCraterEdgeZ - 17.5f);
        AmbulanceSpawnPosition = new Vector3(zoneOrigin.x + 2.35f, DeckY + 0.04f, nearCraterEdgeZ - 39.0f);
        AmbulanceStopPosition = new Vector3(zoneOrigin.x + 2.35f, DeckY + 0.04f, nearCraterEdgeZ - 11.8f);

        // Dramatic elevated camera framing matching Image 2: looking down the lit asphalt,
        // glowing left streetlamp beam, red-white barriers, crashed car & collapsed bridge chasm!
        PreviewCameraPosition = new Vector3(zoneOrigin.x - 2.6f, DeckY + 12.8f, nearCraterEdgeZ - 21.5f);
        PreviewCameraLookTarget = new Vector3(zoneOrigin.x + 0.2f, DeckY + 0.5f, nearCraterEdgeZ + 6.5f);
        MinimapCenter = new Vector2(zoneOrigin.x, nearCraterEdgeZ - 6f);

        // 7. Build static preview accident props (shown when browsing Map 2 in Start Menu, hidden when live mission runs)
        BuildPreviewAccidentProps();
    }

    public void SetPreviewPropsVisible(bool visible)
    {
        if (previewAccidentGroup != null)
            previewAccidentGroup.SetActive(visible);
    }

    public void SetNightAtmosphere(bool enableNight)
    {
        if (!atmosphereSaved) CaptureDaytimeAtmosphere();
        IsNightAtmosphereActive = enableNight;

        if (enableNight)
        {
            for (int i = 0; i < daytimeDirectionalLights.Count; i++)
            {
                if (daytimeDirectionalLights[i] != null)
                    daytimeDirectionalLights[i].enabled = false;
            }
            if (nightMoonLight != null) nightMoonLight.enabled = true;

            Color nightVoid = new Color(0.065f, 0.075f, 0.12f, 1f);
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.16f, 0.19f, 0.28f, 1f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = nightVoid;
            RenderSettings.fogDensity = 0.0145f;

            if (mainCamera != null)
            {
                mainCamera.clearFlags = CameraClearFlags.SolidColor;
                mainCamera.backgroundColor = nightVoid;
            }
        }
        else
        {
            for (int i = 0; i < daytimeDirectionalLights.Count; i++)
            {
                if (daytimeDirectionalLights[i] != null)
                {
                    daytimeDirectionalLights[i].enabled = daytimeLightEnabled[i];
                    daytimeDirectionalLights[i].intensity = daytimeLightIntensity[i];
                }
            }
            if (nightMoonLight != null) nightMoonLight.enabled = false;

            RenderSettings.skybox = savedSkybox;
            RenderSettings.ambientMode = savedAmbientMode;
            RenderSettings.ambientLight = savedAmbientLight;
            RenderSettings.ambientSkyColor = savedAmbientSky;
            RenderSettings.ambientEquatorColor = savedAmbientEquator;
            RenderSettings.ambientGroundColor = savedAmbientGround;
            RenderSettings.fog = savedFog;
            RenderSettings.fogColor = savedFogColor;
            RenderSettings.fogMode = savedFogMode;
            RenderSettings.fogDensity = savedFogDensity;

            if (mainCamera != null)
            {
                mainCamera.clearFlags = savedCamClearFlags;
                mainCamera.backgroundColor = savedCamBgColor;
            }
        }
    }

    // ==================== CONSTRUCTION HELPERS ====================

    private void CaptureDaytimeAtmosphere()
    {
        if (atmosphereSaved) return;
        atmosphereSaved = true;

        daytimeDirectionalLights.Clear();
        daytimeLightEnabled.Clear();
        daytimeLightIntensity.Clear();

        Light[] lights = FindObjectsOfType<Light>(true);
        for (int i = 0; i < lights.Length; i++)
        {
            Light l = lights[i];
            if (l != null && l.type == LightType.Directional && l != nightMoonLight)
            {
                daytimeDirectionalLights.Add(l);
                daytimeLightEnabled.Add(l.enabled);
                daytimeLightIntensity.Add(l.intensity);
            }
        }

        savedSkybox = RenderSettings.skybox;
        savedAmbientMode = RenderSettings.ambientMode;
        savedAmbientLight = RenderSettings.ambientLight;
        savedAmbientSky = RenderSettings.ambientSkyColor;
        savedAmbientEquator = RenderSettings.ambientEquatorColor;
        savedAmbientGround = RenderSettings.ambientGroundColor;
        savedFog = RenderSettings.fog;
        savedFogColor = RenderSettings.fogColor;
        savedFogMode = RenderSettings.fogMode;
        savedFogDensity = RenderSettings.fogDensity;

        if (mainCamera != null)
        {
            savedCamClearFlags = mainCamera.clearFlags;
            savedCamBgColor = mainCamera.backgroundColor;
        }
    }

    private void DisableNearEndBlockers(Transform bridgeRoot)
    {
        Transform[] children = bridgeRoot.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            Transform t = children[i];
            if (t == null) continue;
            string n = t.name;
            // Remove the rear-side cones/blocks on the near (-Z) end so approach road is open for Player & Ambulance
            if ((n.StartsWith("RoadBlock_D") || n.StartsWith("RoadCone_D")) && t.position.z < zoneOrigin.z - 20f)
            {
                t.gameObject.SetActive(false);
            }
        }
    }

    private void MeasureDamagedBridge(Transform bridgeRoot, out float deckY, out float minZ, out float maxZ, out float nearCraterEdgeZ)
    {
        deckY = zoneOrigin.y + 10.58f;
        nearCraterEdgeZ = zoneOrigin.z - 13.5f;

        // Find the 4 RoadBlock_A barriers on the near (-Z) side of the crater — they sit directly on the road deck!
        float sumY = 0f;
        float sumZ = 0f;
        int count = 0;
        Transform[] children = bridgeRoot.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            Transform t = children[i];
            if (!t.gameObject.activeInHierarchy) continue;
            if (t.name.StartsWith("RoadBlock_A") && t.position.z < zoneOrigin.z - 2f)
            {
                sumY += t.position.y;
                sumZ += t.position.z;
                count++;
            }
        }

        if (count > 0)
        {
            deckY = sumY / count;
            nearCraterEdgeZ = sumZ / count;
        }

        // Measure Z bounds from Bridge_Damage_A and Bridge_Damage_B meshes only
        Bounds deckBounds = new Bounds(zoneOrigin, Vector3.zero);
        bool hasBounds = false;
        MeshRenderer[] renderers = bridgeRoot.GetComponentsInChildren<MeshRenderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            MeshRenderer mr = renderers[i];
            if (!mr.gameObject.activeInHierarchy) continue;
            if (mr.name.StartsWith("Bridge_Damage"))
            {
                if (!hasBounds) { deckBounds = mr.bounds; hasBounds = true; }
                else deckBounds.Encapsulate(mr.bounds);
            }
        }

        minZ = hasBounds ? deckBounds.min.z : zoneOrigin.z - 28f;
        maxZ = hasBounds ? deckBounds.max.z : zoneOrigin.z + 28f;
    }

    private static Bounds ComputeHorizontalBounds(Transform root)
    {
        MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>(true);
        Bounds b = new Bounds(root.position, Vector3.zero);
        bool init = false;
        for (int i = 0; i < renderers.Length; i++)
        {
            MeshRenderer mr = renderers[i];
            if (!mr.gameObject.activeInHierarchy) continue;
            if (mr.name.Contains("LightShape")) continue;
            if (!init) { b = mr.bounds; init = true; }
            else b.Encapsulate(mr.bounds);
        }
        return b;
    }

    private void SpawnSignatureStreetLamps(float nearCraterEdgeZ)
    {
        GameObject lampPrefab = LoadPrefab(LampPostJPath);
        if (lampPrefab == null) return;

        // Place iconic streetlamps along the left sidewalk facing inward over the cracked road (just like Image 2)
        float[] zOffsets = { nearCraterEdgeZ - 7.5f, nearCraterEdgeZ - 26f };
        for (int i = 0; i < zOffsets.Length; i++)
        {
            GameObject lamp = Instantiate(lampPrefab, mapRoot.transform);
            lamp.name = "SignatureBridgeLamp_" + (i + 1);
            lamp.transform.position = new Vector3(zoneOrigin.x - 6.3f, DeckY, zOffsets[i]);
            // LampPost_J uses -90 X prefab rotation; keep upright and aim arm toward +X (onto road)
            ConvertStreetPackMaterialsToUrp(lamp);
            ConfigureBridgeLights(lamp);
        }
    }

    private void SetupNightLighting(float nearCraterEdgeZ)
    {
        // Cool subtle moonlight directional light (disabled while in daytime NewMap!)
        GameObject moonObj = new GameObject("BridgeNightMoonLight");
        moonObj.transform.SetParent(mapRoot.transform, false);
        moonObj.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
        nightMoonLight = moonObj.AddComponent<Light>();
        nightMoonLight.type = LightType.Directional;
        nightMoonLight.color = new Color(0.45f, 0.56f, 0.82f, 1f);
        nightMoonLight.intensity = 0.42f;
        nightMoonLight.shadows = LightShadows.Soft;
        nightMoonLight.enabled = false;

        // Warm sodium-vapor streetlamp light pools along the bridge road and crater
        CreateBridgePoolLight("CraterLampSpot",
            new Vector3(zoneOrigin.x - 2.2f, DeckY + 8.2f, nearCraterEdgeZ - 2.5f),
            new Color(1f, 0.9f, 0.72f, 1f), 26f, 5.2f);

        CreateBridgePoolLight("AccidentZoneLight",
            new Vector3(zoneOrigin.x - 1.5f, DeckY + 7.2f, nearCraterEdgeZ - 8.5f),
            new Color(1f, 0.88f, 0.68f, 1f), 24f, 4.4f);

        CreateBridgePoolLight("ApproachRoadLight",
            new Vector3(zoneOrigin.x - 1.2f, DeckY + 7.6f, nearCraterEdgeZ - 24f),
            new Color(0.95f, 0.86f, 0.7f, 1f), 26f, 3.8f);

        CreateBridgePoolLight("FarCraterRimLight",
            new Vector3(zoneOrigin.x + 1.8f, DeckY + 7.5f, nearCraterEdgeZ + 17f),
            new Color(0.85f, 0.88f, 1f, 1f), 24f, 3.6f);
    }

    private void CreateBridgePoolLight(string lightName, Vector3 worldPos, Color color, float range, float intensity)
    {
        GameObject obj = new GameObject(lightName);
        obj.transform.SetParent(mapRoot.transform, false);
        obj.transform.position = worldPos;
        Light l = obj.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.range = range;
        l.intensity = intensity;
        l.shadows = LightShadows.None;
    }

    private void ConfigureBridgeLights(GameObject root)
    {
        Light[] lights = root.GetComponentsInChildren<Light>(true);
        for (int i = 0; i < lights.Length; i++)
        {
            Light l = lights[i];
            if (l == null) continue;
            if (l.type == LightType.Spot)
            {
                l.color = new Color(1f, 0.92f, 0.74f, 1f);
                l.range = 24f;
                l.spotAngle = 72f;
                l.intensity = 16f;
                l.shadows = LightShadows.None;
            }
        }
    }

    private void BuildWalkableAndSafetyColliders(float nearCraterEdgeZ)
    {
        Transform colRoot = new GameObject("BridgeWalkableColliders").transform;
        colRoot.SetParent(mapRoot.transform, false);

        // Smooth walkable road deck from far approach (-56m) right up to the crater barriers
        float floorBackZ = nearCraterEdgeZ - 54f;
        float floorFrontZ = nearCraterEdgeZ - 0.6f;
        float floorLen = floorFrontZ - floorBackZ;
        CreateInvisibleBox(colRoot, "ApproachDeckFloor",
            new Vector3(zoneOrigin.x, DeckY - 0.25f, (floorBackZ + floorFrontZ) * 0.5f),
            new Vector3(13.2f, 0.5f, floorLen));

        // Left & right side safety walls along the guardrails/fences so player can't fall off sides
        CreateInvisibleBox(colRoot, "LeftGuardrailWall",
            new Vector3(zoneOrigin.x - 5.45f, DeckY + 1.4f, (floorBackZ + floorFrontZ) * 0.5f),
            new Vector3(0.5f, 3.0f, floorLen + 4f));

        CreateInvisibleBox(colRoot, "RightGuardrailWall",
            new Vector3(zoneOrigin.x + 5.45f, DeckY + 1.4f, (floorBackZ + floorFrontZ) * 0.5f),
            new Vector3(0.5f, 3.0f, floorLen + 4f));

        // Crater edge safety barrier aligned with the 4 red-white RoadBlock_A barriers
        CreateInvisibleBox(colRoot, "CraterEdgeBlocker",
            new Vector3(zoneOrigin.x, DeckY + 1.4f, nearCraterEdgeZ - 0.65f),
            new Vector3(12f, 3.0f, 0.6f));

        // Back approach boundary so player stays in the lit bridge zone
        CreateInvisibleBox(colRoot, "ApproachRearBlocker",
            new Vector3(zoneOrigin.x, DeckY + 1.4f, nearCraterEdgeZ - 36f),
            new Vector3(12f, 3.0f, 0.6f));
    }

    private static void CreateInvisibleBox(Transform parent, string boxName, Vector3 worldCenter, Vector3 size)
    {
        GameObject obj = new GameObject(boxName);
        obj.transform.SetParent(parent, false);
        obj.transform.position = worldCenter;
        BoxCollider bc = obj.AddComponent<BoxCollider>();
        bc.size = size;
    }

    private void BuildPreviewAccidentProps()
    {
        previewAccidentGroup = new GameObject("BridgePreviewAccidentProps");
        previewAccidentGroup.transform.SetParent(mapRoot.transform, false);

        GameObject carPrefab = LoadPrefab(SedanFlatPath) ?? LoadPrefab(SedanGradPath);
        if (carPrefab != null)
        {
            GameObject car = Instantiate(carPrefab, IncidentPosition + new Vector3(-0.3f, 0.02f, 0.8f),
                Quaternion.Euler(0f, 34f, 4f), previewAccidentGroup.transform);
            ConvertStreetPackMaterialsToUrp(car);
        }

        GameObject smokePrefab = LoadPrefab(SmokeVfxPath);
        if (smokePrefab != null)
        {
            GameObject vfx = Instantiate(smokePrefab, IncidentPosition + new Vector3(0.35f, 1.1f, 1.65f),
                Quaternion.identity, previewAccidentGroup.transform);
            vfx.transform.localScale *= 0.7f;
            foreach (ParticleSystem ps in vfx.GetComponentsInChildren<ParticleSystem>(true))
            {
                ps.Clear(true);
                ps.Play(true);
            }
        }
    }

    private void BuildProceduralFallbackBridge()
    {
        // Only used if LowpolyStreetPack prefabs are missing in a build
        GameObject deck = GameObject.CreatePrimitive(PrimitiveType.Cube);
        deck.transform.SetParent(mapRoot.transform, false);
        deck.transform.position = zoneOrigin + new Vector3(0f, 10.3f, -20f);
        deck.transform.localScale = new Vector3(11f, 0.56f, 44f);

        GameObject blockPrefab = LoadPrefab(RoadBlockAPath);
        GameObject conePrefab = LoadPrefab(RoadConeDPath);
        for (int i = 0; i < 4; i++)
        {
            if (blockPrefab != null)
            {
                GameObject b = Instantiate(blockPrefab, zoneOrigin + new Vector3(-3.3f + i * 2.2f, 10.58f, -12f), Quaternion.identity, mapRoot.transform);
                ConvertStreetPackMaterialsToUrp(b);
            }
        }
        if (conePrefab != null)
        {
            GameObject c = Instantiate(conePrefab, zoneOrigin + new Vector3(0f, 10.58f, 12f), Quaternion.identity, mapRoot.transform);
            ConvertStreetPackMaterialsToUrp(c);
        }
    }

    // ==================== URP MATERIAL CONVERSION ====================

    private void ConvertStreetPackMaterialsToUrp(GameObject root)
    {
        if (root == null) return;
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit");
        if (urpLit == null) return;

        var cache = new Dictionary<Material, Material>();
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null) continue;
            Material[] mats = r.sharedMaterials;
            bool changed = false;
            bool isLightBeam = r.name.IndexOf("LightShape", System.StringComparison.OrdinalIgnoreCase) >= 0;
            if (isLightBeam)
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }

            for (int m = 0; m < mats.Length; m++)
            {
                Material src = mats[m];
                if (src == null) continue;

                string shaderName = src.shader != null ? src.shader.name : string.Empty;
                bool alreadyUrp = shaderName.StartsWith("Universal Render Pipeline/") && !isLightBeam;
                if (alreadyUrp) continue;

                if (!cache.TryGetValue(src, out Material converted))
                {
                    string matName = src.name ?? string.Empty;
                    bool isBeamMat = isLightBeam || matName.IndexOf("LightShape", System.StringComparison.OrdinalIgnoreCase) >= 0;
                    bool isCutout = matName.IndexOf("Fence", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || matName.IndexOf("RoadMarkings", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || matName.IndexOf("Leaves", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || matName.IndexOf("Leavas", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || matName.IndexOf("Grass", System.StringComparison.OrdinalIgnoreCase) >= 0;

                    Texture mainTex = src.HasProperty("_BaseMap") ? src.GetTexture("_BaseMap")
                        : (src.HasProperty("_MainTex") ? src.GetTexture("_MainTex") : null);

                    if (isBeamMat && urpUnlit != null)
                    {
                        // Soft translucent volumetric streetlight beam (matches Image 2!)
                        converted = new Material(urpUnlit);
                        if (mainTex != null && converted.HasProperty("_BaseMap"))
                            converted.SetTexture("_BaseMap", mainTex);
                        Color beamCol = new Color(1.0f, 0.94f, 0.78f, 0.30f);
                        if (converted.HasProperty("_BaseColor")) converted.SetColor("_BaseColor", beamCol);
                        converted.color = beamCol;
                        converted.SetFloat("_Surface", 1f); // Transparent
                        converted.SetFloat("_Blend", 2f);   // Additive
                        converted.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                        converted.SetInt("_DstBlend", (int)BlendMode.One);
                        converted.SetInt("_ZWrite", 0);
                        converted.SetFloat("_Cull", 0f);    // Double-sided
                        converted.renderQueue = (int)RenderQueue.Transparent;
                        converted.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                        r.shadowCastingMode = ShadowCastingMode.Off;
                        r.receiveShadows = false;
                    }
                    else
                    {
                        converted = new Material(urpLit);
                        Color col = src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor")
                            : (src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white);
                        // Brighten Atlas/Fence slightly if legacy vertex/color tint was darkened (e.g. Fence.mat uses 0.588)
                        if (matName.IndexOf("Fence", System.StringComparison.OrdinalIgnoreCase) >= 0)
                            col = Color.white;

                        if (converted.HasProperty("_BaseColor")) converted.SetColor("_BaseColor", col);
                        converted.color = col;
                        if (mainTex != null && converted.HasProperty("_BaseMap"))
                            converted.SetTexture("_BaseMap", mainTex);
                        if (converted.HasProperty("_Smoothness")) converted.SetFloat("_Smoothness", 0.12f);
                        if (converted.HasProperty("_Metallic")) converted.SetFloat("_Metallic", 0f);

                        if (isCutout)
                        {
                            converted.SetFloat("_AlphaClip", 1f);
                            converted.SetFloat("_Cutoff", 0.32f);
                            converted.SetFloat("_Cull", 0f); // Double-sided chain-link fence!
                            converted.EnableKeyword("_ALPHATEST_ON");
                            converted.renderQueue = (int)RenderQueue.AlphaTest;
                        }
                    }

                    runtimeMaterials.Add(converted);
                    cache[src] = converted;
                }

                mats[m] = converted;
                changed = true;
            }

            if (changed) r.sharedMaterials = mats;
        }
    }

    private static GameObject LoadPrefab(string assetPath)
    {
#if UNITY_EDITOR
        return UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
#else
        return null;
#endif
    }

    private void OnDestroy()
    {
        if (IsNightAtmosphereActive)
            SetNightAtmosphere(false);

        if (mapRoot != null) Destroy(mapRoot);
        for (int i = 0; i < runtimeMaterials.Count; i++)
        {
            if (runtimeMaterials[i] != null) Destroy(runtimeMaterials[i]);
        }
        runtimeMaterials.Clear();
    }
}
