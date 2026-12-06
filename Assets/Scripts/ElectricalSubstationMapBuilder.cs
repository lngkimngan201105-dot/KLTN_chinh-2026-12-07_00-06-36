using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Builds and manages the dedicated Stormy Rainy Power Substation Street map for the Electrical Hazard
/// scenario using Assets/LowpolyStreetPack (Powerpoles, FuseBox, LampPost_J, StreetProps, Foliage)
/// and Assets/Jucho/FirefightersPack (ElectricGenerator). Isolated at (0, 0, +800) with atmospheric
/// overcast dusk lighting, 3D falling rain streaks, overhead power cables, and wet reflective asphalt.
/// </summary>
[DisallowMultipleComponent]
public sealed class ElectricalSubstationMapBuilder : MonoBehaviour
{
    private const string StreetBase = "Assets/LowpolyStreetPack/Prefabs/";
    private const string GeneratorPath = "Assets/Jucho/FirefightersPack/Models/Prefabs/Equipment/ElectricGenerator.prefab";

    private readonly Vector3 zoneOrigin = new Vector3(0f, 0f, 800f);
    private readonly List<Material> runtimeMaterials = new List<Material>();
    private readonly Dictionary<Material, Material> urpCache = new Dictionary<Material, Material>();
    private readonly List<Light> daytimeDirectionalLights = new List<Light>();
    private readonly List<bool> daytimeLightEnabled = new List<bool>();
    private readonly List<float> daytimeLightIntensity = new List<float>();

    private Camera mainCamera;
    private GameObject mapRoot;
    private Light stormDirLight;
    private ParticleSystem rainParticles;
    private float nextLightningAt;
    private float lightningFlashUntil;

    // Saved daytime lighting for lossless restore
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
    public bool IsStormAtmosphereActive { get; private set; }
    public Vector3 ZoneOrigin => zoneOrigin;
    public float GroundY => zoneOrigin.y + 0.05f;
    public Vector3 PlayerSpawnPosition { get; private set; }
    public Quaternion PlayerSpawnRotation => Quaternion.LookRotation(new Vector3(0.28f, 0f, 0.96f), Vector3.up);
    public Vector3 IncidentPosition { get; private set; }
    public Vector3 SupportVehicleSpawnPosition { get; private set; }
    public Vector3 SupportVehicleStopPosition { get; private set; }
    public Vector3 PreviewCameraPosition { get; private set; }
    public Vector3 PreviewCameraLookTarget { get; private set; }
    public Vector2 MinimapCenter => new Vector2(zoneOrigin.x + 2f, zoneOrigin.z);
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

        mapRoot = new GameObject("ElectricalSubstationStormMap");
        mapRoot.transform.position = zoneOrigin;

        // 1. Wet asphalt road, raised concrete sidewalks, substation transformer yard pad & hazard curbs
        BuildWetStreetAndSubstationYard();

        // 2. Power poles along both sides of the street with sagging overhead electrical cables
        BuildPowerPolesAndOverheadLines();

        // 3. Fenced substation yard with industrial generators, FuseBox cabinets & warning blocks
        BuildSubstationEquipmentAndProps();

        // 4. Glowing amber streetlamps + warm light pools reflecting on wet asphalt
        BuildStreetLampsAndLighting();

        // 5. 3D Falling Storm Rain ParticleSystem
        BuildStormRainSystem();

        // 6. Perimeter trees, bushes, urban street furniture & invisible safety walls
        BuildStreetDecorAndBoundaries();

        // 7. Key gameplay & Start Menu preview coordinates
        IncidentPosition = new Vector3(zoneOrigin.x + 6.4f, GroundY + 0.02f, zoneOrigin.z + 1.0f);
        PlayerSpawnPosition = new Vector3(zoneOrigin.x - 2.2f, GroundY + 0.08f, zoneOrigin.z - 19.5f);
        SupportVehicleSpawnPosition = new Vector3(zoneOrigin.x - 2.4f, GroundY + 0.04f, zoneOrigin.z - 33.5f);
        SupportVehicleStopPosition = new Vector3(zoneOrigin.x - 1.8f, GroundY + 0.04f, zoneOrigin.z - 4.8f);

        PreviewCameraPosition = new Vector3(zoneOrigin.x - 16.5f, zoneOrigin.y + 13.5f, zoneOrigin.z - 22.5f);
        PreviewCameraLookTarget = new Vector3(zoneOrigin.x + 5.5f, zoneOrigin.y + 2.8f, zoneOrigin.z + 2.5f);

        nextLightningAt = Time.unscaledTime + 6f;
    }

    public void SetStormAtmosphere(bool enableStorm)
    {
        if (!atmosphereSaved) CaptureDaytimeAtmosphere();
        IsStormAtmosphereActive = enableStorm;

        if (rainParticles != null)
        {
            if (enableStorm)
            {
                if (!rainParticles.isPlaying) rainParticles.Play();
            }
            else
            {
                rainParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        if (enableStorm)
        {
            for (int i = 0; i < daytimeDirectionalLights.Count; i++)
            {
                if (daytimeDirectionalLights[i] != null)
                    daytimeDirectionalLights[i].enabled = false;
            }
            if (stormDirLight != null) stormDirLight.enabled = true;

            Color stormSky = new Color(0.11f, 0.145f, 0.215f, 1f);
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.24f, 0.29f, 0.39f, 1f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = stormSky;
            RenderSettings.fogDensity = 0.0135f;

            if (mainCamera != null)
            {
                mainCamera.clearFlags = CameraClearFlags.SolidColor;
                mainCamera.backgroundColor = stormSky;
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
            if (stormDirLight != null) stormDirLight.enabled = false;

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
        if (!IsStormAtmosphereActive || stormDirLight == null) return;

        // Subtle periodic distant storm lightning flicker
        float now = Time.unscaledTime;
        if (now >= nextLightningAt)
        {
            lightningFlashUntil = now + 0.22f;
            nextLightningAt = now + Random.Range(7.5f, 14.5f);
        }

        if (now < lightningFlashUntil)
        {
            float pulse = Mathf.Sin(((lightningFlashUntil - now) / 0.22f) * Mathf.PI * 3f);
            stormDirLight.intensity = 0.58f + Mathf.Abs(pulse) * 1.15f;
        }
        else
        {
            stormDirLight.intensity = 0.58f;
        }
    }

    // ==================== CONSTRUCTION ====================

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
            if (l != null && l.type == LightType.Directional && l != stormDirLight)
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

    private void BuildWetStreetAndSubstationYard()
    {
        Transform groundRoot = new GameObject("WetStreetAndYard").transform;
        groundRoot.SetParent(mapRoot.transform, false);

        Material outerGroundMat = CreateUrpLitColor(new Color(0.16f, 0.23f, 0.17f, 1f), 0.14f);
        Material wetAsphaltMat = CreateUrpLitColor(new Color(0.14f, 0.155f, 0.185f, 1f), 0.52f); // Rain-slicked sheen!
        Material sidewalkMat = CreateUrpLitColor(new Color(0.42f, 0.44f, 0.48f, 1f), 0.30f);
        Material yardConcreteMat = CreateUrpLitColor(new Color(0.32f, 0.35f, 0.39f, 1f), 0.26f);
        Material whiteLineMat = CreateUrpLitColor(new Color(0.88f, 0.90f, 0.94f, 1f), 0.35f);
        Material yellowLineMat = CreateUrpLitColor(new Color(0.95f, 0.76f, 0.16f, 1f), 0.35f);
        Material puddleMat = CreateUrpLitColor(new Color(0.18f, 0.24f, 0.34f, 1f), 0.88f);

        // Wide dark grass terrain + flat walkable collision slab
        CreateSlab(groundRoot, "OuterTerrain", new Vector3(0f, -0.30f, 0f), new Vector3(160f, 0.4f, 160f), outerGroundMat, false);
        CreateSlab(groundRoot, "MainWalkableSlab", new Vector3(0f, -0.20f, 0f), new Vector3(68f, 0.4f, 70f), outerGroundMat, true);

        // Main wet two-lane asphalt road (X: -5.5 to +5.5, Z: -36 to +36)
        CreateSlab(groundRoot, "WetAsphaltRoad", new Vector3(0f, 0.01f, 0f), new Vector3(11.2f, 0.06f, 72f), wetAsphaltMat, false);

        // Crisp road lane markings
        CreateSlab(groundRoot, "LeftEdgeLine", new Vector3(-5.1f, 0.045f, 0f), new Vector3(0.18f, 0.01f, 70f), whiteLineMat, false);
        CreateSlab(groundRoot, "RightEdgeLine", new Vector3(5.1f, 0.045f, 0f), new Vector3(0.18f, 0.01f, 70f), whiteLineMat, false);
        for (float z = -30f; z <= 30f; z += 5.5f)
        {
            CreateSlab(groundRoot, "CenterDash", new Vector3(0f, 0.045f, z), new Vector3(0.20f, 0.01f, 2.8f), yellowLineMat, false);
        }

        // Rain puddles glistening on the asphalt & near the faulty electrical cabinet!
        CreateSlab(groundRoot, "RainPuddle_Hazard", new Vector3(4.6f, 0.046f, 1.4f), new Vector3(3.4f, 0.01f, 4.2f), puddleMat, false);
        CreateSlab(groundRoot, "RainPuddle_Mid", new Vector3(-2.4f, 0.046f, -9.5f), new Vector3(3.0f, 0.01f, 4.8f), puddleMat, false);
        CreateSlab(groundRoot, "RainPuddle_North", new Vector3(2.2f, 0.046f, 14.0f), new Vector3(3.6f, 0.01f, 4.0f), puddleMat, false);

        // West & East Sidewalks
        CreateSlab(groundRoot, "WestSidewalk", new Vector3(-8.4f, 0.04f, 0f), new Vector3(5.4f, 0.12f, 72f), sidewalkMat, false);
        CreateSlab(groundRoot, "EastSidewalk", new Vector3(8.4f, 0.04f, 0f), new Vector3(5.4f, 0.12f, 72f), sidewalkMat, false);

        // East Electrical Substation Concrete Yard (X: +11 to +24, Z: -10 to +12)
        CreateSlab(groundRoot, "SubstationYardPad", new Vector3(17.5f, 0.05f, 1.0f), new Vector3(13.5f, 0.14f, 22f), yardConcreteMat, false);
        // Yellow warning curb stripe right in front of the substation yard
        CreateSlab(groundRoot, "SubstationHazardStripe", new Vector3(10.85f, 0.125f, 1.0f), new Vector3(0.35f, 0.02f, 21.5f), yellowLineMat, false);

        // Crosswalk stripes near South approach
        for (float x = -4.2f; x <= 4.2f; x += 1.4f)
        {
            CreateSlab(groundRoot, "CrosswalkBar", new Vector3(x, 0.046f, -15.5f), new Vector3(0.75f, 0.01f, 3.2f), whiteLineMat, false);
        }
    }

    private void BuildPowerPolesAndOverheadLines()
    {
        Transform poleRoot = new GameObject("PowerPolesAndCables").transform;
        poleRoot.SetParent(mapRoot.transform, false);

        float[] zPositions = { -24f, -4f, 16f };
        var eastTops = new List<Vector3>();
        var westTops = new List<Vector3>();

        for (int i = 0; i < zPositions.Length; i++)
        {
            float z = zPositions[i];
            // East power poles right beside the substation sidewalk (middle pole tilted slightly by storm wind!)
            GameObject ePole = SpawnStreetPrefab(
                i == 1 ? "StreetProps/Powerpoles/Powerpole_B_A.prefab" : "StreetProps/Powerpoles/Powerpole_A_A.prefab",
                poleRoot, new Vector3(9.4f, 0.06f, z),
                i == 1 ? Quaternion.Euler(0f, 0f, 6f) : Quaternion.identity);
            eastTops.Add(zoneOrigin + new Vector3(9.4f + (i == 1 ? -0.6f : 0f), 8.2f, z));

            // West power poles
            SpawnStreetPrefab(
                "StreetProps/Powerpoles/Powerpole_A_B.prefab",
                poleRoot, new Vector3(-9.4f, 0.06f, z), Quaternion.Euler(0f, 180f, 0f));
            westTops.Add(zoneOrigin + new Vector3(-9.4f, 8.2f, z));
        }

        // Overhead sagging electrical lines connecting poles down both sides + cross-street feed!
        Material wireMat = CreateUrpUnlitColor(new Color(0.08f, 0.09f, 0.11f, 1f));
        for (int i = 0; i < eastTops.Count - 1; i++)
        {
            CreateSaggingWire(poleRoot, "EastWireA_" + i, eastTops[i] + new Vector3(-0.7f, 0f, 0f), eastTops[i + 1] + new Vector3(-0.7f, 0f, 0f), wireMat);
            CreateSaggingWire(poleRoot, "EastWireB_" + i, eastTops[i] + new Vector3(0.7f, 0f, 0f), eastTops[i + 1] + new Vector3(0.7f, 0f, 0f), wireMat);
            CreateSaggingWire(poleRoot, "WestWireA_" + i, westTops[i] + new Vector3(-0.7f, 0f, 0f), westTops[i + 1] + new Vector3(-0.7f, 0f, 0f), wireMat);
            CreateSaggingWire(poleRoot, "WestWireB_" + i, westTops[i] + new Vector3(0.7f, 0f, 0f), westTops[i + 1] + new Vector3(0.7f, 0f, 0f), wireMat);
        }
        // Cross-street overhead feed lines
        CreateSaggingWire(poleRoot, "CrossFeed_1", westTops[1], eastTops[1], wireMat, sag: 1.1f);
        CreateSaggingWire(poleRoot, "CrossFeed_2", westTops[2], eastTops[2], wireMat, sag: 1.1f);
    }

    private void CreateSaggingWire(Transform parent, string wireName, Vector3 a, Vector3 b, Material mat, float sag = 1.45f)
    {
        GameObject obj = new GameObject(wireName);
        obj.transform.SetParent(parent, false);
        LineRenderer lr = obj.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.positionCount = 9;
        lr.startWidth = 0.055f;
        lr.endWidth = 0.055f;
        lr.sharedMaterial = mat;
        for (int i = 0; i < 9; i++)
        {
            float t = i / 8f;
            Vector3 p = Vector3.Lerp(a, b, t);
            p.y -= Mathf.Sin(t * Mathf.PI) * sag;
            lr.SetPosition(i, p);
        }
    }

    private void BuildSubstationEquipmentAndProps()
    {
        Transform eqRoot = new GameObject("SubstationEquipment").transform;
        eqRoot.SetParent(mapRoot.transform, false);

        // Industrial Electric Generators inside the fenced substation yard
        GameObject genPrefab = LoadPrefab(GeneratorPath);
        if (genPrefab != null)
        {
            Vector3[] genPos = { new Vector3(14.5f, 0.12f, -3.8f), new Vector3(14.5f, 0.12f, 4.8f), new Vector3(19.5f, 0.12f, 0.5f) };
            for (int i = 0; i < genPos.Length; i++)
            {
                GameObject gen = Instantiate(genPrefab, eqRoot);
                gen.name = "SubstationTransformer_" + (i + 1);
                gen.transform.localPosition = genPos[i];
                gen.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
                gen.transform.localScale = genPrefab.transform.localScale * 1.65f;
                ConvertMaterialsToUrp(gen);
                EnsureSolidCollider(gen);
            }
        }

        // LowpolyStreetPack FuseBox cabinets lined along the substation edge!
        SpawnStreetPrefab("StreetProps/FuseBox/FuseBox.prefab", eqRoot, new Vector3(10.2f, 0.10f, -5.0f), Quaternion.Euler(0f, -90f, 0f), 1.3f);
        SpawnStreetPrefab("StreetProps/FuseBox/FuseBox.prefab", eqRoot, new Vector3(10.2f, 0.10f, 6.2f), Quaternion.Euler(0f, -90f, 0f), 1.3f);

        // Industrial chain-link fence enclosure framing the transformer yard (built with clean metallic posts + rails)
        Material postMat = CreateUrpLitColor(new Color(0.28f, 0.32f, 0.36f, 1f), 0.3f);
        Material hazardYellow = CreateUrpLitColor(new Color(0.95f, 0.78f, 0.14f, 1f), 0.25f);
        // Perimeter fence rails around substation yard (leaving open gate along X = +11 front for clear view)
        CreateSlab(eqRoot, "YardFenceNorth", new Vector3(17.5f, 1.15f, 11.8f), new Vector3(13.2f, 2.2f, 0.16f), postMat, true);
        CreateSlab(eqRoot, "YardFenceSouth", new Vector3(17.5f, 1.15f, -9.8f), new Vector3(13.2f, 2.2f, 0.16f), postMat, true);
        CreateSlab(eqRoot, "YardFenceEast", new Vector3(24.0f, 1.15f, 1.0f), new Vector3(0.16f, 2.2f, 21.8f), postMat, true);

        // High-voltage warning signboard at the substation yard entrance
        CreateSlab(eqRoot, "HighVoltagePost", new Vector3(10.8f, 1.3f, -8.8f), new Vector3(0.14f, 2.5f, 0.14f), postMat, false);
        CreateSlab(eqRoot, "HighVoltageSign", new Vector3(10.7f, 2.15f, -8.8f), new Vector3(0.10f, 0.75f, 1.2f), hazardYellow, false);

        // Road blocks & warning cones near the substation driveway
        SpawnStreetPrefab("StreetProps/RoadBlocks/RoadBlock_D.prefab", eqRoot, new Vector3(10.4f, 0.10f, -7.2f), Quaternion.Euler(0f, 90f, 0f));
        SpawnStreetPrefab("StreetProps/RoadBlocks/RoadBlock_D.prefab", eqRoot, new Vector3(10.4f, 0.10f, 8.8f), Quaternion.Euler(0f, 90f, 0f));
    }

    private void BuildStreetLampsAndLighting()
    {
        Transform lightRoot = new GameObject("StormStreetLamps").transform;
        lightRoot.SetParent(mapRoot.transform, false);

        // Stormy overcast directional light (disabled when in daytime maps!)
        GameObject dirObj = new GameObject("SubstationStormLight");
        dirObj.transform.SetParent(lightRoot, false);
        dirObj.transform.rotation = Quaternion.Euler(52f, -38f, 0f);
        stormDirLight = dirObj.AddComponent<Light>();
        stormDirLight.type = LightType.Directional;
        stormDirLight.color = new Color(0.55f, 0.66f, 0.88f, 1f);
        stormDirLight.intensity = 0.58f;
        stormDirLight.shadows = LightShadows.Soft;
        stormDirLight.enabled = false;

        // Tall streetlamps with volumetric LightShape cones along the rainy avenue
        float[] lampZ = { -18f, 1f, 18f };
        for (int i = 0; i < lampZ.Length; i++)
        {
            GameObject leftLamp = SpawnStreetPrefab("StreetProps/TraficLights/LampPost_J.prefab",
                lightRoot, new Vector3(-6.2f, 0.08f, lampZ[i]), Quaternion.identity);
            TuneLampLights(leftLamp);

            CreatePoolLight(lightRoot, "WarmStreetPool_" + i,
                new Vector3(-2.5f, 7.6f, lampZ[i]), new Color(1f, 0.88f, 0.66f, 1f), 22f, 3.8f);
        }

        // Cool blue-white industrial floodlight illuminating the substation yard
        CreatePoolLight(lightRoot, "SubstationYardFlood",
            new Vector3(12.5f, 7.8f, 1.0f), new Color(0.76f, 0.88f, 1f, 1f), 26f, 4.4f);
    }

    private static void TuneLampLights(GameObject lamp)
    {
        if (lamp == null) return;
        foreach (Light l in lamp.GetComponentsInChildren<Light>(true))
        {
            if (l.type == LightType.Spot)
            {
                l.color = new Color(1f, 0.90f, 0.72f, 1f);
                l.range = 22f;
                l.spotAngle = 72f;
                l.intensity = 14f;
                l.shadows = LightShadows.None;
            }
        }
    }

    private static void CreatePoolLight(Transform parent, string name, Vector3 localPos, Color color, float range, float intensity)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = localPos;
        Light l = obj.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.range = range;
        l.intensity = intensity;
        l.shadows = LightShadows.None;
    }

    private void BuildStormRainSystem()
    {
        GameObject rainObj = new GameObject("StormRainParticles");
        rainObj.transform.SetParent(mapRoot.transform, false);
        rainObj.transform.localPosition = new Vector3(0f, 22f, 0f);
        rainParticles = rainObj.AddComponent<ParticleSystem>();

        var main = rainParticles.main;
        main.loop = true;
        main.startLifetime = 1.25f;
        main.startSpeed = 20f;
        main.startSize = 0.08f;
        main.startColor = new Color(0.72f, 0.84f, 0.98f, 0.42f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 850;
        main.playOnAwake = false;

        var emit = rainParticles.emission;
        emit.rateOverTime = 620f;

        var shape = rainParticles.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(58f, 1f, 64f);
        shape.rotation = new Vector3(90f, 0f, 0f);

        var vel = rainParticles.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(-2.2f);
        vel.y = new ParticleSystem.MinMaxCurve(-18f);
        vel.z = new ParticleSystem.MinMaxCurve(-1.2f);

        ParticleSystemRenderer psr = rainObj.GetComponent<ParticleSystemRenderer>();
        psr.renderMode = ParticleSystemRenderMode.Stretch;
        psr.lengthScale = 5.5f;
        psr.velocityScale = 0.14f;
        psr.material = CreateSoftRainMaterial();
    }

    private void BuildStreetDecorAndBoundaries()
    {
        Transform decorRoot = new GameObject("StreetDecorAndWalls").transform;
        decorRoot.SetParent(mapRoot.transform, false);

        // Sidewalk street props (benches, hydrant, newsboard, street signs)
        SpawnStreetPrefab("StreetProps/Bench/Bench_A.prefab", decorRoot, new Vector3(-9.2f, 0.10f, -10.5f), Quaternion.Euler(0f, 90f, 0f));
        SpawnStreetPrefab("StreetProps/Bench/Bench_A.prefab", decorRoot, new Vector3(-9.2f, 0.10f, 8.5f), Quaternion.Euler(0f, 90f, 0f));
        SpawnStreetPrefab("StreetProps/Hidrant/Hidrant.prefab", decorRoot, new Vector3(-6.4f, 0.10f, -6.2f), Quaternion.identity);
        SpawnStreetPrefab("StreetProps/MailBox/MailBox_A.prefab", decorRoot, new Vector3(-9.6f, 0.10f, -14.2f), Quaternion.Euler(0f, 90f, 0f));
        SpawnStreetPrefab("StreetProps/Signs/StreetSigns/StreetSign_A.prefab", decorRoot, new Vector3(6.2f, 0.10f, -13.0f), Quaternion.identity);
        SpawnStreetPrefab("StreetProps/Signs/StreetSigns/StreetSign_C.prefab", decorRoot, new Vector3(-6.2f, 0.10f, 13.0f), Quaternion.Euler(0f, 180f, 0f));

        // Trees & bushes lining the west side & north/south edges so the rainy street feels complete
        string[] treePrefabs =
        {
            "Foliage/Trees/Tree_A_V01.prefab",
            "Foliage/Trees/Tree_B_V01_Leaves02.prefab",
            "Foliage/Trees/Tree_C_V02.prefab",
            "Foliage/Trees/Tree_D_V01.prefab"
        };
        float[] westTreeZ = { -26f, -16f, -4f, 7f, 19f, 28f };
        for (int i = 0; i < westTreeZ.Length; i++)
        {
            SpawnStreetPrefab(treePrefabs[i % treePrefabs.Length], decorRoot,
                new Vector3(-14.5f, 0.0f, westTreeZ[i]), Quaternion.Euler(0f, i * 55f, 0f), 1.15f);
        }
        float[] eastTreeZ = { -25f, -16f, 16f, 26f };
        for (int i = 0; i < eastTreeZ.Length; i++)
        {
            SpawnStreetPrefab(treePrefabs[(i + 1) % treePrefabs.Length], decorRoot,
                new Vector3(15.5f, 0.0f, eastTreeZ[i]), Quaternion.Euler(0f, i * 68f, 0f), 1.15f);
        }

        // Invisible perimeter walls so Player stays inside the lit rainy street block
        CreateInvisibleWall(decorRoot, "NorthBoundary", new Vector3(0f, 2f, 30f), new Vector3(60f, 4.5f, 1f));
        CreateInvisibleWall(decorRoot, "SouthBoundary", new Vector3(0f, 2f, -30f), new Vector3(60f, 4.5f, 1f));
        CreateInvisibleWall(decorRoot, "WestBoundary", new Vector3(-13.5f, 2f, 0f), new Vector3(1f, 4.5f, 62f));
        CreateInvisibleWall(decorRoot, "EastBoundary", new Vector3(23.5f, 2f, 0f), new Vector3(1f, 4.5f, 62f));
    }

    // ==================== PREFAB & URP HELPERS ====================

    private GameObject SpawnStreetPrefab(string relativePath, Transform parent, Vector3 localPos, Quaternion extraWorldYaw, float scale = 1f)
    {
        GameObject prefab = LoadPrefab(StreetBase + relativePath);
        if (prefab == null) return null;

        GameObject inst = Instantiate(prefab, parent);
        inst.transform.localPosition = localPos;
        // Preserve LowpolyStreetPack's -90 X prefab orientation while applying yaw cleanly around world Up!
        inst.transform.localRotation = extraWorldYaw * prefab.transform.localRotation;
        inst.transform.localScale = prefab.transform.localScale * scale;
        ConvertMaterialsToUrp(inst);
        return inst;
    }

    private void ConvertMaterialsToUrp(GameObject root)
    {
        if (root == null) return;
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit");
        if (urpLit == null) return;

        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null) continue;
            bool isBeam = r.name.IndexOf("LightShape", System.StringComparison.OrdinalIgnoreCase) >= 0;
            if (isBeam)
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }

            Material[] mats = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                Material src = mats[i];
                if (src == null) continue;
                string sName = src.shader != null ? src.shader.name : string.Empty;
                if (sName.StartsWith("Universal Render Pipeline/") && !isBeam) continue;

                if (!urpCache.TryGetValue(src, out Material conv))
                {
                    string mName = src.name ?? string.Empty;
                    bool isBeamMat = isBeam || mName.IndexOf("LightShape", System.StringComparison.OrdinalIgnoreCase) >= 0;
                    bool isCutout = mName.IndexOf("Fence", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || mName.IndexOf("Leaves", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || mName.IndexOf("Leavas", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || mName.IndexOf("Grass", System.StringComparison.OrdinalIgnoreCase) >= 0;

                    Texture tex = src.HasProperty("_BaseMap") ? src.GetTexture("_BaseMap")
                        : (src.HasProperty("_MainTex") ? src.GetTexture("_MainTex") : null);

                    if (isBeamMat && urpUnlit != null)
                    {
                        conv = new Material(urpUnlit);
                        if (tex != null && conv.HasProperty("_BaseMap")) conv.SetTexture("_BaseMap", tex);
                        Color beamCol = new Color(1f, 0.92f, 0.74f, 0.24f);
                        conv.color = beamCol;
                        if (conv.HasProperty("_BaseColor")) conv.SetColor("_BaseColor", beamCol);
                        conv.SetFloat("_Surface", 1f);
                        conv.SetFloat("_Blend", 2f);
                        conv.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                        conv.SetInt("_DstBlend", (int)BlendMode.One);
                        conv.SetInt("_ZWrite", 0);
                        conv.SetFloat("_Cull", 0f);
                        conv.renderQueue = (int)RenderQueue.Transparent;
                        conv.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    }
                    else
                    {
                        conv = new Material(urpLit);
                        Color col = src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor")
                            : (src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white);
                        if (mName.IndexOf("Fence", System.StringComparison.OrdinalIgnoreCase) >= 0) col = Color.white;
                        conv.color = col;
                        if (conv.HasProperty("_BaseColor")) conv.SetColor("_BaseColor", col);
                        if (tex != null && conv.HasProperty("_BaseMap")) conv.SetTexture("_BaseMap", tex);
                        if (conv.HasProperty("_Smoothness")) conv.SetFloat("_Smoothness", 0.16f);
                        if (isCutout)
                        {
                            conv.SetFloat("_AlphaClip", 1f);
                            conv.SetFloat("_Cutoff", 0.32f);
                            conv.SetFloat("_Cull", 0f);
                            conv.EnableKeyword("_ALPHATEST_ON");
                            conv.renderQueue = (int)RenderQueue.AlphaTest;
                        }
                    }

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

    private static void CreateSlab(Transform parent, string slabName, Vector3 localPos, Vector3 size, Material mat, bool withCollider)
    {
        GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obj.name = slabName;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = localPos;
        obj.transform.localScale = size;
        if (!withCollider)
        {
            Collider c = obj.GetComponent<Collider>();
            if (c != null) Destroy(c);
        }
        Renderer r = obj.GetComponent<Renderer>();
        if (r != null && mat != null) r.sharedMaterial = mat;
    }

    private static void CreateInvisibleWall(Transform parent, string name, Vector3 localCenter, Vector3 size)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = localCenter;
        BoxCollider bc = obj.AddComponent<BoxCollider>();
        bc.size = size;
    }

    private static void EnsureSolidCollider(GameObject root)
    {
        if (root == null || root.GetComponentInChildren<Collider>(true) != null) return;
        BoxCollider bc = root.AddComponent<BoxCollider>();
        bc.center = new Vector3(0f, 0.8f, 0f);
        bc.size = new Vector3(1.2f, 1.6f, 1.0f);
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
        if (IsStormAtmosphereActive)
            SetStormAtmosphere(false);
        if (mapRoot != null) Destroy(mapRoot);
        for (int i = 0; i < runtimeMaterials.Count; i++)
        {
            if (runtimeMaterials[i] != null) Destroy(runtimeMaterials[i]);
        }
        runtimeMaterials.Clear();
        urpCache.Clear();
    }
}
