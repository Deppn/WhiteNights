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

- **Village Night (ending, Malam VII):** sudah dipasang 21 Okt (lihat bagian paling bawah).
- **Puzzle "Usulan" tanpa skrip:** Stempel Tanggal, Shelf Label Match, Katup Air, Papan Titian, Nomor Rak, Pantulan Cahaya, Arah Nyala. Gerbangnya sudah diparkir terbuka, jadi jalur tetap bisa dilewati.
- **Item minyak dan surat di cabang:** sistem Lamp Oil baru berupa penghitung.
- **Bos rahasia EX:** pintu dan cutscene sudah dipasang, tapi encounter-nya belum dirancang.
- **HouseNight tidak dipakai:** adegan rumah dipasang di depan rumah Ivo di Village Day.
- **Playtest di Play mode:** sebagian dicoba pengguna (20 Okt); ending belum dicoba di Play mode.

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

Hari 7 sekarang lengkap sampai kredit (lihat bagian 21 Okt).

## QOL, musuh, dan suasana dungeon (18 Okt)

**QOL pemain**

- **Menu Pause (Esc atau P).** Tidak bisa dibuka saat cutscene, dialog, minigame, atau giliran musuh, karena Esc di sana sudah dipakai. Isinya:
  - Party: level, HP, ATK/DEF, EXP, dan level musuh malam ini.
  - Settings: Master Volume, Always Run, Battle Speed. Disimpan di `settings.json`, jadi tidak ikut terhapus oleh New Game.
  - Controls.
  - Main Menu: di field, game disimpan dulu.
  - Quit.
- **Battle**:
  - Tombol Speed x1/x2 (juga Tab).
  - Tombol Flee dengan persentase peluang, hanya untuk musuh biasa.
  - "Lv" musuh di HUD.
  - ~~Second Wind~~ dihapus 21 Okt: menang tidak lagi memulihkan HP.

**Musuh (mode sadis)**

- **Makin kuat per malam**: HP +8%, ATK +12%, DEF +6% per level. Dream Dragon tetap memakai statistik Lv 15-nya.
- **Fury**: mulai ronde 5, damage musuh naik 10% per ronde (maks x2). Bos tidak terkena.
- **Simbol di field makin cepat dan jeli tiap malam**:
  - Elite lebih cepat dari MC berlari.
  - Tertangkap saat dikejar berarti Ambushed.
- **Muncul lagi setiap pindah area.** Simbol cerita tetap hilang permanen.
- **Zona musuh acak di setiap ruangan dungeon** mulai Malam II:
  - Elite 35% mulai Malam III.
  - Kelompok sampai 4 musuh di Malam VI–VII.
  - Sekitar 10–12 simbol per area.
- **Flee** dasar 45%.
- **Rincian dan cara menyetel**: `Assets/Battle/README.md`, bagian "Musuh makin kuat, muncul lagi, dan lebih banyak (mode sadis)".

**Suasana dungeon** (objek `Ambience` di Dungeon 1.1–5.1; pasang ulang dengan bridge `setup-ambience`)

- **Post-processing per area**, aktif hanya di dungeon: bloom pada lilin dan obor, vignette, gradasi warna, film grain halus, dan latar paling jauh sedikit buram.
- **Partikel yang mengikuti pemain**:
  - Semua area: debu melayang dan kabut tipis di lantai.
  - Simpang: serpih debu berjatuhan.
  - Ruang Basah: tetes air.
  - Windhaven: debu terbawa angin.
  - Far End: kilau mimpi dan bara.
- **Bara naik dari setiap obor dan lilin.**
- **Suara ambience dibuat lewat kode** (dengung ruangan, angin, tetes air), karena proyek belum punya file audio. Bisa diganti lewat Custom Loop di komponen `DungeonAmbience`.
- **Kabut per area**: Basah lebih pekat dan kehijauan, Far End keunguan.
- **Pratinjau sebelum/sesudah**: `Artifacts/Ambience/` (bridge `capture-ambience|all`).

**Belum dicoba di Play mode.** Yang perlu dicoba:

- respawn setelah pindah area,
- Flee,
- Speed x2,
- menu Pause,
- suara ambience (volumenya mungkin perlu disetel).

**Usulan QOL berikutnya (belum dibuat)**

- Simbol musuh memakai sprite monster aslinya.
- Titik simpan dan istirahat di tiap dungeon.
- Nama ruangan muncul saat masuk.
- Daftar quest lengkap.
- Kecepatan teks dialog.
- Musuh yang jauh lebih lemah langsung kalah saat ditebas.

## Charm, tutorial, jurnal, UI, dan aset E:\WHITE (20 Okt)

**Charm**
- **Aturan satchel:** di town hanya 3 charm desa yang dipilih. Semua charm Vault yang sudah didapat dari battle selalu ikut di atasnya, jadi yang bisa dipasang bisa lebih dari 3 (sampai 3 + 7).
- **Panel Lantern Satchel:** menampilkan charm Vault sebagai "always packed".
- **Panel Install/Brighten di battle:** sekarang berhalaman (◁ ▷).

**Tutorial battle** (`BattleTutorial`)
- Kartu muncul sekali per New Game:
  - di battle pertama: urutan giliran, Glow, intent dan QTE, HP;
  - di giliran pertama Ivo: Lanternworks;
  - saat musuh pertama kali Charging.
- Tombol **Guide** di kiri atas battle membuka semua kartu lagi.

**Jurnal quest (J)** (`QuestJournal`)
- **Tab:**
  - Main Story: per malam. Berisi objektif sekarang dan ringkasan adegan yang sudah dilihat.
  - Side Quests: aktif, siap dilaporkan, dan tersedia.
  - Completed.
- **Detail quest:** pemberi, objektif dan progres, kutipan, serta hadiah (ikon item, Lantern Charm, EXP, Lamp Oil).
- **Track:** quest yang dilacak tampil di HUD kiri atas. Quest baru otomatis dilacak bila belum ada yang dilacak.
- **Ringkasan cerita:** dibaca dari `Resources/Story/NoctisAlba_CutsceneLog.json`, salinan otomatis dari `Assets/Story/NoctisAlba_Cutscenes.json` (`CutsceneLogMirror`).

**UI baru (kit v2)**
- **Sprite:** `wn_*.png` di `Assets/UI/WhiteNights/Sprites` dibuat ulang dari paket asli di E:\WHITE dengan skrip `Source~/make_kit_v2.py`. Isinya:
  - bingkai tipis fantasygui;
  - ikon Wenrexa Minimalism;
  - panah emas;
  - banner berornamen.
- **Font:** Trajan Pro untuk judul dan nama, Iowan Old Style untuk teks.
- **Turn order:** warna chip diredam.
- **Penerapan:** sudah diterapkan ke semua prefab dan scene (bridge `apply-ui-theme`).
- **Backup:**
  - kit lama: `scratchpad/backup_ui_kit_v1`;
  - scene/prefab UI: `scratchpad/backup_before_theme_install`.

**Audio** (`AudioDirector`, `Resources/SoundLibrary`; ubah lagu/efek langsung di Inspector)
- **Musik per scene:**

  | Scene | Lagu |
  |---|---|
  | Main menu | Lyric Fantasy |
  | Village Day | Village Loop |
  | Forest | Forest Loop |
  | Dungeon 1–2 | Temple Loop |
  | Dungeon 3–4 | ColdPlace Loop |
  | Dungeon 5 | Horror Theme |
  | Malam | Melancholic Piano |

- **Musik battle:** biasa, elite/cerita, dan bos. Musik field dilanjutkan dari posisi terakhir setelah battle.
- **Efek suara:**
  - UI: sorot dan klik di semua tombol.
  - Jurnal dan inventory.
  - Ambil item: kunci, kertas, makanan.
  - Battle: hit, heavy hit, heal, skill, Brighten, Install, Defend, Charging musuh, Flee, Fury, menang.
  - Api unggun: bunyi 3D.
- **Settings:** Music Volume dan SFX Volume ditambahkan di menu Pause.

**Ikon item** (Witchcraft Icons dari E:\WHITE)
- **Item yang sebelumnya tanpa ikon:** Vault Key, South Shelf Key, dan Old Iron Key (masing-masing varian warna), Halm's Hat, Ledger Page, Sun Bread (croissant).
- **Ikon pengganti:** Rusty Key dan Repaired Key, yang dulu memakai ikon yang sama.
- **14 ikon charm:** di `Resources/CharmIcons`, tampil di hadiah jurnal.

**Fog dungeon**
- **Kabut lama dimatikan:**
  - partikel kabut lantai;
  - dinding kabut di portal (`VFX_SilverMistGate` dinonaktifkan, tidak dihapus).
- **Diganti Lighting fog Linear** (Window > Rendering > Lighting > Environment): mulai 9 m, habis 32–44 m, warna per area.
- **Catatan:** `UpgradePortalAtmosphere` lama akan membuat dinding kabutnya lagi bila dijalankan ulang.

**Bridge baru**
- `setup-white-assets`: impor audio, SoundLibrary, dan ikon.
- `capture-journal`: jurnal dan tutorial, hasilnya di `Artifacts/Journal`.

## Alur, kamera, Village Night, dungeon, dan cooldown (21 Okt)

**Village Night (ending Malam VII)**
- **Alur:**
  1. Hari 7: bicara dengan Nesta (N7_01).
  2. N7_02_Sunset: matahari terbenam (`SunsetTransition`), lalu pindah ke VIllage Night di spawn `Night_Gate`.
  3. N7_03: di gerbang, barisan lentera keluarga turun dari jalan pass (`LanternProcession`).
  4. Fade, lalu N7_04 di tangga panggung festival.
  5. N7_05: kamera naik ke langit di atas bukit.
  6. Kredit (`EndingCredits`), simpan sebagai tamat (stage 7, lanjut di pagi Village Day), lalu kembali ke Mainmenu.
- **Scene:**
  - VIllage Night dibangun ulang dari salinan Village Day: tata letak, collider, NPC, dan rig pemain sama persis.
  - Pencahayaan malam: langit M_SkyNight, cahaya bulan, kabut biru, dan profil `Assets/Settings/Ambience/Village_Night` (tanpa grain, chromatic aberration, atau DoF).
  - 6 lentera festival dan 14 lampu kota.
  - Tanpa lightmap; ambient dihitung saat Play oleh `NightAmbience`.
- **Scene demo WindHaven lama** disalin ke `Backups/VIllage Night (demo WindHaven asli).unity`, di luar Assets.
- **Tidak bisa buntu:**
  - Antaradegan, aktor dipindah dengan `CutsceneStage` (fade), tanpa jalan jauh.
  - Kalau pemain keluar di tengah ending lalu Continue, adegan yang sudah selesai dilewati otomatis sampai kredit.
- **Build Settings:** VIllage Night ditambahkan.
- **Bridge:**
  - `setup-village-night`: aman diulang, membangun ulang dari Village Day.
  - `capture-village-night`: hasil di `Artifacts/VillageNight`.

**Kamera tiap scene** (bridge `camera-check|all||render`, laporan `Artifacts/CameraCheck/report.md`)
- **Sebelumnya** framing berbeda-beda:
  - Village Day: kamera 2,6 m di atas pemain, 9 m di belakang, menunduk 15°.
  - Forest dan Dungeon 1.1: hanya 1 m di atas tanah.
  - Dungeon 1.2–5.1: sejajar kaki pemain, bahkan masuk collider lantai.
- **Sekarang** semua scene memakai framing Village Day. VIllage Night ikut karena salinannya.
- **Cara mengubah:** atur kamera di satu scene, lalu jalankan `camera-apply|<scene sumber>|all`.

**Cek alur cerita** (bridge `flow-check|all`)
- Semua 45 cutscene punya pemicu, termasuk N7_03–N7_05; EX_01 kini bisa terpenuhi.
- **Titik buntu yang diperbaiki** (bridge `setup-flow-fixes`):
  - Area pemicu N1_04 (alun-alun) dan N1_07 (gerbang) dulu hanya 3×3 m dan bisa terlewat. Sekarang 12×10 m dan 3×12 m.
  - Litani Gerbang Mimpi bisa dibaca sebelum N1_04, sehingga N1_05 tidak pernah diputar. Sekarang terkunci sampai N1_04 selesai (`CutsceneCompletedGate`).
  - Tujuan di desa kosong atau terlalu umum. HUD dan jurnal kini menunjukkan langkah berikutnya (`StoryObjective`), mis. Hari 7: "Antarkan surat Anselm kepada Nesta".
  - Kalah battle dengan HP habis di tengah ekspedisi dulu tidak punya jalan keluar, karena tidak ada heal setelah menang dan tidak bisa pulang sebelum tujuan tercapai. Panel Game Over kini punya **Retreat to Village**: pulang ke rumah dengan HP penuh, malam belum selesai, dan bisa berangkat lagi.
- **Peringatan yang tersisa** (N1_05, N1_08, N7_02 "syarat opsional") adalah heuristik pemeriksa: syaratnya kini dijamin lewat area besar dan petunjuk tujuan.

**Dungeon**
- **Efek kamera buram dihapus:**
  - Depth of field, film grain, dan chromatic aberration dimatikan; bloom diperhalus.
  - Efek kit `FX_Dust_Large_Soft` dan `FX_Dust_Small_Cube` dimatikan (debu besar yang melayang sampai depan kamera): 57 objek di 6 scene.
- **Kepingan api yang terbang ke kamera dihapus:** bara obor, bara naik Far End, dan debu warna hangat.
- **Yang tersisa:** tetes air (Sluice), debu angin (Windhaven), dan kilau mimpi (Far End), semuanya rendah di dekat lantai.

**Battle**
- Heal kecil setelah menang dihapus.
- Setiap skill punya cooldown sesuai kekuatannya (1–5 ronde). Tabelnya ada di `Assets/Battle/README.md`, bagian "Cooldown skill".
- Tombol menampilkan `CD n`, dan kartu tutorial Glow menjelaskannya.
- **Tes:** lanternworks, skills, intents, leveling, dan field semuanya ALL PASS.

## Kamera gaya Genshin, serangan field, HUD field, dan aset E:\WHITE (21 Okt)

**Kamera**
- **Gerak:**
  - Mouse langsung memutar kamera; kursor dikunci dan disembunyikan (`FieldCursor`).
  - Tahan **Alt** untuk memunculkan kursor.
  - Scroll untuk zoom, klik tengah untuk reset, Q/E ditahan untuk memutar.
- **Kursor otomatis muncul** saat cutscene, dialog, minigame, inventory, jurnal, Pause, battle, dan main menu.
- **Titik tumpu terkunci di MC** (`OctopathCamera.lockOnTarget`): tanpa look-ahead dan tanpa kamera tertinggal lalu memantul ke kiri/kanan; posisi dan putaran dihitung di frame yang sama. Hanya naik-turun tangga yang dihaluskan.
- **Batas miring:** -9° sampai +16° dari sudut scene (15°), jadi kamera menunduk 6°–31°. Sprite billboard tetap menyatu: kamera tidak bisa terlalu datar sampai menembus lantai, dan tidak terlalu menunduk sampai sprite terlihat seperti kartu.
- **Pause > Settings:**
  - Free Camera
  - Mouse Look (Off = putar dengan klik kanan + geser)
  - Camera Sensitivity 0.5–2x

**Serangan field** (klik kiri / R / X gamepad)
- **Gerakan:** memakai frame Attack battle MC (`Resources/FieldAttack_MC`).
  - Tanpa pose berdoa: battle frame 0–6, 1,17 detik.
  - Hanya ancang-ancang, menunjuk, lalu kembali; 6 frame dalam 0,33 detik (battle 2,35 detik).
- **VFX:** dari library VFX battle yang sama (`BattleVfxLibrary`, serangan dasar Ivo) lewat `FieldVfx`.
- **Suara:** "Fast Magic Zap" dari pack Fusehive.
- MC berhenti melangkah selama gerakan serangan.

**HUD field** (`FieldHUD`, otomatis di village, Forest, dan dungeon; tersembunyi di cutscene, menu, dan battle)
- **Kiri atas: minimap bundar** dengan cincin emas, panah MC, penanda N, dan rotasi mengikuti kamera.
  - Village/Forest: gambar kamera atas tanpa kabut.
  - Dungeon: denah ruangan dari FloorCollider.
  - Penanda: ! quest baru, ? siap dilapor, titik merah musuh, X merah elite, titik hijau pintu keluar/gerobak, api unggun, X tujuan malam.
- **Di bawah minimap:** nama tempat dan Hari/Malam.
- **Kanan atas:** tujuan cerita dan quest yang di-Track. Tujuan dobel di GameHUD disembunyikan.
- **Kanan tengah:** party berisi potret dalam cincin emas, Lv, dan HP.
- **Kanan bawah:** petunjuk tombol.
- **Pratinjau:** bridge `capture-field-hud` (`Artifacts/FieldHUD`).

**Aset E:\WHITE yang dipakai** (bridge `setup-field-hud`; disaring dari 70+ pack)
- **Dipakai:**
  - heroicui: cincin emas untuk minimap dan potret, berlian untuk penanda N. Cocok dengan kit emas tipis yang sudah ada.
  - Wenrexa Dark Templar: penanda peta (!, ?, X, titik) dan bar HP.
  - Wenrexa Magic Crystal: kursor kristal emas untuk menu (`Resources/UI/Cursor_Menu`).
  - Suara: Fusehive "Fast Magic Zap" (serangan field), Writing_02 (quest diterima/maju/selesai, `quest_update`), Victory Fanfare_01 (kemenangan battle, menggantikan suara peti).
- **Tidak dipakai:**
  - Golden UI, Candy, Cartoon, Pirate, Medieval Acasas, dan Windows: gaya kartun/mobile.
  - Anime Novella: pink pastel.
  - Pixelart Medieval: piksel kasar, tidak cocok dengan kit halus.
  - icon set 700 dan icon: ikon flat. Bisa dipakai nanti untuk status, tapi belum perlu.

## Main menu, performa, loading, arena battle, objek map, jurnal kertas, audit kode (22 Okt)

**Bug Return to Main Menu tidak bisa diklik**
- **Penyebab:** penghapus EventSystem dobel di `PersistentGameSystems` ikut mematikan EventSystem milik scene Mainmenu.
- **Perbaikan:** EventSystem scene selalu dipakai, dan EventSystem persisten hanya aktif kalau scene tidak punya EventSystem sendiri.

**Performa (GPU 99%)**
- Tidak ada scene yang dimuat additive. Semua pindah scene memakai mode Single.
- **Penyebab utama:** frame rate tidak dibatasi.
- **Frame Limit:** Pause > Settings > Frame Limit 30/60/120/Unlimited, default 60 (`FrameRateLimiter`). Di build, VSync ikut menyala.
- **URP PC asset:**
  - Opaque texture off
  - MSAA 2x
  - 2 shadow cascade
  - Shadow distance 40
  - Additional light shadow 1024
- Minimap field dirender 12x/detik, 256 px, tanpa MSAA/HDR.

**Layar loading** (`LoadingScreen`)
- Muncul saat pindah scene lewat `ScenePortal`: portal, gerobak, pulang, tidur, dan senja.
- Berisi nama tempat, tips acak, dan bar progres emas.
- Hilang setelah titik spawn siap.

**Party muncul dari bawah setelah pindah scene**
- **Perbaikan:**
  - Pendamping disembunyikan 2 frame.
  - Animator diperbarui lalu pendamping ditempel ke lantai (`CutsceneNavigation.TryGround`).
  - Setelah itu baru ditampilkan.
- **Tes Play mode:** bridge `playtest-party|<scene>|<spawn>`. Belum dijalankan karena editor tertutup saat perbaikan.

**Battle**
- Musuh lebih kecil: biasa 1,3x tinggi party, bos 2,1x. Semua formasi disusun ulang dan tetap di dalam layar.
- **Arena baru:**
  - Vault (PolygonDungeon) untuk battle dari dungeon.
  - Forest (terrain + Fantasy Forest) untuk battle dari Forest/Village.
  - Detail: `Assets/Battle/README.md`.

**Objek map primitif diganti prefab kit** (bridge `upgrade-props`, cek sisa: `report-primitives`)
- Village Day: 5 bendera quest Pip menjadi bendera medieval (polyperfect); lentera quest Pip dan festival menjadi tiang lentera WindHaven `O_LanternPost_A`.
- Village Night: 20 lampu (festival + kota) menjadi `O_LanternPost_A`, kaca lenteranya menyala dan Light ada di tengah kedua lentera.
- Item di tanah (Dungeon 1.1, 3.1, 4.1, 5.1): kubus bercahaya menjadi kantong WindHaven `O_Bag_A`, cahayanya tetap.
- Meja laci Dungeon 1.2: kubus menjadi `SM_Prop_Table_01`.
- Sisa primitif yang memang dibiarkan:
  - Alas lantai dungeon, tidak terlihat.
  - Tirai kabut gerbang.
  - Surat dan peta di arsip 4.1/5.1: lembaran tipis, sudah sesuai.
  - Bola lentera barisan keluarga.

**Jurnal quest di atas kertas**
- Halaman detail berupa perkamen bertinta, dengan tepi terbakar dan bingkai garis.
- Segel lilin merah muncul untuk quest yang di-Track.
- Daftar quest tetap panel gelap ala Octopath.
- **Aset:** `Resources/UI/Journal_Page.png` dan `Journal_Seal.png`, dibuat prosedural. Kertas di E:\WHITE bergaya kartun dan tidak cocok dengan font Trajan/Iowan.

**Audit kode** (script di `Assets/Script` yang tidak dipakai scene, prefab, asset, maupun kode lain)
- **Diarsipkan ke `Assets/Script/_Archive~`** (diabaikan Unity, bisa dikembalikan):
  - `BattleSkillQTE`
  - `ResetAllScenesButton`
  - `SimplePersistentPlayerCutscene` (740 baris, diganti StoryCutsceneDirector)
  - `CutsceneRouteBatch`
- **Dibiarkan:**
  - Editor/PropertyDrawer/AssetPostprocessor: dipakai Unity otomatis.
  - `DungeonBatch`: entry batch.
  - `InspectableObject`: komponen mode Inspect yang belum dipasang di scene mana pun.
- **Scene di luar Build Settings:** 1–5, Easter (prefab rig hilang), HouseNight. Tidak dihapus.

**UI bukan kotak biru lagi** (kit v3, `Assets/UI/WhiteNights/Source~/make_kit_v3.py`; kit v2 lama di `Source~/kit_v2_backup`)
- **Tombol:** pelat runcing heroicui `el_19_02` (isi cokelat gelap, rim perunggu); hover amber, pressed, dan disabled diwarnai dari pelat yang sama.
- **Panel dan tooltip:** bingkai perunggu berpaku heroicui `el_23_02` dengan isi gelap hangat (bukan navy).
- **Slot:** bingkai batu fantasygui `slot_04`.
- **Chip urutan giliran:** segi delapan. Party hijau hutan (dulu navy), musuh merah, giliran sekarang emas. Warna ini dipaksa `MedievalUITheme.Apply`.
- **Kartu HP party/musuh di battle dan baris quest jurnal:** pita gelap bergaris emas dengan ujung memudar (`ui_plate`; terpilih `ui_plate_lit`).
  - Bridge `restyle-battle-hud` menerapkannya ke canvas battle tanpa membangun ulang canvas.
- **Main Menu:**
  - Latar navy polos diganti pemandangan alun-alun festival Village Night (`MainMenu_Backdrop.png`, render scene + grading).
  - Bridge `capture-orbit` / `capture-view` untuk membuat ulang.
- **Panel konfirmasi berangkat** (gerobak, Village Day) memakai panel kit.
- Gambar latar di E:\WHITE (pantai, hutan kartun) tidak dipakai karena gayanya tidak cocok.

## Lanjutan 22 Okt: loading, settings, QTE, battle, aset paket

- **Bug layar loading macet** setelah lewat portal.
  - **Penyebab:** coroutine pindah scene berjalan di objek portal, yang ikut hancur saat scene lama dibongkar, sehingga `LoadingScreen.Hide()` tidak pernah dipanggil.
  - **Perbaikan:** coroutine sekarang berjalan di `SceneFadeController` yang persisten. `LoadingScreen` juga menutup sendiri setiap kali scene selesai dimuat.
- **Settings jadi slider** (Pause > Settings).
  - Volume, sensitivitas kamera, dan Frame Limit memakai slider.
  - On/Off (Always Run, Free Camera, Mouse Look, Battle Speed) memakai slider dua posisi.
- **QTE lebih jelas:** keycap besar W/A/S/D dengan panah, dan tombol yang harus ditekan berdenyut emas. Detail di `Assets/Battle/README.md`.
- **Papan nama ruangan di dungeon dihapus** (bridge `remove-place-labels`, 42 objek di Dungeon 2.1–5.1).
  - Builder tidak memasangnya lagi (`DungeonBuilder.PlaceNameLabels`).
  - Label puzzle tetap: nomor katup, "KATUP II-I-III", kota di rak surat, kode rak, peta stasiun.
- **Battle:** nerf party, skill debuff Wren, menu di samping karakter dengan kamera zoom, klik musuh/sekutu langsung, dan tinggi musuh terbang/darat. Detail di `Assets/Battle/README.md`.
- **Aset UI dari paket E:\WHITE**, bukan buatan sendiri:
  - pita kartu HP, baris jurnal, dan banner dari fantasygui `text_bg_01`/`text_bg_04`;
  - garis pemisah dari heroicui `el_21`;
  - panah dari fantasygui `button_07`;
  - chip dari fantasygui (kit v2);
  - halaman jurnal dari fantasygui `bg_01`;
  - penanda quest di-Track: pita merah `banner_01_01` (menggantikan segel lilin).
- **Tumpang tindih dan keterbacaan UI:**
  - Deskripsi charm di Lantern Satchel mengecil otomatis supaya tidak keluar dari barisnya, dan semua barisnya memakai pita.
  - Teks tujuan di HUD field diberi bayangan sudut dan outline tebal supaya terbaca di atas dinding terang.
- **Render cek:**
  - Pause > Settings: `Artifacts/Journal/pause_settings.png`.
  - Menu battle di samping karakter: `Artifacts/BattleUI`, `Artifacts/Lanternworks`.

## 23 Okt: bara di layar, serangan field, gerbang kabut, atap dungeon, tutorial, bahasa Inggris

- **Bara api di layar (dungeon):** partikel bara di dekat kamera sekarang memudar.
  - `FX_Standard.mat` memakai Camera Fading: hilang di bawah 1,2 m dan penuh di 3,5 m.
- **Serangan field hanya di dungeon** (`FieldStrike.AllowedHere`, scene berawalan `Dungeon`).
  - Di Village dan Forest klik kiri tidak menyerang, dan petunjuk "LMB Attack" di HUD disembunyikan.
  - Saat menyerang tanpa musuh, efek pukulan muncul 1,4 m di depan karakter.
- **Pintu antar lantai seperti gerbang kabut Elden Ring:** setiap `ScenePortal` di dungeon memakai `VFX_SilverMistGate` warna emas (bridge `enable-mist-gates`).
- **Atap dan tembok lebih tinggi** di semua dungeon (bridge `raise-dungeon-walls`, `DungeonBuilder.Roof.cs`).
  - Tembok dan pilar digandakan ke atas (collider ikut setinggi dua lantai), lalu ditutup atap dari ubin lantai terbalik (tanpa collider dan bayangan), supaya kamera tidak menembus keluar tembok. Belum dicek di Play mode.
  - Cadangan scene sebelum perubahan ada di scratchpad sesi (`scenes-backup-23`).
- **Awal Village:** kartu party di kanan disembunyikan selama di desa, dan baru muncul saat berangkat bersama party.
- **Tutorial lebih spesifik:**
  - Gelembung petunjuk di battle (`BattleCoach`) menunjuk tombol satu per satu: Attack, Install, Brighten, Skill, End Turn. Tiap gelembung hilang setelah tombolnya ditekan sekali (per New Game).
  - Halaman Lanternworks di Guide memakai langkah bernomor (1. Install, 2. Brighten).
  - Pemain baru mendapat 3 charm latihan (Lunchbox Charm, Festival Flag, Oil Flask) untuk mencoba Install dan Brighten. Charm ini hilang begitu charm pertama didapat.
- **Teks keluar kotak:** isi Pause (Controls) mengecil otomatis 16–27 dan teksnya dipersingkat. Deskripsi charm di Satchel juga mengecil otomatis.
- **Semua teks UI sekarang bahasa Inggris.**
  - Diterjemahkan: prompt `[F]`, notifikasi, tujuan (`StoryObjective`, `ExpeditionFlow`, tujuan tiap dungeon), jurnal, tips loading, inventory, popup item, minigame, menu utama (YES/NO, konfirmasi), dan nama item (Green Apple, Red Apple, Cheese, Bread, Room 1–4 Key).
  - Data: `objective` quest dan `role` NPC di `NoctisAlba_TownNPCs.json`, serta judul dan ringkasan cutscene (Story So Far di jurnal) di `NoctisAlba_Cutscenes.json`.
  - Salinan teks di scene dan prefab ikut diganti. VIllage Night (sedang terbuka di editor) diganti lewat bridge `translate-strings|Scene|peta.tsv`.
  - Dialog cerita dan cutscene memang sudah bahasa Inggris. **Tetap bahasa Indonesia:** catatan developer saja (log, tooltip Inspector, catatan pemasangan di JSON, diagnosa jalur NPC).

## 24 Okt: UI simetris dan nama minigame sesuai cerita

**Nama minigame** (judul jendela, `minigameDisplayName`, prompt `[F]`, pesan selesai, tujuan quest, ringkasan cutscene)

| Tempat | Minigame | Dulu | Sekarang |
|---|---|---|---|
| Village Day, pembukaan festival | Chant Typing | Chant Typing | Dream Gate Litany |
| Village Day, brankas Odell | Dial Combo Lock | Combination Lock | Post Office Safe |
| Village Day, latihan drum Bram | Taiko Rhythm | Echoes of the Tavern | Festival Drums |
| Village Day, gudang Tobin | Lock Picking | Lock Picking | Tobin's Old Lock |
| Dungeon 1.1, meluruskan kunci | QTE Sequence | Forge Rhythm | (tetap) |
| Dungeon 2.1, Simpang Rak | Rune Invaders | Sorting Rush, prompt "Rune Invaders" | Sorting Rush |
| Dungeon 4.1, peta stasiun | Picture Rearrange | tanpa judul | Station Map |

- Dream Bullet Hell (`Canvas Touhou`) tidak dipakai di scene mana pun, jadi tidak diubah.

**Jendela minigame dirapikan** (bridge `fix-minigame-ui`, render cek `capture-minigames` ke `Artifacts/Minigames`)
- Dream Gate Litany dan Sorting Rush: semua teks rata tengah (sebelumnya rata kiri di kotak tengah).
- Station Map:
  - judul baru, dan MOVES di bawah judul;
  - tombol Hint dan Close berdampingan di tengah bawah.
- Tobin's Old Lock:
  - roda bulat gelap dengan cincin emas `field_ring_gold`, sebelumnya kotak emas polos;
  - tombol Pick tidak lagi menempel di bingkai bawah.
- Label yang masih Indonesia diganti: VERSE, ACCURACY, LIVES, MOVES, PATTERN, LATE, COMBINATION FOUND!, Get ready, Reward.

**UI lain**
- Urutan giliran battle: chip tepat di tengah layar di bawah judul Round. Label Turn/Next dipindah ke kiri chip.
- Pause: tumpukan tombol kiri di tengah tinggi jendela.
- Menu utama: jendela konfirmasi (New Game / Exit) menutupi seluruh kotak menu. Tombol menu disembunyikan selama konfirmasi terbuka.
- Popup item: "[F] Continue" tidak menempel di bingkai bawah (prefab `PersistentGameSystems`, salinan di Village Day dan VIllage Night).
- Bridge baru `set-rect|Scene|Path atau Nama|x,y|w,h` untuk menggeser satu RectTransform di scene.

## 24 Okt (lanjutan): lampu desa, arah NPC, roam, titik cutscene, Tobin

Alat baru:
- `report-village|Scene|file`: laporan lampu, NPC, dan titik cutscene.
- `fix-village|Scene`: perbaikan otomatis, aman dijalankan ulang (`VillageLayoutTools`).

Render cek tampak atas ada di `Artifacts/Village`.

- **Lampu tidak lagi di jalan** (Village Day dan VIllage Night).
  - Lampu yang ada di jalur jalan (`TownPathNode`), di titik NPC/cutscene/spawn/portal, atau di tengah lapangan digeser ke pinggir:
    - minimal 2,2 m dari jalur;
    - 1,8 m dari titik-titik itu;
    - 3 m antar lampu;
    - lantainya setinggi semula;
    - sebisa mungkin menempel dinding atau benda.
  - Yang digeser: 19 lampu malam (6 lentera festival, 13 lampu kota), tiang `O_LanternPost_B (2)`, dan 5 tiang lampion quest (Q_D7 Festival Lanterns, Q_D6 Pip). Contoh: StreetLamp_5 sebelumnya tepat di titik Papan Kerja Pip.
  - Koordinat baru juga disimpan di `SceneSetupVillageNight` supaya setup malam tidak mengembalikan posisi lama.
- **Arah hadap NPC:** semua 32 titik harian sebelumnya menghadap +Z, jadi NPC membelakangi kamera. Sekarang:
  - NPC menghadap titik jalan terdekat, tempat pemain datang;
  - kerumunan festival menghadap panggung drum;
  - Bram menghadap alun-alun;
  - NPC yang berdiri di jalan menghadap ke depan (-Z).
- **Roam diterapkan:**
  - **Penyebab:** titik harian tidak punya titik patroli, jadi mode PingPong menunggu waypoint selamanya dan tidak ada NPC yang pernah berjalan.
  - **Perbaikan:** `WanderingNPC` sekarang berjalan acak di sekitar titik hariannya. Tujuannya dicek dulu: lantainya setinggi titik harian (tidak naik/turun tangga) dan bisa dicapai lurus tanpa menabrak. Tujuan yang terhalang langsung diganti.
  - Hari roam (`wander` di JSON) dan radius per NPC:

    | NPC | Radius |
    |---|---|
    | Mara, Greta, Tobin | 1,5 m |
    | Odell | 2 m |
    | Bram, Corin | 2,5 m |
    | Aldric, Lotte, Hilde, Dessa | 3 m |
    | Pip | 4 m |

  - **Tetap diam:** Nesta dan Fenn (duduk), Halm (kaki patah), Wren (di gerobak).
- **Titik cutscene:** 5 titik yang melayang 0,5–0,7 m ditempel ke lantai:
  - adegan keluar rumah: Ivo, Mara, dan Wren di depan pintu;
  - gerbang kota: Wren memegang tali kuda, Corin di sisi gerobak.

  Tidak ada titik cutscene yang terhalang collider. Desa memang tanpa NavMesh, jadi tanda "off-navmesh" di laporan bukan masalah.
- **Tobin:** skala 1,0 menjadi 1,4 seperti NPC lain (tinggi sprite 1,19 m menjadi 1,66 m).
- Belum dicek di Play mode: gerak roam dan arah hadap saat main.

## 24 Okt (lanjutan): dungeon dirapikan, portal di ujung tangga

Bridge baru (`DungeonBuilder.Plan.cs`):
- `tidy-dungeon|Scene`: perbaikan; aman dijalankan ulang.
- `capture-dungeon-plan|Scene|folder`: denah tanpa atap, plus daftar portal, tangga, dan spawn.
- `capture-dungeon-rooms|Scene|folder`: satu render per ruangan dari sudut kamera game.
- `report-dungeon-props|Scene|file`: dekorasi per ruangan.

Hasil render ada di `Artifacts/DungeonPlan` dan `Artifacts/DungeonRooms`.

- **Portal di ujung tangga.** Sebelumnya portal di Dungeon 1.1 (ke Forest) dan 2.1–5.1 ada di kaki tangga, jadi pemain berpindah sebelum naik.
  - Tangga naik: portal dan gerbang kabutnya sekarang berdiri di anak tangga teratas, di depan dinding.
  - Tangga turun (1.1 → 1.2, 1.2 → 2.1): portal di anak tangga terbawah. Portal 1.2 → 2.1 sebelumnya melayang setinggi lantai atas.
  - Arah tangga dibaca dari permukaan anak tangga. Collider lantai ruangan yang menutupi lubang tangga diabaikan.
- **Lubang tangga turun diberi dinding** (Dungeon 1.1 Corridors, Dungeon 1.2 Room_N). Sisi kiri, kanan, dan ujung bawah memakai `SM_Env_Wall_01` setebal 1,5 m dengan ubin lantai di atasnya. Sebelumnya terlihat kehampaan hitam di samping tangga dan di belakang gerbang.
- **Jejak kertas dipadatkan:** jejak surat yang memanjang melintasi ruangan tinggal 4 lembar bertumpuk di awal jejak.
  - Dungeon 4.1: 9 ruangan.
  - Dungeon 5.1: 8 ruangan.
- **Barang kecil di tengah lantai dirapatkan ke dinding:** peti, krat, tong, tumpukan buku, dan tinta, sejauh 1,2 m atau lebih dari dinding, total 104 barang. Posisinya 0,2 m dari dinding, arahnya lurus kelipatan 90°, tidak di depan pintu, dan tidak menumpuk.
  - Yang tidak dipindah: barang di atas/di bawah meja, lilin, obor, lampu, objek gameplay, label, peta puzzle, dan perabot besar.
  - Ruang yang sengaja berantakan karena cerita tidak disentuh: W1 Longsoran Surat (2.1) dan U Ujung (5.1).
- Cadangan scene sebelum perubahan ada di scratchpad sesi (`scenes-backup-24c`).
- Belum dicek di Play mode: naik/turun tangga sampai menyentuh portal.

## 24 Okt (lanjutan): ruangan dungeon tidak lagi kembar

Bridge baru `vary-dungeon|Scene` (`DungeonBuilder.Plan.cs`). Aman dijalankan ulang: penanda `RoomVaried<langkah>` di Decor menyimpan langkah yang sudah dikerjakan.

- **Masalahnya:** ruangan dibangun dari pola yang sama.
  - 2.1 dan 4.1: sepasang rak di dinding belakang, kisi lantai, dan lilin di titik yang persis sama.
  - 5.1: L1, L2, L4, dan L7 identik, begitu juga L3, L5, L6, dan L8.
- **Variasi (32 ruangan berubah):**
  - **Varian rak** per ruangan (`SM_Prop_Bookcase_01`/`_02`), dengan ukuran, collider, dan layer sama dengan rak lama.
  - **Satu rak di dinding belakang** jadi tumpukan peti dan tong (kanan atau kiri bergantian): 2.1 W2/Ec/E2/LS/C, 4.1 K1/K2/K5/K7, 1.1 B1.
  - **Sudut kosong ruangan besar** (≥ 140 m²) diberi dua peti dan satu tong: 16 ruangan.
  - **Cermin kiri-kanan** untuk ruangan kedua, keempat, dan seterusnya yang berukuran sama, hanya bila tidak menutup pintu atau objek gameplay. Yang lolos hanya L6, karena pintu di ruangan lain tidak simetris.
  - **Ruangan yang masih kembar** dengan ruangan sebelumnya (ukuran dan susunan sama) dipaksa berbeda. Kini L1 tetap memakai rak, L2 dan L4 tumpukan peti, dan L7 tumpukan peti.
- **Yang tidak diubah:**
  - ruangan tangga;
  - ruangan berisi puzzle peta (K6), rak Mill Lane (K4), dan cermin (K9);
  - ruangan cerita (Longsoran, Ujung);
  - dekorasi yang punya logika gameplay.

  Di ruangan berlabel rak (petunjuk kota/kode rak), rak dalam radius 2,5 m dari label tidak disentuh.
- Cadangan scene sebelum variasi ada di scratchpad sesi (`scenes-backup-24d`).

## 24 Okt (lanjutan): atap dungeon tidak bolong lagi

Bridge baru `rebuild-roof|Scene` (`DungeonBuilder.Plan.cs`), aman dijalankan ulang. Cek: `capture-view-iso|Scene|x,y,z|tx,ty,tz|fov|file`, render terisolasi dengan latar ungu = bolong.

- **Penyebab bolong:**
  - Atap lama (23 Okt) disalin dari ubin lantai yang berbentuk silang, jadi pinggir ruangan, ambang pintu, dan tangga tidak beratap.
  - Dinding tingkat dua dipasang setinggi collider (bukan setinggi mesh), sehingga ada celah memanjang di tengah dinding dan celah di bawah langit-langit.
- **Perbaikan:**
  - Dinding atas diturunkan menempel puncak dinding bawah (Dungeon 1.1: 36 sambungan, 1.2: 3).
  - Atap lama dibuang. Setiap area beratap dari lantai ruangan/lorong, kelompok ubin `Floor`, dan tangga, diperlebar 1,8 m ke dalam dinding. Areanya diisi ubin `SM_Env_Tiles_01` terbalik (±4 m, saling tumpang 8%), dengan satu ketinggian untuk seluruh dungeon tepat di puncak dinding (8,2 m).
  - Panel penutup tanpa celah: `SM_Env_Wall_01_DoubleSided` rebah di atas seluruh atap, dan panel di tengah ketebalan setiap dinding.
  - Jumlah ubin atap: 1.1: 74, 1.2: 94, 2.1: 223, 3.1: 219, 4.1: 213, 5.1: 297. Atap tanpa collider dan tanpa bayangan.
- **Hasil cek** (render menghadap ke atas, 2 ruangan per dungeon): sisa celah 0–0,3% layar, berupa garis tipis di beberapa sudut dinding.
- Cadangan scene sebelum perubahan ada di scratchpad sesi (`scenes-backup-24e`).

## 27 Okt: menu Select Day dan cheat One Hit di main menu

- **Tombol Select Day** di main menu, di bawah Continue (`DaySelectMenu`).
  - Tombol dan jendelanya dibuat saat runtime dengan gaya tombol yang sama; scene Mainmenu tidak diubah.
  - Kotak menu memanjang satu tombol.
- **Day 1–7:** memulai permainan baru (reset seperti New Game) di pagi hari itu (`DayJump`, spawn `Home_Morning` di Village Day):
  - story stage = hari − 1;
  - semua cutscene malam sebelumnya ditandai selesai (`CompletedStoryCutscene_<id>`, dari `night` di `NoctisAlba_CutsceneLog.json`);
  - level ketiga anggota party = level saran malam itu (1, 3, 6, 8, 11, 14, 15), dengan HP penuh;
  - barang cerita dari malam sebelumnya: Repaired Key (setelah malam II), Brass Lens (III), Wind Shield (IV), Reflector Plate (V), Wick Set (VI).
- **One-Hit Cheat (ON/OFF):** setiap serangan ke musuh di battle langsung mengalahkannya (`BattleCheats.OneHit`, dicek di `EnemyBattle.TakeDamage`).
  - Nilainya tetap setelah New Game atau Select Day, walaupun New Game menghapus semua PlayerPrefs.
- Render cek: `Artifacts/MedievalUI/Preview/menu-dayselect.png` dan `dayselect.png` (bridge `capture-ui-previews`).
- **Belum dicek di Play mode.** Side quest hari-hari sebelumnya tidak ditandai selesai. Pintu/puzzle dungeon malam sebelumnya juga belum terbuka, tapi kuncinya sudah diberikan.


## 27 Okt (lanjutan): pilih lantai saat naik, tutorial dasar, nama NPC, petunjuk quest, menu About

- **Turun dungeon tetap satu lantai per tangga.** Tidak ada lompat otomatis ke lantai terbawah.
- **Naik dungeon (`FloorChoiceMenu`, dipanggil `ScenePortal` saat portal mengarah ke lantai atas):**
  - "Up to …": naik satu lantai seperti biasa.
  - "Go to Floor X": langsung ke lantai mana saja di atasnya (spawn `DungeonX_From…`, atau Forest).
  - "Return to the village": langsung pulang ke Village Day (`Village_FromForest`). Hanya aktif kalau target malam ini sudah tercapai; kalau belum, tombolnya mati dengan keterangan.
  - "Stay here": menutup menu. Portal baru bisa dipakai lagi setelah pemain keluar dari area portal.
- **Tutorial dasar (`FieldTutorial`):**
  - Muncul sekali di Day 1 (Village Day, stage 0) pada permainan baru.
  - Langkah: WASD jalan, Shift lari, mouse untuk kamera, scroll zoom, Alt kursor, F bicara/periksa, J/I/Esc menu.
  - Tiap langkah selesai saat pemain melakukannya. Langkah opsional dilewati sendiri setelah 8–10 detik.
  - Berhenti sementara saat cutscene, dialog, atau menu terbuka.
- **Nama NPC dan tanda quest (`NPCOverhead`, dipasang otomatis oleh `TownNPC`):**
  - Nama ada tepat di atas kepala, dan "!" (quest baru) / "?" (quest siap dilaporkan) di atas nama.
  - Selalu menghadap kamera, tidak miring.
  - Hanya terlihat dalam jarak 16 m. Disembunyikan saat cutscene, saat bicara dengan NPC itu, dan saat NPC tidak hadir.
  - Objek penanda lama di scene dimatikan.
  - Corin sekarang ikut dapat "?" saat quest kotak makan Mara aktif. Sebelumnya Corin tidak punya objek penanda.
- **Petunjuk quest:**
  - `TownQuest.hint` ditambahkan di 14 quest (`NoctisAlba_TownNPCs.json`) dan tampil di Quest Journal (J) di bawah Objective.
  - Brankas Odell (`DialComboLockMinigame`) sekarang menampilkan baris catatan kode di atas dial: simbol yang benar untuk tiap dial.
- **Menu About (`AboutMenu`):** tombol di main menu sebelum Exit, berisi:
  - logo Game Development FTI UNTAR (`Resources/UI/GameDevLogo.png`);
  - judul;
  - pengembang (Deven Yudinho · 535230035);
  - dosen pembimbing (Darius Andana Haris, M.TI; Ir. Jeanny Pragantha, M.Eng);
  - fakultas dan universitas.
- **Render cek:**
  - `Artifacts/NPCOverhead/*.png` (bridge `capture-npc-overhead`);
  - `Artifacts/MedievalUI/Preview/about.png` (`capture-ui-previews`).
- **Belum dicek di Play mode:** menu pilih lantai, tutorial, catatan kode brankas, dan perilaku label NPC saat runtime.

## 27 Okt (lanjutan 2): atap dungeon dijahit ke dinding, dinding tembus pandang kamera

Bridge baru `stitch-roof|Scene|0/1` (`DungeonBuilder.Stitch.cs`). 0 = laporan saja, 1 = terapkan dan simpan. Sudah dijalankan di keenam dungeon dan aman dijalankan ulang.

- **Penyebab celah atap–dinding:** rebuild-roof (24 Okt) menaikkan ubin atap tiap area 4 mm secara bertumpuk (anti z-fighting).
  - Akibatnya ubin atap tersebar di 8,30–8,41 m, sedangkan puncak dinding 8,19 m.
  - Di sepanjang puncak dinding ada celah 11–22 cm ke kehampaan (Dungeon 1.2–5.1).
- **Perbaikan:**
  - Setiap ubin atap (dan tambalan) diratakan 4 cm di bawah puncak dinding. Selisih anti z-fighting sekarang berulang, paling banyak 1 cm.
  - List batu kit `SM_Env_Wall_Trim_Top_01` dipasang di sepanjang setiap deret dinding tepat di bawah atap (kedua sisi). Puncaknya masuk 30 cm ke tebal atap, menutup alur miring di tepi ubin. Jumlah per dungeon: 1.1: 112, 1.2: 115, 2.1: 323, 3.1: 249, 4.1: 302, 5.1: 290.
  - Tiang pengisi (`Corner_Post`) di setiap sambungan dinding, di dalam tebal dinding dan rata dengan permukaannya.
- **Dinding tembus pandang:**
  - Panel belakang dinding (`Wall_Backing`, dibuat 24 Okt di bawah Roof, tanpa collider dan material biasa) tidak ikut dilubangi `CameraObstacleConeFade`. Akibatnya kamera di balik dinding hanya melihat panel itu.
  - Sekarang panel dipindah ke deret dindingnya, memakai material cone-hole, dan dipaskan setinggi dinding.
  - Hasilnya, kamera di balik dinding melihat ruangan dan pemain melalui lubang.
  - List batu dan tiang sudut juga memakai material cone-hole, jadi ikut tembus pandang.
- **Render cek:**
  - Bridge `capture-dungeon-views|Scene|folder` merender sudut kamera game: offset scene, miring paling datar, zoom terjauh, 4 arah, dengan lubang cone disimulasikan dan kapsul biru sebagai pemain.
  - Hasilnya ada di `Artifacts/DungeonViews/after`; perbandingan sebelum/sesudah ada di `Artifacts/DungeonViews/_compare.png`.
  - Area kosong di sambungan atap tinggal 0%. Sisa bintik kecil ada di sambungan tingkat tengah dinding dekat pilar (celah lama, sudah berkurang).
- **Kalau `rebuild-roof` dijalankan lagi:** panel belakang baru akan dibuat lagi di bawah Roof, jadi panel lama di deret dinding perlu dihapus dulu, lalu jalankan `stitch-roof` lagi.
- Cadangan scene sebelum perubahan ada di scratchpad sesi (`scenes-backup-27`).
- **Belum dicek di Play mode.**

## 27–28 Okt: kamera saat loading, dan pemain jatuh ke bawah map setelah cutscene keluarga

- **Kamera berputar sendiri saat loading** (lalu cutscene saat tiba ikut berubah arah):
  - **Penyebab:**
    - Saat kursor dikunci, Unity mengirim lompatan gerakan mouse.
    - Gerakan mouse selama layar hitam atau loading ikut memutar kamera.
    - Langkah cutscene dengan sisi kamera `Keep` memakai sudut itu.
  - **Perbaikan:**
    - Kamera tidak menerima input selama `FieldCursor.InTransition` aktif, yaitu saat loading main menu (`MainMenuController.IsTransitioning`), pindah portal, atau layar fade masih menutup (`SceneFadeController.IsCovering`).
    - Gerakan mouse 2 frame pertama setelah kursor dikunci diabaikan (`FieldCursor.LookReady`).
- **Pemain jatuh ke bawah map setelah N7_03 "Lights from the pass" (Village Night):**
  - **Penyebab:** `Stage_N7_04` memindahkan MC dengan `RestoreSavedPose(titik)`. Fungsi itu menaruh pivot pemain (tengah badan) di titik tanah, sehingga kaki terbenam ±0,83 m dan pemain jatuh menembus tanah.
  - **Perbaikan:** `PersistentPlayerRig.PlaceFeetAt` menaruh kaki di titik, sama seperti Spawn Point. Fungsi ini dipakai `CutsceneStage`.
  - Hanya Village Night yang memakai `CutsceneStage`. `RestoreSavedPose` untuk load save dan kembali dari battle tetap benar, karena memakai posisi pivot yang disimpan.
- **Audit baru `audit-spawn-ground|file`:**
  - Memeriksa Spawn Point, titik `CutsceneStage`, dan titik tujuan/rute/teleport langkah cutscene di semua scene.
  - Hasil 28 Okt: 103 titik, 0 tanpa lantai, melayang, atau terbenam (`Artifacts/SpawnAudit/audit.txt`).
- `test-field`: 43 PASS, 0 FAIL.
- **Belum dicek di Play mode.**

## 28 Okt: keluar dari Vault tidak langsung ke desa, kamera ingat sudut setelah battle

- **Menu naik lantai ("Where to?"):** opsi "Return to the village" dihapus.
  - Gantinya "Leave the Vault · The Pass Road": keluar ke pintu masuk Vault di Forest (spawn `Forest_FromDungeon`) dari lantai mana pun.
  - Pulang ke desa tetap lewat titik [F] "Return to the village" di Forest, setelah tujuan malam tercapai.
- **Game Over → Retreat:** kalah di Forest/Vault sekarang mundur ke pintu masuk Vault (tombol "Retreat to Entrance").
  - HP party tetap dipulihkan. Ekspedisi dan party tidak dibubarkan, jadi pemain bisa langsung masuk lagi.
  - Kalah di luar Forest/Vault tetap pulang ke rumah Ivo ("Retreat to Village").
  - `BattleManager.RetreatToVillage` diganti nama jadi `Retreat`.
  - Tips loading ikut diganti.
- **Kamera setelah battle:**
  - **Penyebab:** saat kembali dari battle, scene asal dimuat ulang. Rig kamera scene itu memanggil `ApplySceneSettings`, yang mengembalikan kamera ke sisi awal scene.
  - **Perbaikan:** `BattleState.BeginBattle` menyimpan sudut, kemiringan, dan zoom kamera (`OctopathCamera.CaptureView`). Setelah posisi pemain dipulihkan, `PersistentPlayerRig.OnSceneLoaded` mengembalikannya (`RestoreView`).
  - Berlaku untuk menang, kabur (Flee), dan setelah Retry.
- `test-field`: semua PASS, 0 FAIL, termasuk 3 tes baru (kamera setelah battle, tujuan Retreat, dan spawn keluar Vault).
- **Belum dicek di Play mode.**

## 28 Okt (lanjutan): Wren dan Corin di pos masing-masing pada Hari 1, dan Wayfinding

- **Hari 1: Wren dan Corin tidak lagi ikut berjalan bersama Ivo.**
  - Dipasang dengan bridge `setup-day1-party|1`. Mode `0` hanya memeriksa rute; mode `2` memasang dan menyimpan walau scene kotor (dipakai 28 Okt atas izin pengguna). Cadangan scene ada di scratchpad sesi (`scenes-backup-28`).
  - N1_01_LeaveHouse dan N1_08_Invite: Party Join = None. Setelah N1_01, Wren pulang ke bengkel; Corin tetap di pos jaga. Keduanya hanya datang untuk cutscene.
  - N1_04_Opening: step baru "01b". Wren berlari dari bengkel ke samping Ivo di kerumunan, menghadap Aldric. Release NPCs OFF supaya Wren masih di sana saat bicara di N1_05; setelah N1_05 Wren dan Corin pulang.
  - N1_07_Horse dan N1_08_Invite: Release NPCs OFF, jadi keduanya tetap di dekat kuda sampai ajakan selesai.
  - Setelah N1_08_Invite selesai, keduanya **berjalan ke gerobak** lewat jaringan jalan desa dan menunggu di sana. Ini memakai titik harian baru "Hari 1 - Gerobak (setelah N1_08)" dengan field baru `TownNPCDaySpot.afterCutscene`. Titik seperti itu hanya berlaku pada hari From Day setelah cutscene itu selesai; Hari 2 kembali ke titik biasa.
  - Party baru terbentuk saat konfirmasi berangkat di gerobak (`ConfirmDeparture` menambahkan keduanya).
  - Titik Hari 6 milik Wren di gerobak terhalang badan gerobak dari arah jalan, jadi Hari 1 memakai titik baru di sisi timur gerobak.
  - Kode pendukung:
    - event `StoryCutsceneDirector.CutsceneCompleted`;
    - `TownNPC.PickDaySpot`;
    - `WanderingNPC.SetHomeFacing`: NPC menghadap arah titiknya setelah pulang, berlaku untuk semua NPC.
- **Wayfinding ala Genshin** (`Assets/Script/UI/Wayfinding.cs`, dibuat otomatis di semua scene gameplay):
  - **Tujuan:** quest sampingan yang di-Track di jurnal: NPC tujuan, titik objektif terdekat yang belum diambil, atau pemberi quest saat siap dilaporkan. Bila tujuan itu tidak ada di scene ini, dipakai objektif Main Story (`StoryObjective.TryGetTarget`), misalnya:
    - alun-alun, Litani, Nesta, gerbang, dan gerobak pada Hari 1;
    - di Vault: tujuan dungeon atau tangga turun, lalu tangga naik, titik pulang di Forest, dan kasur.
  - **Jalur:** panah emas bercahaya yang mengalir di tanah sampai 45 m ke depan.
    - Di desa jalurnya mengikuti `TownPathNetwork` (Dijkstra).
    - Di tempat tanpa jaringan jalan hanya digambar garis lurus bila tidak terhalang.
    - Jalur hilang di dekat tujuan (< 2,5 m).
  - **Penanda layar:** ikon tujuan dan jarak dalam meter. Bila tujuan di luar layar, penanda menempel di tepi layar dengan panah arah. Minimap juga menampilkan tujuan ini.
  - **Tombol V** menyalakan/mematikan jalur. Tombol ini ditambahkan di baris petunjuk HUD dan tips loading.
  - Disembunyikan saat cutscene, dialog, menu, loading, dan battle.
- **Alat:**
  - `dump-cutscene|Scene|id,...`: isi langkah cutscene.
  - `dump-npc|Scene|id,...`: titik harian NPC, titik berangkat, dan portal.
  - `capture-wayfinding|folder`: render jalur cahaya di Village Day. Hasilnya ada di `Artifacts/Wayfinding/_sheet.png`.
- **Hasil pemeriksaan:**
  - Semua rute NPC Hari 1 dan rute Wayfinding ditemukan.
  - `test-field`: 48 PASS, 0 FAIL, termasuk tes titik harian bersyarat dan Wayfinding.
- **Belum dicek di Play mode.**

## 28 Okt (lanjutan 2): efek Wayfinding diganti partikel PolygonParticles

- Pita panah buatan kode dihapus. Efek sekarang memakai paket `Assets/PolygonPackage/PolygonParticles`. Aset `Assets/Resources/WayfindingFx.asset` dibuat dengan bridge `setup-wayfinding-fx|1`. Kandidat efek dipratinjau dengan `capture-particle-fx|folder|FX_A,FX_B`.
  - **Jalur:** `FX_Direction_Arrows_01`, chevron emas rebah di tanah, setiap 1,6 m dengan skala 0,32.
    - Jarak panah dihitung dari tujuan, jadi panah tidak melompat saat pemain berjalan.
    - Panah yang lebih jauh menyala lebih dulu, sehingga nyalanya mengalir ke arah tujuan.
    - Umur chevron dikali 1,6 supaya jalur lebih menyambung.
  - **Kilau:** material `PolygonParticleFX_Sparkle` berwarna emas, mengalir sepanjang jalur ke arah tujuan.
  - **Tujuan:** lingkaran `FX_Healing_Cirle_01` (diwarnai emas) di kaki tujuan, plus `FX_GlowSpot_01` yang melayang 1,1 m di atasnya.
- Semua angka (jarak, skala, warna, jumlah kilau) bisa diubah di aset `WayfindingFx` tanpa mengubah kode.
- Kode:
  - `WayfindingFx.cs`: aset yang menyimpan prefab efek;
  - `WayfindingTrail.cs`: menaruh dan memutar efek, dipakai saat Play dan oleh `capture-wayfinding`.
- Pratinjau: `Artifacts/Wayfinding/_sheet.png`, empat pemandangan termasuk dekat Nesta.
- `test-field`: 49 PASS, 0 FAIL. Tes baru memastikan semua efek Wayfinding berasal dari PolygonParticles.
- **Belum dicek di Play mode.**

## 28 Okt (lanjutan 3): Wayfinding tanpa panah, aliran partikel lebih tebal, quest pencarian

- **Panah `FX_Direction_Arrows_01` dihapus.** Jalur sekarang berupa aliran partikel yang tebal:
  - **cahaya lembut:** `PolygonParticleFX_Soft_Spot`, emas, 0,6–1,05 m, 5 per detik per meter, lebar ±0,28 m;
  - **kilau bintang:** `PolygonParticleFX_Sparkle` di atasnya.
  - Keduanya mengalir ke arah tujuan dengan kecepatan 1,2 m/detik.
  - Tujuan tetap ditandai `FX_Healing_Cirle_01` dan `FX_GlowSpot_01`.
- Semua angka bisa diubah di `Assets/Resources/WayfindingFx.asset`. Aset ini dibuat ulang dengan `setup-wayfinding-fx|1`.
- **Quest pencarian tidak diberi Wayfinding ke objektifnya**, karena pemain harus mencari sendiri:
  - semua quest `collect`: 5 bendera Pip, 4 lampion festival, lampion Pip di atap;
  - quest dengan `"search": true` di JSON: kacamata Fenn, tempat tertinggi Dessa.
  - Setelah objektif selesai, Wayfinding tetap menunjuk kembali ke pemberi quest.
  - Selama objektif belum selesai, jalur menunjuk objektif Main Story.
  - Quest antar/bicara dan quest di lokasi tertentu (brankas, drum, gembok) tetap ditunjuk.
  - Kode: `TownQuest.search` dan `TownQuest.IsSearch`.
- Tips loading diganti menjadi "golden trail of light".
- `test-field`: 50 PASS, 0 FAIL. Tes baru memastikan efek tanpa panah dan quest pencarian tanpa Wayfinding.
- **Belum dicek di Play mode.**

## 28 Okt (lanjutan 4): Wayfinding hanya untuk quest yang di-Track

- **Bawaan sekarang: tidak ada quest yang di-Track** (`QuestJournal.NoneId`). Wayfinding (aliran cahaya, lingkaran tujuan, penanda layar, dan tanda tujuan di minimap) tidak tampil sampai pemain menekan **Track** di jurnal (J).
  - Track pada Main Story: jalur ke objektif Main Story.
  - Track pada quest sampingan: jalur ke quest itu saja. Kalau tujuannya tidak ada di scene ini, atau objektifnya quest pencarian, tidak ada jalur. Wayfinding tidak lagi jatuh ke Main Story.
  - Untrack mengembalikan ke "tidak ada", termasuk untuk Main Story (dulu tidak bisa di-Untrack).
- Quest sampingan **tidak lagi di-Track otomatis** saat diterima. Quest yang selesai dilepas dari pelacakan.
- Objektif Main Story tetap selalu tampil di HUD kiri atas. Baris quest sampingan hanya tampil bila quest itu di-Track.
- Teks petunjuk di jurnal: "Track it to follow a golden trail there. V hides the trail."
- New Game menghapus PlayerPrefs, jadi permainan baru mulai tanpa Track.
- `test-field`: 51 PASS, 0 FAIL. Tes baru: bawaan tidak ada Track, dan tidak jatuh ke Main Story.
- **Belum dicek di Play mode.**

## 30 Okt: revisi hasil playtest (dialog, zoom, Chant, Wayfinding, UI battle, QTE, Corin)

1. **Dialog dengan klik.** Klik kiri sudah memajukan/mempercepat dialog cutscene dan NPC (ditambahkan setelah commit terakhir, jadi build lama belum punya). Sekarang popup "item didapat" juga bisa ditutup dengan klik (`ItemPickupPopup`).
2. **Zoom roda mouse.** Kodenya sudah jalan, tetapi satu takik hanya mengubah jarak 10%, jadi tidak terasa.
   - Sekarang 0,2 per takik dengan rentang 0,5–1,5.
   - Gulir halus touchpad tetap dihitung.
   - Scroll hanya tertahan bila kursor di atas tombol atau daftar gulir, bukan di atas panel HUD biasa.
3. **Litani (Chant Typing).** Semua tanda baca dibuang dari kalimat (`ChantTypingMinigame.PlainChant`), jadi pemain hanya mengetik kata dan spasi. Contoh: "vara lumen etra solis".
4. **Wayfinding di target.**
   - Dalam 3,5 m dari target, semua penanda hilang (aliran, lingkaran, kilau, penanda layar), supaya wajah NPC terlihat.
   - Penanda layar diletakkan di atas kepala dan label nama (`Wayfinding.TopOf`).
   - Kilau tujuan sudah diletakkan dekat kaki (0,15 m) oleh perubahan sebelumnya, dan dibiarkan begitu.
5. **Teks Battle Guide tertimpa tombol.** Sprite panel 93% buram, sehingga tombol Attack/Skill/Defend di belakangnya tembus. Kartu kini punya dasar 97% buram dan latar 72% gelap (`BattleTutorial`). Pratinjau: varian `guide` di `capture-battle-ui`.
6. **Urutan giliran dan kartu HP.** Semua chip urutan giliran (ronde ini dan berikutnya) memakai potret karakter atau musuh, dan kartu HP menampilkan potret serta nama. Kode ini juga lebih baru dari build yang dites.
   - Potret di kartu HP diperbesar (46 px).
   - Pratinjau editor kini memasang potret seperti di game.
7. **QTE.** Tombol yang harus ditekan sekarang di tengah panel, tepat di atas bar timing, dan berdenyut (`DefensiveQteUI`).
8. **Corin terasa tidak berguna.**
   - **Penyebab:** SPD 9, paling akhir di party. Glow dipakai bersama, jadi sering habis sebelum gilirannya. Skill penjaganya juga baru terbuka di Lv 5/9/14, sehingga di awal ia hanya mirip Wren.
   - **Pilihan:** revisi kecepatan, tanpa menurunkan karakter lain:
     - Corin SPD 9 → **14**, maju paling awal di party; hanya Emerald Direwolf (15) yang lebih cepat.
     - **Night Watch** tersedia sejak **Lv 1** (dulu Lv 5).
     - Teks panduan Glow kini "save Glow for the allies who act after you".
   - **Proposal:** tabel SPD dan Tabel 3.5 di proposal masih memakai nilai lama (Corin 9, Night Watch Lv 5).
- Tes: `test-field`, `test-skills`, `test-intents` = 145 PASS, 0 FAIL. Tes baru: Chant tanpa tanda baca, langkah zoom, urutan SPD Corin–Ivo–Wren, dan Night Watch di Lv 1.
- **Belum dicek di Play mode**, terutama rasa zoom, klik di dialog, dan keseimbangan Corin.

## 31 Okt: dungeon tanpa benda melayang, celah dinding/atap ditutup, item lantai jadi cahaya

1. **Benda melayang** (bridge `report-floating` / `fix-floating|Scene`, `DungeonBuilder.Grounding.cs`). Semua 6 dungeon sekarang 0 benda melayang.
   - **Rantai hias** (2 per ruangan, dulu menggantung di udara 0,9 m di depan balok): sekarang tergantung di bawah balok langit-langit, panjang 1,3 m.
   - **Chandelier** (Dungeon 1.2 R4, 4.1 K6): dulu digepengkan sehingga rantai bawaannya jadi tongkat pendek. Sekarang skala seragam dan disambung rantai sampai atap.
   - **Banner** di Dungeon 1.2 R5 (1,5 m dari dinding) didorong menempel dinding.
   - **Papan "MILL LANE"**: yang pudar di 4.1 K3 menempel dinding; yang di 4.1 K4 menempel tepi atas rak. Tulisan ikut ke muka papannya.
   - **Balok langit-langit** basah di Dungeon 3.1 B3 diperpanjang sampai tertanam di kedua dinding.
   - **Gerbang yang diparkir terbuka** (3.1, 4.1 ×2, 5.1 ×2): dulu menggantung 2–3,3 m di udara, sekarang naik sampai menempel atap.
   - **Meja minigame** Sorting Rush (2.1) dan Station Map (4.1) turun ke lantai (dulu melayang 0,25 m).
   - Dibiarkan karena menempel benda lain: papan peta stasiun, rak papan kosong, roda katup, cermin di rak, cerobong tungku.
2. **Celah dinding dan atap** (bridge `locate-holes|Scene` untuk mencari, `fix-wall-gaps|Scene|1` untuk menutup, `DungeonBuilder.Gaps.cs`).
   - **Garis tembus di sambungan dinding bawah/atas (±4 m) dekat sudut.** Panel inti dinding (Wall_Backing) hanya 80% dari panjang deretnya, karena skala induk 0,8 tidak dihitung saat dibuat. Sekarang menutup seluruh deret, dan di sudut menembus ke inti dinding tetangga.
   - **Lubang segitiga di pertemuan atap dan list batu.** Penutup atap kini tepat di atas ubin. Ditambah `Ceiling_Seal` padat (kubus, material Underlay), karena penutup lama adalah mesh dinding bata yang diregangkan dan celah antarbatanya tembus.
   - Hasil `locate-holes` (render sudut kamera game, kamera paling rendah): dari 9–24 celah per dungeon menjadi 0, kecuali 1 piksel di Dungeon 1.2.
   - **Pengaman:** `DungeonAmbience.darkBackground`. Selama di dungeon, latar kamera memakai warna kabut yang digelapkan, bukan biru langit, jadi celah sekecil apa pun tampak seperti bayangan. Latar dikembalikan saat keluar.
3. **Item lantai menjadi cahaya** (`LootGlow`, bridge `setup-loot-glow|1`, pratinjau `capture-loot-glow|Scene|folder`).
   - **Item lantai** (gaya God of War): kantong O_Bag_A dibuang dan diganti bola cahaya berdenyut, kilau bintang, butir cahaya naik, lingkar cahaya di lantai, tiang cahaya tipis yang terlihat dari jauh, dan lampu kecil. Warnanya mengikuti item (kunci jingga, Wind Shield biru, dan seterusnya).
   - **Benda pakai** (soket puzzle, minigame) mendapat kilau putih yang lebih tenang tanpa tiang. Cahaya padam setelah item diambil, puzzle selesai, atau minigame dimenangkan. Minigame yang masih terkunci (`MinigameUnlockGate`) belum bersinar.
   - **Terpasang di:**
     - item: RustyKey, WindShield, SouthShelfKey, ReflectorPlate, LedgerPage, WickSet;
     - benda pakai: meja QTE (1.1), laci DrawerLock (1.2), Sorting Rush (2.1), Station Map (4.1), serta Chant, brankas Odell, drum Bram, dan pintu Tobin di Village Day.
   - Pemasang pickup baru (`SceneSetupKit.PlacePickup`) juga langsung memakai LootGlow.
- **Insiden:** pemindaian celah pertama (ribuan render beruntun) membuat GPU Unity crash (D3D12 device error). Alatnya diganti; `locate-holes` dibatasi sekitar 90 render per scene.
- **Backup:** scene dungeon sebelum perubahan ada di scratchpad sesi (`scenes-backup-31`).
- `test-field` 56 PASS, `test-skills` 51 PASS, 0 FAIL. Tes baru: item lantai berupa cahaya, padam setelah tidak tersedia.
- **Belum dicek di Play mode.**

## 31 Okt (lanjutan): sprite selalu menghadap kamera

- **Bug:** setelah pindah scene, sebagian sprite (NPC, MC, party) terlihat belok/miring dan tidak menghadap kamera.
- **Penyebab:** `CameraFacingBillboard` tidak membaca arah kamera. Rumusnya: rotasi awal sprite dikurangi putaran kamera saat sprite muncul, ditambah putaran kamera sekarang. Saat pindah scene, sprite baru (dan billboard yang dipasang saat `sceneLoaded`) mencatat putaran kamera dari scene sebelumnya. Setelah kamera di-reset ke sudut scene baru, selisih itu tertinggal dan sprite menyamping. Di editor semua sprite dan kamera sudah sama arahnya (`report-sprite-yaw`: 0 yang meleset), jadi bug ini hanya muncul saat bermain.
- **Perbaikan:**
  - Sprite sekarang setiap frame mengambil yaw dari kamera yang benar-benar merender (`OctopathCamera.ViewCamera`). Kemiringan dan roll yang dipasang tetap dipakai.
  - Bentuk euler setara seperti (180, 0, 180) dinormalkan supaya sprite tidak terbalik.
  - Bila kamera lapangan tidak aktif (mis. di Battle), cara lama tetap dipakai.
- `test-field` 57 PASS, 0 FAIL. Tes baru: arah sprite mengikuti yaw kamera, rotasi tercatat yang basi diabaikan, dan sprite tidak terbalik.
- **Belum dicek di Play mode:** pindah Village → Forest → dungeon sambil memutar kamera.

## 31 Okt (lanjutan 2): revisi playtest (Tab, pilihan interaksi, cutscene, serangan, balance, kasur, Select Day, pintu Dungeon 1.2)

1. **Tas dibuka dengan Tab.** Tab sebenarnya sudah membuka `InventoryUIController`, tetapi petunjuk HUD, tutorial, dan menu Pause masih menulis I. Petunjuknya kini Tab, dan tombol I lama (panel cadangan `GameHUD`) ikut pindah ke Tab. Di battle, Tab tetap mengatur kecepatan, bukan membuka tas.
2. **Interaksi bertumpuk** (`InteractionChoice`).
   - Semua benda interaktif (NPC, item, soket puzzle, minigame, pintu, kasur/api unggun, gerobak, objektif quest) tidak membaca F sendiri lagi.
   - Satu kandidat: langsung jalan.
   - Dua atau lebih: muncul menu "Choose an action". Pilih dengan W/S, panah, angka 1–4, atau klik; F/Enter memilih, Esc batal. Esc itu tidak ikut membuka menu Pause.
   - Pemain diam selama menu terbuka.
3. **Urutan cutscene Dungeon 1.1.** N1_11_Station langsung memutar N1_12_AfterTutorial saat selesai, sebelum battle anjing. Event itu dilepas (bridge `fix-playtest-31|1`). Sekarang urutannya: N1_11 → ambush anjing → battle tutorial → menang → N1_12 (diminta encounter lewat `cutsceneAfterVictory`). Cutscene berantai lain hanya ada di Village Day dan tidak melewati battle.
4. **Serangan MC menghadap maju/ke kamera.** Efek tebasan dulu 1,2 m + 1,4 m jauhnya setinggi 0,6 m, sehingga dengan kamera menunduk terlihat melayang di atas kepala. Sekarang lebih dekat dan lebih rendah di depan MC. Sprite serangan tidak lagi dipaksa menghadap kiri. Area kena serangan tidak berubah.
5. **Balance:** Wren penyerang, Corin penjaga, damage musuh ×1,5, dan Analyze memberi titik lemah +30% selama 2 ronde. Rinciannya di `Assets/Battle/README.md`.
6. **Kasur:** Sleep sekaligus memulihkan HP party. Dulu pulang terluka berarti Sleep, lalu besok pagi Rest lagi. Teks kasur sekarang dalam bahasa Inggris.
7. **Aktor cutscene berantai.** Aktor cutscene pertama yang tidak dipakai cutscene berikutnya langsung pulang. Dulu `WanderingNPC` menahan semua NPC selama ada cutscene berjalan, jadi mereka berdiri diam.
8. **Select Day hari 2+** (`DayJump`).
   - Quest dari hari-hari yang dilewati ditandai selesai beserta hadiahnya, jadi tanda "!" quest hari 1 tidak tertinggal.
   - Rantai kunci Vault dibenahi:
     - Repaired Key dimiliki pada hari 2.
     - Vault Key dimiliki mulai hari 3.
     - Laci Dungeon 1.2 ditandai sudah dibuka mulai hari 3.
     - Pintu Vault Key sudah terbuka mulai hari 4.
9. **Dungeon 1.2 → Dungeon 2.** Yang menghalangi adalah pintu Vault Key di koridor R5 → N.
   - `door-check` dan `reach-check` menunjukkan jalan ke portal Dungeon 2.1 bebas bila pintu terbuka.
   - Pintu yang sudah dibuka kini tetap terbuka saat scene dimuat lagi (`OpenedDoor_<id>`). Dulu selalu tertutup lagi.
   - Select Day kini memberi Vault Key; dulu hanya Repaired Key mulai hari 3.
   - Vault Key dan 5 item lain (Halm's Hat, Ledger Page, Old Iron Key, South Shelf Key, Sun Bread) belum ada di database item `InventoryManager`, jadi ditambahkan (`sync-item-database|1`).
- **Alat baru:** `door-check|Scene`, `reach-check|Scene|dari|ke`, `report-sprite-yaw|Scene`, `sync-item-database|0/1`, `fix-playtest-31|0/1`.
- **Tes:** `test-field` 57, `test-skills` 54, `test-intents` 43, `test-leveling` 37, `test-lanternworks` 52 PASS, 0 FAIL.
- **Belum dicek di Play mode.**

## 31 Okt (lanjutan 3): mekanik Glow lebih jelas, UI Lanternworks, popup Install tidak bertumpuk

- Battle Guide punya halaman Glow baru dengan angka lengkap dan empat halaman Lanternworks: Install, Brighten, Spark/Flame/Blaze, Charm Powers.
- Meter Glow: baris "Next round: +X Glow", urutan "Spark > Flame > Blaze", dan tombol "?" yang membuka panduan Glow.
- Papan lentera diberi legenda token.
- Popup efek di karakter yang sama (Install + efek Kindle, slot Brighten) kini bertingkat dan bergiliran, tidak saling tindih.
- Rincian di `Assets/Battle/README.md`.
- Tes `test-lanternworks`, `test-skills`, `test-field`: 0 FAIL.
- **Belum dicek di Play mode**, terutama popup yang bergiliran.
