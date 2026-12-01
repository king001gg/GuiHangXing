using UnityEngine;

/// <summary>
/// 程序化音效引擎：所有声音都在运行时由代码合成（无外部音频文件）。
///
/// 包含：
///   - 引擎循环轰鸣（油门/高度影响音量与音高）
///   - 点火轰鸣、级间分离、抛整流罩、爆炸
///   - 倒计时提示音、UI 点击
///   - 成功/失败短旋律
///   - 高空风声环境层
///
/// 单例跨场景存在（DontDestroyOnLoad），入口与关卡共享。
/// </summary>
[DisallowMultipleComponent]
public sealed class GameAudio : MonoBehaviour
{
    public static GameAudio Instance { get; private set; }

    private const int SampleRate = 44100;
    private const string MuteKey = "ghx_audio_muted";
    private const string VolumeKey = "ghx_audio_volume";

    [SerializeField] private float masterVolume = 0.85f;

    private AudioSource engineSource;
    private AudioSource ambientSource;
    private AudioSource oneShotSource;
    private AudioSource uiSource;

    private AudioClip clickClip;
    private AudioClip beepClip;
    private AudioClip beepUrgentClip;
    private AudioClip ignitionClip;
    private AudioClip explosionClip;
    private AudioClip separationClip;
    private AudioClip fairingClip;
    private AudioClip successClip;
    private AudioClip failClip;
    private AudioClip engineLoopClip;
    private AudioClip windLoopClip;
    private AudioClip rumbleClip;
    private AudioClip stageThumpClip;

    private bool muted;
    private bool engineOn;
    private float engineTargetVolume;
    private float engineTargetPitch = 1f;
    private float ambientTargetVolume = 0.25f;
    private float currentEngineVolume;
    private float currentAmbientVolume;
    private bool ready;

    public bool Muted
    {
        get { return muted; }
    }

    public static GameAudio Ensure()
    {
        if (Instance != null) return Instance;
        GameObject root = new GameObject("Game Audio");
        Instance = root.AddComponent<GameAudio>();
        return Instance;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        muted = PlayerPrefs.GetInt(MuteKey, 0) == 1;
        masterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, masterVolume));

        BuildSources();
        BuildClips();
        ready = true;
        ApplyMasterVolume();
    }

    private void BuildSources()
    {
        engineSource = CreateSource("Engine Loop", 0f);
        engineSource.loop = true;

        ambientSource = CreateSource("Ambient Loop", 0f);
        ambientSource.loop = true;

        oneShotSource = CreateSource("One Shot", 1f);
        uiSource = CreateSource("UI", 1f);
    }

    private AudioSource CreateSource(string sourceName, float volume)
    {
        GameObject sourceObject = new GameObject(sourceName);
        sourceObject.transform.SetParent(transform, false);
        AudioSource source = sourceObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.volume = volume;
        source.loop = false;
        return source;
    }

    // ---------------- 程序化音频生成 ----------------

    private void BuildClips()
    {
        clickClip = MakeClip("Click", 0.06f, ClickSample);
        beepClip = MakeClip("Beep", 0.18f, BeepSample);
        beepUrgentClip = MakeClip("Beep Urgent", 0.2f, BeepUrgentSample);
        ignitionClip = MakeClip("Ignition", 2.4f, IgnitionSample);
        explosionClip = MakeClip("Explosion", 1.6f, ExplosionSample);
        separationClip = MakeClip("Separation", 0.5f, SeparationSample);
        fairingClip = MakeClip("Fairing", 0.45f, FairingSample);
        successClip = MakeClip("Success", 1.5f, SuccessSample);
        failClip = MakeClip("Fail", 1.3f, FailSample);
        engineLoopClip = MakeClip("Engine Loop", 2f, EngineLoopSample);
        windLoopClip = MakeClip("Wind Loop", 3f, WindLoopSample);
        rumbleClip = MakeClip("Max Q Rumble", 2.2f, RumbleSample);
        stageThumpClip = MakeClip("Stage Thump", 0.6f, StageThumpSample);
    }

    private static AudioClip MakeClip(string clipName, float seconds, System.Func<float, int, float> sample)
    {
        int sampleCount = Mathf.Max(1, Mathf.RoundToInt(seconds * SampleRate));
        AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, SampleRate, false);
        float[] data = new float[sampleCount];
        for (int i = 0; i < sampleCount; i++)
        {
            data[i] = Mathf.Clamp(sample((float)i / SampleRate, i), -1f, 1f);
        }
        clip.SetData(data, 0);
        return clip;
    }

    private static float Noise(ref uint state)
    {
        state ^= state << 13;
        state ^= state >> 17;
        state ^= state << 5;
        return ((state & 0xFFFFFF) / (float)0x7FFFFF) - 1f;
    }

    private static float ClickSample(float t, int i)
    {
        float env = Mathf.Exp(-t * 90f);
        return (Mathf.Sin(t * Mathf.PI * 2f * 1350f) * 0.45f + Mathf.Sin(t * Mathf.PI * 2f * 2400f) * 0.2f) * env;
    }

    private static float BeepSample(float t, int i)
    {
        float env = Mathf.Min(1f, t * 120f) * Mathf.Exp(-t * 16f);
        return Mathf.Sin(t * Mathf.PI * 2f * 880f) * 0.32f * env;
    }

    private static float BeepUrgentSample(float t, int i)
    {
        float env = Mathf.Min(1f, t * 140f) * Mathf.Exp(-t * 13f);
        return Mathf.Sin(t * Mathf.PI * 2f * 1320f) * 0.38f * env;
    }

    private static float IgnitionSample(float t, int i)
    {
        uint state = (uint)(i * 2654435761u + 12345u);
        float noise = Noise(ref state);

        float rumbleEnv = Mathf.Min(1f, t * 6f) * Mathf.Exp(-t * 0.9f);
        float boomEnv = Mathf.Exp(-t * 4.5f);
        float low = Mathf.Sin(t * Mathf.PI * 2f * (38f + 26f * Mathf.Exp(-t * 2.2f)));
        float rumble = (noise * 0.5f + low * 0.5f) * rumbleEnv;
        float boom = noise * boomEnv * 0.55f;
        return rumble * 0.6f + boom;
    }

    private static float ExplosionSample(float t, int i)
    {
        uint state = (uint)(i * 747796405u + 2891336453u);
        float noise = Noise(ref state);
        float env = Mathf.Exp(-t * 2.6f);
        float low = Mathf.Sin(t * Mathf.PI * 2f * (55f + 20f * Mathf.Exp(-t * 6f)));
        return (noise * 0.65f + low * 0.4f) * env;
    }

    private static float SeparationSample(float t, int i)
    {
        uint state = (uint)(i * 2246822519u + 3266489917u);
        float noise = Noise(ref state);
        float click = Mathf.Exp(-t * 120f) * Mathf.Sin(t * Mathf.PI * 2f * 180f) * 0.5f;
        float thump = Mathf.Exp(-t * 18f) * Mathf.Sin(t * Mathf.PI * 2f * 72f) * 0.4f;
        float burst = Mathf.Exp(-t * 30f) * noise * 0.35f;
        return click + thump + burst;
    }

    private static float FairingSample(float t, int i)
    {
        uint state = (uint)(i * 1103515245u + 12345u);
        float noise = Noise(ref state);
        float pop = Mathf.Exp(-t * 40f) * noise * 0.6f;
        float ring = Mathf.Exp(-t * 12f) * Mathf.Sin(t * Mathf.PI * 2f * 320f) * 0.18f;
        return pop + ring;
    }

    private static float SuccessSample(float t, int i)
    {
        float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f };
        int noteIndex = Mathf.Clamp(Mathf.FloorToInt(t / 0.28f), 0, notes.Length - 1);
        float noteTime = t - noteIndex * 0.28f;
        float env = Mathf.Min(1f, noteTime * 90f) * Mathf.Exp(-noteTime * 5.5f);
        float freq = notes[noteIndex];
        float tone = Mathf.Sin(noteTime * Mathf.PI * 2f * freq) * 0.5f;
        tone += Mathf.Sin(noteTime * Mathf.PI * 2f * freq * 2f) * 0.12f;
        return tone * env * 0.7f;
    }

    private static float FailSample(float t, int i)
    {
        float freq = Mathf.Lerp(420f, 130f, Mathf.Clamp01(t / 1.1f));
        float env = Mathf.Min(1f, t * 60f) * Mathf.Exp(-t * 2.2f);
        float tone = Mathf.Sin(t * Mathf.PI * 2f * freq) * 0.4f;
        tone += Mathf.Sin(t * Mathf.PI * 2f * freq * 0.5f) * 0.25f;
        return tone * env;
    }

    private static float EngineLoopSample(float t, int i)
    {
        uint state = (uint)(i * 2654435761u + 97u);
        float noise = Noise(ref state);
        // 近似低通：与上一采样平均
        float lowNoise = noise * 0.35f;
        float rumble = Mathf.Sin(t * Mathf.PI * 2f * 47f) * 0.22f;
        float harmonic = Mathf.Sin(t * Mathf.PI * 2f * 94f) * 0.1f;
        float crackle = Mathf.Abs(noise) > 0.92f ? noise * 0.25f : 0f;
        return lowNoise + rumble + harmonic + crackle;
    }

    private static float WindLoopSample(float t, int i)
    {
        uint state = (uint)(i * 2246822519u + 7u);
        float noise = Noise(ref state);
        float slow = 0.6f + 0.4f * Mathf.Sin(t * Mathf.PI * 2f * 0.35f);
        return noise * 0.18f * slow;
    }

    private static float RumbleSample(float t, int i)
    {
        uint state = (uint)(i * 747796405u + 2891336453u);
        float noise = Noise(ref state);
        float env = Mathf.Min(1f, t * 2.2f) * Mathf.Exp(-t * 0.75f);
        float low = Mathf.Sin(t * Mathf.PI * 2f * (32f + 10f * Mathf.Sin(t * 2.3f)));
        float shudder = Mathf.Sin(t * Mathf.PI * 2f * 7.5f) * 0.18f;
        return (noise * 0.42f + low * 0.5f + shudder) * env * 0.85f;
    }

    private static float StageThumpSample(float t, int i)
    {
        uint state = (uint)(i * 2654435761u + 977u);
        float noise = Noise(ref state);
        float thump = Mathf.Exp(-t * 10f) * Mathf.Sin(t * Mathf.PI * 2f * 58f) * 0.6f;
        float rattle = Mathf.Exp(-t * 22f) * noise * 0.3f;
        return thump + rattle;
    }

    // ---------------- 对外播放接口 ----------------

    public void PlayClick()
    {
        PlayOneShot(uiSource, clickClip, 0.5f);
    }

    public void PlayBeep(bool urgent)
    {
        PlayOneShot(uiSource, urgent ? beepUrgentClip : beepClip, 0.8f);
    }

    public void PlayIgnition()
    {
        PlayOneShot(oneShotSource, ignitionClip, 1f);
    }

    public void PlayExplosion()
    {
        PlayOneShot(oneShotSource, explosionClip, 1f);
    }

    public void PlaySeparation()
    {
        PlayOneShot(oneShotSource, separationClip, 0.9f);
    }

    public void PlayFairing()
    {
        PlayOneShot(oneShotSource, fairingClip, 0.8f);
    }

    public void PlayRumble()
    {
        PlayOneShot(oneShotSource, rumbleClip, 0.75f);
    }

    public void PlayStageThump()
    {
        PlayOneShot(oneShotSource, stageThumpClip, 0.7f);
    }

    public void PlaySuccess()
    {
        PlayOneShot(oneShotSource, successClip, 0.9f);
    }

    public void PlayFail()
    {
        PlayOneShot(oneShotSource, failClip, 0.9f);
    }

    public void StartEngine()
    {
        if (!ready || engineSource == null) return;
        engineOn = true;
        if (engineSource.clip != engineLoopClip) engineSource.clip = engineLoopClip;
        if (!engineSource.isPlaying) engineSource.Play();
    }

    public void StopEngine()
    {
        engineOn = false;
        engineTargetVolume = 0f;
        if (engineSource != null && engineSource.isPlaying)
        {
            engineSource.volume = 0f;
            engineSource.Stop();
        }
    }

    /// <summary>每帧更新引擎音色（油门 0~1，高度 0~1 用于让声音变“轻”）。</summary>
    public void SetEngine(float throttle01, float altitude01)
    {
        if (!ready) return;
        throttle01 = Mathf.Clamp01(throttle01);
        altitude01 = Mathf.Clamp01(altitude01);
        engineTargetVolume = engineOn ? Mathf.Lerp(0.35f, 0.85f, throttle01) * Mathf.Lerp(1f, 0.6f, altitude01) : 0f;
        engineTargetPitch = Mathf.Lerp(0.8f, 1.35f, throttle01) * Mathf.Lerp(1f, 0.85f, altitude01);
    }

    /// <summary>环境风声：越高空越明显（0~1）。</summary>
    public void SetAmbient(float altitude01)
    {
        if (!ready) return;
        ambientTargetVolume = Mathf.Lerp(0.22f, 0.5f, Mathf.Clamp01(altitude01));
    }

    public void ToggleMute()
    {
        muted = !muted;
        PlayerPrefs.SetInt(MuteKey, muted ? 1 : 0);
        PlayerPrefs.Save();
        ApplyMasterVolume();
        PlayClick();
    }

    public void SetMasterVolume(float volume01)
    {
        masterVolume = Mathf.Clamp01(volume01);
        PlayerPrefs.SetFloat(VolumeKey, masterVolume);
        PlayerPrefs.Save();
        ApplyMasterVolume();
    }

    private void ApplyMasterVolume()
    {
        float scale = muted ? 0f : masterVolume;
        if (engineSource != null) engineSource.volume = currentEngineVolume * scale;
        if (ambientSource != null) ambientSource.volume = currentAmbientVolume * scale;
    }

    private void PlayOneShot(AudioSource source, AudioClip clip, float volume)
    {
        if (!ready || source == null || clip == null) return;
        if (muted) return;
        float scale = masterVolume;
        source.PlayOneShot(clip, Mathf.Clamp01(volume * scale));
    }

    private void Update()
    {
        if (!ready) return;

        float scale = muted ? 0f : masterVolume;

        currentEngineVolume = Mathf.Lerp(currentEngineVolume, engineTargetVolume, 1f - Mathf.Exp(-4f * Time.unscaledDeltaTime));
        currentAmbientVolume = Mathf.Lerp(currentAmbientVolume, ambientTargetVolume, 1f - Mathf.Exp(-1.2f * Time.unscaledDeltaTime));

        if (engineSource != null)
        {
            engineSource.volume = currentEngineVolume * scale;
            engineSource.pitch = Mathf.Lerp(engineSource.pitch, engineTargetPitch, 1f - Mathf.Exp(-3f * Time.unscaledDeltaTime));
            if (engineOn && engineSource.clip != null && !engineSource.isPlaying && currentEngineVolume > 0.01f)
            {
                engineSource.Play();
            }
        }

        if (ambientSource != null)
        {
            if (ambientSource.clip == null) ambientSource.clip = windLoopClip;
            ambientSource.volume = currentAmbientVolume * scale;
            if (!ambientSource.isPlaying && currentAmbientVolume > 0.01f)
            {
                ambientSource.Play();
            }
        }
    }
}
