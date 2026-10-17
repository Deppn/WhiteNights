using System.Collections.Generic;
using UnityEngine;

// Logika minigame Falling Shelves tanpa UI (proposal subbab 3.1.2.5.1,
// Gambar 3.22): pemain menggerakkan cahaya lentera di arena dan menghindari
// rak serta berkas surat yang jatuh sampai waktu habis. Setiap benturan
// dilaporkan sekali (lalu kebal sebentar); BattleManager yang mengurangi HP.
// Koordinat arena: titik (0,0) di tengah, y ke atas, satuan piksel UI.
public sealed class FallingShelvesSim
{
    public const float Duration = 15f;
    public const float ArenaWidth = 1100f;
    public const float ArenaHeight = 540f;
    public const float PlayerRadius = 14f;
    public const float PlayerSpeed = 520f;
    public const float FocusSpeed = 230f;
    public const float InvulnerableTime = 1f;
    public const float ShelfWarning = 0.7f;
    public const float ShelfHeight = 30f;
    public const float ShelfSpeed = 560f;

    public sealed class Hazard
    {
        public Vector2 position;
        public Vector2 size;
        public float speed;
        public float warning;
        public bool shelf;

        public bool Falling => warning <= 0f;
    }

    private readonly System.Random random;
    private readonly List<Hazard> hazards = new List<Hazard>();
    private float letterTimer = 0.4f;
    private float shelfTimer = 1.2f;

    public FallingShelvesSim(int seed)
    {
        random = new System.Random(seed);
        Player = new Vector2(0f, -ArenaHeight / 2f + 60f);
    }

    public Vector2 Player { get; private set; }
    public float Elapsed { get; private set; }
    public float Invulnerable { get; private set; }
    public int Hits { get; private set; }
    public bool Finished { get; private set; }
    public IReadOnlyList<Hazard> Hazards => hazards;
    public float TimeLeft => Mathf.Max(0f, Duration - Elapsed);

    // Satu langkah simulasi. Mengembalikan true kalau pemain baru saja terkena.
    public bool Step(float deltaTime, Vector2 move, bool focus)
    {
        if (Finished)
        {
            return false;
        }

        float dt = Mathf.Clamp(deltaTime, 0f, 0.05f);
        Elapsed += dt;
        Invulnerable = Mathf.Max(0f, Invulnerable - dt);

        if (move.sqrMagnitude > 1f) move.Normalize();
        Vector2 next = Player + move * (focus ? FocusSpeed : PlayerSpeed) * dt;
        Player = new Vector2(
            Mathf.Clamp(next.x, -ArenaWidth / 2f + PlayerRadius, ArenaWidth / 2f - PlayerRadius),
            Mathf.Clamp(next.y, -ArenaHeight / 2f + PlayerRadius, ArenaHeight / 2f - PlayerRadius)
        );

        if (Elapsed < Duration - 1f)
        {
            SpawnHazards(dt);
        }

        MoveHazards(dt);

        bool hit = false;
        if (Invulnerable <= 0f && Touching())
        {
            Hits++;
            Invulnerable = InvulnerableTime;
            hit = true;
        }

        if (Elapsed >= Duration)
        {
            Finished = true;
        }

        return hit;
    }

    // Selesai lebih awal (mis. seluruh tim ber-HP 0).
    public void Stop() => Finished = true;

    // Untuk tes: rak/berkas di posisi tertentu, langsung jatuh.
    public Hazard AddHazard(Vector2 position, Vector2 size, float speed, bool shelf, float warning = 0f)
    {
        var hazard = new Hazard { position = position, size = size, speed = speed, shelf = shelf, warning = warning };
        hazards.Add(hazard);
        return hazard;
    }

    private float Progress => Mathf.Clamp01(Elapsed / Duration);

    private float Range(float min, float max) => min + (float)random.NextDouble() * (max - min);

    private void SpawnHazards(float dt)
    {
        float top = ArenaHeight / 2f;

        // Berkas surat: kecil, sering, makin cepat.
        letterTimer -= dt;
        if (letterTimer <= 0f)
        {
            var size = new Vector2(24f, 32f);
            AddHazard(new Vector2(Range(-ArenaWidth / 2f + 20f, ArenaWidth / 2f - 20f), top + size.y), size,
                Range(250f, 380f) + 160f * Progress, false);
            letterTimer = Mathf.Lerp(0.42f, 0.17f, Progress);
        }

        // Rak: lebar, didahului tanda peringatan. Setelah separuh waktu, dua
        // rak sekaligus dengan celah di antaranya.
        shelfTimer -= dt;
        if (shelfTimer <= 0f)
        {
            float width = Range(220f, 380f);
            float x = Range(-ArenaWidth / 2f + width / 2f, ArenaWidth / 2f - width / 2f);
            AddHazard(new Vector2(x, top - ShelfHeight / 2f), new Vector2(width, ShelfHeight), ShelfSpeed, true, ShelfWarning);

            if (Progress > 0.45f)
            {
                float gap = Range(140f, 200f);
                float otherWidth = Range(220f, 340f);
                float otherX = x > 0f
                    ? x - width / 2f - gap - otherWidth / 2f
                    : x + width / 2f + gap + otherWidth / 2f;

                if (Mathf.Abs(otherX) + otherWidth / 2f <= ArenaWidth / 2f)
                {
                    AddHazard(new Vector2(otherX, top - ShelfHeight / 2f), new Vector2(otherWidth, ShelfHeight), ShelfSpeed, true, ShelfWarning);
                }
            }

            shelfTimer = Mathf.Lerp(2.3f, 1.4f, Progress);
        }
    }

    private void MoveHazards(float dt)
    {
        for (int i = hazards.Count - 1; i >= 0; i--)
        {
            Hazard hazard = hazards[i];

            if (!hazard.Falling)
            {
                hazard.warning -= dt;
                continue;
            }

            hazard.position.y -= hazard.speed * dt;

            if (hazard.position.y < -ArenaHeight / 2f - hazard.size.y)
            {
                hazards.RemoveAt(i);
            }
        }
    }

    // Lingkaran pemain vs kotak rak/berkas yang sedang jatuh.
    private bool Touching()
    {
        foreach (Hazard hazard in hazards)
        {
            if (!hazard.Falling)
            {
                continue;
            }

            Vector2 half = hazard.size / 2f;
            Vector2 closest = new Vector2(
                Mathf.Clamp(Player.x, hazard.position.x - half.x, hazard.position.x + half.x),
                Mathf.Clamp(Player.y, hazard.position.y - half.y, hazard.position.y + half.y)
            );

            if ((Player - closest).sqrMagnitude <= PlayerRadius * PlayerRadius)
            {
                return true;
            }
        }

        return false;
    }
}
