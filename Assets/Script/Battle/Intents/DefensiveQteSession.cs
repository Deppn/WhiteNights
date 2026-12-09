using System.Collections.Generic;
using UnityEngine;

public enum QteResult
{
    Running = 0,
    Success = 1,
    Fail = 2
}

// Logika satu QTE bertahan tanpa UI (proposal subbab 2.2.8 dan 3.1.2.2.2):
// - Timing: penanda bergerak sekali dari kiri ke kanan; tekan tombol arah
//   yang diminta saat penanda berada di area sasaran.
// - Sequence: tekan urutan tombol arah sebelum waktu habis.
// Salah tombol, terlalu cepat/lambat, atau waktu habis = gagal (damage
// normal, tanpa penalti tambahan). Arah: 0 atas, 1 bawah, 2 kiri, 3 kanan
// (tombol panah atau WASD).
public sealed class DefensiveQteSession
{
    public const float TimingDuration = 1.3f;
    public const float TimingZoneWidth = 0.16f;
    public const float TimingZoneMin = 0.45f;
    public const float TimingZoneMax = 0.8f;
    public const float SequenceBaseTime = 0.9f;
    public const float SequenceTimePerKey = 0.55f;

    private readonly List<int> keys = new List<int>();

    public QteTemplate Template { get; }
    public float Duration { get; }
    public float Elapsed { get; private set; }
    public QteResult Result { get; private set; }

    // Timing
    public float ZoneStart { get; }
    public float ZoneEnd => ZoneStart + TimingZoneWidth;
    public float Marker => Mathf.Clamp01(Elapsed / Duration);

    // Sequence (Timing memakai satu kunci: Keys[0])
    public IReadOnlyList<int> Keys => keys;
    public int Index { get; private set; }
    public float TimeLeft01 => Mathf.Clamp01(1f - Elapsed / Duration);

    public bool IsTiming => Template == QteTemplate.Timing;

    public DefensiveQteSession(QteTemplate template, int length, System.Random random, float timeScale = 1f)
    {
        random ??= new System.Random();
        Template = template == QteTemplate.Sequence ? QteTemplate.Sequence : QteTemplate.Timing;

        int count = IsTiming ? 1 : Mathf.Clamp(length, 2, 8);
        for (int i = 0; i < count; i++)
        {
            keys.Add(random.Next(4));
        }

        if (IsTiming)
        {
            Duration = TimingDuration;
            ZoneStart = Mathf.Lerp(TimingZoneMin, TimingZoneMax - TimingZoneWidth, (float)random.NextDouble());
        }
        else
        {
            Duration = SequenceBaseTime + SequenceTimePerKey * count;
        }

        Duration *= Mathf.Clamp(timeScale, 0.2f, 2f);
    }

    public void Tick(float deltaTime)
    {
        if (Result != QteResult.Running)
        {
            return;
        }

        Elapsed += Mathf.Max(0f, deltaTime);

        if (Elapsed >= Duration)
        {
            Elapsed = Duration;
            Result = QteResult.Fail;
        }
    }

    public void Press(int direction)
    {
        if (Result != QteResult.Running || direction < 0 || direction > 3)
        {
            return;
        }

        if (IsTiming)
        {
            bool inZone = Marker >= ZoneStart && Marker <= ZoneEnd;
            Result = direction == keys[0] && inZone ? QteResult.Success : QteResult.Fail;
            return;
        }

        if (direction != keys[Index])
        {
            Result = QteResult.Fail;
            return;
        }

        Index++;
        if (Index >= keys.Count)
        {
            Result = QteResult.Success;
        }
    }

    public static string Glyph(int direction)
    {
        switch (direction)
        {
            case 0: return "↑";
            case 1: return "↓";
            case 2: return "←";
            default: return "→";
        }
    }

    public static string KeyName(int direction)
    {
        switch (direction)
        {
            case 0: return "W";
            case 1: return "S";
            case 2: return "A";
            default: return "D";
        }
    }
}
