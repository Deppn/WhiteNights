using UnityEngine;

/// <summary>
/// Kontrol uji program di Inspector (ada di objek PersistentGameSystems).
/// Saat Play: ubah level dan HP Ivo/Wren/Corin langsung di field di bawah; perintah
/// lain ada di menu titik tiga (⋮) komponen ini. HP maksimum, ATK, dan DEF per level
/// diatur di aset Resources/PartyStats.
/// </summary>
public sealed class TesterControls : MonoBehaviour
{
    [Header("Level Party (ubah saat Play, langsung berlaku)")]
    [Range(1, PartyProgress.MaxLevel)] public int levelIvo = 1;
    [Range(1, PartyProgress.MaxLevel)] public int levelWren = 1;
    [Range(1, PartyProgress.MaxLevel)] public int levelCorin = 1;

    [Header("HP Sekarang (di luar battle; maks. mengikuti level)")]
    [Min(0)] public int hpIvo;
    [Min(0)] public int hpWren;
    [Min(0)] public int hpCorin;

    [Header("Statistik Saat Ini (hanya tampil)")]
    [TextArea(3, 4)] public string stats;

    [Header("Tambah Item (⋮ > Tambah Item)")]
    [Tooltip("Item ID: BrokenKey (Rusty Key), RepairedKey, VaultKey, SouthShelfKey, OldIronKey, LedgerPage, HalmHat, SunBread.")]
    public string itemId = "VaultKey";
    [Min(1)] public int itemAmount = 1;

    [Header("Cheat (langsung berlaku, tersimpan)")]
    [Tooltip("Setiap serangan langsung mengalahkan musuh.")]
    public bool oneHit;
    [Tooltip("Party tidak menerima damage.")]
    public bool invincible;
    [Tooltip("Glow selalu kembali penuh setelah dipakai.")]
    public bool infiniteGlow;
    [Tooltip("Semua 14 Lantern Charm dianggap dimiliki (Satchel dan Install).")]
    public bool ownAllCharms;

    [Header("Charm (⋮ > Charm: ...)")]
    [LanternCharmId] public string charmId = "";

    [Header("Battle (⋮ > Battle: ...)")]
    [Tooltip("Damage untuk perintah Battle: Damage Musuh.")]
    [Min(1)] public int enemyDamage = 500;

    private bool ready;

    private void Start()
    {
        ReadValues();
        PartyProgress.Changed += ReadValues;
        ready = true;
    }

    private void OnDestroy()
    {
        PartyProgress.Changed -= ReadValues;
    }

    // Field Inspector mengikuti keadaan sebenarnya (mis. setelah battle atau tidur).
    private void ReadValues()
    {
        levelIvo = PartyProgress.Level(PartyMemberId.Ivo);
        levelWren = PartyProgress.Level(PartyMemberId.Wren);
        levelCorin = PartyProgress.Level(PartyMemberId.Corin);
        hpIvo = PartyProgress.CurrentHp(PartyMemberId.Ivo);
        hpWren = PartyProgress.CurrentHp(PartyMemberId.Wren);
        hpCorin = PartyProgress.CurrentHp(PartyMemberId.Corin);
        stats = Line(PartyMemberId.Ivo) + "\n" + Line(PartyMemberId.Wren) + "\n" + Line(PartyMemberId.Corin);
        oneHit = BattleCheats.OneHit;
        invincible = BattleCheats.Invincible;
        infiniteGlow = BattleCheats.InfiniteGlow;
        ownAllCharms = Lanternworks.DebugOwnAllCharms;
    }

    private static string Line(PartyMemberId id)
    {
        MemberStats s = PartyProgress.Stats(id);
        return $"{id}: Lv {PartyProgress.Level(id)}  HP {PartyProgress.CurrentHp(id)}/{s.maxHp}  ATK {s.atk}  DEF {s.def}";
    }

    private void OnValidate()
    {
        if (!Application.isPlaying || !ready) return;
        ApplyLevel(PartyMemberId.Ivo, levelIvo);
        ApplyLevel(PartyMemberId.Wren, levelWren);
        ApplyLevel(PartyMemberId.Corin, levelCorin);
        ApplyHp(PartyMemberId.Ivo, hpIvo);
        ApplyHp(PartyMemberId.Wren, hpWren);
        ApplyHp(PartyMemberId.Corin, hpCorin);

        if (BattleCheats.OneHit != oneHit) BattleCheats.OneHit = oneHit;
        if (BattleCheats.Invincible != invincible) BattleCheats.Invincible = invincible;
        if (BattleCheats.InfiniteGlow != infiniteGlow) BattleCheats.InfiniteGlow = infiniteGlow;
        if (Lanternworks.DebugOwnAllCharms != ownAllCharms) Lanternworks.DebugOwnAllCharms = ownAllCharms;
    }

    private static void ApplyLevel(PartyMemberId id, int level)
    {
        if (PartyProgress.Level(id) == level) return;
        PartyProgress.DebugSetExp(id, PartyProgress.ExpForLevel(id, level));
        Debug.Log($"[TesterControls] {id} sekarang level {level}.");
    }

    private static void ApplyHp(PartyMemberId id, int hp)
    {
        hp = Mathf.Min(hp, PartyProgress.Stats(id).maxHp);
        if (PartyProgress.CurrentHp(id) == hp) return;
        PartyProgress.SetHp(id, hp);
        Debug.Log($"[TesterControls] HP {id} sekarang {hp}.");
    }

    [ContextMenu("Pulihkan HP Party")]
    private void HealParty()
    {
        PartyProgress.RestAll();
        Debug.Log("[TesterControls] HP party dipulihkan.");
    }

    [ContextMenu("Semua Level 20")]
    private void MaxLevels()
    {
        ApplyLevel(PartyMemberId.Ivo, PartyProgress.MaxLevel);
        ApplyLevel(PartyMemberId.Wren, PartyProgress.MaxLevel);
        ApplyLevel(PartyMemberId.Corin, PartyProgress.MaxLevel);
    }

    [ContextMenu("Tambah Item")]
    private void GiveItem()
    {
        InventoryManager inventory = InventoryManager.Instance;
        InventoryItemData item = inventory != null ? inventory.FindItemData(itemId) : null;
        if (item == null) { Debug.LogWarning($"[TesterControls] Item '{itemId}' tidak ditemukan."); return; }
        inventory.AddItem(item, itemAmount);
        Debug.Log($"[TesterControls] {itemAmount}x {itemId} ditambahkan.");
    }

    [ContextMenu("Charm: Miliki Charm Ini")]
    private void GiveCharm()
    {
        LanternCharm charm = LanternCharmCatalog.Find(charmId);
        if (charm == null) { Debug.LogWarning("[TesterControls] Pilih charm di field Charm Id."); return; }
        Lanternworks.SetCheatOwned(charm.id, true);
        Debug.Log($"[TesterControls] {charm.name} sekarang dimiliki.");
    }

    [ContextMenu("Charm: Lepas Charm Ini")]
    private void RemoveCharm()
    {
        Lanternworks.SetCheatOwned(charmId, false);
        Debug.Log($"[TesterControls] Cheat charm {charmId} dilepas.");
    }

    [ContextMenu("Charm: Buka Semua Frame Lentera")]
    private void UnlockFrames()
    {
        InventoryManager inventory = InventoryManager.Instance;
        if (inventory == null) return;
        foreach (string id in new[] { SkillDatabase.RelicWisdom, SkillDatabase.RelicDeath, SkillDatabase.RelicTime })
        {
            InventoryItemData item = inventory.FindItemData(id);
            if (item != null && !inventory.HasItemById(id, 1)) inventory.AddItem(item, 1);
        }
        Debug.Log("[TesterControls] Frame Lens, Shield, dan Reflector terbuka.");
    }

    // -------------------
    // Saat battle berlangsung
    // -------------------
    [ContextMenu("Battle: Pulihkan HP Party")]
    private void BattleHeal()
    {
        if (!InBattle()) return;
        foreach (PlayerBattle member in BattleManager.instance.party)
        {
            if (member == null || !member.HasOwnHp) continue;
            if (member.IsDead) member.Revive(100f);
            else member.Heal(member.maxHP);
        }
    }

    [ContextMenu("Battle: Glow Penuh")]
    private void BattleFullGlow()
    {
        if (!InBattle() || BattleManager.instance.Lantern == null) return;
        BattleLantern lantern = BattleManager.instance.Lantern;
        lantern.Gain(lantern.CapacityHalves);
    }

    [ContextMenu("Battle: Damage Musuh")]
    private void BattleDamageEnemies()
    {
        if (!InBattle()) return;
        foreach (EnemyBattle enemy in BattleManager.instance.enemies.ToArray())
        {
            if (enemy != null && !enemy.IsDead) enemy.TakeDamage(enemyDamage);
        }
    }

    [ContextMenu("Battle: Kalahkan Semua Musuh")]
    private void BattleWin()
    {
        if (!InBattle()) return;
        foreach (EnemyBattle enemy in BattleManager.instance.enemies.ToArray())
        {
            if (enemy != null && !enemy.IsDead) enemy.TakeDamage(enemy.CurrentHP);
        }
    }

    private static bool InBattle()
    {
        if (BattleManager.instance != null) return true;
        Debug.LogWarning("[TesterControls] Perintah ini hanya untuk saat battle berlangsung.");
        return false;
    }
}
