using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Builds and manages Map 06: Flooded Residential Street at (+800, 0, +800) for the Flood Evacuation
/// scenario. Combines residential buildings (ithappy), flooded asphalt road, swirling open manhole hazard
/// (LowpolyStreetPack SewerCap), stranded half-submerged Sedan (Toon Vehicles), elevated dry refuge
/// platform, and heavy 3D monsoon rainfall with overcast atmosphere.
/// </summary>
[DisallowMultipleComponent]
public sealed class FloodZoneMapBuilder : MonoBehaviour
{
    private const string StreetBase = "Assets/LowpolyStreetPack/Prefabs/";
    private const string CityBuildingsBase = "Assets/ithappy/Cartoon_City_Free/Prefabs/Buildings/";
    private const string SedanPath = "Assets/Toon Vehicles Free/Prefabs/Flat/Sedan.prefab";

    private readonly Vector3 zoneOrigin = new Vector3(800f, 0f, 800f);
    private readonly List<Material> runtimeMaterials = new List<Material>();
    private readonly Dictionary<Material, Material> urpCache = new Dictionary<Material, Material>();
    private readonly List<Light> daytimeDirectionalLights = new List<Light>();
    private readonly List<bool> daytimeLightEnabled = new List<bool>();
    private readonly List<float> daytimeLightIntensity = new List<float>();

    private Camera mainCamera;
    private GameObject mapRoot;
    private Light floodDirLight;
    private ParticleSystem rainParticles;
    private Transform floodWaterSurface;
    private Transform manholeVortexRing;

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
    public bool IsFloodAtmosphereActive { get; private set; }
    public Vector3 ZoneOrigin => zoneOrigin;
    public float GroundY => zoneOrigin.y + 0.05f;
    public float DryPlatformY => zoneOrigin.y + 0.72f;
    public Vector3 PlayerSpawnPosition { get; private set; }
    public Quaternion PlayerSpawnRotation => Quaternion.LookRotation(new Vector3(0.15f, 0f, 0.98f), Vector3.up);
    public Vector3 IncidentPosition { get; private set; }
    public Vector3 ManholeHazardPosition { get; private set; }
    public Vector3 DryRefugePosition { get; private set; }
    public Vector3 SupportVehicleSpawnPosition { get; private set; }
    public Vector3 SupportVehicleStopPosition { get; private set; }
    public Vector3 PreviewCameraPosition { get; private set; }
    public Vector3 PreviewCameraLookTarget { get; private set; }
    public Vector2 MinimapCenter => new Vector2(zoneOrigin.x, zoneOrigin.z + 2f);
    public float MinimapHalfExtent => 35f;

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

        mapRoot = new GameObject("FloodEvacuationZoneMap");
        mapRoot.transform.position = zoneOrigin;

        BuildFloodedStreetAndRefuge();
        BuildResidentialBuildingsAndProps();
        BuildMonsoonRainAndLighting();
        BuildBoundaries();

        PlayerSpawnPosition = new Vector3(zoneOrigin.x - 7.4f, GroundY + 0.36f, zoneOrigin.z - 15.5f);
        IncidentPosition = new Vector3(zoneOrigin.x + 2.4f, GroundY + 0.32f, zoneOrigin.z + 1.5f);
        ManholeHazardPosition = new Vector3(zoneOrigin.x - 1.2f, GroundY + 0.32f, zoneOrigin.z - 2.5f);
        DryRefugePosition = new Vector3(zoneOrigin.x - 8.2f, DryPlatformY + 0.05f, zoneOrigin.z + 12.5f);
        // Open flooded street channel strictly clear of West walkway (x=-5.4), Dry Refuge (z>=+6.7), Manhole (z>=-4.4), and Stranded Sedan (x>=+1.5)
        SupportVehicleSpawnPosition = new Vector3(zoneOrigin.x - 1.6f, GroundY + 0.38f, zoneOrigin.z - 24.5f);
        SupportVehicleStopPosition = new Vector3(zoneOrigin.x - 1.6f, GroundY + 0.38f, zoneOrigin.z - 9.4f);

        PreviewCameraPosition = new Vector3(zoneOrigin.x - 18.5f, zoneOrigin.y + 15.2f, zoneOrigin.z - 21.5f);
        PreviewCameraLookTarget = new Vector3(zoneOrigin.x + 1.5f, zoneOrigin.y + 2.5f, zoneOrigin.z + 2.0f);
    }

    public void SetFloodAtmosphere(bool enable)
    {
        if (!atmosphereSaved) CaptureDaytimeAtmosphere();
        IsFloodAtmosphereActive = enable;

        if (rainParticles != null)
        {
            if (enable)
            {
                if (!rainParticles.isPlaying) rainParticles.Play();
            }
            else
            {
                rainParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        if (enable)
        {
            for (int i = 0; i < daytimeDirectionalLights.Count; i++)
                if (daytimeDirectionalLights[i] != null) daytimeDirectionalLights[i].enabled = false;
            if (floodDirLight != null) floodDirLight.enabled = true;

            Color overcast = new Color(0.14f, 0.21f, 0.28f, 1f);
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.28f, 0.38f, 0.48f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.22f, 0.28f, 0.34f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.16f, 0.18f, 0.16f, 1f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = overcast;
            RenderSettings.fogDensity = 0.014f;
            if (mainCamera != null)
            {
                mainCamera.clearFlags = CameraClearFlags.SolidColor;
                mainCamera.backgroundColor = overcast;
            }
        }
        else
        {
            if (floodDirLight != null) floodDirLight.enabled = false;
            for (int i = 0; i < daytimeDirectionalLights.Count; i++)
            {
                if (daytimeDirectionalLights[i] != null)
                {
                    daytimeDirectionalLights[i].enabled = daytimeLightEnabled[i];
                    daytimeDirectionalLights[i].intensity = daytimeLightIntensity[i];
                }
            }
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

    private void Update()
    {
        if (!IsBuilt) return;
        float t = Time.unscaledTime;
        if (floodWaterSurface != null)
        {
            Vector3 p = floodWaterSurface.localPosition;
            p.y = 0.34f + Mathf.Sin(t * 2.1f) * 0.03f;
            floodWaterSurface.localPosition = p;
        }
        if (manholeVortexRing != null)
        {
            manholeVortexRing.Rotate(0f, 165f * Time.unscaledDeltaTime, 0f, Space.Self);
        }
    }

    private void CaptureDaytimeAtmosphere()
    {
        if (atmosphereSaved) return;
        atmosphereSaved = true;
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
        Light[] lights = FindObjectsOfType<Light>(true);
        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i] != null && lights[i].type == LightType.Directional)
            {
                daytimeDirectionalLights.Add(lights[i]);
                daytimeLightEnabled.Add(lights[i].enabled);
                daytimeLightIntensity.Add(lights[i].intensity);
            }
        }
    }

    private void BuildFloodedStreetAndRefuge()
    {
        Material roadMat = CreateUrpLitColor(new Color(0.20f, 0.22f, 0.25f, 1f), 0.55f);
        Material sidewalkMat = CreateUrpLitColor(new Color(0.58f, 0.60f, 0.62f, 1f), 0.25f);
        Material refugeMat = CreateUrpLitColor(new Color(0.76f, 0.78f, 0.80f, 1f), 0.22f);
        Material safetyGreenMat = CreateUrpLitColor(new Color(0.16f, 0.68f, 0.36f, 1f), 0.25f);
        Material muddyWaterMat = CreateFloodWaterMaterial(new Color(0.36f, 0.32f, 0.22f, 0.78f));
        Material vortexMat = CreateUrpUnlitColor(new Color(0.92f, 0.76f, 0.30f, 0.85f));
        Material darkHoleMat = CreateUrpUnlitColor(new Color(0.05f, 0.06f, 0.08f, 1f));

        // Base road (y = 0)
        CreateSlab(mapRoot.transform, "FloodedRoadBase", new Vector3(0f, -0.20f, 0f), new Vector3(64f, 0.50f, 70f), roadMat, true);

        // Raised west sidewalk (safe higher walkway, y = 0.34) & east sidewalk (y = 0.32)
        CreateSlab(mapRoot.transform, "HighWalkwayWest", new Vector3(-8.2f, 0.14f, 0f), new Vector3(5.6f, 0.42f, 64f), sidewalkMat, true);
        CreateSlab(mapRoot.transform, "SidewalkEast", new Vector3(8.4f, 0.12f, 0f), new Vector3(5.6f, 0.38f, 64f), sidewalkMat, true);

        // Elevated dry evacuation refuge platform (BÃI TẬP KẾT CAO RÁO) at (-8.2, 0.72, +12.5)
        CreateSlab(mapRoot.transform, "DryRefugePlatform", new Vector3(-8.2f, 0.38f, 12.5f), new Vector3(7.2f, 0.68f, 8.8f), refugeMat, true);
        CreateSlab(mapRoot.transform, "DryRefugeRamp", new Vector3(-8.2f, 0.36f, 7.6f), new Vector3(4.2f, 0.36f, 1.8f), refugeMat, true);
        CreateSlab(mapRoot.transform, "DryRefugeTrim", new Vector3(-8.2f, 0.73f, 12.5f), new Vector3(6.8f, 0.04f, 8.4f), safetyGreenMat, false);

        // Translucent muddy floodwater layer covering low street (ankle-deep visual, walkable)
        GameObject water = GameObject.CreatePrimitive(PrimitiveType.Cube);
        water.name = "MuddyFloodWater";
        water.transform.SetParent(mapRoot.transform, false);
        water.transform.localPosition = new Vector3(0.4f, 0.34f, 0f);
        water.transform.localScale = new Vector3(36f, 0.08f, 66f);
        Destroy(water.GetComponent<Collider>());
        water.GetComponent<Renderer>().sharedMaterial = muddyWaterMat;
        floodWaterSurface = water.transform;

        // Open manhole vortex hazard at (-1.2, 0.34, -2.5)
        GameObject hole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        hole.name = "OpenManholePit";
        hole.transform.SetParent(mapRoot.transform, false);
        hole.transform.localPosition = new Vector3(-1.2f, 0.36f, -2.5f);
        hole.transform.localScale = new Vector3(1.15f, 0.05f, 1.15f);
        Destroy(hole.GetComponent<Collider>());
        hole.GetComponent<Renderer>().sharedMaterial = darkHoleMat;

        GameObject vortex = new GameObject("ManholeVortex");
        vortex.transform.SetParent(mapRoot.transform, false);
        vortex.transform.localPosition = new Vector3(-1.2f, 0.40f, -2.5f);
        for (int i = 0; i < 6; i++)
        {
            float a = i * 60f * Mathf.Deg2Rad;
            GameObject arc = GameObject.CreatePrimitive(PrimitiveType.Cube);
            arc.transform.SetParent(vortex.transform, false);
            arc.transform.localPosition = new Vector3(Mathf.Cos(a) * 0.82f, 0f, Mathf.Sin(a) * 0.82f);
            arc.transform.localRotation = Quaternion.Euler(0f, -i * 60f, 0f);
            arc.transform.localScale = new Vector3(0.14f, 0.04f, 0.56f);
            Destroy(arc.GetComponent<Collider>());
            arc.GetComponent<Renderer>().sharedMaterial = vortexMat;
        }
        manholeVortexRing = vortex.transform;
    }

    private void BuildResidentialBuildingsAndProps()
    {
        GameObject b1 = LoadPrefab(CityBuildingsBase + "Eco_Building_Terrace.prefab");
        GameObject b2 = LoadPrefab(CityBuildingsBase + "Eco_Building_Slope.prefab");
        GameObject b3 = LoadPrefab(CityBuildingsBase + "Eco_Building_Grid.prefab");
        GameObject lamp = LoadPrefab(StreetBase + "StreetProps/TraficLights/LampPost_J.prefab");
        GameObject pole = LoadPrefab(StreetBase + "StreetProps/Powerpoles/Powerpole_A_A.prefab");
        GameObject sewerCap = LoadPrefab(StreetBase + "StreetProps/SewerCaps/SewerCap_A.prefab");
        GameObject sedan = LoadPrefab(SedanPath);

        // Residential houses lining both sides — auto-pushed strictly outside |x| >= 14.5m using real Renderer bounds
        // so wide overhanging balconies & built-in bushes NEVER intrude onto sidewalks, spawn, or Dry Refuge!
        SpawnBuildingOutsideCorridor(b1, -1f, 14.8f, -15f, Quaternion.Euler(0f, 90f, 0f), 0.56f);
        SpawnBuildingOutsideCorridor(b2, -1f, 14.8f, 3f, Quaternion.Euler(0f, 90f, 0f), 0.56f);
        SpawnBuildingOutsideCorridor(b3, -1f, 14.8f, 20f, Quaternion.Euler(0f, 90f, 0f), 0.52f);

        SpawnBuildingOutsideCorridor(b2, 1f, 14.8f, -15f, Quaternion.Euler(0f, -90f, 0f), 0.56f);
        SpawnBuildingOutsideCorridor(b1, 1f, 14.8f, 3f, Quaternion.Euler(0f, -90f, 0f), 0.56f);
        SpawnBuildingOutsideCorridor(b3, 1f, 14.8f, 20f, Quaternion.Euler(0f, -90f, 0f), 0.52f);

        // Streetlamps & power poles kept neatly along outer sidewalk curb so walkway center stays 100% clear
        float[] zPos = { -16f, -4f, 8f, 20f };
        for (int i = 0; i < zPos.Length; i++)
        {
            SpawnDecor(lamp, new Vector3(-5.6f, 0.34f, zPos[i]), Quaternion.Euler(0f, 90f, 0f), 1.0f);
            SpawnDecor(pole, new Vector3(6.2f, 0.30f, zPos[i]), Quaternion.identity, 0.95f);
        }

        // Displaced sewer cap next to open manhole
        SpawnDecor(sewerCap, new Vector3(-2.3f, 0.36f, -1.8f), Quaternion.Euler(12f, 25f, 0f), 1.2f);

        // Half-submerged stranded car where trapped residents wait nearby
        if (sedan != null)
        {
            GameObject stranded = Instantiate(sedan, mapRoot.transform);
            stranded.name = "FloodStrandedSedan";
            stranded.transform.localPosition = new Vector3(2.8f, 0.08f, 3.8f);
            stranded.transform.localRotation = Quaternion.Euler(3f, 24f, -4f);
            stranded.transform.localScale = Vector3.one * 0.95f;
            ConvertMaterialsToUrp(stranded);
            EnsureLocalObbCollider(stranded);
        }
    }

    private void BuildMonsoonRainAndLighting()
    {
        GameObject lightObj = new GameObject("FloodStormDirectionalLight");
        lightObj.transform.SetParent(mapRoot.transform, false);
        lightObj.transform.rotation = Quaternion.Euler(52f, -30f, 0f);
        floodDirLight = lightObj.AddComponent<Light>();
        floodDirLight.type = LightType.Directional;
        floodDirLight.color = new Color(0.68f, 0.78f, 0.90f, 1f);
        floodDirLight.intensity = 0.62f;
        floodDirLight.shadows = LightShadows.Soft;
        floodDirLight.enabled = false;

        GameObject rainObj = new GameObject("MonsoonRainParticles");
        rainObj.transform.SetParent(mapRoot.transform, false);
        rainObj.transform.localPosition = new Vector3(0f, 18f, 0f);

        rainParticles = rainObj.AddComponent<ParticleSystem>();
        var main = rainParticles.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.55f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(15f, 20f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.10f);
        main.startColor = new Color(0.78f, 0.88f, 0.98f, 0.56f);
        main.maxParticles = 950;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = rainParticles.emission;
        emission.rateOverTime = 620f;

        var shape = rainParticles.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(46f, 1f, 56f);

        var velocity = rainParticles.velocityOverLifetime;
        velocity.enabled = true;
        velocity.x = 2.6f;
        velocity.y = -17f;
        velocity.z = -1.2f;

        ParticleSystemRenderer psr = rainObj.GetComponent<ParticleSystemRenderer>();
        psr.renderMode = ParticleSystemRenderMode.Stretch;
        psr.lengthScale = 6.5f;
        psr.sharedMaterial = CreateSoftRainMaterial();
        rainParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private void BuildBoundaries()
    {
        CreateInvisibleWall(mapRoot.transform, "FloodWallWest", new Vector3(-13.2f, 3f, 0f), new Vector3(1f, 6f, 62f));
        CreateInvisibleWall(mapRoot.transform, "FloodWallEast", new Vector3(13.2f, 3f, 0f), new Vector3(1f, 6f, 62f));
        CreateInvisibleWall(mapRoot.transform, "FloodWallNorth", new Vector3(0f, 3f, 26f), new Vector3(30f, 6f, 1f));
        CreateInvisibleWall(mapRoot.transform, "FloodWallSouth", new Vector3(0f, 3f, -26f), new Vector3(30f, 6f, 1f));
    }

    private void SpawnBuildingOutsideCorridor(GameObject prefab, float sideSign, float minClearAbsX, float localZ, Quaternion localRot, float scale)
    {
        if (prefab == null) return;
        GameObject inst = Instantiate(prefab, mapRoot.transform);
        inst.transform.localPosition = new Vector3(sideSign * (minClearAbsX + 12f), 0.1f, localZ);
        inst.transform.localRotation = localRot;
        inst.transform.localScale = Vector3.one * scale;
        ConvertMaterialsToUrp(inst);

        // Compute exact Frame-0 world X extents directly from MeshFilter matrices (never stale Renderer.bounds!)
        MeshFilter[] mfs = inst.GetComponentsInChildren<MeshFilter>(true);
        float minWorldX = float.PositiveInfinity;
        float maxWorldX = float.NegativeInfinity;
        bool hasMesh = false;
        for (int i = 0; i < mfs.Length; i++)
        {
            MeshFilter mf = mfs[i];
            if (mf == null || mf.sharedMesh == null) continue;
            Bounds mb = mf.sharedMesh.bounds;
            Matrix4x4 l2w = mf.transform.localToWorldMatrix;
            Vector3 mn = mb.min, mx = mb.max;
            for (int x = 0; x <= 1; x++)
            for (int y = 0; y <= 1; y++)
            for (int z = 0; z <= 1; z++)
            {
                Vector3 wp = l2w.MultiplyPoint3x4(new Vector3(x == 0 ? mn.x : mx.x, y == 0 ? mn.y : mx.y, z == 0 ? mn.z : mx.z));
                if (wp.x < minWorldX) minWorldX = wp.x;
                if (wp.x > maxWorldX) maxWorldX = wp.x;
                hasMesh = true;
            }
        }

        if (hasMesh)
        {
            float targetEdgeWorldX = zoneOrigin.x + sideSign * minClearAbsX;
            float deltaX = sideSign < 0f ? (targetEdgeWorldX - maxWorldX) : (targetEdgeWorldX - minWorldX);
            inst.transform.position += new Vector3(deltaX, 0f, 0f);
        }
    }

    private void SpawnDecor(GameObject prefab, Vector3 localPos, Quaternion localRot, float scale)
    {
        if (prefab == null) return;
        GameObject inst = Instantiate(prefab, mapRoot.transform);
        inst.transform.localPosition = localPos;
        inst.transform.localRotation = localRot;
        inst.transform.localScale = Vector3.one * scale;
        ConvertMaterialsToUrp(inst);
    }

    private static void EnsureLocalObbCollider(GameObject root)
    {
        if (root == null || root.GetComponentInChildren<Collider>(true) != null) return;
        MeshFilter[] mfs = root.GetComponentsInChildren<MeshFilter>(true);
        if (mfs.Length == 0) return;
        Matrix4x4 rootInv = root.transform.worldToLocalMatrix;
        Bounds localBounds = default;
        bool hasBounds = false;
        foreach (MeshFilter mf in mfs)
        {
            if (mf.sharedMesh == null) continue;
            Bounds mb = mf.sharedMesh.bounds;
            Matrix4x4 m = rootInv * mf.transform.localToWorldMatrix;
            for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
            for (int z = -1; z <= 1; z += 2)
            {
                Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3(x, y, z));
                Vector3 lp = m.MultiplyPoint3x4(corner);
                if (!hasBounds) { localBounds = new Bounds(lp, Vector3.zero); hasBounds = true; }
                else localBounds.Encapsulate(lp);
            }
        }
        if (hasBounds)
        {
            BoxCollider bc = root.AddComponent<BoxCollider>();
            bc.center = localBounds.center;
            bc.size = localBounds.size;
        }
    }

    private void ConvertMaterialsToUrp(GameObject root)
    {
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
        if (urpLit == null) return;
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        foreach (Renderer r in renderers)
        {
            Material[] mats = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                Material src = mats[i];
                if (src == null) continue;
                if (src.shader != null && src.shader.name.StartsWith("Universal Render Pipeline/")) continue;
                if (!urpCache.TryGetValue(src, out Material conv))
                {
                    conv = new Material(urpLit);
                    Color col = src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor")
                        : (src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white);
                    Texture tex = src.HasProperty("_BaseMap") ? src.GetTexture("_BaseMap")
                        : (src.HasProperty("_MainTex") ? src.GetTexture("_MainTex") : null);
                    conv.color = col;
                    if (conv.HasProperty("_BaseColor")) conv.SetColor("_BaseColor", col);
                    if (tex != null && conv.HasProperty("_BaseMap")) conv.SetTexture("_BaseMap", tex);
                    if (conv.HasProperty("_Smoothness")) conv.SetFloat("_Smoothness", 0.22f);
                    runtimeMaterials.Add(conv);
                    urpCache[src] = conv;
                }
                mats[i] = conv;
                changed = true;
            }
            if (changed) r.sharedMaterials = mats;
        }
    }

    private Material CreateUrpLitColor(Color color, float smoothness)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Unlit");
        Material mat = new Material(shader) { color = color };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
        runtimeMaterials.Add(mat);
        return mat;
    }

    private Material CreateUrpUnlitColor(Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
        Material mat = new Material(shader) { color = color };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        runtimeMaterials.Add(mat);
        return mat;
    }

    private Material CreateFloodWaterMaterial(Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Unlit");
        Material mat = new Material(shader) { color = color };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.72f);
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)RenderQueue.Transparent;
        runtimeMaterials.Add(mat);
        return mat;
    }

    private Material CreateSoftRainMaterial()
    {
        Shader shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
        Material mat = new Material(shader) { color = Color.white };
        Texture2D tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
        Color[] px = new Color[16 * 16];
        for (int y = 0; y < 16; y++)
        for (int x = 0; x < 16; x++)
        {
            float dx = (x - 7.5f) / 7.5f;
            float dy = (y - 7.5f) / 7.5f;
            float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
            px[y * 16 + x] = new Color(1f, 1f, 1f, a * a);
        }
        tex.SetPixels(px);
        tex.Apply();
        mat.mainTexture = tex;
        runtimeMaterials.Add(mat);
        return mat;
    }

    private static void CreateSlab(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat, bool withCollider)
    {
        GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obj.name = name;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = localPos;
        obj.transform.localScale = size;
        if (!withCollider)
        {
            Collider c = obj.GetComponent<Collider>();
            if (c != null) Destroy(c);
        }
        if (mat != null) obj.GetComponent<Renderer>().sharedMaterial = mat;
    }

    private static void CreateInvisibleWall(Transform parent, string name, Vector3 localCenter, Vector3 size)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = localCenter;
        BoxCollider bc = obj.AddComponent<BoxCollider>();
        bc.size = size;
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
        if (IsFloodAtmosphereActive) SetFloodAtmosphere(false);
        if (mapRoot != null) Destroy(mapRoot);
        for (int i = 0; i < runtimeMaterials.Count; i++)
            if (runtimeMaterials[i] != null) Destroy(runtimeMaterials[i]);
        runtimeMaterials.Clear();
        urpCache.Clear();
    }
}
