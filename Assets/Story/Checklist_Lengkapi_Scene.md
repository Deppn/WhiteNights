# Checklist melengkapi scene (audit 17 Okt 2026)

Dibuat dari audit otomatis semua scene kecuali prototipe 1–5. Audit ulang kapan saja lewat
**Tools > Audit > Audit Semua Scene**; laporan mentahnya ada di `Artifacts/SceneAudit/report.md`.
Audit hanya membaca. Scene yang tertutup dibuka sebentar lalu ditutup tanpa disimpan.

Urutan pengerjaan yang disarankan: **A**, lalu scene sesuai urutan malam (B sampai J), lalu **K**.

Istilah yang dipakai di bawah:

- **Director**: objek `StoryCutsceneDirector`. Cara paling cepat membuatnya: **Tools > Cutscene > Cutscene Builder**, pilih id, lalu Build di scene yang sedang terbuka. Builder ikut mengisi syarat stage (min/maks) dari `NoctisAlba_Cutscenes.json`.
- **Battle**: pakai fitur di Tools > Battle.
  - Buat encounter lewat **Formasi Musuh (Battle Builder)** atau *Create > Battle > Battle Encounter*.
  - Untuk menaruh simbol: pilih marker battle di Hierarchy, tekan **F** di Scene view, lalu **Tools > Battle > Taruh Musuh Roaming di Scene**.
  - Di simbol yang baru ditaruh: isi **Encounter**, lalu **Reward Charm Id** di encounter-nya.
- **Prefab musuh per peran proposal**:
  - Shadow Warden: `Keroco.prefab`
  - Snowolf: `Emerald Direwolf.prefab`
  - Monarch: `Grotesque Monster.prefab`
  - Tyrannodrake: `Tyrannodrake.prefab`
- **Story stage**: Hari N = stage N−1 (Hari 1 = stage 0, Hari 2 = 1, dan seterusnya). Tidur menaikkan stage 1 tingkat.

---

## A. Wajib dulu (tanpa ini game rusak)

### A1. `PersistentPlayerRig.prefab` terhapus

Akibatnya:

- **New Game dari Mainmenu gagal** dengan pesan "Persistent Player Rig Prefab belum diisi".
- Referensi di `Mainmenu/MainMenuManager` jadi Missing.
- Scene Easter memuat prefab yang hilang.

Perbaiki dengan memulihkannya dari git. GUID-nya sama, jadi kedua referensi langsung pulih:

```
git restore "Assets/Character/PersistentPlayerRig.prefab" "Assets/Character/PersistentPlayerRig.prefab.meta"
```

Kalau prefab itu memang sengaja dihapus:

1. Drag objek `PersistentPlayerRig` dari Village Day ke `Assets/Character` untuk membuat prefab baru.
2. Isi **Mainmenu > MainMenuManager > Persistent Player Rig Prefab** dengan prefab itu.

### A2. Notifikasi HUD tidak pernah tampil

Di prefab `PersistentGameSystems`, `GameHUD.notificationText` kosong. Akibatnya semua pesan tidak muncul: quest selesai, charm didapat, item, dan pesan pintu terkunci.

1. Buka `Assets/Character/PersistentGameSystems.prefab`.
2. Klik kanan **Canvas**, pilih **UI > Text – TextMeshPro**, dan beri nama `Notification Text`.
3. Atur teksnya:
   - Anchor top-center, posisi Y −150, ukuran 1000×60.
   - Font 26, rata tengah.
   - Raycast Target OFF.
4. Pilih **GameManager**, lalu isi **Game HUD > Notification Text** dengan objek tadi. Simpan prefab.

### A3. Hari bisa terlewat (stage dinaikkan dua kali)

Di JSON, cutscene pulang `N2_07_CartDown`, `N3_05_CartDown`, `N4_06_CartDown`, `N5_04_CartDown`, dan `N6_06_CartDown` punya `storyStageAfter` 2 sampai 6. Masalahnya, tidur juga menaikkan stage +1, sehingga Hari 3, 5, dan seterusnya terlewat.

Perbaiki dengan salah satu cara:

- Setelah Builder membuat director-director itu, kosongkan **Story Stage After Cutscene** (−1).
- Atau ubah nilainya menjadi −1 di JSON.

Biarkan `N7_05_Ending` = 7, karena setelah ending tidak ada tidur.

### A4. Build Settings

Di **File > Build Profiles / Build Settings**:

- Hapus entri `SampleScene` (filenya sudah tidak ada).
- Tambahkan `VIllage Night` (dipakai di ending).
- Tambahkan `HouseNight` hanya kalau dipakai untuk adegan rumah (lihat bagian I).
- `Easter` tidak perlu dimasukkan.
- Pastikan `Mainmenu` berada paling atas.

---

## B. Village Day (kota, Hari 1–7)

**Sudah ada:**

- 14 TownNPC.
- 7 cutscene Hari 1.
- Gerobak (PartyDeparture).
- Kasur (SleepInteraction) dengan spawn `Home_Morning`.
- Minigame Chant.

**Belum ada:**

- [ ] **NPC Halm** (muncul mulai Hari 4): **Tools > Town > NPC Builder**, pilih `halm`, lalu Build.
- [ ] **Director** (lewat Cutscene Builder):
  - `N2_02_Pip`, `N2_03_Workshop`
  - `N3_01_PostOffice`
  - `N4_01_Halm`, `N4_02_Bram`, `N4_03_NestaTalk`
  - `N5_01_Tobin`
  - `N6_02_Send`
  - `N7_01_Deliver`, `N7_02_Sunset`
- [ ] **Quest trigger.** Buat GameObject kosong, tambahkan `QuestObjectiveTrigger`, isi `questId` persis seperti di tabel, dan biarkan Hide When Quest Inactive ON.

  | Quest | Hari | Jumlah | Mode | objectiveId | Tempat |
  |---|---|---|---|---|---|
  | `Q_D1_DessaSunset` | 1 | 1 | EnterArea | `HighPoint` | titik tertinggi kota |
  | `Q_D2_PipFlags` | 2 | 5 | Interact | `Flag1`…`Flag5` | bendera tersebar |
  | `Q_D3_FennGlasses` | 3 | 1 | EnterArea | `SearchPost` | sekitar pos jaga |
  | `Q_D3_OdellSafe` | 3 | 1 | Manual | `Safe` | brankas kantor pos |
  | `Q_D4_BramDrums` | 4 | 1 | Manual | `Drums` | panggung |
  | `Q_D5_TobinDoor` | 5 | 1 | Manual | `Door` | pintu gudang Tobin |
  | `Q_D6_PipLantern` | 6 | 1 | Interact | `PipLantern` | atap rendah/pohon |
  | `Q_D7_FestivalLanterns` | 7 | 4 | Interact | `Lantern1`…`Lantern4` | tiang lampion alun-alun |

- [ ] **Minigame untuk quest Manual.** Hubungkan event selesai minigame ke `QuestObjectiveTrigger.Fire`. Minigame belum ada di scene game mana pun, jadi salin dari scene prototipe: buka kedua scene, lalu Copy/Paste objeknya di Hierarchy.
  - Dial Combo Lock untuk Odell: dari scene `3`.
  - Taiko Rhythm untuk Bram: dari `Easter` atau scene `4`.
  - Lock Picking untuk Tobin: belum dipakai di scene mana pun. Buat objek baru dengan komponen `LockPickingMinigame`.
- [ ] **Item hadiah quest yang asetnya belum ada:** `SunBread` dan `OldIronKey`.
  1. Buat `InventoryItemData` dengan itemId persis itu.
  2. Masukkan ke **Reward Items** TownNPC pemberinya.

  `BramWristband` sudah menjadi Lantern Charm, jadi itemId-nya boleh dihapus dari JSON.
- [ ] *(Opsional)* Isi Interaction Point gerobak (`Canvas/PartyDeparture_Gerobak`) dengan Transform di gerobak, kalau prompt "[F] Prepare to leave" tidak muncul di dekatnya.

---

## C. Forest (perjalanan gerobak, rencana scene "Cart")

**Sudah ada:** `N1_10_CartUp`, `N1_13_CartDown`, dan titik pulang ke village.

- [ ] **Director:**
  - `N2_04_CartUp`, `N2_07_CartDown`
  - `N3_02_CartUp`, `N3_05_CartDown`
  - `N4_04_CartUp`, `N4_06_CartDown`
  - `N5_02_CartUp`, `N5_04_CartDown`
  - `N6_06_CartDown`

  Jangan lupa A3 untuk semua director CartDown.

---

## D. Dungeon 1.1 (Ruang Terima R1–R3, Malam I–II)

**Sudah ada:**

- Battle tutorial (`N1_11 Tutorial`, hadiah Oil Flask).
- `N1_11_Station`, `N1_12_AfterTutorial`.
- Goal Malam I.

- [ ] Hapus atau ganti `Roaming Monster` (Forest Moth). Ini sisa uji coba.
- [ ] **Battle R3 Ruang Timbang** (battle pertama Malam II):
  - Encounter 2× `Keroco`.
  - **Reward Charm Id = Festival Flag**.
- [ ] **Director `N2_05_Reception`** di R2.
- [ ] **Item R2 "Rusty Key":** `WorldItemPickup`.
  - Pakai aset `BrokenOldKey`. Ganti Item Name-nya menjadi "Rusty Key", tapi biarkan itemId.
- [ ] **Forge Rhythm** (QTE Sequence, salin dari scene `1` atau `Easter`) di gerobak/ujung tangga R1:
  - Butuh Rusty Key.
  - Hadiahnya `RepairedKey` (asetnya sudah ada).
- [ ] *(Opsional)* Cabang B1 Gudang Arsip:
  - Puzzle "Stempel Tanggal" (script baru, belum ada).
  - Minyak dan surat. Sistem Lamp Oil baru berupa penghitung, belum ada pintu/cabang yang memakainya.

---

## E. Dungeon 1.2 (R4, R5, EX; Malam II)

- [ ] **Battle R4** dan **Battle R5**: masing-masing 2× `Keroco`.
- [ ] **Drawer Lock R4:** `PuzzleItemSocket`.
  - Butuh `RepairedKey`.
  - Hadiahnya **Vault Key**. Aset item ini perlu dibuat.
- [ ] Pastikan pintu "Terkunci, butuh Vault Key" (R5 → tangga ke Area 2) benar-benar meminta Vault Key.
- [ ] **Director `N2_06_Hat`** dan item **Halm's Hat** (aset baru) di R5.
- [ ] **Goal Malam II:** `ExpeditionGoal` mode **Manual**.
  - Panggil `ReachGoal()` dari **On Cutscene Finished** milik `N2_06_Hat`.
- [ ] **Portal ke Dungeon 2.1:** Minimum Story Stage = **2**, supaya tidak bisa lanjut di Malam II.
- [ ] *(Setelah tamat)* Ruang EX:
  - Pintu dipalang (Old Iron Key).
  - Director `EX_01_IronDoor`.
  - Battle bos rahasia.

---

## F. Dungeon 2.1 (Simpang Rak, Malam III)

- [ ] **Director `N3_03_Shelves`** di C.
- [ ] **Sorting Rush** (`RuneInvadersMinigame`, salin dari scene `3`/`Easter`) di W1.
  - Hadiahnya **Brass Lens**: aset `CoreFlame 1` (itemId `CoreFlame_Wisdom`). Ganti Item Name-nya menjadi "Brass Lens".
  - Item ini membuka Lens Frame.
- [ ] **Battle W2:** 2× Keroco.
- [ ] **Battle E1 (elite):**
  - Encounter 2× Keroco + 1 Emerald Direwolf.
  - **Reward Charm = Sunset Poem**.
- [ ] **Director `N3_04_FindHalm`** di E2, plus **Goal Malam III** (Manual, dipanggil dari On Cutscene Finished).
- [ ] **Portal X1 ke Dungeon 3.1:** Minimum Story Stage = **3**.
- [ ] Shelf Label Match (`PuzzleItemSocket`) di C. Rak barat sekarang diparkir terbuka, jadi ini boleh belakangan.
- [ ] Pintu LS:
  - Butuh **Kunci Rak Selatan** dari Dungeon 3.1 D2. Aset item ini perlu dibuat.
  - Isinya minyak dan surat.

---

## G. Dungeon 3.1 (Ruang Basah, Malam IV)

- [ ] **Director `N4_05_WetRoom`** di B1.
- [ ] **Battle B1, B3, B4:** masing-masing 2× Emerald Direwolf.
  - B3 (battle ke-2): **Reward Charm = Hilde's Thank-You Note**.
  - B4 (battle ke-3): **Reward Charm = Paper Lantern**.
- [ ] **Wind Shield** (aset `CoreFlame 2` / `CoreFlame_Death`, ganti namanya) di B4, setelah battle.
- [ ] **Goal Malam IV:** `ExpeditionGoal` Interact di dekat Wind Shield, atau Manual dari event pickup.
- [ ] **Item D2:** Kunci Rak Selatan.
- [ ] **Portal X2 ke Dungeon 4.1:** Minimum Story Stage = **4**.
- [ ] *(Opsional)* Puzzle Katup Air (B2; gerbangnya sekarang diparkir terbuka) dan Papan Titian (D1).

---

## H. Dungeon 4.1 (Rak Windhaven, Malam V)

- [ ] **Battle K1, K4, K7:** masing-masing 2× Keroco.
- [ ] **Battle K5 (elite, battle ke-3 di jalur utama):**
  - Encounter 2× Keroco + Grotesque Monster.
  - **Reward Charm = Post Stamp**.
- [ ] **Hidden Clue Reveal** (salin dari scene `4`) di K3, plus **Reflector Plate** (`CoreFlame 3` / `CoreFlame_Time`, ganti namanya).
- [ ] **K6:**
  - Picture Rearrange (salin dari scene `1`).
  - Director `N5_03_Map`.
  - **Goal Malam V** (Manual dari On Cutscene Finished).
- [ ] **Portal X3 ke Dungeon 5.1:** Minimum Story Stage = **5**.
- [ ] *(Opsional)*:
  - Ledger Page di K7.
  - Nomor Rak (Dial Combo Lock) dan item di K8.
  - Pantulan Cahaya di K9 (script baru).

---

## I. Dungeon 5.1 (Ruang Bakar dan Ujung, Malam VI)

**Sudah ada:**

- Simbol Dream Dragon.
- Falling Shelves (sudah terjadi di dalam battle, marker M boleh diabaikan).

- [ ] **Director `N6_03_Furnace`** di F1.
- [ ] **Battle F1 (pertarungan panjang):**
  - Encounter Grotesque Monster + Tyrannodrake + Keroco.
  - **Reward Charm = Festival Lantern**.
- [ ] **Wick Set** di L6 (aset `CoreFlame 4` / `CoreFlame_World`, ganti namanya). Full Lantern di L5.
- [ ] **Battle L8:** 1 Emerald Direwolf. Ditambah item di sana.
- [ ] **Director `N6_04_Nest`** di depan bos.
- [ ] **Encounter `Dream Dragon`:** isi **Cutscene After Victory = `N6_05_Letters`**.
- [ ] **Director `N6_05_Letters`** dan **Goal Malam VI** (Manual dari On Cutscene Finished).
- [ ] *(Opsional)* Isi Disable When Cleared di `Boss_DreamDragon`, dan buat puzzle Arah Nyala (L3).

---

## J. VIllage Night (ending, Malam VII)

Scene ini belum berisi komponen game apa pun.

- [ ] Masukkan ke Build Settings (A4).
- [ ] Pertimbangkan mengganti nama filenya menjadi `Village Night` (huruf "I" kedua sekarang kapital). Belum ada yang mereferensikannya, jadi aman diganti sekarang.
- [ ] Tambahkan `SceneSpawnPoint`, misalnya `VillageNight_FromDay`.
- [ ] Hubungkan perpindahan ke scene ini:
  - On Cutscene Finished `N7_02_Sunset` di Village Day memanggil portal/teleport ke Village Night dengan spawn tersebut.
- [ ] **Director** `N7_03_Families`, `N7_04_NoWish`, `N7_05_Ending`. Ending menaikkan stage ke 7.

## Rumah (N2_01_Home, N6_01_Home)

Rencana scene "Home". `HouseNight` masih kosong.

- **Pilihan paling sederhana:** buat kedua director di Village Day, di dekat kasur (SleepInteraction sudah ada di sana).
- **Pilihan lain:** isi HouseNight dan masukkan ke Build Settings.

---

## K. Bersih-bersih (tidak memblokir)

- **Battle:**
  - Hapus `Room 5/Portal (1)`. Objek ini punya skrip hilang dan portal ke scene prototipe `2`. Geometri `Room 5` jangan dihapus, karena itu latar battle.
  - `BattleCanvas (lama)` sudah nonaktif dan boleh dihapus.
- **Easter** (scene uji minigame): beres sendiri setelah A1. Scene ini tidak perlu masuk build.
- **Mainmenu:** Button Click Sound dan UI Audio Source masih kosong (opsional).
- Banyak slot audio dan ikon minigame yang kosong (opsional).
- Field `StoryCutsceneDirector` seperti Player Root dan Dialogue Presenter yang kosong diisi otomatis saat Play, jadi abaikan.
- `RoamingEnemy` tidak punya syarat malam. Batas per malam diatur lewat `StoryStageBarrier` atau **Minimum Story Stage** di portal (lihat E, F, G, H). Musuh yang sudah dikalahkan tidak muncul lagi.
