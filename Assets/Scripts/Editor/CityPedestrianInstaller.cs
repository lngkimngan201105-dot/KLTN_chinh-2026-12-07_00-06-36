#if UNITY_EDITOR
using System.Linq;
using ithappy.Creative_Characters_FREE.CharacterCustomizationTool.Editor;
using ithappy.Creative_Characters_FREE.CharacterCustomizationTool.Editor.Character;
using ithappy.Creative_Characters_FREE.CharacterCustomizationTool.Editor.MaterialManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class CityPedestrianInstaller
{
    private const string ScenePath = "Assets/Scenes/NewMap.unity";
    private const string CharacterPrefabPath =
        "Assets/ithappy/Creative_Characters_FREE/Meshes/Base_Mesh.fbx";
    private const string AnimatorControllerPath =
        "Assets/ithappy/Creative_Characters_FREE/Animations/Animation_Controllers/Character_Movement.controller";
    private const string ContainerName = "NPC_Pedestrians";
    // Prevents re-randomizing outfits every time Unity reloads scripts.
    private const string AppearanceMarkerName = "Dressed_With_Creative_Characters_v2";

    private static readonly Vector3[][] Routes =
    {
        new[] { new Vector3(-16f, 1.05f, -48f), new Vector3(-16f, 1.05f, 48f) },
        new[] { new Vector3(5f, 1.05f, -48f), new Vector3(5f, 1.05f, 48f) },
        new[] { new Vector3(-48f, 1.05f, -27f), new Vector3(48f, 1.05f, -27f) },
        new[] { new Vector3(-48f, 1.05f, 40f), new Vector3(48f, 1.05f, 40f) },
        new[] { new Vector3(-42f, 1.05f, -55f), new Vector3(42f, 1.05f, -55f) },
        new[] { new Vector3(-42f, 1.05f, 56f), new Vector3(42f, 1.05f, 56f) }
    };

    static CityPedestrianInstaller()
    {
        EditorApplication.delayCall += InstallIntoOpenScene;
        EditorSceneManager.sceneOpened += OnSceneOpened;
    }

    [MenuItem("Tools/City NPC/Install Pedestrians In NewMap")]
    public static void InstallIntoOpenScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            return;
        }

        Install(SceneManager.GetActiveScene());
    }

    // Entry point used by Unity batch mode so the NPCs are physically saved
    // into NewMap even when the Editor is not currently open.
    public static void InstallIntoNewMapBatch()
    {
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Install(scene);
    }

    [MenuItem("Tools/City NPC/Reinstall Pedestrians In NewMap")]
    public static void Reinstall()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        GameObject existing = GameObject.Find(ContainerName);
        if (existing != null)
        {
            Object.DestroyImmediate(existing);
        }

        Install(scene);
    }

    private static void OnSceneOpened(Scene scene, OpenSceneMode mode)
    {
        Install(scene);
    }

    private static void Install(Scene scene)
    {
        if (!scene.IsValid() || scene.path != ScenePath)
        {
            return;
        }

        GameObject existing = GameObject.Find(ContainerName);
        if (existing != null)
        {
            if (existing.transform.Find(AppearanceMarkerName) != null)
            {
                return;
            }

            Object.DestroyImmediate(existing);
        }

        GameObject characterPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterPrefabPath);
        if (characterPrefab == null)
        {
            Debug.LogError("Cannot install city NPCs: Base_Mesh.fbx was not found.");
            return;
        }

        GameObject container = new GameObject(ContainerName);
        SceneManager.MoveGameObjectToScene(container, scene);
        GameObject appearanceMarker = new GameObject(AppearanceMarkerName);
        appearanceMarker.transform.SetParent(container.transform, false);

        SlotLibrary slotLibrary = SlotLibraryLoader.LoadSlotLibrary();
        Material mainMaterial = new MaterialProvider().MainColor;
        RuntimeAnimatorController animatorController =
            AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(AnimatorControllerPath);

        const int pedestrianCount = 12;
        for (int index = 0; index < pedestrianCount; index++)
        {
            int routeIndex = index % Routes.Length;
            Vector3[] route = Routes[routeIndex];
            float routeRatio = ((index / Routes.Length) + 1f) / 3f;
            Vector3 spawnPosition = Vector3.Lerp(route[0], route[1], routeRatio);

            GameObject pedestrian = PrefabUtility.InstantiatePrefab(characterPrefab, scene) as GameObject;
            if (pedestrian == null)
            {
                continue;
            }

            pedestrian.name = "Pedestrian_" + (index + 1).ToString("00");
            pedestrian.transform.SetParent(container.transform, true);
            pedestrian.transform.position = spawnPosition;
            pedestrian.transform.rotation = Quaternion.LookRotation(route[1] - route[0], Vector3.up);

            ApplyRandomAppearance(pedestrian, slotLibrary, mainMaterial, index);
            Animator animator = pedestrian.GetComponent<Animator>();
            if (animator != null)
            {
                animator.runtimeAnimatorController = animatorController;
                animator.applyRootMotion = false;
            }

            CityPedestrianNPC controller = pedestrian.AddComponent<CityPedestrianNPC>();
            controller.Configure(route, 0.9f + (index % 4) * 0.12f, index * 0.35f);
            EditorUtility.SetDirty(controller);
            EditorUtility.SetDirty(pedestrian);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("Installed 12 Creative Characters pedestrians into NewMap.");
    }

    private static void ApplyRandomAppearance(
        GameObject pedestrian,
        SlotLibrary slotLibrary,
        Material mainMaterial,
        int pedestrianIndex)
    {
        Random.State previousRandomState = Random.state;
        Random.InitState(20261116 + pedestrianIndex * 7919);

        CustomizableCharacter appearance = new CustomizableCharacter(slotLibrary);
        for (int attempt = 0; attempt < 24; attempt++)
        {
            appearance.Randomize();
            if (HasCompleteClothing(appearance))
            {
                break;
            }
        }

        foreach (SlotBase slot in appearance.Slots.Where(slot => slot.IsEnabled))
        {
            foreach ((SlotType type, Mesh mesh) in slot.Meshes)
            {
                SkinnedMeshRenderer renderer = pedestrian
                    .GetComponentsInChildren<SkinnedMeshRenderer>(true)
                    .FirstOrDefault(candidate => candidate.name.StartsWith(type.ToString()));
                if (renderer == null)
                {
                    continue;
                }

                renderer.sharedMesh = mesh;
                renderer.sharedMaterial = mainMaterial;
                renderer.localBounds = mesh.bounds;
            }
        }

        Random.state = previousRandomState;
    }

    private static bool HasCompleteClothing(CustomizableCharacter appearance)
    {
        bool fullBody = appearance.Slots.Any(slot =>
            slot.IsEnabled && slot.Type == SlotType.FullBody);
        bool upperBody = appearance.Slots.Any(slot =>
            slot.IsEnabled && (slot.Type == SlotType.TShirt || slot.Type == SlotType.Outerwear));
        bool lowerBody = appearance.Slots.Any(slot =>
            slot.IsEnabled && slot.Type == SlotType.Pants);
        bool shoes = appearance.Slots.Any(slot =>
            slot.IsEnabled && slot.Type == SlotType.Shoes);

        return fullBody || (upperBody && lowerBody && shoes);
    }
}
#endif
