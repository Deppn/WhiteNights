using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Daftar musik dan efek suara game (Resources/SoundLibrary), dipakai
/// AudioDirector. Musik dipilih menurut awalan nama scene; efek suara
/// dipanggil lewat id (mis. "ui_click", "hit", "brighten").
/// Diisi otomatis oleh Tools > Audio > Pasang Aset Audio (bridge
/// setup-white-assets), boleh disunting langsung di Inspector.
/// </summary>
[CreateAssetMenu(fileName = "SoundLibrary", menuName = "Audio/Sound Library")]
public sealed class SoundLibrary : ScriptableObject
{
    [Serializable]
    public sealed class SceneMusic
    {
        [Tooltip("Awalan nama scene, mis. \"Dungeon 1\" untuk Dungeon 1.1 dan 1.2.")]
        public string scenePrefix;
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 0.6f;
    }

    [Serializable]
    public sealed class Sfx
    {
        public string id;
        public AudioClip[] clips = Array.Empty<AudioClip>();
        [Range(0f, 1f)] public float volume = 1f;
        [Range(0f, 0.3f)] public float pitchJitter = 0.05f;
    }

    public List<SceneMusic> sceneMusic = new List<SceneMusic>();

    [Header("Battle")]
    public AudioClip battle;
    public AudioClip battleElite;
    public AudioClip battleBoss;
    [Range(0f, 1f)] public float battleVolume = 0.65f;

    public List<Sfx> sfx = new List<Sfx>();

    public SceneMusic MusicFor(string sceneName)
    {
        SceneMusic best = null;
        foreach (SceneMusic entry in sceneMusic)
        {
            if (entry == null || entry.clip == null || string.IsNullOrEmpty(entry.scenePrefix)) continue;
            if (!sceneName.StartsWith(entry.scenePrefix, StringComparison.OrdinalIgnoreCase)) continue;
            if (best == null || entry.scenePrefix.Length > best.scenePrefix.Length) best = entry;
        }

        return best;
    }

    public Sfx Find(string id)
    {
        foreach (Sfx entry in sfx)
        {
            if (entry != null && entry.id == id) return entry;
        }

        return null;
    }
}
