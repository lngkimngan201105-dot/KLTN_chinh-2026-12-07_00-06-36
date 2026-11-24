using System;
using System.Text;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class BuildingFireSystem : MonoBehaviour
{
    [Serializable]
    private sealed class Site
    {
        public int id;
        public Transform building;
        public Vector3 fireOffset;
        public Vector3 labelOffset;
    }

    [SerializeField] private Camera mainCamera;
    [SerializeField] private GameObject fireAndSmokePrefab;
    [SerializeField, Min(0.1f)] private float intervalSeconds = 20f;
    [SerializeField, Min(0.1f)] private float effectScale = 2.4f;
    [SerializeField] private Site[] sites;

    private BuildingFireSchedule schedule;
    private GameObject[] effects;
    private Transform effectsRoot;
    private double startedAt;
    private double alertUntil;
    private int latestIncident;
    private string activeBuildings;
    private GUIStyle titleStyle;
    private GUIStyle markerStyle;

    private void OnEnable()
    {
        if (mainCamera == null || fireAndSmokePrefab == null || sites == null || sites.Length != 3
            || !ValidSites())
        {
            Debug.LogError("Building fires require a camera, a fire prefab and three distinct sites ordered by ID.", this);
            enabled = false;
            return;
        }

        schedule = new BuildingFireSchedule(sites.Length, Mathf.Max(0.1f, intervalSeconds));
        effects = new GameObject[sites.Length];
        effectsRoot = new GameObject("Active building fires").transform;
        effectsRoot.SetParent(transform, false);
        startedAt = Time.timeAsDouble;
        alertUntil = 0.0;
        latestIncident = 0;
        UpdateActiveBuildings();
    }

    private bool ValidSites()
    {
        for (int index = 0; index < sites.Length; index++)
        {
            Site site = sites[index];
            if (site == null || site.id != index + 1 || site.building == null) return false;
            for (int previous = 0; previous < index; previous++)
            {
                if (sites[previous].building == site.building) return false;
            }
        }

        return true;
    }

    private void Update()
    {
        double elapsed = Time.timeAsDouble - startedAt;
        while (schedule.TryIgnite(elapsed, ChooseSite, out int id))
        {
            Site site = sites[id - 1];
            GameObject effect = Instantiate(fireAndSmokePrefab, site.building.TransformPoint(site.fireOffset),
                Quaternion.identity, effectsRoot);
            effect.name = "Building fire " + id;
            effect.transform.localScale *= effectScale;
            effects[id - 1] = effect;
            latestIncident = id;
            alertUntil = elapsed + 8.0;
            UpdateActiveBuildings();
        }
    }

    private static int ChooseSite(int available) => UnityEngine.Random.Range(0, available);

    // A future suppression system can make the site eligible again without resetting the clock.
    public bool ClearFire(int id)
    {
        if (schedule == null || !schedule.Clear(id)) return false;

        GameObject effect = effects[id - 1];
        if (effect != null)
        {
            effect.SetActive(false);
            Destroy(effect);
        }
        effects[id - 1] = null;
        if (latestIncident == id) alertUntil = 0.0;
        UpdateActiveBuildings();
        return true;
    }

    private void UpdateActiveBuildings()
    {
        var ids = new StringBuilder();
        foreach (Site site in sites)
        {
            if (!schedule.IsBurning(site.id)) continue;
            if (ids.Length != 0) ids.Append(", ");
            ids.Append(site.id);
        }

        activeBuildings = ids.Length == 0 ? "Tòa đang cháy: không có" : "Tòa đang cháy: " + ids;
    }

    private void OnDisable()
    {
        if (effectsRoot != null) Destroy(effectsRoot.gameObject);
        effectsRoot = null;
        effects = null;
        schedule = null;
    }

    private void OnGUI()
    {
        if (schedule == null) return;
        if (titleStyle == null)
        {
            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 17, fontStyle = FontStyle.Bold };
            markerStyle = new GUIStyle(GUI.skin.box) { fontSize = 15, fontStyle = FontStyle.Bold };
        }

        foreach (Site site in sites)
        {
            Vector3 point = mainCamera.WorldToScreenPoint(site.building.TransformPoint(site.labelOffset));
            if (point.z <= 0f || point.x < 0f || point.x > Screen.width || point.y < 0f || point.y > Screen.height)
                continue;

            Color originalColor = GUI.color;
            if (schedule.IsBurning(site.id)) GUI.color = new Color(1f, 0.6f, 0.34f);
            GUI.Box(new Rect(point.x - 32f, Screen.height - point.y - 13f, 64f, 26f),
                "Tòa " + site.id, markerStyle);
            GUI.color = originalColor;
        }

        string alert = Time.timeAsDouble - startedAt < alertUntil ? "Cháy tại tòa số " + latestIncident : string.Empty;
        float width = Mathf.Min(310f, Screen.width - 24f);
        GUI.Box(new Rect(12f, 12f, width, alert.Length == 0 ? 62f : 86f), GUIContent.none);
        GUI.Label(new Rect(24f, 20f, width - 24f, 25f), "GIÁM SÁT CHÁY", titleStyle);
        GUI.Label(new Rect(24f, 46f, width - 24f, 22f), activeBuildings);
        if (alert.Length != 0) GUI.Label(new Rect(24f, 68f, width - 24f, 22f), alert);
    }

    private void OnDrawGizmosSelected()
    {
        if (sites == null) return;

        Gizmos.color = new Color(1f, 0.5f, 0.12f);
        foreach (Site site in sites)
        {
            if (site?.building == null) continue;
            Gizmos.DrawWireSphere(site.building.TransformPoint(site.fireOffset), 0.8f);
        }
    }
}

internal sealed class BuildingFireSchedule
{
    private readonly bool[] burning;
    private readonly double interval;
    private double nextIgnition;
    private int active;

    internal BuildingFireSchedule(int count, double interval)
    {
        burning = new bool[count];
        this.interval = interval;
        nextIgnition = interval;
    }

    internal bool IsBurning(int id) => burning[id - 1];

    internal bool TryIgnite(double elapsed, Func<int, int> choose, out int id)
    {
        id = 0;
        if (elapsed < nextIgnition) return false;
        if (active == burning.Length)
        {
            nextIgnition += (Math.Floor((elapsed - nextIgnition) / interval) + 1.0) * interval;
            return false;
        }

        nextIgnition += interval;
        int remaining = choose(burning.Length - active);
        for (int index = 0; index < burning.Length; index++)
        {
            if (burning[index]) continue;
            if (remaining-- != 0) continue;

            burning[index] = true;
            active++;
            id = index + 1;
            return true;
        }

        return false;
    }

    internal bool Clear(int id)
    {
        if (id < 1 || id > burning.Length || !IsBurning(id)) return false;

        burning[id - 1] = false;
        active--;
        return true;
    }
}
