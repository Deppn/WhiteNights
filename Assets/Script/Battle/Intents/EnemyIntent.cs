using UnityEngine;

// Jenis intent di atas musuh (proposal subbab 3.1.2.2.2): serangan biasa,
// serangan berat, beberapa hit, serangan ke seluruh tim, atau bersiap.
public enum IntentKind
{
    Attack = 0,
    Heavy = 1,
    MultiHit = 2,
    Area = 3,
    Charging = 4,

    // Aksi berikutnya dibatalkan Quench.
    Cancelled = 5,

    // Bos berganti fase (Dream Dragon: Enrage, lalu Frenzy).
    PhaseShift = 6
}

// Satu aksi musuh berikutnya: memakai jurus, atau aksi bersiap (charge)
// sebelum jurus wind-up seperti Freezing Howl dan Drake Charge.
public readonly struct EnemyAction
{
    // Pengali damage mulai dianggap serangan berat.
    public const float HeavyMultiplier = 1.5f;

    public readonly SkillData move;
    public readonly bool charge;
    public readonly bool cancelled;

    // Pergantian fase bos: fase baru (0 = bukan pergantian fase) dan apakah
    // rak runtuh (Falling Shelves, sekali saat pertama masuk fase 2).
    public readonly int phase;
    public readonly bool fallingShelves;

    public EnemyAction(SkillData move, bool charge, bool cancelled = false)
    {
        this.move = move;
        this.charge = charge;
        this.cancelled = cancelled;
        phase = 0;
        fallingShelves = false;
    }

    public static EnemyAction PhaseShift(int newPhase, bool shelves) => new EnemyAction(newPhase, shelves);

    private EnemyAction(int newPhase, bool shelves)
    {
        move = null;
        charge = false;
        cancelled = false;
        phase = newPhase;
        fallingShelves = shelves;
    }

    public bool HasMove => move != null;

    public bool IsPhaseShift => phase > 0;

    // Ada sesuatu yang perlu ditampilkan sebagai intent.
    public bool IsVisible => HasMove || IsPhaseShift;

    // QTE bertahan hanya untuk serangan yang benar-benar dilepas.
    public bool HasQte => move != null && !charge && !cancelled && move.UsesQte;

    public IntentKind Kind
    {
        get
        {
            if (IsPhaseShift) return IntentKind.PhaseShift;
            if (move == null) return IntentKind.Attack;
            if (cancelled) return IntentKind.Cancelled;
            if (charge) return IntentKind.Charging;
            if (move.targetType == SkillTargetType.AllAllies) return IntentKind.Area;
            if (move.hitCount > 1) return IntentKind.MultiHit;
            return move.damageMultiplier >= HeavyMultiplier ? IntentKind.Heavy : IntentKind.Attack;
        }
    }

    public string Label
    {
        get
        {
            string label;
            switch (Kind)
            {
                case IntentKind.Charging: label = "Charging"; break;
                case IntentKind.Cancelled: label = "Quenched"; break;
                case IntentKind.PhaseShift: label = phase >= 3 ? "Frenzy" : "Enrage"; break;
                case IntentKind.Area: label = "All"; break;
                case IntentKind.MultiHit: label = move.hitCount + " Hits"; break;
                case IntentKind.Heavy: label = "Heavy"; break;
                default: label = "Attack"; break;
            }

            return HasQte ? label + " · QTE" : label;
        }
    }

    public Color Color => ColorOf(Kind);

    public static Color ColorOf(IntentKind kind)
    {
        switch (kind)
        {
            case IntentKind.Heavy: return new Color(1f, 0.62f, 0.3f);
            case IntentKind.MultiHit: return new Color(1f, 0.84f, 0.45f);
            case IntentKind.Area: return new Color(1f, 0.47f, 0.42f);
            case IntentKind.Charging: return new Color(0.78f, 0.62f, 1f);
            case IntentKind.Cancelled: return new Color(0.62f, 0.66f, 0.72f);
            case IntentKind.PhaseShift: return new Color(1f, 0.36f, 0.55f);
            default: return new Color(0.93f, 0.9f, 0.84f);
        }
    }
}
