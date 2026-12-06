using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Builds and manages Map 07: Urban Construction Site at (-800, 0, +800) for the Construction Trapped
/// scenario. Features a multi-story steel scaffolding structure, collapsed/tilted scaffolding beams,
/// fallen concrete rubble, construction barriers & traffic cones (LowpolyStreetPack), site generator
/// and stretcher equipment (Jucho), and an unfinished building frame (ithappy).
/// </summary>
[DisallowMultipleComponent]
public sealed class ConstructionSiteMapBuilder : MonoBehaviour
{
    private const string StreetBase = "Assets/LowpolyStreetPack/Prefabs/";
    private const string CityBuildingsBase = "Assets/ithappy/Cartoon_City_Free/Prefabs/Buildings/";
    private const string GeneratorPath = "Assets/Jucho/FirefightersPack/Models/Prefabs/Equipment/ElectricGenerator.prefab";

    private readonly Vector3 zoneOrigin = new Vector3(-800f, 0f, 800f);
    private readonly List<Material> runtimeMaterials = new List<Material>();
    private readonly Dictionary<Material, Material> urpCache = new Dictionary<Material, Material>();

    private GameObject mapRoot;
    private ParticleSystem dustParticles;

    public bool IsBuilt { get; private set; }
    public Vector3 ZoneOrigin => zoneOrigin;
    public float GroundY => zoneOrigin.y + 0.05f;
    public Vector3 PlayerSpawnPosition { get; private set; }
    public Quaternion PlayerSpawnRotation => Quaternion.LookRotation(new Vector3(0.20f, 0f, 0.98f), Vector3.up);
    public Vector3 IncidentPosition { get; private set; }
    public Vector3 CollapseHazardCenter { get; private set; }
    public Vector3 SafeEvacPosition { get; private set; }
    public Vector3 SupportVehicleSpawnPosition { get; private set; }
    public Vector3 SupportVehicleStopPosition { get; private set; }
    public Vector3 PreviewCameraPosition { get; private set; }
    public Vector3 PreviewCameraLookTarget { get; private set; }
    public Vector2 MinimapCenter => new Vector2(zoneOrigin.x, zoneOrigin.z + 1f);
    public float MinimapHalfExtent => 34f;

    internal void Configure()
    {
        EnsureBuilt();
    }

    public void EnsureBuilt()
    {
        if (IsBuilt) return;
        IsBuilt = true;

        mapRoot = new GameObject("ConstructionSiteRescueMap");
        mapRoot.transform.position = zoneOrigin;

        BuildConstructionYardGround();
        BuildScaffoldingAndCollapsedDebris();
        BuildSitePropsAndPerimeter();
        BuildDustParticles();

        PlayerSpawnPosition = new Vector3(zoneOrigin.x - 6.5f, GroundY + 0.08f, zoneOrigin.z - 16.5f);
        IncidentPosition = new Vector3(zoneOrigin.x + 1.8f, GroundY + 0.05f, zoneOrigin.z + 2.2f);
        CollapseHazardCenter = new Vector3(zoneOrigin.x + 2.8f, GroundY + 0.05f, zoneOrigin.z + 5.8f);
        SafeEvacPosition = new Vector3(zoneOrigin.x - 8.5f, GroundY + 0.05f, zoneOrigin.z - 6.5f);

        SupportVehicleSpawnPosition = new Vector3(zoneOrigin.x - 16f, GroundY + 0.05f, zoneOrigin.z - 22f);
        SupportVehicleStopPosition = new Vector3(zoneOrigin.x - 10.5f, GroundY + 0.05f, zoneOrigin.z - 10.2f);

        PreviewCameraPosition = new Vector3(zoneOrigin.x - 19.5f, zoneOrigin.y + 14.5f, zoneOrigin.z - 18.5f);
        PreviewCameraLookTarget = new Vector3(zoneOrigin.x + 2.5f, zoneOrigin.y + 3.2f, zoneOrigin.z + 4.5f);
    }

    public void PulseCollapseDust(bool active)
    {
        if (dustParticles == null) return;
        if (active)
        {
            if (!dustParticles.isPlaying) dustParticles.Play();
        }
        else
        {
            dustParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    private void BuildConstructionYardGround()
    {
        Material dirtMat = CreateUrpLitColor(new Color(0.62f, 0.54f, 0.42f, 1f), 0.10f);
        Material concreteMat = CreateUrpLitColor(new Color(0.54f, 0.56f, 0.58f, 1f), 0.16f);
        Material roadMat = CreateUrpLitColor(new Color(0.24f, 0.25f, 0.28f, 1f), 0.18f);
        Material yellowMat = CreateUrpLitColor(new Color(0.95f, 0.74f, 0.12f, 1f), 0.22f);

        // Main compacted dirt construction yard
        CreateSlab(mapRoot.transform, "ConstructionDirtYard", new Vector3(0f, -0.20f, 0f), new Vector3(66f, 0.50f, 66f), dirtMat, true);
        // Concrete building foundation slab under scaffolding
        CreateSlab(mapRoot.transform, "ConcreteFoundation", new Vector3(3.5f, 0.02f, 9.5f), new Vector3(22f, 0.12f, 16f), concreteMat, true);
        // Site access road on West/South side for Rescue Vehicle
        CreateSlab(mapRoot.transform, "SiteAccessRoad", new Vector3(-12.5f, 0.01f, -4f), new Vector3(9.5f, 0.10f, 52f), roadMat, true);
        // Safety yellow boundary stripe around foundation
        CreateSlab(mapRoot.transform, "SafetyLine", new Vector3(3.5f, 0.08f, 1.4f), new Vector3(22f, 0.03f, 0.35f), yellowMat, false);
    }

    private void BuildScaffoldingAndCollapsedDebris()
    {
        Material steelMat = CreateUrpLitColor(new Color(0.76f, 0.44f, 0.14f, 1f), 0.45f);
        Material plankMat = CreateUrpLitColor(new Color(0.68f, 0.50f, 0.28f, 1f), 0.15f);
        Material concreteBlockMat = CreateUrpLitColor(new Color(0.50f, 0.52f, 0.54f, 1f), 0.12f);
        Material rebarMat = CreateUrpLitColor(new Color(0.32f, 0.34f, 0.38f, 1f), 0.55f);

        // Unfinished core building placed strictly BEHIND the scaffolding (z >= 9.4m) using real Renderer bounds
        GameObject building = LoadPrefab(CityBuildingsBase + "Eco_Building_Grid.prefab");
        if (building != null)
        {
            GameObject bInst = Instantiate(building, mapRoot.transform);
            bInst.transform.localPosition = new Vector3(3.5f, 0.05f, 18.5f);
            bInst.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            bInst.transform.localScale = Vector3.one * 0.62f;
            ConvertMaterialsToUrp(bInst);
            Renderer[] rends = bInst.GetComponentsInChildren<Renderer>(true);
            if (rends.Length > 0)
            {
                Bounds b = rends[0].bounds;
                for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
                float minFrontZ = zoneOrigin.z + 9.4f;
                if (b.min.z < minFrontZ)
                    bInst.transform.position += new Vector3(0f, 0f, minFrontZ - b.min.z);
            }
        }

        // Standing 3-level steel scaffolding frame on right & center
        float[] sx = { -3.5f, 0.5f, 4.5f, 8.5f };
        float[] sz = { 5.8f, 8.2f };
        for (int i = 0; i < sx.Length; i++)
        for (int j = 0; j < sz.Length; j++)
        {
            GameObject pipe = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pipe.name = "ScaffoldPole";
            pipe.transform.SetParent(mapRoot.transform, false);
            pipe.transform.localPosition = new Vector3(sx[i], 3.8f, sz[j]);
            pipe.transform.localScale = new Vector3(0.14f, 3.8f, 0.14f);
            pipe.GetComponent<Renderer>().sharedMaterial = steelMat;
        }
        // Horizontal scaffold decks at y = 2.6, 5.2, 7.6
        float[] levels = { 2.6f, 5.2f, 7.4f };
        for (int l = 0; l < levels.Length; l++)
        {
            CreateSlab(mapRoot.transform, "ScaffoldDeck_" + l, new Vector3(2.5f, levels[l], 7.0f), new Vector3(12.4f, 0.14f, 2.5f), plankMat, false);
            CreateSlab(mapRoot.transform, "ScaffoldGuard_" + l, new Vector3(2.5f, levels[l] + 0.85f, 5.78f), new Vector3(12.4f, 0.09f, 0.09f), steelMat, false);
        }

        // COLLAPSED TILTED SCAFFOLDING SECTION & FALLEN BEAMS (center-front hazard!)
        GameObject fallenBeam1 = GameObject.CreatePrimitive(PrimitiveType.Cube);
        fallenBeam1.name = "CollapsedBeam_A";
        fallenBeam1.transform.SetParent(mapRoot.transform, false);
        fallenBeam1.transform.localPosition = new Vector3(2.2f, 0.58f, 3.7f);
        fallenBeam1.transform.localRotation = Quaternion.Euler(14f, -22f, 8f);
        fallenBeam1.transform.localScale = new Vector3(3.8f, 0.24f, 0.34f);
        fallenBeam1.GetComponent<Renderer>().sharedMaterial = steelMat;

        GameObject fallenPlank = GameObject.CreatePrimitive(PrimitiveType.Cube);
        fallenPlank.name = "CollapsedPlank";
        fallenPlank.transform.SetParent(mapRoot.transform, false);
        fallenPlank.transform.localPosition = new Vector3(3.6f, 0.42f, 4.1f);
        fallenPlank.transform.localRotation = Quaternion.Euler(-18f, 16f, -12f);
        fallenPlank.transform.localScale = new Vector3(3.2f, 0.12f, 0.72f);
        fallenPlank.GetComponent<Renderer>().sharedMaterial = plankMat;

        // Concrete rubble chunks around the collapsed scaffolding
        Vector3[] rubblePos =
        {
            new Vector3(1.1f, 0.25f, 4.6f), new Vector3(3.4f, 0.32f, 4.9f),
            new Vector3(4.5f, 0.22f, 3.6f), new Vector3(2.6f, 0.28f, 5.2f),
            new Vector3(0.4f, 0.20f, 5.1f), new Vector3(5.1f, 0.24f, 4.8f),
        };
        for (int i = 0; i < rubblePos.Length; i++)
        {
            GameObject chunk = GameObject.CreatePrimitive(PrimitiveType.Cube);
            chunk.name = "ConcreteRubble_" + i;
            chunk.transform.SetParent(mapRoot.transform, false);
            chunk.transform.localPosition = rubblePos[i];
            chunk.transform.localRotation = Quaternion.Euler(i * 17f, i * 43f, i * 11f);
            chunk.transform.localScale = new Vector3(0.55f + (i % 3) * 0.22f, 0.35f + (i % 2) * 0.18f, 0.52f + ((i + 1) % 3) * 0.18f);
            chunk.GetComponent<Renderer>().sharedMaterial = (i % 2 == 0) ? concreteBlockMat : rebarMat;
        }
    }

    private void BuildSitePropsAndPerimeter()
    {
        GameObject blockA = LoadPrefab(StreetBase + "StreetProps/RoadBlocks/RoadBlock_A.prefab");
        GameObject blockB = LoadPrefab(StreetBase + "StreetProps/RoadBlocks/RoadBlock_B.prefab");
        GameObject cone = LoadPrefab(StreetBase + "StreetProps/RoadBlocks/RoadCone_A.prefab");
        GameObject lamp = LoadPrefab(StreetBase + "StreetProps/TraficLights/LampPost_J.prefab");
        GameObject gen = LoadPrefab(GeneratorPath);

        // Construction perimeter barriers & cones
        for (int i = -2; i <= 3; i++)
        {
            SpawnDecor(i % 2 == 0 ? blockA : blockB, new Vector3(i * 4.5f, 0.05f, -12.5f), Quaternion.identity, 1.05f);
        }
        SpawnDecor(cone, new Vector3(-2.5f, 0.05f, 0.5f), Quaternion.identity, 1.15f);
        SpawnDecor(cone, new Vector3(6.8f, 0.05f, 0.5f), Quaternion.identity, 1.15f);
        SpawnDecor(cone, new Vector3(7.5f, 0.05f, 4.5f), Quaternion.identity, 1.15f);

        // Site power generator near West edge
        SpawnDecor(gen, new Vector3(-6.2f, 0.05f, 3.2f), Quaternion.Euler(0f, 35f, 0f), 1.15f);

        // Site floodlights
        SpawnDecor(lamp, new Vector3(-7.2f, 0.05f, -5f), Quaternion.Euler(0f, 90f, 0f), 1.0f);
        SpawnDecor(lamp, new Vector3(-7.2f, 0.05f, 9f), Quaternion.Euler(0f, 90f, 0f), 1.0f);
        SpawnDecor(lamp, new Vector3(13.5f, 0.05f, 2f), Quaternion.Euler(0f, -90f, 0f), 1.0f);

        // Material pallet stacks (bricks & timber) on East yard
        Material brickMat = CreateUrpLitColor(new Color(0.74f, 0.30f, 0.20f, 1f), 0.14f);
        CreateSlab(mapRoot.transform, "BrickStack_A", new Vector3(12.2f, 0.55f, -4.5f), new Vector3(2.4f, 1.1f, 1.8f), brickMat, true);
        CreateSlab(mapRoot.transform, "BrickStack_B", new Vector3(12.2f, 0.45f, -7.2f), new Vector3(2.2f, 0.9f, 1.6f), brickMat, true);

        // Invisible boundaries
        CreateInvisibleWall(mapRoot.transform, "SiteWallWest", new Vector3(-20f, 3f, 0f), new Vector3(1f, 6f, 56f));
        CreateInvisibleWall(mapRoot.transform, "SiteWallEast", new Vector3(20f, 3f, 0f), new Vector3(1f, 6f, 56f));
        CreateInvisibleWall(mapRoot.transform, "SiteWallNorth", new Vector3(0f, 3f, 24f), new Vector3(44f, 6f, 1f));
        CreateInvisibleWall(mapRoot.transform, "SiteWallSouth", new Vector3(0f, 3f, -24f), new Vector3(44f, 6f, 1f));
    }

    private void BuildDustParticles()
    {
        GameObject dustObj = new GameObject("CollapseDustParticles");
        dustObj.transform.SetParent(mapRoot.transform, false);
        dustObj.transform.localPosition = new Vector3(2.8f, 0.6f, 4.6f);

        dustParticles = dustObj.AddComponent<ParticleSystem>();
        var main = dustParticles.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.55f, 1.35f);
        main.startColor = new Color(0.76f, 0.72f, 0.64f, 0.42f);
        main.maxParticles = 90;

        var emission = dustParticles.emission;
        emission.rateOverTime = 24f;

        var shape = dustParticles.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 2.4f;

        ParticleSystemRenderer psr = dustObj.GetComponent<ParticleSystemRenderer>();
        Shader sh = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
        Material mat = new Material(sh) { color = new Color(0.84f, 0.80f, 0.72f, 0.48f) };
        runtimeMaterials.Add(mat);
        psr.sharedMaterial = mat;
        dustParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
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
                    if (conv.HasProperty("_Smoothness")) conv.SetFloat("_Smoothness", 0.16f);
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
        if (mapRoot != null) Destroy(mapRoot);
        for (int i = 0; i < runtimeMaterials.Count; i++)
            if (runtimeMaterials[i] != null) Destroy(runtimeMaterials[i]);
        runtimeMaterials.Clear();
        urpCache.Clear();
    }
}
