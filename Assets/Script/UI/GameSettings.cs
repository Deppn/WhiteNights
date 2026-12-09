using System;
using System.IO;
using UnityEngine;

/// <summary>
/// Pengaturan pemain (volume, selalu lari, kecepatan battle). Disimpan di
/// file settings.json terpisah dari save game, jadi tidak ikut terhapus saat
/// New Game menghapus PlayerPrefs.
/// </summary>
[Serializable]
public sealed class GameSettings
{
    public float masterVolume = 1f;
    public float musicVolume = 0.7f;
    public float sfxVolume = 0.9f;
    public bool alwaysRun;
    public bool npcRoaming = true;
    public bool freeCamera = true;
    public bool mouseLook = true;
    public float cameraSensitivity = 1f;
    public int frameRateLimit = 60;
    public float battleSpeed = 1f;

    private static GameSettings current;

    private static string FilePath => Path.Combine(Application.persistentDataPath, "settings.json");

    public static GameSettings Current
    {
        get
        {
            if (current == null) Load();
            return current;
        }
    }

    public static float MasterVolume
    {
        get => Current.masterVolume;
        set
        {
            Current.masterVolume = Mathf.Clamp01(value);
            AudioListener.volume = Current.masterVolume;
            Save();
        }
    }

    public static float MusicVolume
    {
        get => Current.musicVolume;
        set
        {
            Current.musicVolume = Mathf.Clamp01(value);
            Save();
        }
    }

    public static float SfxVolume
    {
        get => Current.sfxVolume;
        set
        {
            Current.sfxVolume = Mathf.Clamp01(value);
            Save();
        }
    }

    // Kamera bebas (klik kanan + geser, scroll zoom). OFF = 4 sisi tetap.
    public static bool FreeCamera
    {
        get => Current.freeCamera;
        set
        {
            Current.freeCamera = value;
            Save();
        }
    }

    // Gaya Genshin: mouse langsung memutar kamera (kursor dikunci; tahan Alt
    // untuk memunculkan kursor). OFF = putar dengan klik kanan + geser.
    public static bool MouseLook
    {
        get => Current.mouseLook;
        set
        {
            Current.mouseLook = value;
            Save();
        }
    }

    // 30/60/120 FPS, 0 = tanpa batas (FrameRateLimiter).
    public static int FrameRateLimit
    {
        get => Current.frameRateLimit < 0 ? 60 : Current.frameRateLimit;
        set
        {
            Current.frameRateLimit = Mathf.Max(0, value);
            Save();
            FrameRateLimiter.Apply();
        }
    }

    public static float CameraSensitivity
    {
        get => Current.cameraSensitivity <= 0f ? 1f : Current.cameraSensitivity;
        set
        {
            Current.cameraSensitivity = Mathf.Clamp(value, 0.25f, 3f);
            Save();
        }
    }

    // OFF: NPC kota diam di titiknya (tidak mondar-mandir); tetap menghadap pemain saat diajak bicara.
    public static bool NpcRoaming
    {
        get => Current.npcRoaming;
        set
        {
            Current.npcRoaming = value;
            Save();
        }
    }

    public static bool AlwaysRun
    {
        get => Current.alwaysRun;
        set
        {
            Current.alwaysRun = value;
            Save();
        }
    }

    // 1 = normal, 2 = cepat (Tab di battle).
    public static float BattleSpeed
    {
        get => Current.battleSpeed > 1.5f ? 2f : 1f;
        set
        {
            Current.battleSpeed = value > 1.5f ? 2f : 1f;
            Save();
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void ApplyOnStart()
    {
        AudioListener.volume = Current.masterVolume;
    }

    private static void Load()
    {
        try
        {
            current = File.Exists(FilePath) ? JsonUtility.FromJson<GameSettings>(File.ReadAllText(FilePath)) : null;
        }
        catch (Exception exception)
        {
            Debug.LogWarning("[Settings] settings.json tidak terbaca, memakai bawaan: " + exception.Message);
            current = null;
        }

        current ??= new GameSettings();
    }

    private static void Save()
    {
        try
        {
            File.WriteAllText(FilePath, JsonUtility.ToJson(Current, true));
        }
        catch (Exception exception)
        {
            Debug.LogWarning("[Settings] Gagal menyimpan settings.json: " + exception.Message);
        }
    }
}
