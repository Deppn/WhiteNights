# Status pemasangan scene (17 Okt 2026)

Dipasang otomatis lewat editor (Hari 1–7 siang, Malam I–VI), lalu dicek ulang:

- **Audit:** **Tools > Audit > Audit Semua Scene**. Satu-satunya masalah yang tersisa ada di scene uji Easter.
- **Posisi:** bridge `check-placement|<Scene>`. Semua titik berdiri di lantai dan tidak menembus bangunan, batu, atau pohon.
- **Render tampak atas:** `Artifacts/SceneSetup/Village Day - cutscene.png`, `Village Day - NPC per hari dan quest.png`, dan `top_Dungeon_*_a.png`.

Langkah-langkahnya bisa diulang tanpa menggandakan objek: bridge `setup-assets`, `setup-village`, `setup-forest`, `setup-dungeons`, dan `setup-fixes`. Kodenya ada di `Assets/Script/Editor/SceneSetup*.cs`.

Backup sebelum pemasangan ada di folder scratchpad sesi: `backup_before_setup/`.

## Aset

- **Item baru:** Vault Key, Halm's Hat, South Shelf Key, Ledger Page, Sun Bread, Old Iron Key.
- **Item yang diganti namanya** (Item Id tetap):
  - Rusty Key (BrokenOldKey)
  - Brass Lens, Wind Shield, Reflector Plate, dan Wick Set (CoreFlame 1–4)
- **Ikon item baru belum ada.**
- **14 encounter** di `Assets/Battle/Encounters/`, lengkap dengan formasi, charm Vault, dan cutscene setelah menang (`N2_R5` → `N2_06_Hat`). Encounter Dream Dragon → `N6_05_Letters`.
- **JSON:** cutscene pulang N2–N6 tidak lagi menaikkan stage. Tidur sudah menaikkannya.
- **Build Settings:** entri SampleScene yang hilang dihapus.
- **HUD:** teks notifikasi dipasang di `PersistentGameSystems`.
- **Mainmenu:** sekarang memakai `PersistentPlayerRig.prefab` yang baru.
- **Panel Lock Picking baru:** `Assets/Prefab/Canvas/CanvasLockPick.prefab`.
- **Komponen baru `StoryStageActive`:** mengaktifkan objek hanya di malam tertentu. Dipakai untuk goal per malam.

## Village Day

- **Director**, semuanya dengan rentang stage per hari:
  - N1_01–N1_09: sudah ada sebelumnya dan dibiarkan.
  - N2_01_Home (Auto, rumah Ivo; Mara datang) → N2_02_Pip (Pip menjemput, lalu ke Papan Kerja).
  - N2_03_Workshop dan N6_02_Send: area di depan gerobak.
  - N3_01, N4_02, N5_01: diputar saat quest diterima, lalu membuka minigame-nya.
  - N4_01_Halm: area di depan rumah Halm, sisi timur alun-alun.
  - N4_03: bicara dengan Nesta. N6_01_Home: Auto.
  - N7_01 → N7_02: transisi ke Village Night belum.
- **Cutscene gerobak** (N2_04, N3_02, N3_05, N4_04) dipindah ke Forest, karena tidak ada scene perjalanan.
- **NPC per hari** (`TownNPCSpots`): pip, greta, odell, tobin, nesta, halm, wren, corin, lotte, hilde.
  - **Halm** baru dibuat. Ia hadir mulai Hari 4: Hari 4–5 di kursi depan rumahnya, Hari 6 dekat gerobak, Hari 7 di gerbang kota.
- **15 trigger quest** dengan objectiveId sesuai JSON. Bendera dan lampion diberi visual sederhana sementara.
- **Minigame**, masing-masing terkunci sampai cutscene pengantarnya selesai. Selesai minigame → `QuestObjectiveTrigger.Fire`.
  - Dial Combo Lock: brankas Odell.
  - Taiko: drum Bram.
  - Lock Picking: pintu gudang Tobin.
- **Hadiah item quest:** Sun Bread (Mara, Lotte) dan Old Iron Key (Tobin).

## Forest

Semua cutscene gerobak N2–N6 memakai pola N1_10/N1_13:

- Auto Play saat masuk Forest, dengan rentang stage per hari dan syarat cutscene sebelumnya.
- CartUp di titik naik, CartDown di titik turun.

## Dungeon

| Scene | Dipasang |
|---|---|
| 1.1 | Battle R3 (Festival Flag). N2_05_Reception (area R2). Rusty Key di R2. Forge Rhythm (Rusty Key → Repaired Key). Goal Malam I hanya aktif di Malam I |
| 1.2 | Battle R4 dan R5 (R5 → N2_06_Hat). Drawer Lock (Repaired Key → Vault Key). Pintu Vault Key dan pintu besi EX (Old Iron Key) kini berengsel. N2_06_Hat (beri Halm's Hat → goal Malam II). EX_01 (setelah tamat). Portal ke 2.1 mulai stage 2 |
| 2.1 | N3_03 (area C). Sorting Rush (hadiah Brass Lens). Battle W2 dan E1 elite (Sunset Poem). Aktor Halm (hanya Malam III). N3_04 (area E2 → goal Malam III). Pintu Rak Selatan (South Shelf Key). Portal ke 3.1 mulai stage 3 |
| 3.1 | N4_05 (area B1). Battle B1, B3 (Hilde's Note), B4 (Paper Lantern). Wind Shield (diambil → goal Malam IV). South Shelf Key. Portal ke 4.1 mulai stage 4 |
| 4.1 | N5_03_Map (dipindah dari 3.1; area K6 → membuka Picture Rearrange). Peta selesai → goal Malam V. Battle K1, K4, K5 elite (Post Stamp), K7. Hidden Clue dan Reflector Plate. Ledger Page. Portal ke 5.1 mulai stage 5 |
| 5.1 | N6_03, N6_04, N6_05 (dipindah dari 4.1). N6_04 → mulai battle Dream Dragon → N6_05 → goal Malam VI. Battle Furnace (Festival Lantern) dan L8. Wick Set |

## Belum dikerjakan

- **Village Night (ending, Malam VII):**
  - Ditunda sesuai permintaan.
  - N7_02_Sunset belum dihubungkan ke perpindahan scene.
  - N7_03–N7_05 belum dibangun.
- **Puzzle "Usulan" tanpa skrip:** Stempel Tanggal, Shelf Label Match, Katup Air, Papan Titian, Nomor Rak, Pantulan Cahaya, Arah Nyala. Gerbangnya sudah diparkir terbuka, jadi jalur tetap bisa dilewati.
- **Item minyak dan surat di cabang:** sistem Lamp Oil baru berupa penghitung.
- **Bos rahasia EX:** pintu dan cutscene sudah dipasang, tapi encounter-nya belum dirancang.
- **HouseNight tidak dipakai:** adegan rumah dipasang di depan rumah Ivo di Village Day.
- **Playtest di Play mode:** belum dilakukan.

## Pemeriksaan alur cerita (18 Okt)

Bridge `flow-check|all` menulis hasilnya ke `Artifacts/SceneSetup/flow_check.md`. Malam I–VI tidak punya titik buntu.

Syarat tiga cutscene diubah supaya alur tidak putus kalau pemain melewatkan adegan opsional di kota:

| Cutscene | Syarat lama | Syarat baru |
|---|---|---|
| N2_04_CartUp | N2_03_Workshop | N1_13_CartDown |
| N4_04_CartUp | N4_03_NestaTalk | N3_05_CartDown |
| N6_03_Furnace | N6_02_Send | N5_04_CartDown |

**Portal antar-area memang terkunci per malam**, mengikuti rancangan cerita:

| Portal | Terbuka mulai |
|---|---|
| Dungeon 1.1 → 1.2 | Malam II |
| Dungeon 1.2 → 2.1 | Malam III |
| Dungeon 2.1 → 3.1 | Malam IV |
| Dungeon 3.1 → 4.1 | Malam V |
| Dungeon 4.1 → 5.1 | Malam VI |

**Untuk menguji malam tertentu:** saat Play, pilih **Tools > Story > Debug: Lompat ke Hari N**. Alat ini:

- menandai cutscene hari-hari sebelumnya selesai;
- memberi item cerita: Vault Key dan Lantern Part;
- memberi charm Vault dari malam-malam sebelumnya;
- menaikkan party ke level saran malam itu;
- memuat pagi di Village Day.

Hari 7 baru sampai N7_02_Sunset; ending di Village Night belum dipasang.
