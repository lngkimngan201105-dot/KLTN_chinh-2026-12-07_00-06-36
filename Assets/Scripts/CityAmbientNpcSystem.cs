using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Populates standalone maps (Public Park & Night Collapsed Bridge) with lively ambient NPCs:
/// - Public Park: 12 everyday citizens strolling scenic routes, sitting on benches, eating/picnicking
///   at tables & blankets, and chatting in pairs.
/// - Night Collapsed Bridge: 5 everyday citizen bystanders + 3 uniformed Police Officers (with glowing
///   traffic baton & parked Police patrol car with flashing red/blue lightbar).
/// All ambient NPCs are independent clones with CityPedestrianNPC removed so they never interfere with
/// NewMap's pedestrian pool or scenario victim claiming.
/// </summary>
[DisallowMultipleComponent]
public sealed class CityAmbientNpcSystem : MonoBehaviour
{
    private const string PoliceCarPath = "Assets/Toon Vehicles Free/Prefabs/Flat/Police.prefab";

    private GameObject npcTemplate;
    private GameObject parkAmbientRoot;
    private GameObject bridgeAmbientRoot;
    private GameObject substationAmbientRoot;
    private GameObject lakeAmbientRoot;
    private GameObject floodAmbientRoot;
    private GameObject constructionAmbientRoot;
    private readonly List<Material> runtimeMaterials = new List<Material>();

    private Light policeRedLight;
    private Light policeBlueLight;
    private Renderer policeBarRenderer;
    private Material policeRedMat;
    private Material policeBlueMat;

    internal void Configure(GameObject pedestrianTemplate)
    {
        npcTemplate = pedestrianTemplate;
    }

    public void EnsureParkPopulated(LostChildParkMapBuilder parkMap)
    {
        if (parkAmbientRoot != null || parkMap == null || npcTemplate == null) return;

        parkAmbientRoot = new GameObject("ParkAmbientCitizensRoot");
        Vector3 o = parkMap.ZoneOrigin;
        float y = parkMap.GroundY;

        // ===== 1. FOUR STROLLING PARK VISITORS (Strictly along clear stone walkways, zero bench/curb snagging!) =====
        SpawnStroller(parkAmbientRoot.transform, "ParkStroller_Promenade", 1, new[]
        {
            o + new Vector3(-1.35f, y, -23.5f),
            o + new Vector3(1.35f, y, -23.5f),
            o + new Vector3(1.35f, y, -10.0f),
            o + new Vector3(-1.35f, y, -10.0f)
        }, 1.55f);

        SpawnStroller(parkAmbientRoot.transform, "ParkStroller_Avenue", 3, new[]
        {
            o + new Vector3(-15.0f, y, -4.4f),
            o + new Vector3(15.0f, y, -4.4f),
            o + new Vector3(15.0f, y, -2.5f),
            o + new Vector3(-15.0f, y, -2.5f)
        }, 1.50f);

        SpawnStroller(parkAmbientRoot.transform, "ParkStroller_WestPond", 5, new[]
        {
            o + new Vector3(-11.5f, y, 7.8f),
            o + new Vector3(-22.5f, y, 7.8f),
            o + new Vector3(-22.5f, y, 9.2f),
            o + new Vector3(-11.5f, y, 9.2f)
        }, 1.48f);

        SpawnStroller(parkAmbientRoot.transform, "ParkStroller_EastSakura", 7, new[]
        {
            o + new Vector3(11.5f, y, 7.8f),
            o + new Vector3(22.5f, y, 7.8f),
            o + new Vector3(22.5f, y, 9.2f),
            o + new Vector3(11.5f, y, 9.2f)
        }, 1.52f);

        // ===== 2. TWO CITIZENS SITTING ON PARK BENCHES (Ngồi ghế công viên nghỉ ngơi) =====
        SpawnBenchSitter(parkAmbientRoot.transform, "ParkBenchSitter_West", 2,
            o + new Vector3(-4.15f, y + 0.05f, -3.3f), Quaternion.Euler(0f, 90f, 0f));

        SpawnBenchSitter(parkAmbientRoot.transform, "ParkBenchSitter_East", 8,
            o + new Vector3(4.15f, y + 0.05f, -3.3f), Quaternion.Euler(0f, -90f, 0f));

        // ===== 3. TWO CITIZENS EATING / PICNICKING (Ngồi ăn uống dã ngoại) =====
        SpawnPicnicEater(parkAmbientRoot.transform, "ParkPicnicEater_SakuraTable", 4,
            o + new Vector3(24.3f, y + 0.10f, -6.5f), Quaternion.Euler(0f, 20f, 0f), seatedOnGround: false);

        SpawnPicnicEater(parkAmbientRoot.transform, "ParkPicnicEater_Blanket", 9,
            o + new Vector3(-18.6f, y + 0.14f, -18.2f), Quaternion.Euler(0f, 35f, 0f), seatedOnGround: true);

        // ===== 4. TWO CHATTING PAIRS = 4 CITIZENS (Trò chuyện với người đi chung) =====
        SpawnChattingPair(parkAmbientRoot.transform, "ParkChatOak", 6, 10,
            o + new Vector3(4.6f, y, -14.8f),
            o + new Vector3(6.1f, y, -14.4f));

        SpawnChattingPair(parkAmbientRoot.transform, "ParkChatPond", 0, 11,
            o + new Vector3(-12.2f, y, -5.8f),
            o + new Vector3(-10.8f, y, -6.2f));
    }

    public void EnsureBridgePopulated(TrafficAccidentMapBuilder bridgeMap)
    {
        if (bridgeAmbientRoot != null || bridgeMap == null || npcTemplate == null) return;

        bridgeAmbientRoot = new GameObject("BridgeAmbientPoliceAndCitizensRoot");
        Vector3 o = bridgeMap.ZoneOrigin;
        float y = bridgeMap.DeckY;
        float incidentZ = bridgeMap.IncidentPosition.z;

        // ===== 1. PARKED POLICE PATROL CAR WITH FLASHING RED/BLUE LIGHTBAR =====
        SpawnBridgePoliceCar(bridgeAmbientRoot.transform,
            new Vector3(o.x - 2.6f, y + 0.04f, incidentZ - 11.2f),
            Quaternion.Euler(0f, 14f, 0f));

        // ===== 2. THREE UNIFORMED POLICE OFFICERS (Cảnh sát trực chốt & điều tiết giao thông) =====
        // Officer 1: Right near the red-white crater barriers directing traffic with glowing red baton
        SpawnPoliceOfficer(bridgeAmbientRoot.transform, "PoliceOfficer_BarrierControl", 0,
            new Vector3(o.x - 3.65f, y + 0.04f, incidentZ + 3.2f),
            Quaternion.LookRotation(Vector3.back, Vector3.up),
            AmbientNpcBehaviour.AmbientMode.PoliceTrafficControl, null);

        // Officer 2: Standing beside the Police patrol car securing the scene
        SpawnPoliceOfficer(bridgeAmbientRoot.transform, "PoliceOfficer_PatrolCar", 1,
            new Vector3(o.x - 4.15f, y + 0.04f, incidentZ - 10.6f),
            Quaternion.LookRotation(new Vector3(0.45f, 0f, 0.89f), Vector3.up),
            AmbientNpcBehaviour.AmbientMode.PoliceGuard, null);

        // Officer 3: Patrolling calmly along the right bridge lane edge
        SpawnPoliceOfficer(bridgeAmbientRoot.transform, "PoliceOfficer_PatrolBeat", 2,
            new Vector3(o.x + 4.1f, y + 0.04f, incidentZ - 14.0f),
            Quaternion.LookRotation(Vector3.forward, Vector3.up),
            AmbientNpcBehaviour.AmbientMode.StrollLoop,
            new[]
            {
                new Vector3(o.x + 4.15f, y + 0.04f, incidentZ - 20.5f),
                new Vector3(o.x + 4.15f, y + 0.04f, incidentZ - 7.5f)
            });

        // ===== 3. FIVE CIVILIAN BYSTANDERS / WALKERS (>= 4 civilian NPCs!) =====
        // Pair 1 (2 civilians) chatting worriedly on the left sidewalk
        SpawnChattingPair(bridgeAmbientRoot.transform, "BridgeCivilianChat", 2, 7,
            new Vector3(o.x - 4.25f, y + 0.04f, incidentZ - 16.4f),
            new Vector3(o.x - 4.25f, y + 0.04f, incidentZ - 17.8f));

        // Civilian 3 & 4 strolling safely along the bridge sidewalks
        SpawnStroller(bridgeAmbientRoot.transform, "BridgeCivilian_WalkLeft", 4, new[]
        {
            new Vector3(o.x - 4.2f, y + 0.04f, incidentZ - 26.5f),
            new Vector3(o.x - 4.2f, y + 0.04f, incidentZ - 20.0f)
        }, 1.4f);

        SpawnStroller(bridgeAmbientRoot.transform, "BridgeCivilian_WalkRight", 9, new[]
        {
            new Vector3(o.x + 4.2f, y + 0.04f, incidentZ - 26.0f),
            new Vector3(o.x + 4.2f, y + 0.04f, incidentZ - 16.5f)
        }, 1.45f);

        // Civilian 5 standing on the right edge observing the collapsed bridge barriers
        GameObject observer = SpawnNpcClone(bridgeAmbientRoot.transform, "BridgeCivilian_Observer",
            new Vector3(o.x + 4.15f, y + 0.04f, incidentZ - 4.8f),
            Quaternion.LookRotation(new Vector3(-0.35f, 0f, 0.94f), Vector3.up), false, 11);
        if (observer != null)
        {
            AmbientNpcBehaviour beh = observer.AddComponent<AmbientNpcBehaviour>();
            beh.ConfigureGuard(new Vector3(o.x, y + 0.04f, incidentZ + 4f), isPolice: false);
        }
    }

    public void EnsureSubstationPopulated(ElectricalSubstationMapBuilder substationMap)
    {
        if (substationAmbientRoot != null || substationMap == null || npcTemplate == null) return;

        substationAmbientRoot = new GameObject("SubstationAmbientCitizensRoot");
        Vector3 o = substationMap.ZoneOrigin;
        float y = substationMap.GroundY;

        // 6 everyday citizens (>= 4 required) along the safe West & North sidewalks in the rain:
        // 2 strolling citizens walking strictly down the clear center of West sidewalk (clear of benches at x=-9.2 & kit at x=-7.4,z=-10.5)
        SpawnStroller(substationAmbientRoot.transform, "SubstationWalk_South", 1, new[]
        {
            o + new Vector3(-6.8f, y, -23.0f),
            o + new Vector3(-6.8f, y, -13.2f)
        }, 1.55f);

        SpawnStroller(substationAmbientRoot.transform, "SubstationWalk_North", 5, new[]
        {
            o + new Vector3(-6.9f, y, 4.5f),
            o + new Vector3(-6.9f, y, 20.5f)
        }, 1.52f);

        // 2 chatting citizens standing clearly beside the West street bench
        SpawnChattingPair(substationAmbientRoot.transform, "SubstationChatWest", 3, 8,
            o + new Vector3(-9.1f, y, -16.8f),
            o + new Vector3(-9.1f, y, -18.2f));

        // 2 chatting citizens observing near the North sidewalk corner
        SpawnChattingPair(substationAmbientRoot.transform, "SubstationChatNorth", 0, 10,
            o + new Vector3(-7.4f, y, 14.5f),
            o + new Vector3(-8.6f, y, 15.2f));

        // 1 Uniformed guard/security monitoring the substation yard perimeter
        SpawnPoliceOfficer(substationAmbientRoot.transform, "SubstationSafetyGuard", 2,
            o + new Vector3(11.6f, y + 0.06f, -8.2f),
            Quaternion.LookRotation(new Vector3(-0.75f, 0f, -0.66f), Vector3.up),
            AmbientNpcBehaviour.AmbientMode.PoliceGuard, null);
    }

    public void EnsureLakePopulated(DrowningLakeMapBuilder lakeMap)
    {
        if (lakeAmbientRoot != null || lakeMap == null || npcTemplate == null) return;
        lakeAmbientRoot = new GameObject("LakeAmbientCitizensRoot");
        Vector3 o = lakeMap.ZoneOrigin;
        float y = lakeMap.GroundY + 0.03f;

        // 2 strolling visitors along the scenic lakeside promenade
        SpawnStroller(lakeAmbientRoot.transform, "LakeStroller_West", 2, new[]
        {
            o + new Vector3(-20f, y, -4.2f),
            o + new Vector3(-6.5f, y, -4.2f)
        }, 1.65f);

        SpawnStroller(lakeAmbientRoot.transform, "LakeStroller_East", 6, new[]
        {
            o + new Vector3(7.0f, y, -4.5f),
            o + new Vector3(21.0f, y, -4.5f)
        }, 1.60f);

        // 2 bench sitters facing the turquoise lake
        SpawnBenchSitter(lakeAmbientRoot.transform, "LakeBench_West", 4,
            o + new Vector3(-11.5f, y + 0.04f, -1.8f), Quaternion.identity);
        SpawnBenchSitter(lakeAmbientRoot.transform, "LakeBench_East", 9,
            o + new Vector3(11.5f, y + 0.04f, -1.8f), Quaternion.identity);

        // 2 chatting visitors near the lakeside picnic table
        SpawnChattingPair(lakeAmbientRoot.transform, "LakeChat_Picnic", 1, 11,
            o + new Vector3(14.5f, y, -9.2f),
            o + new Vector3(15.9f, y, -9.2f));

        // 1 Uniformed Lifeguard / Lakeside Security monitoring the shore
        SpawnPoliceOfficer(lakeAmbientRoot.transform, "LakeSafetyGuard", 0,
            o + new Vector3(-6.2f, y, 0.8f),
            Quaternion.LookRotation(new Vector3(0.45f, 0f, 0.89f), Vector3.up),
            AmbientNpcBehaviour.AmbientMode.PoliceGuard, null);
    }

    public void EnsureFloodPopulated(FloodZoneMapBuilder floodMap)
    {
        if (floodAmbientRoot != null || floodMap == null || npcTemplate == null) return;
        floodAmbientRoot = new GameObject("FloodAmbientCitizensRoot");
        Vector3 o = floodMap.ZoneOrigin;
        float yWalk = floodMap.GroundY + 0.30f;
        float yDry = floodMap.DryPlatformY + 0.03f;

        // 2 residents walking carefully along the elevated West sidewalk
        SpawnStroller(floodAmbientRoot.transform, "FloodWalk_West", 3, new[]
        {
            o + new Vector3(-8.4f, yWalk, -20f),
            o + new Vector3(-8.4f, yWalk, -6.5f)
        }, 1.45f);

        // 2 chatting residents already waiting safely on the elevated Dry Refuge platform
        SpawnChattingPair(floodAmbientRoot.transform, "FloodRefugeChat", 5, 7,
            o + new Vector3(-9.2f, yDry, 13.5f),
            o + new Vector3(-7.6f, yDry, 13.5f));

        // 2 residents talking near the high West porch
        SpawnChattingPair(floodAmbientRoot.transform, "FloodSidewalkChat", 0, 10,
            o + new Vector3(-9.4f, yWalk, -1.5f),
            o + new Vector3(-9.4f, yWalk, -3.0f));

        // 1 Flood Safety Officer guiding people toward the Dry Refuge
        SpawnPoliceOfficer(floodAmbientRoot.transform, "FloodSafetyOfficer", 1,
            o + new Vector3(-6.2f, yDry, 10.2f),
            Quaternion.LookRotation(new Vector3(0.55f, 0f, -0.83f), Vector3.up),
            AmbientNpcBehaviour.AmbientMode.PoliceTrafficControl, null);
    }

    public void EnsureConstructionPopulated(ConstructionSiteMapBuilder siteMap)
    {
        if (constructionAmbientRoot != null || siteMap == null || npcTemplate == null) return;
        constructionAmbientRoot = new GameObject("ConstructionAmbientCitizensRoot");
        Vector3 o = siteMap.ZoneOrigin;
        float y = siteMap.GroundY + 0.02f;

        // 2 strolling workers/bystanders outside the perimeter barriers
        SpawnStroller(constructionAmbientRoot.transform, "SiteStroll_South", 2, new[]
        {
            o + new Vector3(-9.0f, y, -16.5f),
            o + new Vector3(9.5f, y, -16.5f)
        }, 1.65f);

        SpawnStroller(constructionAmbientRoot.transform, "SiteStroll_West", 8, new[]
        {
            o + new Vector3(-13.5f, y, -12f),
            o + new Vector3(-13.5f, y, 4.5f)
        }, 1.60f);

        // 2 pairs of bystanders/workers discussing near the brick stack & entrance
        SpawnChattingPair(constructionAmbientRoot.transform, "SiteChat_East", 4, 6,
            o + new Vector3(9.8f, y, -6.5f),
            o + new Vector3(11.0f, y, -6.5f));

        SpawnChattingPair(constructionAmbientRoot.transform, "SiteChat_Entrance", 1, 9,
            o + new Vector3(-6.8f, y, -10.2f),
            o + new Vector3(-5.5f, y, -10.8f));

        // 1 Safety Officer managing the site entrance perimeter
        SpawnPoliceOfficer(constructionAmbientRoot.transform, "SiteSafetyOfficer", 2,
            o + new Vector3(-9.5f, y, -4.5f),
            Quaternion.LookRotation(new Vector3(0.85f, 0f, 0.52f), Vector3.up),
            AmbientNpcBehaviour.AmbientMode.PoliceGuard, null);
    }

    private void Update()
    {
        // Alternate red/blue flashing police patrol lightbar on the Night Bridge Map!
        if (policeRedLight != null && policeBlueLight != null)
        {
            bool redPhase = Mathf.FloorToInt(Time.time * 4.5f) % 2 == 0;
            policeRedLight.intensity = redPhase ? 4.2f : 0.2f;
            policeBlueLight.intensity = redPhase ? 0.2f : 4.2f;
            if (policeBarRenderer != null)
            {
                policeBarRenderer.sharedMaterial = redPhase ? policeRedMat : policeBlueMat;
            }
        }
    }

    // ==================== SPAWN HELPERS ====================

    private GameObject SpawnNpcClone(Transform parent, string npcName, Vector3 pos, Quaternion rot, bool isPolice, int styleIndex)
    {
        if (npcTemplate == null) return null;

        GameObject clone = Instantiate(npcTemplate, pos, rot, parent);
        clone.name = npcName;

        // Strip CityPedestrianNPC so scenario victim-claimers & city traffic never hijack ambient NPCs!
        CityPedestrianNPC ped = clone.GetComponent<CityPedestrianNPC>();
        if (ped != null) Destroy(ped);
        CityPlayerController pc = clone.GetComponent<CityPlayerController>();
        if (pc != null) Destroy(pc);

        int npcLayer = LayerMask.NameToLayer("NPC");
        if (npcLayer >= 0) clone.layer = npcLayer;

        CharacterController cc = clone.GetComponent<CharacterController>();
        if (cc != null)
        {
            cc.height = 1.8f;
            cc.radius = 0.26f;
            cc.skinWidth = 0.02f;
            cc.center = new Vector3(0f, 0.92f, 0f);
            cc.stepOffset = 0.35f;
            cc.enabled = true;
        }

        if (isPolice)
            CityCharacterAppearance.ApplyPoliceOfficerLook(clone, styleIndex);
        else
            CityCharacterAppearance.RestoreCitizenLook(clone, styleIndex);

        return clone;
    }

    private void SpawnStroller(Transform parent, string npcName, int styleIndex, Vector3[] loopPoints, float speed)
    {
        if (loopPoints == null || loopPoints.Length < 2) return;
        Vector3 dir = Vector3.ProjectOnPlane(loopPoints[1] - loopPoints[0], Vector3.up);
        Quaternion rot = dir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(dir.normalized, Vector3.up) : Quaternion.identity;

        GameObject npc = SpawnNpcClone(parent, npcName, loopPoints[0], rot, false, styleIndex);
        if (npc == null) return;
        AmbientNpcBehaviour beh = npc.AddComponent<AmbientNpcBehaviour>();
        beh.ConfigureStroll(loopPoints, speed);
    }

    private void SpawnBenchSitter(Transform parent, string npcName, int styleIndex, Vector3 pos, Quaternion rot)
    {
        GameObject npc = SpawnNpcClone(parent, npcName, pos, rot, false, styleIndex);
        if (npc == null) return;
        AmbientNpcBehaviour beh = npc.AddComponent<AmbientNpcBehaviour>();
        beh.ConfigureSitBench();
    }

    private void SpawnPicnicEater(Transform parent, string npcName, int styleIndex, Vector3 pos, Quaternion rot, bool seatedOnGround)
    {
        GameObject npc = SpawnNpcClone(parent, npcName, pos, rot, false, styleIndex);
        if (npc == null) return;
        AmbientNpcBehaviour beh = npc.AddComponent<AmbientNpcBehaviour>();
        beh.ConfigurePicnicEat(seatedOnGround, CreateUnlitMat(new Color(0.96f, 0.56f, 0.16f, 1f)));
    }

    private void SpawnChattingPair(Transform parent, string baseName, int styleA, int styleB, Vector3 posA, Vector3 posB)
    {
        Vector3 dirAB = Vector3.ProjectOnPlane(posB - posA, Vector3.up);
        Quaternion rotA = dirAB.sqrMagnitude > 0.001f ? Quaternion.LookRotation(dirAB.normalized, Vector3.up) : Quaternion.identity;
        Quaternion rotB = dirAB.sqrMagnitude > 0.001f ? Quaternion.LookRotation(-dirAB.normalized, Vector3.up) : Quaternion.Euler(0f, 180f, 0f);

        GameObject npcA = SpawnNpcClone(parent, baseName + "_A", posA, rotA, false, styleA);
        GameObject npcB = SpawnNpcClone(parent, baseName + "_B", posB, rotB, false, styleB);
        if (npcA == null || npcB == null) return;

        npcA.AddComponent<AmbientNpcBehaviour>().ConfigureChat(npcB.transform, 0f);
        npcB.AddComponent<AmbientNpcBehaviour>().ConfigureChat(npcA.transform, Mathf.PI);
    }

    private void SpawnPoliceOfficer(
        Transform parent, string npcName, int variant, Vector3 pos, Quaternion rot,
        AmbientNpcBehaviour.AmbientMode mode, Vector3[] patrolPoints)
    {
        GameObject officer = SpawnNpcClone(parent, npcName, pos, rot, true, variant);
        if (officer == null) return;

        AmbientNpcBehaviour beh = officer.AddComponent<AmbientNpcBehaviour>();
        if (mode == AmbientNpcBehaviour.AmbientMode.PoliceTrafficControl)
        {
            beh.ConfigurePoliceTrafficControl(CreateUnlitMat(new Color(1f, 0.18f, 0.12f, 1f)));
        }
        else if (mode == AmbientNpcBehaviour.AmbientMode.StrollLoop && patrolPoints != null && patrolPoints.Length >= 2)
        {
            beh.ConfigureStroll(patrolPoints, 1.5f);
        }
        else
        {
            beh.ConfigureGuard(pos + rot * Vector3.forward * 5f, isPolice: true);
        }
    }

    private void SpawnBridgePoliceCar(Transform parent, Vector3 pos, Quaternion rot)
    {
        GameObject prefab = LoadPrefab(PoliceCarPath);
        GameObject car;
        if (prefab != null)
        {
            car = Instantiate(prefab, pos, rot, parent);
            ConvertStandardMaterialsToUrp(car);
        }
        else
        {
            car = GameObject.CreatePrimitive(PrimitiveType.Cube);
            car.transform.SetParent(parent, false);
            car.transform.SetPositionAndRotation(pos + Vector3.up * 0.7f, rot);
            car.transform.localScale = new Vector3(1.9f, 1.3f, 4.0f);
            car.GetComponent<Renderer>().sharedMaterial = CreateUnlitMat(new Color(0.12f, 0.2f, 0.42f, 1f));
        }
        car.name = "BridgePolicePatrolCar";
        EnsureSolidBoxCollider(car);

        // Flashing Red / Blue Police Roof Lightbar
        policeRedMat = CreateUnlitMat(new Color(1f, 0.14f, 0.14f, 1f));
        policeBlueMat = CreateUnlitMat(new Color(0.14f, 0.56f, 1f, 1f));

        GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(bar.GetComponent<Collider>());
        bar.name = "PoliceLightbar";
        bar.transform.SetParent(car.transform, false);
        bar.transform.localPosition = new Vector3(0f, 1.72f, 0.05f);
        bar.transform.localScale = new Vector3(0.95f, 0.16f, 0.28f);
        policeBarRenderer = bar.GetComponent<Renderer>();
        policeBarRenderer.sharedMaterial = policeRedMat;

        GameObject redObj = new GameObject("PoliceRedGlow");
        redObj.transform.SetParent(bar.transform, false);
        redObj.transform.localPosition = new Vector3(-0.35f, 0.3f, 0f);
        policeRedLight = redObj.AddComponent<Light>();
        policeRedLight.type = LightType.Point;
        policeRedLight.color = new Color(1f, 0.18f, 0.16f, 1f);
        policeRedLight.range = 13f;
        policeRedLight.intensity = 4f;

        GameObject blueObj = new GameObject("PoliceBlueGlow");
        blueObj.transform.SetParent(bar.transform, false);
        blueObj.transform.localPosition = new Vector3(0.35f, 0.3f, 0f);
        policeBlueLight = blueObj.AddComponent<Light>();
        policeBlueLight.type = LightType.Point;
        policeBlueLight.color = new Color(0.16f, 0.58f, 1f, 1f);
        policeBlueLight.range = 13f;
        policeBlueLight.intensity = 0.2f;
    }

    private Material CreateUnlitMat(Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
        Material mat = new Material(shader) { color = color };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        runtimeMaterials.Add(mat);
        return mat;
    }

    private void ConvertStandardMaterialsToUrp(GameObject root)
    {
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null || root == null) return;
        var map = new Dictionary<Material, Material>();
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
        {
            Material[] mats = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                Material src = mats[i];
                if (src == null) continue;
                if (src.shader != null && src.shader.name.StartsWith("Universal Render Pipeline/")) continue;
                if (!map.TryGetValue(src, out Material conv))
                {
                    conv = new Material(urpLit);
                    Color c = src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor")
                        : (src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white);
                    conv.color = c;
                    if (conv.HasProperty("_BaseColor")) conv.SetColor("_BaseColor", c);
                    Texture tex = src.HasProperty("_BaseMap") ? src.GetTexture("_BaseMap")
                        : (src.HasProperty("_MainTex") ? src.GetTexture("_MainTex") : null);
                    if (tex != null && conv.HasProperty("_BaseMap")) conv.SetTexture("_BaseMap", tex);
                    if (conv.HasProperty("_Smoothness")) conv.SetFloat("_Smoothness", 0.2f);
                    runtimeMaterials.Add(conv);
                    map[src] = conv;
                }
                mats[i] = conv;
                changed = true;
            }
            if (changed) r.sharedMaterials = mats;
        }
    }

    private static void EnsureSolidBoxCollider(GameObject root)
    {
        if (root == null || root.GetComponentInChildren<Collider>(true) != null) return;
        MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
        Bounds b = new Bounds();
        bool has = false;
        Matrix4x4 inv = root.transform.worldToLocalMatrix;
        for (int i = 0; i < filters.Length; i++)
        {
            if (filters[i].sharedMesh == null) continue;
            Bounds mb = filters[i].sharedMesh.bounds;
            Matrix4x4 toRoot = inv * filters[i].transform.localToWorldMatrix;
            Vector3 mn = mb.min, mx = mb.max;
            for (int x = 0; x <= 1; x++)
            for (int y = 0; y <= 1; y++)
            for (int z = 0; z <= 1; z++)
            {
                Vector3 p = toRoot.MultiplyPoint3x4(new Vector3(x == 0 ? mn.x : mx.x, y == 0 ? mn.y : mx.y, z == 0 ? mn.z : mx.z));
                if (!has) { b = new Bounds(p, Vector3.zero); has = true; }
                else b.Encapsulate(p);
            }
        }
        if (!has) return;
        BoxCollider bc = root.AddComponent<BoxCollider>();
        bc.center = b.center;
        bc.size = b.size;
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
        if (parkAmbientRoot != null) Destroy(parkAmbientRoot);
        if (bridgeAmbientRoot != null) Destroy(bridgeAmbientRoot);
        if (substationAmbientRoot != null) Destroy(substationAmbientRoot);
        if (lakeAmbientRoot != null) Destroy(lakeAmbientRoot);
        if (floodAmbientRoot != null) Destroy(floodAmbientRoot);
        if (constructionAmbientRoot != null) Destroy(constructionAmbientRoot);
        for (int i = 0; i < runtimeMaterials.Count; i++)
        {
            if (runtimeMaterials[i] != null) Destroy(runtimeMaterials[i]);
        }
        runtimeMaterials.Clear();
    }
}

/// <summary>
/// Drives realistic ambient NPC life: strolling loops, sitting on benches, eating/picnicking,
/// chatting in pairs, and Police officers directing traffic with a glowing traffic baton.
/// </summary>
internal sealed class AmbientNpcBehaviour : MonoBehaviour
{
    internal enum AmbientMode { StrollLoop, SitBench, PicnicEat, ChatPair, PoliceTrafficControl, PoliceGuard }

    private AmbientMode mode;
    private CharacterController controller;
    private Animator animator;
    private float verticalVelocity;

    // Stroll state
    private Vector3[] waypoints;
    private int wpIndex;
    private float walkSpeed;
    private float pauseUntil;
    private float stalledFor;
    private float recoveryUntil;
    private int recoveryAttempts;
    private Vector3 recoveryDirection;

    // Pose / Chat state
    private Transform chatPartner;
    private float phaseOffset;
    private bool eatSeatedOnGround;
    private Vector3 guardLookPoint;
    private bool isPoliceOfficer;

    // Cached humanoid bones for natural LateUpdate poses
    private Transform hips, spine, chest, head;
    private Transform leftUpLeg, leftLeg, leftFoot;
    private Transform rightUpLeg, rightLeg, rightFoot;
    private Transform leftArm, leftForeArm, leftHand;
    private Transform rightArm, rightForeArm, rightHand;

    private void InitCommon()
    {
        controller = GetComponent<CharacterController>();
        animator = GetComponentInChildren<Animator>(true);
        if (animator != null)
        {
            animator.enabled = true;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }
        CacheBones();
    }

    internal void ConfigureStroll(Vector3[] loopPoints, float speed)
    {
        mode = AmbientMode.StrollLoop;
        waypoints = loopPoints;
        wpIndex = 1 % loopPoints.Length;
        walkSpeed = speed;
        InitCommon();
    }

    internal void ConfigureSitBench()
    {
        mode = AmbientMode.SitBench;
        phaseOffset = Random.Range(0f, 6.28f);
        InitCommon();
        if (controller != null) controller.enabled = false;
        CityCharacterAppearance.SetExpression(gameObject, CityFaceEmotion.Happy);
    }

    internal void ConfigurePicnicEat(bool onGround, Material snackMat)
    {
        mode = AmbientMode.PicnicEat;
        eatSeatedOnGround = onGround;
        phaseOffset = Random.Range(0f, 6.28f);
        InitCommon();
        if (controller != null) controller.enabled = false;
        CityCharacterAppearance.SetExpression(gameObject, CityFaceEmotion.Happy);

        // Attach a cute snack/drink cup prop in right hand!
        if (rightHand != null && snackMat != null)
        {
            GameObject cup = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cup.name = "PicnicCup";
            Destroy(cup.GetComponent<Collider>());
            cup.transform.SetParent(rightHand, false);
            cup.transform.localPosition = new Vector3(0f, 0.07f, 0.02f);
            cup.transform.localScale = new Vector3(0.07f, 0.08f, 0.07f);
            cup.GetComponent<Renderer>().sharedMaterial = snackMat;
        }
    }

    internal void ConfigureChat(Transform partner, float offset)
    {
        mode = AmbientMode.ChatPair;
        chatPartner = partner;
        phaseOffset = offset;
        InitCommon();
        CityCharacterAppearance.SetExpression(gameObject, CityFaceEmotion.Happy);
    }

    internal void ConfigurePoliceTrafficControl(Material batonGlowMat)
    {
        mode = AmbientMode.PoliceTrafficControl;
        isPoliceOfficer = true;
        phaseOffset = Random.Range(0f, 3.14f);
        InitCommon();

        // Glowing red police traffic-control baton in right hand!
        if (rightHand != null && batonGlowMat != null)
        {
            GameObject baton = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            baton.name = "TrafficBaton";
            Destroy(baton.GetComponent<Collider>());
            baton.transform.SetParent(rightHand, false);
            baton.transform.localPosition = new Vector3(0f, 0.16f, 0.02f);
            baton.transform.localScale = new Vector3(0.045f, 0.20f, 0.045f);
            baton.GetComponent<Renderer>().sharedMaterial = batonGlowMat;

            Light glow = baton.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.22f, 0.14f, 1f);
            glow.range = 4.5f;
            glow.intensity = 1.4f;
        }
    }

    internal void ConfigureGuard(Vector3 lookAtPoint, bool isPolice)
    {
        mode = AmbientMode.PoliceGuard;
        guardLookPoint = lookAtPoint;
        isPoliceOfficer = isPolice;
        phaseOffset = Random.Range(0f, 6.28f);
        InitCommon();
    }

    private void CacheBones()
    {
        if (animator != null && animator.isHuman)
        {
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            spine = animator.GetBoneTransform(HumanBodyBones.Spine);
            chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            head = animator.GetBoneTransform(HumanBodyBones.Head);
            leftUpLeg = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            leftLeg = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            rightUpLeg = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            rightLeg = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            leftArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            leftForeArm = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            rightArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            rightForeArm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (mode == AmbientMode.StrollLoop)
        {
            UpdateStroll(dt);
            return;
        }

        SetAnim(0f, dt);

        if (controller != null && controller.enabled)
        {
            verticalVelocity = controller.isGrounded ? -2f : verticalVelocity + Physics.gravity.y * dt;
            controller.Move(Vector3.up * (verticalVelocity * dt));
        }

        if (mode == AmbientMode.ChatPair && chatPartner != null)
        {
            Vector3 d = Vector3.ProjectOnPlane(chatPartner.position - transform.position, Vector3.up);
            if (d.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d.normalized, Vector3.up), 240f * dt);
        }
        else if (mode == AmbientMode.PoliceGuard)
        {
            Vector3 d = Vector3.ProjectOnPlane(guardLookPoint - transform.position, Vector3.up);
            if (d.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d.normalized, Vector3.up), 180f * dt);
        }
    }

    private void UpdateStroll(float dt)
    {
        if (waypoints == null || waypoints.Length < 2 || controller == null || !controller.enabled)
        {
            SetAnim(0f, dt);
            return;
        }

        if (Time.time < pauseUntil)
        {
            verticalVelocity = controller.isGrounded ? -2f : verticalVelocity + Physics.gravity.y * dt;
            controller.Move(Vector3.up * (verticalVelocity * dt));
            SetAnim(0f, dt);
            return;
        }

        Vector3 target = waypoints[wpIndex];
        Vector3 flat = Vector3.ProjectOnPlane(target - transform.position, Vector3.up);
        if (flat.sqrMagnitude <= 0.55f)
        {
            wpIndex = (wpIndex + 1) % waypoints.Length;
            pauseUntil = Time.time + Random.Range(1.0f, 2.2f);
            stalledFor = 0f;
            recoveryAttempts = 0;
            verticalVelocity = controller.isGrounded ? -2f : verticalVelocity + Physics.gravity.y * dt;
            controller.Move(Vector3.up * (verticalVelocity * dt));
            SetAnim(0f, dt);
            return;
        }

        Vector3 desiredDir = flat.normalized;
        Vector3 travelDir = Time.time < recoveryUntil ? recoveryDirection : desiredDir;
        transform.rotation = Quaternion.RotateTowards(
            transform.rotation, Quaternion.LookRotation(travelDir, Vector3.up), 320f * dt);

        float effectiveSpeed = Mathf.Clamp(walkSpeed, 1.35f, 1.75f);
        float facingAlignment = Vector3.Dot(transform.forward, travelDir);
        float moveFactor = Mathf.Clamp01((facingAlignment + 0.15f) / 1.15f);

        Vector3 prevPos = transform.position;
        verticalVelocity = controller.isGrounded ? -2f : verticalVelocity + Physics.gravity.y * dt;
        Vector3 horizVel = transform.forward * (effectiveSpeed * moveFactor);
        controller.Move(new Vector3(horizVel.x, verticalVelocity, horizVel.z) * dt);

        float moved = Vector3.ProjectOnPlane(transform.position - prevPos, Vector3.up).magnitude;
        float actualSpeed = moved / dt;

        // Smooth obstacle/stall recovery so NPCs never walk in place against benches, curbs, or Player
        if (moveFactor > 0.5f && actualSpeed < effectiveSpeed * 0.22f)
        {
            stalledFor += dt;
            if (stalledFor >= 0.55f)
            {
                stalledFor = 0f;
                recoveryAttempts++;
                float sideSign = (recoveryAttempts % 2 == 0) ? -1f : 1f;
                Vector3 side = Vector3.Cross(Vector3.up, desiredDir) * sideSign;
                recoveryDirection = (side * 0.85f + desiredDir * 0.35f).normalized;
                recoveryUntil = Time.time + 0.95f;
                if (recoveryAttempts >= 3)
                {
                    recoveryAttempts = 0;
                    recoveryUntil = 0f;
                    wpIndex = (wpIndex + 1) % waypoints.Length;
                }
            }
        }
        else
        {
            stalledFor = 0f;
            recoveryAttempts = 0;
        }

        // Drive pure 1.0 Walk clip when moving so arms & legs swing naturally (no stiff half-idle blend!)
        bool isWalking = actualSpeed > 0.14f;
        if (animator != null)
            animator.speed = isWalking ? Mathf.Clamp(actualSpeed / 1.50f, 0.82f, 1.12f) : 1f;
        SetAnim(isWalking ? 1f : 0f, dt);
    }

    private void LateUpdate()
    {
        if (hips == null || mode == AmbientMode.StrollLoop) return;

        Vector3 fwd = transform.forward;
        Vector3 right = transform.right;

        switch (mode)
        {
            case AmbientMode.SitBench:
                ApplySeatedPose(dropHeight: 0.36f, onGround: false);
                if (head != null)
                {
                    float look = Mathf.Sin(Time.time * 0.75f + phaseOffset) * 18f;
                    head.rotation = Quaternion.AngleAxis(look, Vector3.up) * head.rotation;
                }
                break;

            case AmbientMode.PicnicEat:
                ApplySeatedPose(dropHeight: eatSeatedOnGround ? 0.58f : 0.36f, onGround: eatSeatedOnGround);
                // Animated eating / sipping motion with right hand holding cup/snack!
                float sipCycle = Mathf.Clamp01(Mathf.Sin(Time.time * 1.4f + phaseOffset) * 1.6f - 0.35f);
                Vector3 restHand = hips.position + right * 0.22f + fwd * 0.30f + Vector3.up * 0.16f;
                Vector3 mouthTarget = hips.position + right * 0.06f + fwd * 0.22f + Vector3.up * 0.52f;
                Vector3 handPos = Vector3.Lerp(restHand, mouthTarget, sipCycle);
                Vector3 rElbow = hips.position + right * 0.32f + fwd * 0.14f + Vector3.up * 0.22f;
                PoseTwoBone(rightArm, rightForeArm, rightHand, rElbow, handPos);
                if (head != null)
                {
                    float nod = Mathf.Sin(Time.time * 2.8f + phaseOffset) * 5f;
                    head.rotation = Quaternion.AngleAxis(nod, right) * head.rotation;
                }
                break;

            case AmbientMode.ChatPair:
                // Relaxed natural conversation stance: keep Animator's organic idle arms & add subtle friendly head nods
                if (head != null)
                {
                    float speak = Mathf.Sin(Time.time * 1.3f + phaseOffset);
                    float nod = Mathf.Sin(Time.time * 2.8f + phaseOffset) * (speak <= 0.1f ? 6.5f : 3.5f);
                    float glance = Mathf.Sin(Time.time * 0.9f + phaseOffset) * 5.0f;
                    head.rotation = Quaternion.AngleAxis(glance, Vector3.up) * Quaternion.AngleAxis(nod, right) * head.rotation;
                }
                break;

            case AmbientMode.PoliceTrafficControl:
                // Police officer holding & waving glowing red traffic baton to direct vehicles!
                Vector3 origin = transform.position;
                float swing = Mathf.Sin(Time.time * 2.8f + phaseOffset);
                Vector3 batonElbow = origin + right * 0.36f + Vector3.up * 1.24f + fwd * 0.14f;
                Vector3 batonHand = origin + right * (0.28f + swing * 0.24f) + Vector3.up * (1.52f + Mathf.Abs(swing) * 0.10f) + fwd * 0.30f;
                PoseTwoBone(rightArm, rightForeArm, rightHand, batonElbow, batonHand);

                // Left hand gesturing "slow / stop" forward
                PoseTwoBone(leftArm, leftForeArm, leftHand,
                    origin - right * 0.30f + Vector3.up * 1.10f + fwd * 0.12f,
                    origin - right * 0.20f + Vector3.up * 1.18f + fwd * 0.38f);
                break;

            case AmbientMode.PoliceGuard:
                Vector3 gOrigin = transform.position;
                if (isPoliceOfficer)
                {
                    // Calm vigilant stance with hands near utility belt/radio
                    PoseTwoBone(leftArm, leftForeArm, leftHand,
                        gOrigin - right * 0.32f + Vector3.up * 1.04f - fwd * 0.02f,
                        gOrigin - right * 0.18f + Vector3.up * 0.96f + fwd * 0.14f);
                    PoseTwoBone(rightArm, rightForeArm, rightHand,
                        gOrigin + right * 0.32f + Vector3.up * 1.04f - fwd * 0.02f,
                        gOrigin + right * 0.18f + Vector3.up * 0.96f + fwd * 0.14f);
                }
                if (head != null)
                {
                    float scan = Mathf.Sin(Time.time * 0.85f + phaseOffset) * 16f;
                    head.rotation = Quaternion.AngleAxis(scan, Vector3.up) * head.rotation;
                }
                break;
        }
    }

    private void ApplySeatedPose(float dropHeight, bool onGround)
    {
        hips.position -= Vector3.up * dropHeight;
        Vector3 hp = hips.position;
        Vector3 fwd = transform.forward;
        Vector3 right = transform.right;

        if (onGround)
        {
            // Seated comfortably on picnic blanket with legs angled forward
            PoseTwoBone(leftUpLeg, leftLeg, leftFoot,
                hp + fwd * 0.38f - right * 0.22f + Vector3.up * 0.04f,
                hp + fwd * 0.68f - right * 0.14f - Vector3.up * 0.06f);
            PoseTwoBone(rightUpLeg, rightLeg, rightFoot,
                hp + fwd * 0.38f + right * 0.22f + Vector3.up * 0.04f,
                hp + fwd * 0.68f + right * 0.14f - Vector3.up * 0.06f);
        }
        else
        {
            // Seated upright on park bench with knees bent cleanly at 90 degrees
            PoseTwoBone(leftUpLeg, leftLeg, leftFoot,
                hp + fwd * 0.42f - right * 0.14f - Vector3.up * 0.02f,
                hp + fwd * 0.44f - right * 0.14f - Vector3.up * 0.44f);
            PoseTwoBone(rightUpLeg, rightLeg, rightFoot,
                hp + fwd * 0.42f + right * 0.14f - Vector3.up * 0.02f,
                hp + fwd * 0.44f + right * 0.14f - Vector3.up * 0.44f);
        }

        // Rest hands relaxed on thighs/lap
        PoseTwoBone(leftArm, leftForeArm, leftHand,
            hp - right * 0.26f + Vector3.up * 0.22f + fwd * 0.08f,
            hp - right * 0.16f + Vector3.up * 0.08f + fwd * 0.32f);
        PoseTwoBone(rightArm, rightForeArm, rightHand,
            hp + right * 0.26f + Vector3.up * 0.22f + fwd * 0.08f,
            hp + right * 0.16f + Vector3.up * 0.08f + fwd * 0.32f);
    }

    private void SetAnim(float forward, float dt)
    {
        if (animator == null) return;
        animator.SetFloat("Hor", 0f, 0.12f, dt);
        animator.SetFloat("Vert", forward, 0.12f, dt);
        animator.SetFloat("State", 0f, 0.12f, dt);
        animator.SetBool("IsJump", false);
    }

    private static void PoseTwoBone(Transform upper, Transform mid, Transform end, Vector3 midTarget, Vector3 endTarget)
    {
        if (upper == null || mid == null) return;
        Vector3 curUpper = mid.position - upper.position;
        Vector3 wantUpper = midTarget - upper.position;
        if (curUpper.sqrMagnitude > 0.0001f && wantUpper.sqrMagnitude > 0.0001f)
            upper.rotation = Quaternion.FromToRotation(curUpper.normalized, wantUpper.normalized) * upper.rotation;

        if (end == null) return;
        Vector3 curMid = end.position - mid.position;
        Vector3 wantMid = endTarget - mid.position;
        if (curMid.sqrMagnitude > 0.0001f && wantMid.sqrMagnitude > 0.0001f)
            mid.rotation = Quaternion.FromToRotation(curMid.normalized, wantMid.normalized) * mid.rotation;
    }
}
