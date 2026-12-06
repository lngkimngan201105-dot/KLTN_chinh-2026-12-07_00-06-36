using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Builds and manages the dedicated sunny Public Park map for the Lost Child scenario
/// using Assets/Palmov Island/Low Poly Environment Park prefabs. Connects the signature
/// hedge mazes, tree-lined promenade, central oak plaza, wooden-bridge ponds, sakura picnic grove,
/// and tree swing into one cohesive walkable park isolated in world space from NewMap.
/// </summary>
[DisallowMultipleComponent]
public sealed class LostChildParkMapBuilder : MonoBehaviour
{
    private const string ParkBase = "Assets/Palmov Island/Low Poly Environment Park/Prefabs/";

    private readonly Vector3 zoneOrigin = new Vector3(-800f, 0f, 0f);
    private readonly List<Material> runtimeMaterials = new List<Material>();
    private readonly Dictionary<Material, Material> urpMatCache = new Dictionary<Material, Material>();

    private GameObject mapRoot;

    public bool IsBuilt { get; private set; }
    public Vector3 ZoneOrigin => zoneOrigin;
    public float GroundY => zoneOrigin.y + 0.05f;
    public Vector3 PlayerSpawnPosition { get; private set; }
    public Quaternion PlayerSpawnRotation => Quaternion.LookRotation(Vector3.forward, Vector3.up);
    public Vector3 ChildIncidentPosition { get; private set; }
    public Vector3 ParentStartPosition { get; private set; }
    public Vector3 PreviewCameraPosition { get; private set; }
    public Vector3 PreviewCameraLookTarget { get; private set; }
    public Vector2 MinimapCenter => new Vector2(zoneOrigin.x, zoneOrigin.z + 2f);
    public float MinimapHalfExtent => 40f;

    internal void Configure()
    {
        EnsureBuilt();
    }

    public void EnsureBuilt()
    {
        if (IsBuilt) return;
        IsBuilt = true;

        mapRoot = new GameObject("LostChildPublicParkMap");
        mapRoot.transform.position = zoneOrigin;

        // 1. Unified lush green park base lawn + warm stone walkways connecting every zone
        BuildParkBaseAndWalkways();

        // 2. South Entrance: Tree-lined Promenade (ground park 1 + benches, elongated trees, lampposts, bins)
        BuildEntrancePromenade();

        // 3. South-Center: Central Shaded Oak Plaza (ground park 4 + oak tree, curved benches, 4 lampposts)
        BuildCentralOakPlaza(new Vector3(0f, -0.04f, -15.5f));

        // 4. Center: Open Sunny Fountain Courtyard (where the Lost Child waits — clear path for Parent reunion!)
        BuildCentralFountainCourtyard(new Vector3(0f, 0f, -3.5f));

        // 5. North-Center: Grand Hedge Maze (ground park 5 + central fountain 1, benches, 8 lampposts)
        BuildGrandHedgeMaze(new Vector3(0f, -0.02f, 16.5f));

        // 6. North-West: Second Garden Hedge Maze (ground park 6 + central fountain 2, 4 lampposts)
        // Positioned at x=-25.5 so there is a wide 2.5m clear open corridor between Grand Maze & Small Maze!
        BuildSmallHedgeMaze(new Vector3(-25.5f, -0.02f, 17.5f));

        // 7. West & North-East: Scenic Ponds with Wooden Arched Bridges (ground park 2 + bridge, trees, rocks, picnic)
        BuildBridgePondZone(new Vector3(-19.5f, -0.04f, -3.5f), 15f);
        BuildBridgePondZone(new Vector3(22.5f, -0.04f, 16.5f), -135f);

        // 8. East: Sakura Cherry-Blossom Pond & Wooden Picnic Tables (ground park 7 + sakura trees, tables, rocks)
        BuildSakuraPondZone(new Vector3(21.5f, -0.04f, -3.0f));

        // 9. South-West & South-East: Cozy Picnic Meadows + Tree Swing (ground park 3 + blankets, picnic bags, swing)
        BuildPicnicMeadowZone(new Vector3(-17.5f, -0.04f, -19.0f), withSwing: true);
        BuildPicnicMeadowZone(new Vector3(17.5f, -0.04f, -18.5f), withSwing: false);

        // 10. Rich Perimeter Park Forest (varied trees, shrubs, boulders, lampposts framing the entire park)
        BuildPerimeterParkTreesAndDecor();

        // 11. Walkable park floor & invisible perimeter fence boundaries
        BuildParkBoundaryColliders();

        // 12. Key gameplay & Start Menu preview coordinates:
        // Lost Child waits right outside the Small Hedge Maze on the wide-open North-West stone walkway
        // (100% clear of hedge walls & fountains), while the worried Parent starts near the Central Fountain
        // (~22m away) and runs cleanly straight along the stone walkways to reunite with the child!
        ChildIncidentPosition = new Vector3(zoneOrigin.x - 19.5f, GroundY + 0.06f, zoneOrigin.z + 8.5f);
        ParentStartPosition = new Vector3(zoneOrigin.x - 1.5f, GroundY + 0.06f, zoneOrigin.z - 5.5f);
        PlayerSpawnPosition = new Vector3(zoneOrigin.x, GroundY + 0.08f, zoneOrigin.z - 21.5f);

        // Dramatic isometric-style aerial overview showing the entire lush park:
        // Grand Hedge Maze, Second Maze, Sakura Pond, Wooden Bridge Ponds, Oak Plaza & Promenade!
        PreviewCameraPosition = new Vector3(zoneOrigin.x - 24f, zoneOrigin.y + 32f, zoneOrigin.z - 36f);
        PreviewCameraLookTarget = new Vector3(zoneOrigin.x + 1.5f, zoneOrigin.y + 1.5f, zoneOrigin.z + 3.5f);
    }

    // ==================== UNIFIED PARK LAYOUT BUILDERS ====================

    private void BuildParkBaseAndWalkways()
    {
        Transform baseRoot = new GameObject("ParkGroundAndPaths").transform;
        baseRoot.SetParent(mapRoot.transform, false);

        // Large continuous park meadow (extends outward so there are no floating edges visible)
        Material lawnMat = CreateUrpLitColor(new Color(0.42f, 0.67f, 0.27f, 1f), 0.06f);
        Material outerGrassMat = CreateUrpLitColor(new Color(0.34f, 0.56f, 0.23f, 1f), 0.06f);
        Material pathMat = CreateUrpLitColor(new Color(0.84f, 0.74f, 0.57f, 1f), 0.08f);
        Material borderMat = CreateUrpLitColor(new Color(0.70f, 0.64f, 0.55f, 1f), 0.1f);

        // Outer expansive grass backdrop
        CreateFlatSlab(baseRoot, "OuterParkMeadow", new Vector3(0f, -0.30f, 0f), new Vector3(170f, 0.4f, 170f), outerGrassMat, withCollider: false);
        // Inner manicured park lawn
        CreateFlatSlab(baseRoot, "MainParkLawn", new Vector3(0f, -0.20f, 0f), new Vector3(76f, 0.4f, 76f), lawnMat, withCollider: true);

        // Main North-South central promenade walkway (entrance -> Oak Plaza -> Fountain -> Grand Hedge Maze)
        CreateWalkway(baseRoot, "CentralAxisPath", new Vector3(0f, 0.02f, -12.5f), new Vector3(4.8f, 0.06f, 36f), pathMat, borderMat);

        // East-West cross avenue (Wooden-Bridge Pond <-> Central Fountain <-> Sakura Pond)
        CreateWalkway(baseRoot, "CrossAvenuePath", new Vector3(1.0f, 0.02f, -3.5f), new Vector3(42f, 0.06f, 4.4f), pathMat, borderMat);

        // Central fountain plaza paving
        CreateWalkway(baseRoot, "FountainPlazaPad", new Vector3(0f, 0.025f, -3.5f), new Vector3(11.2f, 0.07f, 10.6f), pathMat, borderMat);

        // North scenic loop paths connecting Grand Hedge Maze to Small Maze (West) & North-East Bridge Pond (East)
        CreateWalkway(baseRoot, "NorthWestConnector", new Vector3(-16.5f, 0.02f, 8.5f), new Vector3(16f, 0.06f, 3.4f), pathMat, borderMat);
        CreateWalkway(baseRoot, "NorthEastConnector", new Vector3(16.5f, 0.02f, 8.5f), new Vector3(16f, 0.06f, 3.4f), pathMat, borderMat);

        // Outer park decorative stone rim curb
        CreateFlatSlab(baseRoot, "NorthParkBorder", new Vector3(0f, 0.15f, 38f), new Vector3(77f, 0.45f, 1.0f), borderMat, withCollider: false);
        CreateFlatSlab(baseRoot, "SouthParkBorder", new Vector3(0f, 0.15f, -38f), new Vector3(77f, 0.45f, 1.0f), borderMat, withCollider: false);
        CreateFlatSlab(baseRoot, "WestParkBorder", new Vector3(-38f, 0.15f, 0f), new Vector3(1.0f, 0.45f, 77f), borderMat, withCollider: false);
        CreateFlatSlab(baseRoot, "EastParkBorder", new Vector3(38f, 0.15f, 0f), new Vector3(1.0f, 0.45f, 77f), borderMat, withCollider: false);
    }

    private void CreateWalkway(Transform parent, string name, Vector3 localPos, Vector3 size, Material pathMat, Material borderMat)
    {
        CreateFlatSlab(parent, name + "_Border", localPos + new Vector3(0f, -0.01f, 0f),
            new Vector3(size.x + 0.55f, size.y, size.z + 0.55f), borderMat, withCollider: false);
        CreateFlatSlab(parent, name, localPos, size, pathMat, withCollider: false);
    }

    private static void CreateFlatSlab(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat, bool withCollider)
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
        Renderer r = obj.GetComponent<Renderer>();
        if (r != null && mat != null) r.sharedMaterial = mat;
    }

    private void BuildEntrancePromenade()
    {
        Transform group = new GameObject("EntrancePromenade").transform;
        group.SetParent(mapRoot.transform, false);

        // Two iconic Palmov Island tree-lined walkway pieces flanking the south avenue
        SpawnParkPrefab("Park grounds/ground park 1.prefab", group, new Vector3(-11.5f, -0.14f, -29.0f), Quaternion.identity);
        SpawnParkPrefab("Park grounds/ground park 1.prefab", group, new Vector3(11.5f, -0.14f, -29.0f), Quaternion.identity);

        // Decorate both promenades with elongated trees, park benches, lampposts & trash bins (matching Image 2 bottom-left!)
        float[] sideSigns = { -1f, 1f };
        for (int s = 0; s < sideSigns.Length; s++)
        {
            float baseX = sideSigns[s] * 11.5f;
            float[] xPts = { -5.8f, 0f, 5.8f };
            for (int i = 0; i < xPts.Length; i++)
            {
                SpawnParkPrefab("Environment/bench 1.prefab", group, new Vector3(baseX + xPts[i], 0.08f, -26.4f), Quaternion.Euler(0f, 180f, 0f));
                SpawnParkPrefab("Environment/lamppost.prefab", group, new Vector3(baseX + xPts[i] - 1.9f, 0.08f, -26.2f), Quaternion.identity);
                SpawnParkPrefab("Trees/elongated tree.prefab", group, new Vector3(baseX + xPts[i], 0.08f, -31.8f), Quaternion.Euler(0f, i * 45f, 0f), 1.05f);
                SpawnParkPrefab("Trees/elongated tree.prefab", group, new Vector3(baseX + xPts[i] + 2.2f, 0.08f, -25.4f), Quaternion.Euler(0f, i * 65f, 0f), 0.92f);
                if (i == 1)
                    SpawnParkPrefab("Environment/trash can 1.prefab", group, new Vector3(baseX + xPts[i] + 1.5f, 0.08f, -26.4f), Quaternion.identity);
            }
        }

        // Entrance welcome lampposts & benches along the main walkway
        SpawnParkPrefab("Environment/lamppost.prefab", group, new Vector3(-3.2f, 0f, -27.5f), Quaternion.identity);
        SpawnParkPrefab("Environment/lamppost.prefab", group, new Vector3(3.2f, 0f, -27.5f), Quaternion.identity);
        SpawnParkPrefab("Environment/bench 1.prefab", group, new Vector3(-3.3f, 0f, -22.5f), Quaternion.Euler(0f, 90f, 0f));
        SpawnParkPrefab("Environment/bench 1.prefab", group, new Vector3(3.3f, 0f, -22.5f), Quaternion.Euler(0f, -90f, 0f));
    }

    private void BuildCentralOakPlaza(Vector3 center)
    {
        Transform group = new GameObject("CentralOakPlaza").transform;
        group.SetParent(mapRoot.transform, false);
        group.localPosition = center;

        // Ground park 4: Square tree plaza (matching Image 2 bottom-center!)
        GameObject pad = SpawnParkPrefab("Park grounds/ground park 4.prefab", group, Vector3.zero, Quaternion.identity);
        ReplaceBoxWithMeshCollider(pad);

        // Shaded central oak tree + curved benches + 4 corner lampposts
        SpawnParkPrefab("Trees/tree oak.prefab", group, new Vector3(0f, 0.15f, 0f), Quaternion.Euler(0f, 20f, 0f), 1.15f);
        SpawnParkPrefab("Environment/bench 2.prefab", group, new Vector3(-1.8f, 0.12f, -1.6f), Quaternion.Euler(0f, 45f, 0f));
        SpawnParkPrefab("Environment/bench 2.prefab", group, new Vector3(1.8f, 0.12f, 1.6f), Quaternion.Euler(0f, -135f, 0f));

        float c = 3.55f;
        SpawnParkPrefab("Environment/lamppost.prefab", group, new Vector3(-c, 0.12f, -c), Quaternion.identity);
        SpawnParkPrefab("Environment/lamppost.prefab", group, new Vector3(c, 0.12f, -c), Quaternion.identity);
        SpawnParkPrefab("Environment/lamppost.prefab", group, new Vector3(-c, 0.12f, c), Quaternion.identity);
        SpawnParkPrefab("Environment/lamppost.prefab", group, new Vector3(c, 0.12f, c), Quaternion.identity);
        SpawnParkPrefab("Stones/stone 2.prefab", group, new Vector3(-2.8f, 0.1f, 2.5f), Quaternion.identity);
        SpawnParkPrefab("Grass/grass 2.prefab", group, new Vector3(2.7f, 0.1f, -2.6f), Quaternion.identity);
    }

    private void BuildCentralFountainCourtyard(Vector3 center)
    {
        Transform group = new GameObject("CentralFountainCourtyard").transform;
        group.SetParent(mapRoot.transform, false);
        group.localPosition = center;

        // Sparkling central fountain slightly north of courtyard center so Child & Parent reunite cleanly in front of it
        SpawnParkPrefab("Environment/fountain 1.prefab", group, new Vector3(0f, 0.05f, 1.9f), Quaternion.identity, 1.15f);

        // Park benches & lampposts framing the courtyard (leaving South-Center completely wide open!)
        SpawnParkPrefab("Environment/bench 1.prefab", group, new Vector3(-4.4f, 0.05f, 0.2f), Quaternion.Euler(0f, 90f, 0f));
        SpawnParkPrefab("Environment/bench 1.prefab", group, new Vector3(4.4f, 0.05f, 0.2f), Quaternion.Euler(0f, -90f, 0f));
        SpawnParkPrefab("Environment/trash can 1.prefab", group, new Vector3(-4.6f, 0.05f, -2.0f), Quaternion.identity);
        SpawnParkPrefab("Environment/trash can 2.prefab", group, new Vector3(4.6f, 0.05f, -2.0f), Quaternion.identity);

        SpawnParkPrefab("Environment/lamppost.prefab", group, new Vector3(-4.9f, 0.05f, -4.3f), Quaternion.identity);
        SpawnParkPrefab("Environment/lamppost.prefab", group, new Vector3(4.9f, 0.05f, -4.3f), Quaternion.identity);
        SpawnParkPrefab("Environment/lamppost.prefab", group, new Vector3(-4.9f, 0.05f, 4.3f), Quaternion.identity);
        SpawnParkPrefab("Environment/lamppost.prefab", group, new Vector3(4.9f, 0.05f, 4.3f), Quaternion.identity);
    }

    private void BuildGrandHedgeMaze(Vector3 center)
    {
        Transform group = new GameObject("GrandHedgeMaze").transform;
        group.SetParent(mapRoot.transform, false);
        group.localPosition = center;

        // Ground park 5: The signature Hedge Maze from Image 2!
        // Scale 1.12x makes corridors extra roomy (~2.1m wide) for smooth player & parent walking!
        // Replace solid bounding BoxCollider with exact non-convex MeshCollider so players can walk inside the maze!
        GameObject maze = SpawnParkPrefab("Park grounds/ground park 5.prefab", group, Vector3.zero, Quaternion.identity, 1.12f);
        ReplaceBoxWithMeshCollider(maze);

        // Central courtyard fountain, two benches, trash cans & corner lantern posts (identical to Image 2!)
        SpawnParkPrefab("Environment/fountain 1.prefab", group, new Vector3(0f, 0.08f, 0.55f), Quaternion.identity);
        SpawnParkPrefab("Environment/bench 1.prefab", group, new Vector3(-2.9f, 0.08f, 1.8f), Quaternion.Euler(0f, 135f, 0f));
        SpawnParkPrefab("Environment/bench 1.prefab", group, new Vector3(2.9f, 0.08f, 1.8f), Quaternion.Euler(0f, -135f, 0f));
        SpawnParkPrefab("Environment/trash can 1.prefab", group, new Vector3(-3.6f, 0.08f, 0.4f), Quaternion.identity);
        SpawnParkPrefab("Environment/trash can 1.prefab", group, new Vector3(3.6f, 0.08f, 0.4f), Quaternion.identity);

        // Inner & outer hedge corner lamps scaled to 1.12x maze footprint
        float inner = 5.05f;
        float outer = 13.2f;
        SpawnParkPrefab("Environment/lamppost.prefab", group, new Vector3(-inner, 1.62f, -inner), Quaternion.identity);
        SpawnParkPrefab("Environment/lamppost.prefab", group, new Vector3(inner, 1.62f, -inner), Quaternion.identity);
        SpawnParkPrefab("Environment/lamppost.prefab", group, new Vector3(-inner, 1.62f, inner), Quaternion.identity);
        SpawnParkPrefab("Environment/lamppost.prefab", group, new Vector3(inner, 1.62f, inner), Quaternion.identity);

        SpawnParkPrefab("Environment/lamppost.prefab", group, new Vector3(-outer, 1.62f, -outer), Quaternion.identity);
        SpawnParkPrefab("Environment/lamppost.prefab", group, new Vector3(outer, 1.62f, -outer), Quaternion.identity);
        SpawnParkPrefab("Environment/lamppost.prefab", group, new Vector3(-outer, 1.62f, outer), Quaternion.identity);
        SpawnParkPrefab("Environment/lamppost.prefab", group, new Vector3(outer, 1.62f, outer), Quaternion.identity);
    }

    private void BuildSmallHedgeMaze(Vector3 center)
    {
        Transform group = new GameObject("SmallHedgeMaze").transform;
        group.SetParent(mapRoot.transform, false);
        group.localPosition = center;

        // Ground park 6: Cozy 2-ring Garden Hedge Maze scaled 1.12x for roomy corridors & clear gap from Grand Maze!
        GameObject maze = SpawnParkPrefab("Park grounds/ground park 6.prefab", group, Vector3.zero, Quaternion.identity, 1.12f);
        ReplaceBoxWithMeshCollider(maze);

        // Place small central fountain slightly north so the southern half of the inner courtyard is wide open for Child & Parent reunion
        SpawnParkPrefab("Environment/fountain 2.prefab", group, new Vector3(0f, 0.08f, 1.0f), Quaternion.identity);

        float corner = 7.7f;
        SpawnParkPrefab("Environment/lamppost.prefab", group, new Vector3(-corner, 1.40f, -corner), Quaternion.identity);
        SpawnParkPrefab("Environment/lamppost.prefab", group, new Vector3(corner, 1.40f, -corner), Quaternion.identity);
        SpawnParkPrefab("Environment/lamppost.prefab", group, new Vector3(-corner, 1.40f, corner), Quaternion.identity);
        SpawnParkPrefab("Environment/lamppost.prefab", group, new Vector3(corner, 1.40f, corner), Quaternion.identity);
    }

    private void BuildBridgePondZone(Vector3 center, float yawDeg)
    {
        Transform group = new GameObject("BridgePondZone").transform;
        group.SetParent(mapRoot.transform, false);
        group.localPosition = center;
        group.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

        // Ground park 2: Scenic pond island with wooden arched bridge (Image 2 left & upper-right!)
        GameObject pond = SpawnParkPrefab("Park grounds/ground park 2.prefab", group, Vector3.zero, Quaternion.identity, 1.25f);
        ReplaceBoxWithMeshCollider(pond);

        GameObject bridge = SpawnParkPrefab("Environment/bridge.prefab", group, new Vector3(0.3f, 0.14f, 0.2f), Quaternion.Euler(0f, 18f, 0f), 1.25f);
        ReplaceBoxWithMeshCollider(bridge);

        SpawnParkPrefab("Trees/deciduous tree.prefab", group, new Vector3(-3.6f, 0.12f, 2.2f), Quaternion.Euler(0f, 35f, 0f), 1.15f);
        SpawnParkPrefab("Environment/carpet red.prefab", group, new Vector3(2.8f, 0.18f, -2.5f), Quaternion.Euler(0f, 12f, 0f));
        SpawnParkPrefab("Environment/picnic bag.prefab", group, new Vector3(3.1f, 0.22f, -2.3f), Quaternion.Euler(0f, -25f, 0f));
        SpawnParkPrefab("Stones/stone 1.prefab", group, new Vector3(-2.6f, 0.12f, -2.4f), Quaternion.identity);
        SpawnParkPrefab("Stones/stone 3.prefab", group, new Vector3(2.5f, 0.12f, 2.6f), Quaternion.Euler(0f, 70f, 0f));
        SpawnParkPrefab("Grass/grass 3.prefab", group, new Vector3(-3.0f, 0.12f, 0.8f), Quaternion.identity);
        SpawnParkPrefab("Grass/grass 4.prefab", group, new Vector3(3.2f, 0.12f, 1.0f), Quaternion.identity);
    }

    private void BuildSakuraPondZone(Vector3 center)
    {
        Transform group = new GameObject("SakuraPicnicPondZone").transform;
        group.SetParent(mapRoot.transform, false);
        group.localPosition = center;

        // Ground park 7: Large Cherry-Blossom Pond & Picnic Grove (Image 2 bottom-right!)
        GameObject pond = SpawnParkPrefab("Park grounds/ground park 7.prefab", group, Vector3.zero, Quaternion.identity, 1.18f);
        ReplaceBoxWithMeshCollider(pond);

        SpawnParkPrefab("Trees/sakura tree.prefab", group, new Vector3(-4.2f, 0.10f, 3.6f), Quaternion.Euler(0f, 25f, 0f), 1.2f);
        SpawnParkPrefab("Trees/sakura tree.prefab", group, new Vector3(4.5f, 0.10f, 3.2f), Quaternion.Euler(0f, 140f, 0f), 1.12f);
        SpawnParkPrefab("Trees/japanese deciduous tree.prefab", group, new Vector3(-5.8f, 0.08f, -4.4f), Quaternion.Euler(0f, -30f, 0f), 1.15f);

        SpawnParkPrefab("Environment/wooden table.prefab", group, new Vector3(3.6f, 0.12f, -2.8f), Quaternion.Euler(0f, 18f, 0f), 1.1f);
        SpawnParkPrefab("Environment/wooden table.prefab", group, new Vector3(5.2f, 0.12f, 0.6f), Quaternion.Euler(0f, -15f, 0f), 1.1f);
        SpawnParkPrefab("Environment/picnic bag.prefab", group, new Vector3(3.6f, 0.88f, -2.8f), Quaternion.identity);
        SpawnParkPrefab("Stones/stone 4.prefab", group, new Vector3(-1.2f, 0.10f, 4.4f), Quaternion.identity);
        SpawnParkPrefab("Stones/stone 5.prefab", group, new Vector3(-4.8f, 0.10f, -0.5f), Quaternion.Euler(0f, 60f, 0f));
        SpawnParkPrefab("Grass/grass 2.prefab", group, new Vector3(2.2f, 0.10f, 4.5f), Quaternion.identity);
    }

    private void BuildPicnicMeadowZone(Vector3 center, bool withSwing)
    {
        Transform group = new GameObject("PicnicMeadowZone").transform;
        group.SetParent(mapRoot.transform, false);
        group.localPosition = center;

        // Ground park 3: Cozy picnic lawn (Image 2 mid-left!)
        GameObject lawn = SpawnParkPrefab("Park grounds/ground park 3.prefab", group, Vector3.zero, Quaternion.identity, 1.35f);
        ReplaceBoxWithMeshCollider(lawn);

        SpawnParkPrefab("Environment/carpet red.prefab", group, new Vector3(-1.2f, 0.18f, 0.8f), Quaternion.Euler(0f, 14f, 0f));
        SpawnParkPrefab("Environment/carpet blue.prefab", group, new Vector3(1.1f, 0.18f, -1.1f), Quaternion.Euler(0f, -20f, 0f));
        SpawnParkPrefab("Environment/picnic bag.prefab", group, new Vector3(-0.6f, 0.22f, 1.0f), Quaternion.Euler(0f, 40f, 0f));
        SpawnParkPrefab("Environment/wooden bench.prefab", group, new Vector3(-3.6f, 0.08f, -2.2f), Quaternion.Euler(0f, 35f, 0f));

        if (withSwing)
        {
            SpawnParkPrefab("Trees/tree swing.prefab", group, new Vector3(2.8f, 0.12f, 1.8f), Quaternion.Euler(0f, -45f, 0f), 1.15f);
        }
        else
        {
            SpawnParkPrefab("Trees/tree round foliage.prefab", group, new Vector3(2.4f, 0.12f, 1.8f), Quaternion.Euler(0f, 25f, 0f), 1.15f);
        }

        SpawnParkPrefab("Stones/stone 2.prefab", group, new Vector3(2.9f, 0.12f, -1.8f), Quaternion.identity);
        SpawnParkPrefab("Grass/grass 1.prefab", group, new Vector3(-2.4f, 0.12f, 2.2f), Quaternion.identity);
    }

    private void BuildPerimeterParkTreesAndDecor()
    {
        Transform group = new GameObject("ParkTreesAndPerimeter").transform;
        group.SetParent(mapRoot.transform, false);

        // Varied decorative trees scattered naturally around the park (birch, orange autumn, sakura, fir, oak, palm, spherical)
        (string prefab, Vector3 pos, float scale)[] scenicTrees =
        {
            ("Trees/birch tree.prefab", new Vector3(-9.5f, 0f, -8.5f), 1.1f),
            ("Trees/tree orange foliage.prefab", new Vector3(9.8f, 0f, 5.2f), 1.15f),
            ("Trees/japanese deciduous tree.prefab", new Vector3(11.5f, 0f, -11.5f), 1.08f),
            ("Trees/spherical tree.prefab", new Vector3(-9.2f, 0f, 3.2f), 1.12f),
            ("Trees/sakura tree.prefab", new Vector3(-11.5f, 0f, -12.5f), 1.05f),
            ("Trees/birch tree.prefab", new Vector3(13.8f, 0f, 22.5f), 1.12f),
            ("Trees/fir tree 1.prefab", new Vector3(-30.5f, 0f, 28.5f), 1.25f),
            ("Trees/fir tree 2.prefab", new Vector3(30.0f, 0f, 29.0f), 1.22f),
            ("Trees/palm tree.prefab", new Vector3(31.5f, 0f, 6.5f), 1.15f),
            ("Trees/tall palm tree.prefab", new Vector3(-31.5f, 0f, 4.5f), 1.12f),
            ("Trees/tree white foliage.prefab", new Vector3(-29.0f, 0f, -12.5f), 1.15f),
            ("Trees/tree orange foliage.prefab", new Vector3(29.5f, 0f, -14.0f), 1.18f),
            ("Trees/deciduous tree.prefab", new Vector3(-29.5f, 0f, -26.5f), 1.22f),
            ("Trees/tree oak.prefab", new Vector3(29.5f, 0f, -26.0f), 1.20f),
            ("Trees/tree round foliage.prefab", new Vector3(-14.5f, 0f, 32.5f), 1.25f),
            ("Trees/deciduous tree.prefab", new Vector3(0f, 0f, 33.5f), 1.28f),
            ("Trees/sakura tree.prefab", new Vector3(15.5f, 0f, 32.5f), 1.18f),
            ("Trees/birch tree.prefab", new Vector3(-26.5f, 0f, 33.0f), 1.15f),
            ("Trees/fir tree 1.prefab", new Vector3(27.5f, 0f, 33.0f), 1.25f),
            ("Trees/little palm tree.prefab", new Vector3(13.2f, 0f, -24.5f), 1.0f),
            ("Trees/bonsai tree.prefab", new Vector3(-9.2f, 0f, -18.5f), 1.05f),
            ("Trees/tree orange foliage.prefab", new Vector3(-34.2f, 0f, 29.5f), 1.15f),
            ("Trees/fir tree 2.prefab", new Vector3(33.5f, 0f, 19.5f), 1.22f),
            ("Trees/spherical tree.prefab", new Vector3(-33.5f, 0f, -4.0f), 1.20f),
            ("Trees/deciduous tree.prefab", new Vector3(33.5f, 0f, -6.5f), 1.20f),
        };

        for (int i = 0; i < scenicTrees.Length; i++)
        {
            SpawnParkPrefab(scenicTrees[i].prefab, group, scenicTrees[i].pos,
                Quaternion.Euler(0f, (i * 53f) % 360f, 0f), scenicTrees[i].scale);
        }

        // Grass tufts & stones for organic park detail
        string[] grassPrefabs = { "Grass/grass 1.prefab", "Grass/grass 2.prefab", "Grass/grass 3.prefab", "Grass/grass 4.prefab" };
        for (int i = 0; i < 24; i++)
        {
            float angle = i * (Mathf.PI * 2f / 24f);
            float rad = (i % 2 == 0) ? 28f : 33f;
            Vector3 p = new Vector3(Mathf.Cos(angle) * rad, 0.02f, Mathf.Sin(angle) * rad);
            SpawnParkPrefab(grassPrefabs[i % grassPrefabs.Length], group, p, Quaternion.Euler(0f, i * 37f, 0f), 1.1f);
        }
    }

    private void BuildParkBoundaryColliders()
    {
        Transform colRoot = new GameObject("ParkPerimeterColliders").transform;
        colRoot.SetParent(mapRoot.transform, false);

        CreateInvisibleWall(colRoot, "NorthWall", new Vector3(0f, 2f, 36.5f), new Vector3(75f, 4.5f, 1f));
        CreateInvisibleWall(colRoot, "SouthWall", new Vector3(0f, 2f, -36.5f), new Vector3(75f, 4.5f, 1f));
        CreateInvisibleWall(colRoot, "WestWall", new Vector3(-36.5f, 2f, 0f), new Vector3(1f, 4.5f, 75f));
        CreateInvisibleWall(colRoot, "EastWall", new Vector3(36.5f, 2f, 0f), new Vector3(1f, 4.5f, 75f));
    }

    private static void CreateInvisibleWall(Transform parent, string wallName, Vector3 localCenter, Vector3 size)
    {
        GameObject obj = new GameObject(wallName);
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = localCenter;
        BoxCollider bc = obj.AddComponent<BoxCollider>();
        bc.size = size;
    }

    // ==================== PREFAB & URP HELPERS ====================

    private GameObject SpawnParkPrefab(string relativePath, Transform parent, Vector3 localPos, Quaternion localRot, float scale = 1f)
    {
        GameObject prefab = LoadPrefab(ParkBase + relativePath);
        if (prefab == null) return null;

        GameObject inst = Instantiate(prefab, parent);
        inst.transform.localPosition = localPos;
        inst.transform.localRotation = localRot;
        inst.transform.localScale = prefab.transform.localScale * scale;
        ConvertParkMaterialsToUrp(inst);
        return inst;
    }

    private static void ReplaceBoxWithMeshCollider(GameObject obj)
    {
        if (obj == null) return;
        BoxCollider[] boxes = obj.GetComponentsInChildren<BoxCollider>(true);
        for (int i = 0; i < boxes.Length; i++)
        {
            Destroy(boxes[i]);
        }

        MeshFilter[] filters = obj.GetComponentsInChildren<MeshFilter>(true);
        for (int i = 0; i < filters.Length; i++)
        {
            if (filters[i].sharedMesh == null) continue;
            if (filters[i].GetComponent<MeshCollider>() == null)
            {
                MeshCollider mc = filters[i].gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = filters[i].sharedMesh;
                mc.convex = false;
            }
        }
    }

    private void ConvertParkMaterialsToUrp(GameObject root)
    {
        if (root == null) return;
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null) return;

        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null) continue;
            Material[] mats = r.sharedMaterials;
            bool changed = false;

            for (int m = 0; m < mats.Length; m++)
            {
                Material src = mats[m];
                if (src == null) continue;
                if (src.shader != null && src.shader.name.StartsWith("Universal Render Pipeline/")) continue;

                if (!urpMatCache.TryGetValue(src, out Material converted))
                {
                    converted = new Material(urpLit);
                    Color col = src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor")
                        : (src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white);
                    if (converted.HasProperty("_BaseColor")) converted.SetColor("_BaseColor", col);
                    converted.color = col;

                    Texture tex = src.HasProperty("_BaseMap") ? src.GetTexture("_BaseMap")
                        : (src.HasProperty("_MainTex") ? src.GetTexture("_MainTex") : null);
                    if (tex != null && converted.HasProperty("_BaseMap"))
                        converted.SetTexture("_BaseMap", tex);

                    if (converted.HasProperty("_Smoothness")) converted.SetFloat("_Smoothness", 0.08f);
                    if (converted.HasProperty("_Metallic")) converted.SetFloat("_Metallic", 0f);

                    runtimeMaterials.Add(converted);
                    urpMatCache[src] = converted;
                }

                mats[m] = converted;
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
        {
            if (runtimeMaterials[i] != null) Destroy(runtimeMaterials[i]);
        }
        runtimeMaterials.Clear();
        urpMatCache.Clear();
    }
}
