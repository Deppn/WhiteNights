using UnityEngine;

/// <summary>
/// Animasi sprite sederhana: memutar daftar frame secara berulang pada
/// SpriteRenderer yang sama. Dipakai Darius (bos rahasia) di Easter dan di battle.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(SpriteRenderer))]
public sealed class SpriteFrameLoop : MonoBehaviour
{
    [Tooltip("Frame yang diputar berurutan, lalu kembali ke awal.")]
    public Sprite[] frames;

    [Tooltip("Frame per detik.")]
    [Min(0.1f)] public float framesPerSecond = 3f;

    [Tooltip("ON: urutan bolak-balik (1-2-3-2-1), cocok untuk frame jalan di tempat.")]
    public bool pingPong = true;

    private SpriteRenderer spriteRenderer;
    private float time;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    private void Update()
    {
        if (frames == null || frames.Length == 0) return;

        time += Time.deltaTime * framesPerSecond;
        int step = Mathf.FloorToInt(time);
        int index;

        if (pingPong && frames.Length > 1)
        {
            int cycle = (frames.Length - 1) * 2;
            int t = step % cycle;
            index = t < frames.Length ? t : cycle - t;
        }
        else
        {
            index = step % frames.Length;
        }

        if (frames[index] != null) spriteRenderer.sprite = frames[index];
    }
}
