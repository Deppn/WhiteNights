# Panduan pasang komponen per scene

Panduan ini pasangan dari `Checklist_Lengkapi_Scene.md`. Isinya dua bagian:

- **Bagian 1, Resep:** cara memasang setiap jenis komponen. Langkahnya selalu sama, di scene mana pun.
- **Bagian 2, Per scene:** apa yang dipasang di tiap scene, lengkap dengan nilai field-nya. Setiap baris menunjuk ke nomor resep.

Kebiasaan yang membantu:

- **Ctrl+S** setelah tiap scene selesai.
- Jalankan **Tools > Audit > Audit Semua Scene** untuk mengecek apa yang masih kurang. Laporannya ada di `Artifacts/SceneAudit/report.md`.
- Panduan trigger tiap cutscene ada di `Assets/Script/Cutscene/README_TRIGGER_SEMUA_CUTSCENE.md`. Catatan yang sama tampil di Inspector director.

## Hari dan story stage

| Hari / Malam | 1 | 2 | 3 | 4 | 5 | 6 | 7 | Tamat |
|---|---|---|---|---|---|---|---|---|
| Story stage | 0 | 1 | 2 | 3 | 4 | 5 | 6 | 7 |

Director untuk Hari N memakai:

- **Play At Or After Story Stage** = N−1
- **Do Not Play At Or After Story Stage** = N

Tidur menaikkan stage 1 tingkat.

---

# Bagian 1 — Resep komponen

## R1. Cutscene (StoryCutsceneDirector)

1. Buka scene tujuan. Buka **Tools > Cutscene > Cutscene Builder**, buka malamnya, lalu klik **Bangun di Scene Ini** pada id yang diinginkan.
2. Hasilnya objek `Cutscene_<id>` berisi titik-titik `Points`. Geser titik-titik itu di Scene view ke posisi aktor.
3. Periksa Inspector director:
   - **Play At Or After Story Stage / Do Not Play At Or After Story Stage**: isi sesuai tabel di atas. Builder hanya mengisi otomatis untuk N1, jadi untuk N2–N7 isi sendiri.
   - **Required Cutscene Ids**: id cutscene sebelumnya. Rekomendasinya tertulis di kotak catatan Inspector.
   - **Play Only Once Per New Game**: ON.
   - **Set Story Stage When Finished**: OFF untuk semua cutscene, kecuali `N7_05_Ending` (ON, nilai 7).
4. Pilih cara memulai cutscene sesuai pemicunya:

   | Pemicu | Cara |
   |---|---|
   | Masuk scene | **Play Automatically On Scene Start** ON |
   | Masuk area | Auto OFF. Klik **Buat Trigger Area untuk Cutscene Ini**, lalu geser/ubah ukuran BoxCollider-nya ke jalur masuk |
   | Cutscene sebelumnya selesai | Auto OFF. Di director sebelumnya: **On Cutscene Finished** (+), drag director ini, pilih `StoryCutsceneDirector.PlayCutscene` |
   | Menang battle | Auto OFF. Isi **Cutscene After Victory** di encounter battle itu dengan id ini (R2). Director harus ada di scene tempat pemain kembali |
   | Bicara dengan NPC [F] | Auto OFF. Katalog TownNPC sudah menunjuk id ini, cukup bangun director-nya |
   | Quest diterima | Sama seperti NPC: quest di JSON sudah menunjuk cutscene-nya |
   | Minigame selesai | Auto OFF. Di minigame: **On Minigame Completed**, lalu `PlayCutscene` director ini |

5. Langkah yang perlu aset (SFX, munculkan objek, beri item) ditandai `[SFX: …]` / `[EVENT: …]` pada nama step. Isi lewat **Sfx On Step** / **On Step Reached**.

## R2. Battle (encounter + simbol musuh)

1. **Buat encounter:** *Project > klik kanan > Create > Battle > Battle Encounter*. Simpan di `Assets/Battle/Encounters/`, beri nama misalnya `N2_R3 Shadow Warden`.
   - **Enemy Prefabs:** isi sesuai peran.
     - Shadow Warden: `Assets/Battle/Keroco.prefab`
     - Snowolf: `Monster/prefabs/Emerald Direwolf`
     - Monarch: `Grotesque Monster`
     - Tyrannodrake: `Tyrannodrake`
   - **Recommended Level:** biarkan 0 (otomatis ikut malam).
   - **Reward Charm Id:** pilih dari dropdown kalau battle ini memberi charm.
   - **Cutscene After Victory:** isi kalau ada cutscene setelah menang.
2. **Atur formasi:** **Tools > Battle > Formasi Musuh (Battle Builder)**, pilih encounter, klik **Susun Otomatis…** atau **Simpan ke Encounter**.
3. **Taruh simbolnya:**
   1. Pilih marker battle-nya di Hierarchy (`…/Markers/Marker_B_…`), lalu tekan **F** di Scene view supaya kamera fokus ke situ.
   2. Jalankan **Tools > Battle > Taruh Musuh Roaming di Scene**. Simbol muncul di titik fokus kamera.
   3. Di simbol itu, isi **Encounter** dengan encounter tadi dan pastikan **Battle Scene Name** = `Battle`.
4. Musuh yang sudah dikalahkan tidak muncul lagi, jadi aman untuk area yang dilewati beberapa malam.

## R3. Quest trigger (QuestObjectiveTrigger)

Cara cepat:

1. Buka **Tools > Town > NPC Builder**, pilih NPC pemberi quest, lalu klik **Objek Quest**.
2. Objek dibuat di `TownQuestObjectives/<questId>/` dengan mode yang sudah benar: collect jadi Interact, event tanpa cutscene jadi EnterArea, dan event dengan cutscene jadi Manual.
3. Geser tiap objek ke tempatnya.

Setelah itu:

- **Interact** (bendera, lampion): beri visual. Taruh model/sprite bendera sebagai child objek trigger. **Hide After Use** ON akan menyembunyikannya setelah diambil.
- **EnterArea**: atur **Radius** sesuai luas area.
- **Manual**: tidak terpicu sendiri. Hubungkan event selesai minigame ke `QuestObjectiveTrigger.Fire` (R4).

## R4. Minigame

Panel UI-nya ada di `Assets/Prefab/Canvas/`:

| Minigame | Canvas | Contoh siap pakai |
|---|---|---|
| Chant Typing | `Canvas Chant` | Village Day (`Chant`) |
| Dial Combo Lock | `CanvasDial` | scene `3` |
| Taiko Rhythm | `Canvas Taiko` | `Easter` > `Minigame/Taiko` |
| QTE Sequence (Forge Rhythm) | `Canvas QTE` | `Easter` > `Minigame/QTE` |
| Rune Invaders (Sorting Rush) | `CanvasInvader` | `Easter` > `Minigame/Invader` |
| Picture Rearrange | `Canvas Puzzle` | scene `1` |
| Lock Picking | **belum ada panel** | belum dipakai di mana pun |

**Cara paling aman adalah menyalin contoh yang sudah jalan:**

1. Buka scene tujuan. Drag scene contoh (mis. `Easter`) dari Project ke Hierarchy supaya terbuka berdampingan.
2. Di scene contoh, pilih objek minigame **dan** instance Canvas-nya, lalu tekan **Ctrl+C**. Pilih scene tujuan di Hierarchy, lalu tekan **Ctrl+V**.
3. Klik kanan scene contoh, pilih **Remove Scene**, lalu **Don't Save**.
4. Periksa di objek minigame:
   - **Minigame Canvas Group** menunjuk panel di Canvas hasil paste. Isi ulang kalau tertulis None.
   - **Minigame Id**: ganti dengan nama unik, mis. `MG_Odell_Safe`.
   - **Interaction Trigger**: BoxCollider (Is Trigger ON) di objek yang didekati pemain.
   - **Required Start Item / Reward Item**: kosongkan kalau tidak perlu, atau isi item (R6).
5. Event:
   - **On Minigame Completed**, lalu `QuestObjectiveTrigger.Fire` (quest) atau `StoryCutsceneDirector.PlayCutscene` (cerita).
6. Pemain memulai minigame dengan menekan **F** di area trigger. Hanya Chant yang punya `StartFromEvent` dan bisa dimulai dari event.

**Supaya minigame baru bisa dimainkan setelah cutscene atau quest:**

1. Tambahkan `MinigameUnlockGate` di objek yang sama.
2. Isi **Gate Id** yang unik.
3. **Unlock Mode** = **ManualEvent**.
4. **Interaction Trigger** = collider minigame.
5. Di director pengantar: **On Cutscene Finished**, lalu `MinigameUnlockGate.UnlockFromEvent`.

## R5. Item di dunia (WorldItemPickup)

1. Buat GameObject (atau pakai model benda itu), lalu Add Component `WorldItemPickup` dan `BoxCollider` (Is Trigger).
2. Isi:
   - **Pickup Id** unik, mis. `Pickup_D1_2_HalmHat`.
   - **Item Data**: aset item (R6).
   - **Amount**.
   - **Require Interact Button** ON (tekan F).
3. *(Opsional)* Gunakan **On Item Picked Up** untuk memicu goal malam, membuka pintu, dan sejenisnya.

Kalau item didapat **dari cutscene** (mis. topi Halm saat `N2_06_Hat`):

1. Tambahkan `StoryCutsceneItemReward` di objek mana saja.
2. Isi **Reward Id** dan **Reward Item**.
3. Di director: **On Cutscene Finished**, lalu `StoryCutsceneItemReward.GiveReward`.

## R6. Aset item (InventoryItemData)

1. *Project > klik kanan > Create > Game Skripsi > Inventory Item*. Simpan di `Assets/Item/`.
2. Isi **Item Id** (unik dan persis), **Item Name** (bahasa Inggris), **Description**, **Icon**, dan **Is Quest Item** untuk item cerita.
3. Item yang dibutuhkan:

| Item Name | Item Id | Catatan |
|---|---|---|
| Rusty Key | `BrokenKey` | **pakai aset `BrokenOldKey`**, ganti Item Name saja |
| Repaired Key | `RepairedKey` | sudah ada (`RepairedKey.asset`) |
| Vault Key | `VaultKey` | baru |
| Halm's Hat | `HalmHat` | baru |
| South Shelf Key | `SouthShelfKey` | baru |
| Ledger Page | `LedgerPage` | baru (opsional) |
| Sun Bread | `SunBread` | baru, hadiah quest Mara/Dessa (id dari JSON) |
| Old Iron Key | `OldIronKey` | baru, hadiah quest Tobin |
| Brass Lens | `CoreFlame_Wisdom` | **aset `CoreFlame 1`**, ganti Item Name. Membuka Lens Frame |
| Wind Shield | `CoreFlame_Death` | **aset `CoreFlame 2`**. Membuka Shield Frame, Chain Lightning, Break Guard |
| Reflector Plate | `CoreFlame_Time` | **aset `CoreFlame 3`**. Membuka Reflector Frame |
| Wick Set | `CoreFlame_World` | **aset `CoreFlame 4`**. Full Lantern: Meteor, Finishing Blow, Coreflame Resonance |

Jangan ubah Item Id pada aset CoreFlame, karena kode memakai id itu.

Hadiah quest: tambahkan aset ke **Reward Items** pada TownNPC pemberinya. `SunBread` untuk Mara dan Dessa, `OldIronKey` untuk Tobin.

## R7. Puzzle pakai item (PuzzleItemSocket) dan pintu terkunci (DoorHingeFixed)

**Socket (mis. Drawer Lock):**

1. Contohnya prefab `DreamlockAltar.prefab`. Drag ke scene, atau Add Component `PuzzleItemSocket` ke objek laci.
2. Isi **Puzzle Id** yang unik dan **Required Item** (mis. Repaired Key). Hadiahnya diisi di **Hadiah Quest** (mis. Vault Key).
3. Pemain membuka inventory (**Tab**), memilih item, lalu **Use** di dekat socket.
4. **On Puzzle Solved** bisa membuka gerbang dan sejenisnya.

**Pintu terkunci:** di objek pintu, `DoorHingeFixed` > **Required Item** = kunci yang dibutuhkan. Pintu dari builder dungeon sudah memakai komponen ini; cukup isi item-nya.

## R8. Goal malam (ExpeditionGoal)

Goal menandai "tujuan malam ini tercapai", lalu objective berubah menjadi "Kembali ke desa" dan jalan pulang terbuka.

1. Buat objek `Goal_MalamN`, lalu Add Component `ExpeditionGoal`.
2. **Mode = Manual**, supaya hanya terpicu lewat event, tidak terpicu di malam yang salah.
3. **Objective Text**: buat umum (mis. "Telusuri Vault"), karena scene ini dilewati lagi di malam berikutnya.
4. Panggil `ExpeditionGoal.ReachGoal` dari event penutup malam itu: **On Cutscene Finished** cutscene terakhir, atau **On Item Picked Up**.

Satu scene cukup satu goal. Contoh yang sudah jalan: `Goal_Day1_RuangTerima` di Dungeon 1.1, dipanggil dari `N1_12`.

## R9. Batas per malam (portal dan penghalang)

- **Portal antar-area:** di `ScenePortal`, isi **Minimum Story Stage**. Pemain tidak bisa lewat sebelum malam itu. Contohnya portal Dungeon 1.1 → 1.2 = 1.
- **Penghalang fisik di tengah scene:** `StoryStageBarrier`, dengan **Minimum Story Stage** dan **Blocked Message**. Contohnya `Barrier_Malam1_JanganTurun`.
- **Pindah scene dari event** (mis. setelah cutscene):
  1. Buat `ScenePortal` dengan BoxCollider kecil di tempat yang tidak bisa diinjak, mis. Y −50.
  2. Isi **Target Scene Name** dan **Target Spawn Id**.
  3. Panggil `ScenePortal.EnterFromEvent` dari **On Cutscene Finished**.

## R10. Spawn point (SceneSpawnPoint)

Buat objek kosong di titik muncul (hadapkan ke arah jalan), lalu Add Component `SceneSpawnPoint` dan isi **Spawn Id** yang unik. Portal, gerobak, dan tidur memakai id ini.

## R11. NPC kota (TownNPC)

Buka **Tools > Town > NPC Builder**, pilih NPC, lalu klik **Bangun NPC**. Hari, posisi, dialog, dan quest dibaca dari JSON. Tombol lainnya:

- **Titik per Hari**: mengatur posisi tiap hari.
- **Rute Masuk + Patroli**: membuat jalur jalan NPC.
- **Rigidbody + Area Ngobrol**: menyiapkan fisika dan area bicara.

Aktor NPC di dalam cutscene dungeon (mis. Halm di `N3_04`) dijelaskan di `README_PEMASANGAN_STORY_NPC.md`.

## R12. Teks notifikasi HUD (sekali saja, di prefab)

1. Buka `Assets/Character/PersistentGameSystems.prefab`.
2. Klik kanan **Canvas**, pilih **UI > Text – TextMeshPro**, beri nama `Notification Text`.
3. Atur teksnya: anchor top-center, Pos Y −150, ukuran 1000×60, font 26, rata tengah, Raycast Target OFF.
4. **GameManager** > Game HUD > **Notification Text** = objek ini. Simpan prefab.

---

# Bagian 2 — Per scene

## Mainmenu

- [ ] **MainMenuManager** > **Persistent Player Rig Prefab** masih menunjuk prefab **lama** (GUID lama), jadi tetap Missing. Drag `Assets/Character/PersistentPlayerRig.prefab` yang baru ke field itu, lalu simpan.
  - Prefab baru ini juga membuat `Easter` masih memuat prefab hilang. Abaikan saja, Easter bukan scene game.

## Village Day

Urutkan per hari. Semua director dibangun dengan R1.

**Hari 2**

- [ ] `N2_01_Home` (kalau rumah ada di Village Day): **masuk area**, trigger di depan pintu rumah. Stage 1–2, Required `N1_13_CartDown`.
- [ ] `N2_02_Pip`: **masuk area**, trigger dekat papan kerja. Stage 1–2, Required `N2_01_Home` (kosongkan kalau N2_01 tidak dibuat).
- [ ] `N2_03_Workshop`: **masuk area** di jalan menuju gerobak. Stage 1–2, Required `N2_02_Pip`.
  - Cara ini dipakai karena satu gerobak dipakai semua hari, dan komponennya belum bisa memilih cutscene per hari.
- [ ] Quest Pip `Q_D2_PipFlags`: R3 lewat NPC Builder > `pip` > Objek Quest. Taruh 5 bendera di sekitar kota.

**Hari 1 dan 3**

- [ ] Quest Dessa `Q_D1_DessaSunset`: R3 (`dessa`). Taruh di titik tertinggi kota, radius ±3.
- [ ] Quest Fenn `Q_D3_FennGlasses`: R3 (`fenn`). Taruh di sekitar pos jaga.
- [ ] `N3_01_PostOffice` + quest Odell `Q_D3_OdellSafe`:
  1. Bangun director (R1, stage 2–3). Cutscene ini otomatis diputar saat quest diterima.
  2. R3 (`odell`) membuat trigger Manual. Taruh di brankas.
  3. Salin Dial Combo Lock dari scene `3` (R4) ke dekat brankas, ditambah `MinigameUnlockGate` ManualEvent.
  4. Sambungkan `N3_01` **On Cutscene Finished** ke `UnlockFromEvent`.
  5. Sambungkan **On Minigame Completed** ke `QuestObjectiveTrigger.Fire`.

**Hari 4**

- [ ] NPC **Halm**: R11 (`halm`).
- [ ] `N4_01_Halm`: **masuk area** dekat rumah Halm. Stage 3–4, Required `N3_05_CartDown`.
- [ ] `N4_02_Bram` + quest `Q_D4_BramDrums`: sama seperti Odell. Minigame-nya **Taiko** (salin dari `Easter`), trigger di panggung.
- [ ] `N4_03_NestaTalk`: bicara dengan Nesta. Cukup bangun director-nya (stage 3–4).

**Hari 5**

- [ ] `N5_01_Tobin` + quest `Q_D5_TobinDoor`: sama seperti Odell, tapi minigame-nya **Lock Picking** yang belum punya panel UI. Ada dua pilihan:
  - Saya buatkan panelnya.
  - Untuk sementara pakai Dial Combo Lock kedua.
- [ ] Item hadiah: buat `OldIronKey` (R6), lalu masukkan ke Reward Items Tobin.

**Hari 6**

- [ ] `N6_01_Home` (kalau rumah di Village Day): area di depan rumah, stage 5–6.
- [ ] `N6_02_Send`: **masuk area** di jalan menuju gerobak (sama seperti N2_03). Stage 5–6.
- [ ] Quest `Q_D6_PipLantern`: R3 (`pip`).

**Hari 7**

- [ ] Quest `Q_D7_FestivalLanterns`: R3 (`aldric`), 4 lampion di alun-alun.
- [ ] `N7_01_Deliver`: bicara dengan Nesta. Bangun director (stage 6–7).
  - **On Cutscene Finished** → `N7_02_Sunset.PlayCutscene`.
- [ ] `N7_02_Sunset`: stage 6–7. **On Cutscene Finished** → portal ke Village Night (R9 `EnterFromEvent`):
  - Target Scene `VIllage Night` (atau nama baru kalau filenya diganti).
  - Spawn `VillageNight_Start`.

**Lain-lain**

- [ ] Item `SunBread` (R6) → Reward Items Mara dan Dessa.

## Forest (perjalanan gerobak)

Semua director cart: **Auto Play ON**, stage sesuai hari, dan **Set Story Stage When Finished OFF**. Pola ini sama dengan N1_10/N1_13 yang sudah jalan.

| Director | Stage | Required |
|---|---|---|
| `N2_04_CartUp` | 1–2 | `N2_03_Workshop` |
| `N2_07_CartDown` | 1–2 | `N2_06_Hat` |
| `N3_02_CartUp` | 2–3 | `N2_07_CartDown` |
| `N3_05_CartDown` | 2–3 | `N3_04_FindHalm` |
| `N4_04_CartUp` | 3–4 | `N4_03_NestaTalk` |
| `N4_06_CartDown` | 3–4 | `N4_05_WetRoom` (lihat catatan) |
| `N5_02_CartUp` | 4–5 | `N4_06_CartDown` |
| `N5_04_CartDown` | 4–5 | `N5_03_Map` |
| `N6_06_CartDown` | 5–6 | `N6_05_Letters` |

Catatan: `N4_06_CartDown` butuh `N4_05_WetRoom`. Untuk Malam IV yang lebih ketat, cukup pastikan goal malam itu ada di Wind Shield; jalan pulang (`ReturnToVillageInteraction`) memang menunggu goal.

Malam VI tidak punya CartUp; `N6_02_Send` sudah menjadi adegan berangkat.

## Dungeon 1.1 (R1–R3, Malam I dan II)

- [ ] **R3, battle 1 Malam II** (R2):
  - Simbol `Roaming Monster` sudah berdiri di R3, tapi encounter-nya masih Forest Moth (sisa uji). Cukup ganti **Encounter**-nya.
  - Encounter baru `N2_R3` = 2× Keroco, **Reward Charm = Festival Flag**.
- [ ] **`N2_05_Reception`** di R2: **masuk area** di pintu R2. Stage 1–2, Required `N2_04_CartUp`.
- [ ] **Rusty Key** di R2: R5 + R6 (aset `BrokenOldKey`). Taruh di peti.
- [ ] **Forge Rhythm** (QTE, salin dari `Easter`) di dekat tangga/gerobak R1:
  - **Required Start Item** = Rusty Key (Consume ON).
  - **Reward Item** = Repaired Key.

## Dungeon 1.2 (R4, R5, Malam II)

- [ ] **R4**: battle 2× Keroco (R2), plus **Drawer Lock** (R7):
  - Required Item = Repaired Key.
  - Hadiah = Vault Key.
- [ ] Pintu `Door_locked_Vault Key`: `DoorHingeFixed` > Required Item = Vault Key.
- [ ] **R5, battle terakhir Malam II**: 2× Keroco, **Cutscene After Victory = `N2_06_Hat`**.
- [ ] **`N2_06_Hat`** (R1, stage 1–2, Auto OFF, dipicu dari battle). Pada **On Cutscene Finished**:
  - `StoryCutsceneItemReward.GiveReward` (Halm's Hat, R5)
  - `Goal_Malam2.ReachGoal` (R8)
- [ ] **Portal ke Dungeon 2.1**: Minimum Story Stage = **2** (R9).
- [ ] *(Setelah tamat)* Ruang EX:
  - Pintu dipalang dengan Required Item = Old Iron Key.
  - Director `EX_01_IronDoor` (stage 7, tanpa batas atas).
  - Battle bos rahasia.

## Dungeon 2.1 (Simpang Rak, Malam III)

- [ ] **`N3_03_Shelves`** di C: masuk area. Stage 2–3, Required `N3_02_CartUp`.
- [ ] **Sorting Rush** (Invader, salin dari `Easter`) di W1. **Reward Item = Brass Lens** (`CoreFlame 1`).
- [ ] **W2**: battle 2× Keroco.
- [ ] **E1 (elite)**: 2× Keroco + Emerald Direwolf. **Reward Charm = Sunset Poem**, **Cutscene After Victory = `N3_04_FindHalm`**.
- [ ] **`N3_04_FindHalm`** di E2:
  - Stage 2–3, Auto OFF.
  - Siapkan aktor Halm di ceruk E2 (README_PEMASANGAN_STORY_NPC).
  - **On Cutscene Finished** → `Goal_Malam3.ReachGoal`.
- [ ] **Portal X1 ke Dungeon 3.1**: Minimum Story Stage = **3**.
- [ ] Pintu Rak Selatan: Required Item = South Shelf Key. Di dalamnya taruh item surat/minyak (opsional).

## Dungeon 3.1 (Ruang Basah, Malam IV)

- [ ] **`N4_05_WetRoom`** di B1: masuk area. Stage 3–4, Required `N4_04_CartUp`.
- [ ] **B1**: battle 2× Emerald Direwolf.
- [ ] **B3**: 2× Emerald Direwolf, **Reward Charm = Hilde's Thank-You Note**.
- [ ] **B4**: 2× Emerald Direwolf, **Reward Charm = Paper Lantern**.
- [ ] **Wind Shield** di B4: R5 (`CoreFlame 2`), ditaruh setelah arena B4. **On Item Picked Up** → `Goal_Malam4.ReachGoal`.
- [ ] **South Shelf Key** di D2 (R5 + R6).
- [ ] **Portal X2 ke Dungeon 4.1**: Minimum Story Stage = **4**.

## Dungeon 4.1 (Rak Windhaven, Malam V)

- [ ] **K1** dan **K4**: battle 2× Keroco.
- [ ] **K5 (elite)**: 2× Keroco + Grotesque Monster, **Reward Charm = Post Stamp**.
- [ ] **K7**: battle 2× Keroco (cabang), plus Ledger Page (opsional).
- [ ] **K3**: Hidden Clue Reveal (salin dari scene `4`) plus **Reflector Plate** (`CoreFlame 3`).
  - Pemain menyalakan cahaya dengan **L** di dekat clue.
- [ ] **K6**:
  1. `N5_03_Map`: masuk area, stage 4–5.
  2. **On Cutscene Finished** → mulai Picture Rearrange. Minigame ini disalin dari scene `1` dan dikunci `MinigameUnlockGate`, jadi panggil `UnlockFromEvent`.
  3. **On Minigame Completed** → `Goal_Malam5.ReachGoal`, lalu buka gerbang `ArchiveGate_ParkedOpen_X3` kalau nanti dikunci.
- [ ] **Portal X3 ke Dungeon 5.1**: Minimum Story Stage = **5**.

## Dungeon 5.1 (Ruang Bakar dan Ujung, Malam VI)

- [ ] **`N6_03_Furnace`** di F1: masuk area, stage 5–6.
- [ ] **F1, battle panjang**: Grotesque Monster + Tyrannodrake + Keroco, **Reward Charm = Festival Lantern**.
- [ ] **Wick Set** di L6: R5 (`CoreFlame 4`).
- [ ] **L8**: battle 1 Emerald Direwolf, plus item (opsional).
- [ ] **`N6_04_Nest`** di depan arena U:
  - Masuk area, stage 5–6.
  - **On Cutscene Finished** → `Boss_DreamDragon` (RoamingEnemy) `.StartBattleNow`.
- [ ] Encounter `Dream Dragon`: **Cutscene After Victory = `N6_05_Letters`**.
- [ ] **`N6_05_Letters`** (stage 5–6, Auto OFF). **On Cutscene Finished** → `Goal_Malam6.ReachGoal`.
- [ ] *(Opsional)* `Boss_DreamDragon` > **Disable When Cleared** = simbol itu sendiri.

## VIllage Night (ending)

- [ ] Tambahkan ke Build Settings. Sebaiknya ganti nama filenya menjadi `Village Night` dulu, karena belum ada yang mereferensikannya.
- [ ] **Spawn** `VillageNight_Start` (R10) di alun-alun.
- [ ] Atur cahaya malam, dan isi NPC yang hadir di ending lewat NPC Builder kalau perlu.
- [ ] Director (R1), semuanya stage 6–7:
  1. `N7_03_Families`: Auto Play ON, Required `N7_02_Sunset`. **On Cutscene Finished** → `N7_04_NoWish.PlayCutscene`.
  2. `N7_04_NoWish`: **On Cutscene Finished** → `N7_05_Ending.PlayCutscene`.
  3. `N7_05_Ending`: **Set Story Stage When Finished ON = 7**. **On Cutscene Finished** → layar kredit lalu kembali ke Mainmenu.
     - Belum ada komponen untuk ini, dan portal biasa tidak cocok karena Mainmenu tidak punya spawn. Ini bagian yang perlu skrip kecil (bisa saya buatkan).

## Battle

- [ ] Hapus `Room 5/Portal (1)` (skrip hilang). Geometri `Room 5` jangan dihapus.
- [ ] *(Opsional)* Hapus `BattleCanvas (lama)`, yang sudah nonaktif.

## Pengaturan proyek

- [ ] **Build Settings:** hapus `SampleScene`, tambah Village Night, pastikan Mainmenu paling atas.
- [ ] **R12** teks notifikasi HUD.
- [ ] Bersihkan `storyStageAfter` di JSON untuk `N2_07`–`N6_06` (jadi −1). Bisa juga lewat langkah R1 nomor 3 di tiap director CartDown.

---

## Yang bisa saya kerjakan otomatis

Bagian-bagian ini mekanis dan bisa saya buatkan lewat editor:

- R12, Build Settings, dan perbaikan JSON.
- Semua aset item dari tabel R6.
- Semua encounter dari Bagian 2, termasuk Reward Charm-nya.
- Simbol battle di tiap marker.
- Portal Minimum Story Stage.
- Panel Lock Picking.
- Komponen kecil `ActiveOnStoryDay` untuk gerobak atau objek yang harus berbeda per hari.

Penempatan visual (posisi bendera, titik cutscene, dekorasi) tetap lebih baik kamu atur sendiri di Scene view.
