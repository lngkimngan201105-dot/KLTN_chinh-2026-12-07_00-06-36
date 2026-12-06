using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Centralized emergency soundscape, synthesized SFX, and live Emergency Dispatch Toast system
/// for ĐƯỜNG SỐNG – Community Rescue. Combines real Vefects fire audio clips with crisp runtime DSP
/// sirens (114/115), pressurized water spray, electric arcs, park birdsong, and UI feedback chimes.
/// </summary>
[DisallowMultipleComponent]
public sealed class CityAudioSystem : MonoBehaviour
{
    private const string FireBigPath = "Assets/Vefects/Free Fire VFX URP/Audio/SFX_FireBig_L.wav";
    private const string FireMedPath = "Assets/Vefects/Free Fire VFX URP/Audio/SFX_FireMedium_L.wav";

    public static CityAudioSystem Instance { get; private set; }

    private float sfxVolume = 0.7f;

    private AudioSource uiSfxSource;
    private AudioSource fireLoopSource;
    private AudioSource sirenLoopSource;
    private AudioSource waterLoopSource;
    private AudioSource electricLoopSource;
    private AudioSource parkLoopSource;
    private AudioSource rainLoopSource;

    private Transform sirenFollowTarget;
    private bool fireLoopWanted;
    private bool sirenLoopWanted;
    private bool waterLoopWanted;
    private bool electricLoopWanted;
    private bool parkLoopWanted;
    private bool rainLoopWanted;

    private AudioClip fireClip;
    private AudioClip sirenFireClip;
    private AudioClip sirenAmbulanceClip;
    private AudioClip waterClip;
    private AudioClip electricClip;
    private AudioClip parkBirdsClip;
    private AudioClip rainClip;
    private AudioClip dispatchAlertClip;
    private AudioClip correctClip;
    private AudioClip wrongClip;
    private AudioClip hazardClip;
    private AudioClip victoryClip;
    private AudioClip failClip;

    private readonly List<AudioClip> runtimeClips = new List<AudioClip>();

    // Animated Emergency Dispatch Toast Banner
    private RectTransform toastRootRt;
    private CanvasGroup toastGroup;
    private Image toastBorderImg;
    private Image toastBadgeBg;
    private Text toastBadgeText;
    private Text toastTitleText;
    private Text toastSubText;
    private float toastShowUntil;
    private float toastStartAt;

    internal void Configure()
    {
        Instance = this;
        sfxVolume = PlayerPrefs.GetFloat("DuongSong_SfxVol", 0.7f);

        LoadAndSynthesizeClips();
        BuildAudioSources();
        BuildDispatchToastUi();
    }

    private void LoadAndSynthesizeClips()
    {
        fireClip = LoadEditorClip(FireBigPath) ?? LoadEditorClip(FireMedPath) ?? BuildFireNoiseClip();
        sirenFireClip = BuildSirenClip(620f, 840f, 1.35f, wail: true);
        sirenAmbulanceClip = BuildSirenClip(660f, 880f, 1.1f, wail: false);
        waterClip = BuildWaterSprayClip();
        electricClip = BuildElectricArcClip();
        parkBirdsClip = BuildParkBirdsongClip();
        rainClip = BuildRainAmbienceClip();
        dispatchAlertClip = BuildDispatchAlertClip();
        correctClip = BuildChordClip(new[] { 523.25f, 659.25f, 783.99f }, 0.36f, stepDelay: 0.06f);
        wrongClip = BuildWrongBuzzClip();
        hazardClip = BuildHazardZapClip();
        victoryClip = BuildChordClip(new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.72f, stepDelay: 0.09f);
        failClip = BuildChordClip(new[] { 392.0f, 349.23f, 293.66f }, 0.65f, stepDelay: 0.14f);
    }

    private void BuildAudioSources()
    {
        uiSfxSource = CreateSource("UiSfxSource", spatial: false, loop: false);
        fireLoopSource = CreateSource("FireLoopSource", spatial: true, loop: true, minDist: 6f, maxDist: 42f);
        sirenLoopSource = CreateSource("SirenLoopSource", spatial: true, loop: true, minDist: 8f, maxDist: 55f);
        waterLoopSource = CreateSource("WaterLoopSource", spatial: true, loop: true, minDist: 5f, maxDist: 32f);
        electricLoopSource = CreateSource("ElectricLoopSource", spatial: true, loop: true, minDist: 4f, maxDist: 28f);
        parkLoopSource = CreateSource("ParkAmbienceSource", spatial: false, loop: true);
        rainLoopSource = CreateSource("RainAmbienceSource", spatial: false, loop: true);

        fireLoopSource.clip = fireClip;
        waterLoopSource.clip = waterClip;
        electricLoopSource.clip = electricClip;
        parkLoopSource.clip = parkBirdsClip;
        rainLoopSource.clip = rainClip;
    }

    private AudioSource CreateSource(string objName, bool spatial, bool loop, float minDist = 4f, float maxDist = 30f)
    {
        GameObject go = new GameObject(objName);
        go.transform.SetParent(transform, false);
        AudioSource src = go.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.loop = loop;
        src.spatialBlend = spatial ? 0.85f : 0f;
        src.rolloffMode = AudioRolloffMode.Linear;
        src.minDistance = minDist;
        src.maxDistance = maxDist;
        return src;
    }

    private void Update()
    {
        bool mutedByMenu = CityStartMenuSystem.IsMenuOpen;
        float v = mutedByMenu ? 0f : sfxVolume;

        if (sirenFollowTarget != null && sirenLoopSource != null)
            sirenLoopSource.transform.position = sirenFollowTarget.position;

        SyncLoop(fireLoopSource, fireLoopWanted && !mutedByMenu, v * 0.55f);
        SyncLoop(sirenLoopSource, sirenLoopWanted && !mutedByMenu, v * 0.36f);
        SyncLoop(waterLoopSource, waterLoopWanted && !mutedByMenu, v * 0.42f);
        SyncLoop(electricLoopSource, electricLoopWanted && !mutedByMenu, v * 0.34f);
        SyncLoop(parkLoopSource, parkLoopWanted && !mutedByMenu, v * 0.22f);
        SyncLoop(rainLoopSource, rainLoopWanted && !mutedByMenu, v * 0.26f);

        UpdateDispatchToast();
    }

    private static void SyncLoop(AudioSource src, bool shouldPlay, float targetVolume)
    {
        if (src == null || src.clip == null) return;
        if (shouldPlay && targetVolume > 0.002f)
        {
            if (!src.isPlaying) src.Play();
            src.volume = Mathf.MoveTowards(src.volume, targetVolume, Time.unscaledDeltaTime * 2.5f);
        }
        else if (src.isPlaying)
        {
            src.volume = Mathf.MoveTowards(src.volume, 0f, Time.unscaledDeltaTime * 3.5f);
            if (src.volume <= 0.005f) src.Stop();
        }
    }

    // ==================== PUBLIC STATIC API ====================

    public static void SetSfxVolume(float volume)
    {
        if (Instance == null) return;
        Instance.sfxVolume = Mathf.Clamp01(volume);
    }

    public static void PlayDispatchAlert(string badge, string title, string subtitle, Color accent)
    {
        if (Instance == null) return;
        Instance.PlayOneShotUi(Instance.dispatchAlertClip, 0.72f);
        Instance.ShowDispatchToast(badge, title, subtitle, accent);
    }

    public static void PlayDecisionFeedback(bool correct)
    {
        if (Instance == null) return;
        Instance.PlayOneShotUi(correct ? Instance.correctClip : Instance.wrongClip, correct ? 0.65f : 0.72f);
    }

    public static void PlayHazardWarning()
    {
        if (Instance == null) return;
        Instance.PlayOneShotUi(Instance.hazardClip, 0.65f);
    }

    public static void PlayMissionSummary(bool succeeded)
    {
        if (Instance == null) return;
        Instance.PlayOneShotUi(succeeded ? Instance.victoryClip : Instance.failClip, 0.75f);
    }

    public static void SetFireLoop(bool active, Vector3 worldPos = default)
    {
        if (Instance == null) return;
        Instance.fireLoopWanted = active;
        if (active && Instance.fireLoopSource != null)
            Instance.fireLoopSource.transform.position = worldPos;
    }

    public static void SetSirenLoop(bool active, Transform emitter = null, bool isAmbulance = false)
    {
        if (Instance == null) return;
        Instance.sirenLoopWanted = active;
        Instance.sirenFollowTarget = emitter;
        if (active && Instance.sirenLoopSource != null)
        {
            AudioClip desired = isAmbulance ? Instance.sirenAmbulanceClip : Instance.sirenFireClip;
            if (Instance.sirenLoopSource.clip != desired)
            {
                Instance.sirenLoopSource.Stop();
                Instance.sirenLoopSource.clip = desired;
            }
            if (emitter != null) Instance.sirenLoopSource.transform.position = emitter.position;
        }
    }

    public static void SetWaterSprayLoop(bool active, Vector3 worldPos = default)
    {
        if (Instance == null) return;
        Instance.waterLoopWanted = active;
        if (active && Instance.waterLoopSource != null)
            Instance.waterLoopSource.transform.position = worldPos;
    }

    public static void SetElectricLoop(bool active, Vector3 worldPos = default)
    {
        if (Instance == null) return;
        Instance.electricLoopWanted = active;
        if (active && Instance.electricLoopSource != null)
            Instance.electricLoopSource.transform.position = worldPos;
    }

    public static void SetParkAmbience(bool active)
    {
        if (Instance == null) return;
        Instance.parkLoopWanted = active;
    }

    public static void SetRainAmbience(bool active)
    {
        if (Instance == null) return;
        Instance.rainLoopWanted = active;
    }

    public static void StopAllWorldLoops()
    {
        if (Instance == null) return;
        Instance.fireLoopWanted = false;
        Instance.sirenLoopWanted = false;
        Instance.waterLoopWanted = false;
        Instance.electricLoopWanted = false;
        Instance.sirenFollowTarget = null;
    }

    private void PlayOneShotUi(AudioClip clip, float scale)
    {
        if (uiSfxSource == null || clip == null || sfxVolume <= 0.001f) return;
        uiSfxSource.PlayOneShot(clip, sfxVolume * scale);
    }

    // ==================== EMERGENCY DISPATCH TOAST UI ====================

    private void BuildDispatchToastUi()
    {
        Canvas canvas = CityUiKit.GetOrCreateCanvas();
        toastBorderImg = CityUiKit.CreateBorderedCard("EmergencyDispatchToast", canvas.transform, CityUiKit.CardBgDeep, CityUiKit.BorderDanger, 2f);
        toastRootRt = toastBorderImg.rectTransform;
        toastRootRt.anchorMin = new Vector2(0.5f, 1f);
        toastRootRt.anchorMax = new Vector2(0.5f, 1f);
        toastRootRt.pivot = new Vector2(0.5f, 1f);
        toastRootRt.anchoredPosition = new Vector2(0f, -72f);
        toastRootRt.sizeDelta = new Vector2(540f, 70f);
        toastGroup = toastBorderImg.gameObject.AddComponent<CanvasGroup>();
        toastGroup.blocksRaycasts = false;

        GameObject row = new GameObject("Row", typeof(RectTransform));
        row.transform.SetParent(toastRootRt, false);
        CityUiKit.Stretch(row.GetComponent<RectTransform>(), 14f, 10f);

        HorizontalLayoutGroup hlg = row.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 12f;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;

        toastBadgeBg = CityUiKit.CreateRoundedImage("Badge", row.transform, CityUiKit.AccentDanger, pill: true, raycastTarget: false);
        LayoutElement bLe = toastBadgeBg.gameObject.AddComponent<LayoutElement>();
        bLe.minWidth = 116f;
        bLe.preferredWidth = 116f;
        bLe.minHeight = 30f;
        bLe.preferredHeight = 30f;

        toastBadgeText = CityUiKit.CreateText("Txt", toastBadgeBg.transform, "! KHẨN CẤP", 11, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
        CityUiKit.Stretch(toastBadgeText.rectTransform, 6f, 0f);

        GameObject textCol = new GameObject("TextCol", typeof(RectTransform));
        textCol.transform.SetParent(row.transform, false);
        textCol.AddComponent<LayoutElement>().flexibleWidth = 1f;
        VerticalLayoutGroup tvlg = textCol.AddComponent<VerticalLayoutGroup>();
        tvlg.spacing = 2f;
        tvlg.childControlWidth = true;
        tvlg.childControlHeight = true;

        toastTitleText = CityUiKit.CreateText("Title", textCol.transform, "", 14, CityUiKit.TextGold, TextAnchor.MiddleLeft, FontStyle.Bold);
        toastTitleText.gameObject.AddComponent<LayoutElement>().minHeight = 20f;
        toastSubText = CityUiKit.CreateText("Sub", textCol.transform, "", 12, CityUiKit.TextPrimary, TextAnchor.MiddleLeft);
        toastSubText.gameObject.AddComponent<LayoutElement>().minHeight = 18f;

        toastRootRt.gameObject.SetActive(false);
    }

    private void ShowDispatchToast(string badge, string title, string subtitle, Color accent)
    {
        if (toastRootRt == null) return;
        toastBorderImg.color = accent;
        toastBadgeBg.color = accent;
        toastBadgeText.text = badge;
        toastTitleText.text = title;
        toastSubText.text = subtitle;
        toastStartAt = Time.unscaledTime;
        toastShowUntil = toastStartAt + 4.2f;
        toastRootRt.gameObject.SetActive(true);
    }

    private void UpdateDispatchToast()
    {
        if (toastRootRt == null || !toastRootRt.gameObject.activeSelf) return;

        if (CityStartMenuSystem.IsMenuOpen || BuildingFireSystem.IsModalUiOpen || CityCommunityRescueSystem.IsModalUiOpen)
        {
            toastRootRt.gameObject.SetActive(false);
            return;
        }

        float now = Time.unscaledTime;
        if (now >= toastShowUntil)
        {
            toastRootRt.gameObject.SetActive(false);
            return;
        }

        float elapsed = now - toastStartAt;
        float remaining = toastShowUntil - now;
        float alpha = Mathf.Clamp01(elapsed / 0.25f) * Mathf.Clamp01(remaining / 0.45f);
        toastGroup.alpha = alpha;

        float slideY = Mathf.Lerp(-52f, -74f, Mathf.Clamp01(elapsed / 0.28f));
        toastRootRt.anchoredPosition = new Vector2(0f, slideY);
    }

    // ==================== PROCEDURAL DSP AUDIO SYNTHESIS ====================

    private AudioClip RegisterClip(string clipName, float[] samples, int sampleRate)
    {
        AudioClip clip = AudioClip.Create(clipName, samples.Length, 1, sampleRate, false);
        clip.SetData(samples, 0);
        runtimeClips.Add(clip);
        return clip;
    }

    private AudioClip BuildSirenClip(float freqA, float freqB, float duration, bool wail)
    {
        const int sr = 22050;
        int count = Mathf.RoundToInt(sr * duration);
        float[] data = new float[count];
        float phase = 0f;

        for (int i = 0; i < count; i++)
        {
            float t = i / (float)count;
            float freq;
            if (wail)
            {
                float wave = 0.5f - 0.5f * Mathf.Cos(t * Mathf.PI * 2f);
                freq = Mathf.Lerp(freqA, freqB, wave);
            }
            else
            {
                // Crisp European/Vietnamese 115 two-tone siren with smooth transition
                float edge = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.48f) * 28f))
                    - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.98f) * 28f));
                freq = Mathf.Lerp(freqA, freqB, edge);
            }

            phase += (2f * Mathf.PI * freq) / sr;
            float s = Mathf.Sin(phase) * 0.55f + Mathf.Sin(phase * 2f) * 0.18f + Mathf.Sin(phase * 3f) * 0.08f;
            data[i] = s * 0.45f;
        }
        return RegisterClip(wail ? "Siren_114" : "Siren_115", data, sr);
    }

    private AudioClip BuildWaterSprayClip()
    {
        const int sr = 22050;
        int count = sr * 2;
        float[] data = new float[count];
        System.Random rng = new System.Random(114);
        float lp = 0f;
        float hp = 0f;
        for (int i = 0; i < count; i++)
        {
            float n = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += 0.28f * (n - lp);
            hp += 0.05f * (lp - hp);
            float band = lp - hp;
            float mod = 0.85f + 0.15f * Mathf.Sin((i / (float)count) * Mathf.PI * 6f);
            data[i] = Mathf.Clamp(band * 1.4f * mod, -0.65f, 0.65f);
        }
        return RegisterClip("WaterJetSpray", data, sr);
    }

    private AudioClip BuildFireNoiseClip()
    {
        const int sr = 22050;
        int count = sr * 2;
        float[] data = new float[count];
        System.Random rng = new System.Random(911);
        float rumble = 0f;
        for (int i = 0; i < count; i++)
        {
            float n = (float)(rng.NextDouble() * 2.0 - 1.0);
            rumble += 0.06f * (n - rumble);
            float crackle = rng.NextDouble() > 0.996 ? n * 0.55f : 0f;
            data[i] = Mathf.Clamp(rumble * 1.8f + crackle, -0.7f, 0.7f);
        }
        return RegisterClip("FireFallbackLoop", data, sr);
    }

    private AudioClip BuildElectricArcClip()
    {
        const int sr = 22050;
        int count = sr * 2;
        float[] data = new float[count];
        System.Random rng = new System.Random(220);
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)sr;
            float hum = (Mathf.Sin(2f * Mathf.PI * 100f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 200f * t)) * 0.16f;
            float burstGate = Mathf.Sin(t * 11f) * Mathf.Sin(t * 27f) > 0.35f ? 1f : 0.15f;
            float zap = (float)(rng.NextDouble() * 2.0 - 1.0) * 0.42f * burstGate;
            data[i] = Mathf.Clamp(hum + zap, -0.65f, 0.65f);
        }
        return RegisterClip("ElectricArcLoop", data, sr);
    }

    private AudioClip BuildParkBirdsongClip()
    {
        const int sr = 22050;
        int count = sr * 6;
        float[] data = new float[count];
        // Soft breeze + gentle periodic melodic bird chirps
        System.Random rng = new System.Random(777);
        float breeze = 0f;
        float[] chirpStarts = { 0.5f, 0.85f, 2.2f, 2.48f, 4.1f, 4.45f, 4.75f };
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)sr;
            float n = (float)(rng.NextDouble() * 2.0 - 1.0);
            breeze += 0.025f * (n - breeze);
            float sample = breeze * 0.22f;

            for (int c = 0; c < chirpStarts.Length; c++)
            {
                float dt = t - chirpStarts[c];
                if (dt >= 0f && dt <= 0.16f)
                {
                    float u = dt / 0.16f;
                    float env = Mathf.Sin(u * Mathf.PI);
                    float f = (c % 2 == 0) ? Mathf.Lerp(2600f, 3450f, u) : Mathf.Lerp(3200f, 2450f, u);
                    sample += Mathf.Sin(2f * Mathf.PI * f * dt) * env * 0.16f;
                }
            }
            data[i] = Mathf.Clamp(sample, -0.45f, 0.45f);
        }
        return RegisterClip("ParkBirdsong", data, sr);
    }

    private AudioClip BuildRainAmbienceClip()
    {
        const int sr = 22050;
        int count = sr * 3;
        float[] data = new float[count];
        System.Random rng = new System.Random(404);
        float lp = 0f;
        float lp2 = 0f;
        for (int i = 0; i < count; i++)
        {
            float n = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += 0.16f * (n - lp);
            lp2 += 0.04f * (lp - lp2);
            float rainBody = (lp * 0.65f + (lp - lp2) * 0.9f);
            float drop = rng.NextDouble() > 0.992 ? n * 0.22f : 0f;
            data[i] = Mathf.Clamp(rainBody * 0.72f + drop, -0.55f, 0.55f);
        }
        return RegisterClip("StormRainLoop", data, sr);
    }

    private AudioClip BuildDispatchAlertClip()
    {
        const int sr = 22050;
        int count = Mathf.RoundToInt(sr * 0.52f);
        float[] data = new float[count];
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)sr;
            float env = 0f;
            float freq = 880f;
            if (t < 0.16f) { env = Mathf.Sin((t / 0.16f) * Mathf.PI); freq = 880f; }
            else if (t >= 0.20f && t < 0.48f) { env = Mathf.Sin(((t - 0.20f) / 0.28f) * Mathf.PI); freq = 1174.66f; }
            data[i] = (Mathf.Sin(2f * Mathf.PI * freq * t) * 0.6f + Mathf.Sin(4f * Mathf.PI * freq * t) * 0.18f) * env * 0.55f;
        }
        return RegisterClip("DispatchAlert", data, sr);
    }

    private AudioClip BuildChordClip(float[] freqs, float duration, float stepDelay)
    {
        const int sr = 22050;
        int count = Mathf.RoundToInt(sr * duration);
        float[] data = new float[count];
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)sr;
            float sum = 0f;
            for (int n = 0; n < freqs.Length; n++)
            {
                float nt = t - n * stepDelay;
                if (nt < 0f) continue;
                float env = Mathf.Exp(-nt * 5.5f) * Mathf.Clamp01(nt / 0.012f);
                sum += (Mathf.Sin(2f * Mathf.PI * freqs[n] * nt) * 0.7f
                    + Mathf.Sin(4f * Mathf.PI * freqs[n] * nt) * 0.2f) * env;
            }
            data[i] = Mathf.Clamp(sum * 0.34f, -0.75f, 0.75f);
        }
        return RegisterClip("UiChord", data, sr);
    }

    private AudioClip BuildWrongBuzzClip()
    {
        const int sr = 22050;
        int count = Mathf.RoundToInt(sr * 0.34f);
        float[] data = new float[count];
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)sr;
            float env = 0f;
            float freq = 220f;
            if (t < 0.12f) { env = Mathf.Sin((t / 0.12f) * Mathf.PI); freq = 235f; }
            else if (t >= 0.15f && t < 0.32f) { env = Mathf.Sin(((t - 0.15f) / 0.17f) * Mathf.PI); freq = 180f; }
            float sq = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * freq * t)) * 0.35f + Mathf.Sin(2f * Mathf.PI * freq * t) * 0.55f;
            data[i] = sq * env * 0.45f;
        }
        return RegisterClip("WrongChoiceBuzz", data, sr);
    }

    private AudioClip BuildHazardZapClip()
    {
        const int sr = 22050;
        int count = Mathf.RoundToInt(sr * 0.25f);
        float[] data = new float[count];
        System.Random rng = new System.Random(55);
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)sr;
            float env = Mathf.Exp(-t * 12f);
            float n = (float)(rng.NextDouble() * 2.0 - 1.0);
            float tone = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(420f, 140f, t / 0.25f) * t);
            data[i] = (tone * 0.5f + n * 0.45f) * env * 0.55f;
        }
        return RegisterClip("HazardWarningZap", data, sr);
    }

    private static AudioClip LoadEditorClip(string assetPath)
    {
#if UNITY_EDITOR
        return UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath);
#else
        return null;
#endif
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (toastRootRt != null) Destroy(toastRootRt.gameObject);
        for (int i = 0; i < runtimeClips.Count; i++)
        {
            if (runtimeClips[i] != null) Destroy(runtimeClips[i]);
        }
        runtimeClips.Clear();
    }
}
