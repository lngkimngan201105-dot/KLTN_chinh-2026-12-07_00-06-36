using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Builds and manages Map 05: Scenic Eco Lakefront & Wooden Pier at (0, 0, -800)
/// for the Drowning Rescue scenario using Assets/Palmov Island prefabs (palm trees, wooden benches,
/// wooden tables, stones, lampposts, grass, park ground) combined with an animated 3D lake surface,
/// wooden rescue pier, warning buoys, and safety railings.
/// </summary>
[DisallowMultipleComponent]
public sealed class DrowningLakeMapBuilder : MonoBehaviour
{
    private const string ParkBase = "Assets/Palmov Island/Low Poly Environment Park/Prefabs/";
    private const string StreetBase = "Assets/LowpolyStreetPack/Prefabs/";

    private readonly Vector3 zoneOrigin = new Vector3(0f, 0f, -800f);
    private readonly List<Material> runtimeMaterials = new List<Material>();
    private readonly Dictionary<Material, Material> urpCache = new Dictionary<Material, Material>();
    private readonly List<Transform> floatingBuoys = new List<Transform>();

    private GameObject mapRoot;
    private Transform waterSurface;

    public bool IsBuilt { get; private set; }
    public Vector3 ZoneOrigin => zoneOrigin;
    public float GroundY => zoneOrigin.y + 0.05f;
    public float WaterY => zoneOrigin.y - 0.52f;
    public Vector3 PlayerSpawnPosition { get; private set; }
    public Quaternion PlayerSpawnRotation => Quaternion.LookRotation(new Vector3(0f, 0f, 1f), Vector3.up);
    public Vector3 PierTipPosition { get; private set; }
    public Vector3 DrowningVictimPosition { get; private set; }
    public Vector3 ShoreHelperPosition { get; private set; }
    public Vector3 SafeShoreLandingPosition { get; private set; }
    public Vector3 SupportVehicleSpawnPosition { get; private set; }
    public Vector3 SupportVehicleStopPosition { get; private set; }
    public Vector3 PreviewCameraPosition { get; private set; }
    public Vector3 PreviewCameraLookTarget { get; private set; }
    public Vector2 MinimapCenter => new Vector2(zoneOrigin.x, zoneOrigin.z + 2f);
    public float MinimapHalfExtent => 34f;
    public float DeepWaterStartZ => zoneOrigin.z + 5.6f;

    internal void Configure()
    {
        EnsureBuilt();
    }

    public void EnsureBuilt()
    {
        if (IsBuilt) return;
        IsBuilt = true;

        mapRoot = new GameObject("DrowningLakefrontMap");
        mapRoot.transform.position = zoneOrigin;

        BuildShoreAndLakeBasin();
        BuildWoodenPierAndSafetyStation();
        BuildLakefrontFoliageAndFurniture();
        BuildWarningBuoysAndBoundaries();

        PlayerSpawnPosition = new Vector3(zoneOrigin.x - 9.5f, GroundY + 0.08f, zoneOrigin.z - 11.5f);
        PierTipPosition = new Vector3(zoneOrigin.x, GroundY + 0.14f, zoneOrigin.z + 4.9f);
        ShoreHelperPosition = new Vector3(zoneOrigin.x + 1.45f, GroundY + 0.14f, zoneOrigin.z + 3.8f);
        DrowningVictimPosition = new Vector3(zoneOrigin.x - 0.4f, WaterY + 0.12f, zoneOrigin.z + 11.6f);
        SafeShoreLandingPosition = new Vector3(zoneOrigin.x - 1.35f, GroundY + 0.14f, zoneOrigin.z + 3.4f);

        SupportVehicleSpawnPosition = new Vector3(zoneOrigin.x - 24.5f, GroundY + 0.05f, zoneOrigin.z - 19.5f);
        SupportVehicleStopPosition = new Vector3(zoneOrigin.x - 4.5f, GroundY + 0.05f, zoneOrigin.z - 19.5f);

        PreviewCameraPosition = new Vector3(zoneOrigin.x + 21.5f, zoneOrigin.y + 15.5f, zoneOrigin.z - 18.5f);
        PreviewCameraLookTarget = new Vector3(zoneOrigin.x, zoneOrigin.y + 0.8f, zoneOrigin.z + 6.5f);
    }

    private void Update()
    {
        if (!IsBuilt) return;
        float t = Time.unscaledTime;
        if (waterSurface != null)
        {
            Vector3 lp = waterSurface.localPosition;
            lp.y = -0.52f + Mathf.Sin(t * 1.65f) * 0.045f;
            waterSurface.localPosition = lp;
        }
        for (int i = 0; i < floatingBuoys.Count; i++)
        {
            Transform b = floatingBuoys[i];
            if (b == null) continue;
            Vector3 p = b.localPosition;
            p.y = -0.44f + Mathf.Sin(t * 2.3f + i * 1.15f) * 0.07f;
            b.localPosition = p;
        }
    }

    private void BuildShoreAndLakeBasin()
    {
        Material grassMat = CreateUrpLitColor(new Color(0.32f, 0.64f, 0.27f, 1f), 0.12f);
        Material promenadeMat = CreateUrpLitColor(new Color(0.76f, 0.72f, 0.63f, 1f), 0.15f);
        Material stoneWallMat = CreateUrpLitColor(new Color(0.56f, 0.58f, 0.60f, 1f), 0.14f);
        Material roadMat = CreateUrpLitColor(new Color(0.24f, 0.26f, 0.30f, 1f), 0.18f);
        Material sandBedMat = CreateUrpLitColor(new Color(0.14f, 0.34f, 0.44f, 1f), 0.08f);
        Material waterMat = CreateWaterMaterial(new Color(0.10f, 0.62f, 0.80f, 0.84f));

        // South lawn & boardwalk promenade (z from -32 to +2.4)
        CreateSlab(mapRoot.transform, "SouthParkLawn", new Vector3(0f, -0.20f, -15f), new Vector3(72f, 0.50f, 35f), grassMat, true);
        // Paved lakeside promenade along shore
        CreateSlab(mapRoot.transform, "LakesidePromenade", new Vector3(0f, 0.02f, -3.5f), new Vector3(68f, 0.12f, 11.5f), promenadeMat, true);
        // Stone quay curb overlooking water
        CreateSlab(mapRoot.transform, "QuayStoneCurb", new Vector3(0f, -0.10f, 2.35f), new Vector3(68f, 0.48f, 0.85f), stoneWallMat, true);
        // Access road at far south for Ambulance 115
        CreateSlab(mapRoot.transform, "EmergencyAccessRoad", new Vector3(0f, 0.01f, -19.5f), new Vector3(68f, 0.10f, 7.2f), roadMat, true);

        // Lake deep basin bed (z from +2.5 to +42)
        CreateSlab(mapRoot.transform, "LakeBed", new Vector3(0f, -2.1f, 22f), new Vector3(76f, 0.4f, 42f), sandBedMat, true);
        // Far north green island shore for scenic horizon
        CreateSlab(mapRoot.transform, "NorthIslandShore", new Vector3(0f, -0.15f, 34f), new Vector3(74f, 0.8f, 12f), grassMat, false);

        // Animated translucent turquoise lake water plane
        GameObject water = GameObject.CreatePrimitive(PrimitiveType.Cube);
        water.name = "LakeWaterSurface";
        water.transform.SetParent(mapRoot.transform, false);
        water.transform.localPosition = new Vector3(0f, -0.52f, 17.5f);
        water.transform.localScale = new Vector3(74f, 0.12f, 30.5f);
        Destroy(water.GetComponent<Collider>());
        water.GetComponent<Renderer>().sharedMaterial = waterMat;
        waterSurface = water.transform;

        // Subtle shoreline foam strip
        Material foamMat = CreateUrpUnlitColor(new Color(0.84f, 0.96f, 1f, 0.72f));
        CreateSlab(mapRoot.transform, "ShoreFoam", new Vector3(0f, -0.45f, 2.85f), new Vector3(66f, 0.04f, 0.45f), foamMat, false);
    }

    private void BuildWoodenPierAndSafetyStation()
    {
        Material woodDeckMat = CreateUrpLitColor(new Color(0.56f, 0.37f, 0.21f, 1f), 0.18f);
        Material darkWoodMat = CreateUrpLitColor(new Color(0.38f, 0.24f, 0.13f, 1f), 0.14f);
        Material redMat = CreateUrpLitColor(new Color(0.92f, 0.24f, 0.16f, 1f), 0.3f);
        Material whiteMat = CreateUrpLitColor(new Color(0.96f, 0.96f, 0.97f, 1f), 0.25f);
        Material yellowMat = CreateUrpLitColor(new Color(0.96f, 0.78f, 0.16f, 1f), 0.25f);

        // Main wooden pier extending from z = 1.6 to z = 6.2 (width 5.4m)
        CreateSlab(mapRoot.transform, "WoodenPierDeck", new Vector3(0f, 0.07f, 3.85f), new Vector3(5.4f, 0.14f, 4.7f), woodDeckMat, true);

        // Support pilings into water
        float[] px = { -2.4f, 0f, 2.4f };
        float[] pz = { 2.4f, 4.2f, 5.9f };
        for (int i = 0; i < px.Length; i++)
        for (int j = 0; j < pz.Length; j++)
        {
            GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            post.name = "PierPost";
            post.transform.SetParent(mapRoot.transform, false);
            post.transform.localPosition = new Vector3(px[i], -0.48f, pz[j]);
            post.transform.localScale = new Vector3(0.24f, 1.05f, 0.24f);
            Destroy(post.GetComponent<Collider>());
            post.GetComponent<Renderer>().sharedMaterial = darkWoodMat;
        }

        // Low side railings on left & right of pier
        CreateSlab(mapRoot.transform, "PierRailLeft", new Vector3(-2.55f, 0.75f, 3.85f), new Vector3(0.14f, 0.12f, 4.4f), darkWoodMat, true);
        CreateSlab(mapRoot.transform, "PierRailRight", new Vector3(2.55f, 0.75f, 3.85f), new Vector3(0.14f, 0.12f, 4.4f), darkWoodMat, true);

        // Lifeguard warning sign & lifebuoy post on shore next to pier
        GameObject signPost = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        signPost.name = "WarningSignPost";
        signPost.transform.SetParent(mapRoot.transform, false);
        signPost.transform.localPosition = new Vector3(-4.6f, 1.1f, 1.5f);
        signPost.transform.localScale = new Vector3(0.12f, 1.1f, 0.12f);
        signPost.GetComponent<Renderer>().sharedMaterial = whiteMat;

        CreateSlab(mapRoot.transform, "WarningSignBoard", new Vector3(-4.6f, 2.05f, 1.5f), new Vector3(1.65f, 0.85f, 0.12f), yellowMat, false);
        CreateSlab(mapRoot.transform, "WarningSignStripe", new Vector3(-4.6f, 2.05f, 1.43f), new Vector3(1.42f, 0.20f, 0.04f), redMat, false);

        // Quay safety guardrails along shore away from pier
        CreateSlab(mapRoot.transform, "ShoreGuardLeft", new Vector3(-16.5f, 0.62f, 2.25f), new Vector3(27.5f, 0.14f, 0.14f), darkWoodMat, true);
        CreateSlab(mapRoot.transform, "ShoreGuardRight", new Vector3(16.5f, 0.62f, 2.25f), new Vector3(27.5f, 0.14f, 0.14f), darkWoodMat, true);
    }

    private void BuildLakefrontFoliageAndFurniture()
    {
        GameObject palm = LoadPrefab(ParkBase + "Trees/palm tree.prefab");
        GameObject tallPalm = LoadPrefab(ParkBase + "Trees/tall palm tree.prefab");
        GameObject oak = LoadPrefab(ParkBase + "Trees/tree oak.prefab");
        GameObject sakura = LoadPrefab(ParkBase + "Trees/sakura tree.prefab");
        GameObject bench = LoadPrefab(ParkBase + "Environment/wooden bench.prefab");
        GameObject table = LoadPrefab(ParkBase + "Environment/wooden table.prefab");
        GameObject lamp = LoadPrefab(ParkBase + "Environment/lamppost.prefab");
        GameObject stone1 = LoadPrefab(ParkBase + "Stones/stone 1.prefab");
        GameObject stone2 = LoadPrefab(ParkBase + "Stones/stone 3.prefab");
        GameObject fountain = LoadPrefab(ParkBase + "Environment/fountain 1.prefab");

        // Lakeside palm & shade trees along shore & far island
        Vector3[] treeSpots =
        {
            new Vector3(-22f, 0f, -1.5f), new Vector3(-14f, 0f, -10.5f), new Vector3(-6.5f, 0f, -12.5f),
            new Vector3(9.5f, 0f, -11.5f), new Vector3(18.5f, 0f, -10.0f), new Vector3(23f, 0f, -1.2f),
            new Vector3(-18f, 0f, 30f), new Vector3(-6f, 0f, 31f), new Vector3(8f, 0f, 30.5f), new Vector3(20f, 0f, 30f),
        };
        for (int i = 0; i < treeSpots.Length; i++)
        {
            GameObject pf = (i % 3 == 0 ? tallPalm : (i % 3 == 1 ? palm : (i < 6 ? oak : sakura))) ?? palm ?? oak;
            SpawnDecor(pf, treeSpots[i], Quaternion.Euler(0f, i * 47f, 0f), 1.15f);
        }

        // Benches facing the lake (matching NPC seating positions!)
        SpawnDecor(bench, new Vector3(-11.5f, 0.08f, -1.8f), Quaternion.Euler(0f, 0f, 0f), 1.0f);
        SpawnDecor(bench, new Vector3(11.5f, 0.08f, -1.8f), Quaternion.Euler(0f, 0f, 0f), 1.0f);
        SpawnDecor(table, new Vector3(15.5f, 0.08f, -7.2f), Quaternion.Euler(0f, 15f, 0f), 1.0f);
        SpawnDecor(fountain, new Vector3(-15.5f, 0.08f, -7.5f), Quaternion.identity, 0.9f);

        // Promenade lamps
        float[] lx = { -20f, -9f, 9f, 20f };
        for (int i = 0; i < lx.Length; i++)
            SpawnDecor(lamp, new Vector3(lx[i], 0.08f, 1.4f), Quaternion.identity, 1.0f);

        // Decorative shoreline boulders
        SpawnDecor(stone1, new Vector3(-24.5f, -0.1f, 3.2f), Quaternion.Euler(0f, 22f, 0f), 1.5f);
        SpawnDecor(stone2, new Vector3(24.5f, -0.1f, 3.5f), Quaternion.Euler(0f, 110f, 0f), 1.6f);
        SpawnDecor(stone1, new Vector3(14f, -0.2f, 29f), Quaternion.Euler(0f, 55f, 0f), 2.1f);
    }

    private void BuildWarningBuoysAndBoundaries()
    {
        Material orangeMat = CreateUrpLitColor(new Color(0.98f, 0.36f, 0.10f, 1f), 0.35f);
        Material whiteMat = CreateUrpLitColor(new Color(0.97f, 0.97f, 0.98f, 1f), 0.25f);

        // Floating safety line buoys separating shallow shore from deep water
        for (int i = -4; i <= 4; i++)
        {
            GameObject buoy = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            buoy.name = "DeepWaterBuoy_" + i;
            buoy.transform.SetParent(mapRoot.transform, false);
            buoy.transform.localPosition = new Vector3(i * 4.5f, -0.44f, 14.5f);
            buoy.transform.localScale = new Vector3(0.55f, 0.48f, 0.55f);
            Destroy(buoy.GetComponent<Collider>());
            buoy.GetComponent<Renderer>().sharedMaterial = (i % 2 == 0) ? orangeMat : whiteMat;
            floatingBuoys.Add(buoy.transform);
        }

        // Invisible safety walls around playable shore + deep water edge
        CreateInvisibleWall(mapRoot.transform, "WallWest", new Vector3(-31f, 2.5f, -8f), new Vector3(1f, 6f, 44f));
        CreateInvisibleWall(mapRoot.transform, "WallEast", new Vector3(31f, 2.5f, -8f), new Vector3(1f, 6f, 44f));
        CreateInvisibleWall(mapRoot.transform, "WallSouth", new Vector3(0f, 2.5f, -26f), new Vector3(64f, 6f, 1f));
        // Prevent falling off quay away from pier & at tip of pier
        CreateInvisibleWall(mapRoot.transform, "WaterGuardLeft", new Vector3(-16.5f, 1.5f, 2.75f), new Vector3(27.5f, 4f, 0.6f));
        CreateInvisibleWall(mapRoot.transform, "WaterGuardRight", new Vector3(16.5f, 1.5f, 2.75f), new Vector3(27.5f, 4f, 0.6f));
        CreateInvisibleWall(mapRoot.transform, "WaterGuardPierTip", new Vector3(0f, 1.5f, 6.45f), new Vector3(6.2f, 4f, 0.6f));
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
                    if (conv.HasProperty("_Smoothness")) conv.SetFloat("_Smoothness", 0.14f);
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

    private Material CreateWaterMaterial(Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Unlit");
        Material mat = new Material(shader) { color = color };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.78f);
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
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
