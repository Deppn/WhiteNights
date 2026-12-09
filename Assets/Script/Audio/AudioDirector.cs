using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Musik dan efek suara seluruh game (dibuat otomatis, ikut pindah scene).
/// - Musik per scene dari SoundLibrary, disilangkan halus saat pindah scene.
///   Scene dengan musik yang sama (Dungeon 1.1 ke 1.2) tidak memulai ulang.
/// - Battle memakai musik battle biasa, elite, atau bos; setelah battle,
///   musik field dilanjutkan dari posisi terakhirnya.
/// - Semua tombol UI otomatis berbunyi saat disorot dan diklik.
/// - Efek suara lain dipanggil lewat AudioDirector.Play("id").
/// Volume mengikuti Settings (Music Volume, SFX Volume) di menu Pause.
/// </summary>
public sealed class AudioDirector : MonoBehaviour
{
    public static AudioDirector Instance { get; private set; }

    private SoundLibrary library;
    private AudioSource musicA;
    private AudioSource musicB;
    private AudioSource activeMusic;
    private AudioSource sfxSource;
    private AudioSource uiSource;
    private float activeVolume = 1f;
    private Coroutine fade;
    private float nextButtonScan;
    private float quietUntil;

    // Posisi lagu field sebelum battle, supaya dilanjutkan sesudahnya.
    private AudioClip fieldClip;
    private float fieldTime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null) return;
        var host = new GameObject("AudioDirector");
        DontDestroyOnLoad(host);
        host.AddComponent<AudioDirector>();
    }

    private void Awake()
    {
        Instance = this;
        library = Resources.Load<SoundLibrary>("SoundLibrary");
        musicA = MakeSource("MusicA", true);
        musicB = MakeSource("MusicB", true);
        sfxSource = MakeSource("Sfx", false);
        uiSource = MakeSource("UI", false);
        uiSource.ignoreListenerPause = true;
        activeMusic = musicA;

        SceneManager.sceneLoaded += OnSceneLoaded;
        InventoryManager.ItemAdded += OnItemAdded;
        QuestManager.QuestChanged += OnQuestChanged;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        InventoryManager.ItemAdded -= OnItemAdded;
        QuestManager.QuestChanged -= OnQuestChanged;
        if (Instance == this) Instance = null;
    }

    private AudioSource MakeSource(string name, bool loop)
    {
        var child = new GameObject(name);
        child.transform.SetParent(transform, false);
        AudioSource source = child.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = loop;
        source.spatialBlend = 0f;
        return source;
    }

    // -------------------
    // Musik
    // -------------------
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Additive || library == null) return;

        // Hindari bunyi "ambil item" saat inventory dipulihkan dari save.
        quietUntil = Time.unscaledTime + 1.5f;
        nextButtonScan = 0f;

        if (scene.name == "Battle")
        {
            if (activeMusic.clip != null && !IsBattleClip(activeMusic.clip))
            {
                fieldClip = activeMusic.clip;
                fieldTime = activeMusic.time;
            }

            PlayMusic(BattleClip(), library.battleVolume, 0f);
            return;
        }

        SoundLibrary.SceneMusic entry = library.MusicFor(scene.name);
        if (entry == null)
        {
            StopMusic();
            return;
        }

        float resume = entry.clip == fieldClip ? fieldTime : 0f;
        fieldClip = null;
        PlayMusic(entry.clip, entry.volume, resume);
    }

    private AudioClip BattleClip()
    {
        BattleEncounterData encounter = BattleState.pendingEncounter != null ? BattleState.pendingEncounter : BattleState.activeEncounter;
        if (encounter != null && encounter.IsStoryBattle && library.battleBoss != null && HasBoss(encounter)) return library.battleBoss;
        bool elite = BattleState.activeLevelBonus > 0 || (encounter != null && (encounter.levelBonus > 0 || encounter.IsStoryBattle));
        return elite && library.battleElite != null ? library.battleElite : library.battle;
    }

    private static bool HasBoss(BattleEncounterData encounter)
    {
        foreach (GameObject prefab in encounter.enemyPrefabs)
        {
            EnemyBattle enemy = prefab != null ? prefab.GetComponent<EnemyBattle>() : null;
            if (enemy != null && enemy.HasPhases) return true;
        }

        return false;
    }

    private bool IsBattleClip(AudioClip clip) =>
        clip == library.battle || clip == library.battleElite || clip == library.battleBoss;

    private void PlayMusic(AudioClip clip, float volume, float startTime)
    {
        if (clip == null)
        {
            StopMusic();
            return;
        }

        if (activeMusic.clip == clip && activeMusic.isPlaying)
        {
            activeVolume = volume;
            return;
        }

        AudioSource next = activeMusic == musicA ? musicB : musicA;
        next.clip = clip;
        next.time = Mathf.Clamp(startTime, 0f, Mathf.Max(0f, clip.length - 0.1f));
        next.volume = 0f;
        next.Play();

        if (fade != null) StopCoroutine(fade);
        fade = StartCoroutine(Crossfade(activeMusic, next, volume, 1.2f));
        activeMusic = next;
        activeVolume = volume;
    }

    private void StopMusic()
    {
        if (fade != null) StopCoroutine(fade);
        fade = StartCoroutine(Crossfade(activeMusic, null, 0f, 0.8f));
    }

    private IEnumerator Crossfade(AudioSource from, AudioSource to, float targetVolume, float duration)
    {
        float fromStart = from != null ? from.volume : 0f;
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            float k = t / duration;
            if (from != null) from.volume = Mathf.Lerp(fromStart, 0f, k);
            if (to != null) to.volume = Mathf.Lerp(0f, targetVolume * GameSettings.MusicVolume, k);
            yield return null;
        }

        if (from != null && from != to)
        {
            from.Stop();
            from.clip = null;
        }

        if (to != null) to.volume = targetVolume * GameSettings.MusicVolume;
        fade = null;
    }

    // -------------------
    // Efek suara
    // -------------------
    public static void Play(string id, float volumeScale = 1f) => Instance?.PlayInternal(id, volumeScale, false);

    // Bunyi UI tetap terdengar walau game dijeda (menu Pause).
    public static void PlayUi(string id, float volumeScale = 1f) => Instance?.PlayInternal(id, volumeScale, true);

    public static AudioClip Clip(string id)
    {
        SoundLibrary.Sfx entry = Instance != null && Instance.library != null ? Instance.library.Find(id) : null;
        return entry != null && entry.clips.Length > 0 ? entry.clips[0] : null;
    }

    private void PlayInternal(string id, float volumeScale, bool ui)
    {
        SoundLibrary.Sfx entry = library != null ? library.Find(id) : null;
        if (entry == null || entry.clips.Length == 0) return;

        AudioClip clip = entry.clips[Random.Range(0, entry.clips.Length)];
        if (clip == null) return;

        AudioSource source = ui ? uiSource : sfxSource;
        source.pitch = 1f + Random.Range(-entry.pitchJitter, entry.pitchJitter);
        source.PlayOneShot(clip, entry.volume * volumeScale * GameSettings.SfxVolume);
    }

    // Quest diterima, maju, atau selesai: bunyi pena menulis di jurnal.
    private float nextQuestSound;

    private void OnQuestChanged(string questId)
    {
        if (string.IsNullOrEmpty(questId) || Time.unscaledTime < nextQuestSound || Time.unscaledTime < quietUntil) return;
        nextQuestSound = Time.unscaledTime + 0.8f;
        PlayUi("quest_update");
    }

    private void OnItemAdded(InventoryItemData item)
    {
        if (item == null || Time.unscaledTime < quietUntil) return;

        string key = (item.itemId + " " + item.itemName).ToLowerInvariant();
        string id =
            key.Contains("key") ? "pickup_key" :
            key.Contains("page") || key.Contains("letter") || key.Contains("note") || key.Contains("ledger") ? "pickup_paper" :
            key.Contains("bread") || key.Contains("roti") || key.Contains("apel") || key.Contains("keju") ? "pickup_food" :
            "pickup";
        Play(id);
    }

    private void Update()
    {
        // Volume musik mengikuti Settings tanpa menunggu lagu berikutnya.
        if (fade == null && activeMusic != null && activeMusic.isPlaying)
        {
            activeMusic.volume = activeVolume * GameSettings.MusicVolume;
        }

        if (Time.unscaledTime >= nextButtonScan)
        {
            nextButtonScan = Time.unscaledTime + 0.75f;
            foreach (Button button in FindObjectsByType<Button>(FindObjectsInactive.Include))
            {
                if (button.GetComponent<UiButtonSound>() == null) button.gameObject.AddComponent<UiButtonSound>();
            }
        }
    }
}
