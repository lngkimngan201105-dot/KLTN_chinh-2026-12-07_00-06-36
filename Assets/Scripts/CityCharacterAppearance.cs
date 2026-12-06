using System.Collections.Generic;
using UnityEngine;

public enum CityFaceEmotion
{
    Usual,
    Happy,
    Distressed
}

[DisallowMultipleComponent]
public sealed class CityFaceExpression : MonoBehaviour
{
    private SkinnedMeshRenderer faceRenderer;
    private Mesh usualMesh;
    private Mesh happyMesh;
    private Mesh distressedMesh;

    private CityFaceEmotion defaultEmotion = CityFaceEmotion.Usual;
    private CityFaceEmotion currentEmotion = CityFaceEmotion.Usual;
    private float overrideUntil;
    private float nextAmbientBlink;
    private bool lockEmotion;

    internal void Configure(
        SkinnedMeshRenderer renderer,
        Mesh usual,
        Mesh happy,
        Mesh distressed,
        CityFaceEmotion initialEmotion)
    {
        faceRenderer = renderer;
        usualMesh = usual;
        happyMesh = happy;
        distressedMesh = distressed;
        defaultEmotion = initialEmotion;
        lockEmotion = false;
        overrideUntil = 0f;
        nextAmbientBlink = Time.time + Random.Range(3f, 8f);
        ApplyMesh(initialEmotion);
    }

    public void SetEmotion(CityFaceEmotion emotion, float holdSeconds = 0f)
    {
        if (holdSeconds > 0f)
        {
            lockEmotion = false;
            overrideUntil = Time.time + holdSeconds;
        }
        else
        {
            lockEmotion = true;
            overrideUntil = 0f;
        }

        ApplyMesh(emotion);
    }

    public void ReleaseEmotion()
    {
        lockEmotion = false;
        overrideUntil = 0f;
        ApplyMesh(defaultEmotion);
    }

    private void Update()
    {
        if (faceRenderer == null || lockEmotion) return;

        if (overrideUntil > 0f)
        {
            if (Time.time >= overrideUntil)
            {
                overrideUntil = 0f;
                ApplyMesh(defaultEmotion);
            }
            return;
        }

        // Subtle lively ambient expression shifts between Usual and Happy while walking the city
        if (Time.time >= nextAmbientBlink)
        {
            nextAmbientBlink = Time.time + Random.Range(4.5f, 10f);
            CityFaceEmotion next = currentEmotion == CityFaceEmotion.Happy
                ? CityFaceEmotion.Usual
                : CityFaceEmotion.Happy;
            ApplyMesh(next);
        }
    }

    private void ApplyMesh(CityFaceEmotion emotion)
    {
        currentEmotion = emotion;
        if (faceRenderer == null) return;

        Mesh target = usualMesh;
        switch (emotion)
        {
            case CityFaceEmotion.Happy:
                target = happyMesh != null ? happyMesh : usualMesh;
                break;
            case CityFaceEmotion.Distressed:
                target = distressedMesh != null ? distressedMesh : usualMesh;
                break;
        }

        if (target != null)
        {
            faceRenderer.sharedMesh = target;
            faceRenderer.localBounds = target.bounds;
            faceRenderer.enabled = true;
        }
    }
}

public static class CityCharacterAppearance
{
    private const string MeshRoot = "Assets/ithappy/Creative_Characters_FREE/Meshes/";
    private const string MatRoot = "Assets/ithappy/Creative_Characters_FREE/Materials/";

    private readonly struct OutfitPreset
    {
        public readonly string Hair;
        public readonly string Hat;
        public readonly string Glasses;
        public readonly string Mustache;
        public readonly string Accessory;
        public readonly string Top;
        public readonly string Pants;
        public readonly string Shoes;
        public readonly string Gloves;
        public readonly CityFaceEmotion DefaultEmotion;

        public OutfitPreset(
            string hair, string hat, string glasses, string mustache, string accessory,
            string top, string pants, string shoes, string gloves, CityFaceEmotion emotion)
        {
            Hair = hair;
            Hat = hat;
            Glasses = glasses;
            Mustache = mustache;
            Accessory = accessory;
            Top = top;
            Pants = pants;
            Shoes = shoes;
            Gloves = gloves;
            DefaultEmotion = emotion;
        }
    }

    // Rescue Volunteer uniform for Player (matches Community Rescue volunteer role!)
    private static readonly OutfitPreset PlayerVolunteerPreset = new OutfitPreset(
        hair: null,
        hat: "Hat Single/Hat_Single_013.fbx",
        glasses: null,
        mustache: null,
        accessory: null,
        top: "Outwear/Outwear_050.fbx",
        pants: "Pants/Pants_010.fbx",
        shoes: "Shoes/Shoe_Sneakers_009.fbx",
        gloves: "Gloves/Gloves_006.fbx",
        emotion: CityFaceEmotion.Usual);

    // 12 completely distinct everyday citizen styles (ZERO repetitive clown/mouse suits!)
    private static readonly OutfitPreset[] CitizenPresets =
    {
        // 1. Sporty youth with sunglasses & AirPods
        new OutfitPreset("Hairstyle/Hairstyle_Male_001.fbx", null, "Glasses/Glasses_004.fbx", null, "Face Accessories/Headphones_002.fbx",
            "Outfit/Outfit_010.fbx", "Pants/Pants_009.fbx", "Shoes/Shoe_Sneakers_009.fbx", null, CityFaceEmotion.Happy),
        // 2. Office worker with red glasses & jacket
        new OutfitPreset("Hairstyle/Hairstyle_Male_005.fbx", null, "Glasses/Glasses_006.fbx", null, null,
            "Outwear/Outwear_004.fbx", "Pants/Pants_009.fbx", "Shoes/Shoe_Sneakers_009.fbx", null, CityFaceEmotion.Usual),
        // 3. Friendly elder with sunhat, mustache & striped sweater
        new OutfitPreset("Hairstyle Single/Hairstyle_Male_Single_006.fbx", "Hat/Hat_010.fbx", null, "Face Accessories/Mustache_011.fbx", null,
            "Outwear/Outwear_043.fbx", "Pants/Pants_010.fbx", "Shoes/Shoe_Slippers_005.fbx", null, CityFaceEmotion.Happy),
        // 4. Jogger in orange hoodie & shorts
        new OutfitPreset("Hairstyle/Hairstyle_Male_001.fbx", null, null, null, "Face Accessories/Headphones_002.fbx",
            "Outwear/Outwear_050.fbx", "Shorts/Shorts_003.fbx", "Shoes/Shoe_Sneakers_009.fbx", null, CityFaceEmotion.Happy),
        // 5. Motorbike commuter with helmet & gloves
        new OutfitPreset(null, "Hat Single/Hat_Single_008.fbx", null, null, null,
            "Outwear/Outwear_004.fbx", "Pants/Pants_009.fbx", "Shoes/Shoe_Sneakers_009.fbx", "Gloves/Gloves_006.fbx", CityFaceEmotion.Usual),
        // 6. Park gardener with sunhat, mustache, green gloves & red boots
        new OutfitPreset(null, "Hat/Hat_010.fbx", null, "Face Accessories/Mustache_003.fbx", null,
            "Outfit/Outfit_010.fbx", "Pants/Pants_010.fbx", "Socks/Socks_008.fbx", "Gloves/Gloves_014.fbx", CityFaceEmotion.Happy),
        // 7. Student with red glasses, striped sweater & sandals
        new OutfitPreset("Hairstyle/Hairstyle_Male_005.fbx", null, "Glasses/Glasses_006.fbx", null, null,
            "Outwear/Outwear_043.fbx", "Shorts/Shorts_003.fbx", "Shoes/Shoe_Slippers_005.fbx", null, CityFaceEmotion.Happy),
        // 8. Relaxed stroller with sunglasses, orange hoodie & blue slippers
        new OutfitPreset("Hairstyle Single/Hairstyle_Male_Single_006.fbx", null, "Glasses/Glasses_004.fbx", null, null,
            "Outwear/Outwear_050.fbx", "Pants/Pants_009.fbx", "Shoes/Shoe_Slippers_002.fbx", null, CityFaceEmotion.Usual),
        // 9. Neighborhood resident with mustache, blue T-shirt & cargo pants
        new OutfitPreset("Hairstyle/Hairstyle_Male_001.fbx", null, null, "Face Accessories/Mustache_003.fbx", null,
            "Outfit/Outfit_010.fbx", "Pants/Pants_010.fbx", "Shoes/Shoe_Sneakers_009.fbx", null, CityFaceEmotion.Happy),
        // 10. Playful youth with bunny hat & striped sweater
        new OutfitPreset(null, "Hat Single/Hat_Single_016.fbx", null, null, null,
            "Outwear/Outwear_043.fbx", "Pants/Pants_009.fbx", "Shoes/Shoe_Sneakers_009.fbx", null, CityFaceEmotion.Happy),
        // 11. Casual walker with AirPods, jacket & shorts
        new OutfitPreset("Hairstyle/Hairstyle_Male_005.fbx", null, null, null, "Face Accessories/Headphones_002.fbx",
            "Outwear/Outwear_004.fbx", "Shorts/Shorts_003.fbx", "Shoes/Shoe_Slippers_005.fbx", null, CityFaceEmotion.Usual),
        // 12. Stylish gentleman with glasses, mustache & orange hoodie
        new OutfitPreset("Hairstyle Single/Hairstyle_Male_Single_006.fbx", null, "Glasses/Glasses_004.fbx", "Face Accessories/Mustache_011.fbx", null,
            "Outwear/Outwear_050.fbx", "Pants/Pants_010.fbx", "Shoes/Shoe_Sneakers_009.fbx", "Gloves/Gloves_014.fbx", CityFaceEmotion.Happy)
    };

    private static readonly OutfitPreset LostChildPreset = new OutfitPreset(
        hair: null,
        hat: "Hat Single/Hat_Single_016.fbx",
        glasses: null,
        mustache: null,
        accessory: null,
        top: "Outwear/Outwear_043.fbx",
        pants: "Shorts/Shorts_003.fbx",
        shoes: "Shoes/Shoe_Sneakers_009.fbx",
        gloves: null,
        emotion: CityFaceEmotion.Distressed);

    private static readonly OutfitPreset[] PolicePresets =
    {
        new OutfitPreset(null, "Hat Single/Hat_Single_013.fbx", "Glasses/Glasses_004.fbx", null, null,
            "Outwear/Outwear_004.fbx", "Pants/Pants_009.fbx", "Shoes/Shoe_Sneakers_009.fbx", "Gloves/Gloves_006.fbx", CityFaceEmotion.Usual),
        new OutfitPreset(null, "Hat Single/Hat_Single_013.fbx", null, "Face Accessories/Mustache_003.fbx", null,
            "Outwear/Outwear_004.fbx", "Pants/Pants_009.fbx", "Shoes/Shoe_Sneakers_009.fbx", "Gloves/Gloves_006.fbx", CityFaceEmotion.Usual),
        new OutfitPreset(null, "Hat Single/Hat_Single_013.fbx", "Glasses/Glasses_006.fbx", null, null,
            "Outwear/Outwear_004.fbx", "Pants/Pants_009.fbx", "Shoes/Shoe_Sneakers_009.fbx", "Gloves/Gloves_006.fbx", CityFaceEmotion.Usual),
    };

    private static Material policeNavyMat;
    private static Material policeAccentMat;

    private static readonly Dictionary<string, Mesh> MeshCache = new Dictionary<string, Mesh>();
    private static Material mainColorMat;
    private static Material glassMat;

    public static void ApplyToAll(GameObject player, CityPedestrianNPC[] pedestrians)
    {
        if (player != null)
        {
            ApplyPreset(player, PlayerVolunteerPreset);
        }

        if (pedestrians == null) return;
        int citizenIndex = 0;
        for (int i = 0; i < pedestrians.Length; i++)
        {
            if (pedestrians[i] == null || pedestrians[i].gameObject == player) continue;
            ApplyPreset(pedestrians[i].gameObject, CitizenPresets[citizenIndex % CitizenPresets.Length]);
            citizenIndex++;
        }
    }

    public static void ApplyLostChildLook(GameObject child)
    {
        if (child == null) return;
        ApplyPreset(child, LostChildPreset);
        SetExpression(child, CityFaceEmotion.Distressed);
    }

    public static void ApplyPoliceOfficerLook(GameObject officer, int variant)
    {
        if (officer == null) return;
        ApplyPreset(officer, PolicePresets[Mathf.Abs(variant) % PolicePresets.Length]);

        EnsurePoliceMaterials();
        // Tint jacket & trousers dark police navy blue so officers stand out unmistakably!
        SkinnedMeshRenderer[] smrs = officer.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        for (int i = 0; i < smrs.Length; i++)
        {
            SkinnedMeshRenderer r = smrs[i];
            if (r == null) continue;
            string n = r.name;
            if (n == "Slot_Top" || n == "Slot_Pants" || n == "Slot_Hat")
            {
                if (policeNavyMat != null) r.sharedMaterial = policeNavyMat;
            }
        }

        // Attach a clean high-visibility reflective vest band + golden chest badge on chest bone
        Animator anim = officer.GetComponentInChildren<Animator>(true);
        Transform chest = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Chest) : null;
        if (chest != null && chest.Find("PoliceBadge") == null && policeAccentMat != null)
        {
            GameObject badge = GameObject.CreatePrimitive(PrimitiveType.Cube);
            badge.name = "PoliceBadge";
            Object.Destroy(badge.GetComponent<Collider>());
            badge.transform.SetParent(chest, false);
            badge.transform.localPosition = new Vector3(0.08f, 0.08f, 0.14f);
            badge.transform.localScale = new Vector3(0.06f, 0.06f, 0.02f);
            badge.GetComponent<Renderer>().sharedMaterial = policeAccentMat;
        }
    }

    private static void EnsurePoliceMaterials()
    {
        if (policeNavyMat == null)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            policeNavyMat = new Material(lit) { name = "PoliceUniformNavy" };
            Color navy = new Color(0.09f, 0.15f, 0.30f, 1f);
            policeNavyMat.color = navy;
            if (policeNavyMat.HasProperty("_BaseColor")) policeNavyMat.SetColor("_BaseColor", navy);
            if (policeNavyMat.HasProperty("_Smoothness")) policeNavyMat.SetFloat("_Smoothness", 0.15f);
        }

        if (policeAccentMat == null)
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            policeAccentMat = new Material(unlit) { name = "PoliceGoldBadge" };
            Color gold = new Color(1.0f, 0.84f, 0.18f, 1f);
            policeAccentMat.color = gold;
            if (policeAccentMat.HasProperty("_BaseColor")) policeAccentMat.SetColor("_BaseColor", gold);
        }
    }

    public static void RestoreCitizenLook(GameObject npc, int seedIndex)
    {
        if (npc == null) return;
        ApplyPreset(npc, CitizenPresets[Mathf.Abs(seedIndex) % CitizenPresets.Length]);
    }

    public static void SetExpression(GameObject character, CityFaceEmotion emotion, float holdSeconds = 0f)
    {
        if (character == null) return;
        CityFaceExpression face = character.GetComponent<CityFaceExpression>();
        if (face != null) face.SetEmotion(emotion, holdSeconds);
    }

    public static void ReleaseExpression(GameObject character)
    {
        if (character == null) return;
        CityFaceExpression face = character.GetComponent<CityFaceExpression>();
        if (face != null) face.ReleaseEmotion();
    }

    private static void ApplyPreset(GameObject character, OutfitPreset preset)
    {
        EnsureMaterials();
        Mesh bodyMesh = LoadMesh("Body/Body_010.fbx");
        Mesh usualFace = LoadMesh("Faces/Male_emotion_usual_001.fbx");
        Mesh happyFace = LoadMesh("Faces/Male_emotion_happy_002.fbx");
        Mesh angryFace = LoadMesh("Faces/Male_emotion_angry_003.fbx");

        // If running in a standalone build without Editor AssetDatabase, keep existing meshes and only attach face controller if possible
        if (bodyMesh == null && usualFace == null) return;

        SkinnedMeshRenderer faceRenderer = null;
        SkinnedMeshRenderer[] renderers = character.GetComponentsInChildren<SkinnedMeshRenderer>(true);

        foreach (SkinnedMeshRenderer smr in renderers)
        {
            string n = smr.name;
            if (n.StartsWith("Body"))
            {
                AssignSlot(smr, bodyMesh, false);
            }
            else if (n.StartsWith("Face"))
            {
                faceRenderer = smr;
                AssignSlot(smr, usualFace, false);
            }
            else if (n.StartsWith("Hairstyle"))
            {
                AssignSlot(smr, LoadMesh(preset.Hair), false);
            }
            else if (n.StartsWith("Hat"))
            {
                AssignSlot(smr, LoadMesh(preset.Hat), false);
            }
            else if (n.StartsWith("Glasses"))
            {
                AssignSlot(smr, LoadMesh(preset.Glasses), true);
            }
            else if (n.StartsWith("Mustache"))
            {
                AssignSlot(smr, LoadMesh(preset.Mustache), false);
            }
            else if (n.StartsWith("Accessories"))
            {
                AssignSlot(smr, LoadMesh(preset.Accessory), false);
            }
            else if (n.StartsWith("Outerwear") || n.StartsWith("TShirt"))
            {
                AssignSlot(smr, LoadMesh(preset.Top), false);
            }
            else if (n.StartsWith("Pants"))
            {
                AssignSlot(smr, LoadMesh(preset.Pants), false);
            }
            else if (n.StartsWith("Shoes"))
            {
                AssignSlot(smr, LoadMesh(preset.Shoes), false);
            }
            else if (n.StartsWith("Gloves"))
            {
                AssignSlot(smr, LoadMesh(preset.Gloves), false);
            }
            else if (n.StartsWith("FullBody"))
            {
                AssignSlot(smr, null, false);
            }
        }

        if (faceRenderer != null)
        {
            CityFaceExpression expr = character.GetComponent<CityFaceExpression>();
            if (expr == null) expr = character.AddComponent<CityFaceExpression>();
            expr.Configure(faceRenderer, usualFace, happyFace, angryFace, preset.DefaultEmotion);
        }
    }

    private static void AssignSlot(SkinnedMeshRenderer smr, Mesh mesh, bool isGlasses)
    {
        if (smr == null) return;
        if (mesh == null)
        {
            smr.sharedMesh = null;
            smr.enabled = false;
            return;
        }

        smr.sharedMesh = mesh;
        smr.localBounds = mesh.bounds;
        smr.enabled = true;

        if (mainColorMat != null)
        {
            if (isGlasses && mesh.subMeshCount >= 2 && glassMat != null)
            {
                smr.sharedMaterials = new[] { mainColorMat, glassMat };
            }
            else if (mesh.subMeshCount > 1)
            {
                Material[] mats = new Material[mesh.subMeshCount];
                for (int i = 0; i < mats.Length; i++) mats[i] = mainColorMat;
                smr.sharedMaterials = mats;
            }
            else
            {
                smr.sharedMaterial = mainColorMat;
            }
        }
    }

    private static void EnsureMaterials()
    {
#if UNITY_EDITOR
        if (mainColorMat == null)
            mainColorMat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(MatRoot + "Color.mat");
        if (glassMat == null)
            glassMat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(MatRoot + "Glass.mat");
#endif
    }

    private static Mesh LoadMesh(string relativeFbxPath)
    {
        if (string.IsNullOrEmpty(relativeFbxPath)) return null;
        if (MeshCache.TryGetValue(relativeFbxPath, out Mesh cached)) return cached;

        Mesh found = null;
#if UNITY_EDITOR
        Object[] assets = UnityEditor.AssetDatabase.LoadAllAssetsAtPath(MeshRoot + relativeFbxPath);
        if (assets != null)
        {
            foreach (Object obj in assets)
            {
                if (obj is Mesh m)
                {
                    found = m;
                    break;
                }
            }
        }
#endif
        MeshCache[relativeFbxPath] = found;
        return found;
    }
}
