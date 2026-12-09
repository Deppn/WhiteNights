using UnityEngine;

/// <summary>
/// Teks identitas game untuk jendela About dan kredit penutup (Resources/GameInfo).
/// </summary>
[CreateAssetMenu(menuName = "White Nights/Game Info")]
public sealed class GameInfo : ScriptableObject
{
    public string title = "White Nights";
    [TextArea(1, 3)] public string tagline = "A 2.5D narrative RPG with turn-based combat for PC";
    [Tooltip("Nama dan NIM pengembang.")]
    public string developer = "Deven Yudinho  (535230035)";
    [Tooltip("Satu dosen pembimbing per baris.")]
    [TextArea(2, 4)] public string supervisors = "Darius Andana Haris, S.Kom., M.T.I.\nIr. Jeanny Pragantha, M.Eng.";
    [TextArea(2, 4)] public string institution = "Game Development  ·  Faculty of Information Technology\nUniversitas Tarumanagara";

    [Header("Logo (Resources/UI)")]
    public Texture2D facultyLogo;
    public Texture2D gameDevLogo;

    private static GameInfo current;
    private static GameInfo fallback;

    public static GameInfo Current
    {
        get
        {
            if (current == null) current = Resources.Load<GameInfo>("GameInfo");
            if (current != null) return current;
            if (fallback == null) fallback = CreateInstance<GameInfo>();
            return fallback;
        }
    }

    public Texture2D FacultyLogo => facultyLogo != null ? facultyLogo : Resources.Load<Texture2D>("UI/FtiUntarLogo");
    public Texture2D GameDevLogo => gameDevLogo != null ? gameDevLogo : Resources.Load<Texture2D>("UI/GameDevLogo");
}
