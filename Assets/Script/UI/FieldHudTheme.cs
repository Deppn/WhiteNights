using UnityEngine;

/// <summary>
/// Gambar HUD field (village dan dungeon), dibuat bridge setup-field-hud dari
/// pack E:\WHITE: cincin emas heroicui untuk minimap dan potret, bar HP dan
/// penanda peta Wenrexa Dark Templar. Disimpan di Resources/FieldHudTheme.
/// </summary>
[CreateAssetMenu(menuName = "White Nights/Field HUD Theme")]
public sealed class FieldHudTheme : ScriptableObject
{
    [Header("Minimap")]
    public Sprite ringGold;
    public Sprite ringThin;
    public Sprite circleMask;
    public Sprite disc;
    public Sprite playerArrow;
    public Sprite northMarker;

    [Header("Penanda minimap")]
    public Sprite markerQuest;
    public Sprite markerReady;
    public Sprite markerEnemy;
    public Sprite markerElite;
    public Sprite markerExit;
    public Sprite markerGoal;
    public Sprite markerRest;

    [Header("Bar")]
    public Sprite barHealth;
    public Sprite barBack;

    [Header("Party (Ivo, Wren, Corin)")]
    public Sprite[] portraits = new Sprite[3];

    [Header("Minimap (pengaturan)")]
    [Tooltip("Jangkauan minimap dalam meter dari posisi Ivo.")]
    [Min(1f)] public float mapRange = 24f;
    [Tooltip("Ukuran minimap di layar (piksel UI).")]
    [Min(50f)] public float mapSize = 250f;
    [Tooltip("Resolusi tekstur minimap.")]
    [Min(32)] public int mapTexture = 256;
    [Tooltip("Berapa kali minimap digambar ulang per detik.")]
    [Min(1f)] public float mapRendersPerSecond = 12f;

    [Header("Warna teks HUD")]
    public Color gold = new Color32(242, 212, 138, 255);
    public Color parchment = new Color32(255, 243, 205, 255);
    public Color muted = new Color32(201, 182, 138, 255);

    [Header("Nama NPC di atas kepala")]
    [Tooltip("Nama NPC tampil bila Ivo sedekat ini (meter).")]
    [Min(0f)] public float npcNameDistance = 16f;
    [Min(0f)] public float npcNameGap = 0.16f;
    [Tooltip("Jarak tanda ! / ? di atas nama.")]
    [Min(0f)] public float npcMarkerGap = 0.5f;

    private static FieldHudTheme current;

    public static FieldHudTheme Current => current != null ? current : current = Resources.Load<FieldHudTheme>("FieldHudTheme");
}
