# Battle: timing animasi, canvas, dan formasi musuh

Data monster, SPD, dan sergapan: lihat `Monster/README.md`.

## Timing benturan (damage pas di frame pukulan)

Damage, angka melayang, kilat putih, dan getar baru masuk saat clip serangan mencapai
**AnimationEvent `OnBattleImpact`**, bukan langsung saat tombol ditekan. Alur satu aksi:
maju (serangan jarak dekat party) -> animasi -> damage di frame benturan -> sisa clip -> kembali.
BattleManager menunggu aksi selesai, lalu jeda `After Action Delay` (0,35 dtk); musuh diberi
`Enemy Turn Lead In` (0,45 dtk) supaya banner giliran sempat terbaca.

| Clip | Benturan (dtk) | Frame |
|---|---|---|
| Wren `battle attack` / `battle skill` | 0,367 / 0,667 | tongkat terjulur penuh / ayunan skill |
| Corin `att2 male` (Slash) | 0,333 | pedang turun |
| Corin `att male` (Double Edge) | 0,167 + 0,25 | dua jejak tebasan |
| Corin `skill male` | 0,167, 0,333, 0,5, 0,667 | tiap tusukan tombak |
| MC `skill` | 1,5 | tangan menunjuk setelah merapal |
| Grotesque `boss attack` / Lajackal `keroco attc` | 0,667 / 0,417 | menerkam / cakaran kuning |
| Cateracta / Heavenwing | 0,433 / 0,733 + 0,867 | semburan air / bulu sampai |
| Tyrannodrake | 1,133, 1,533, 1,933 | tiap auman |
| Emerald Direwolf / Forest Moth | 0,25 | setelah kilatan |

- Skill multi-hit memakai event berikutnya; kalau event habis, hit berikutnya berjarak 0,12 dtk.
- Clip tanpa event memakai 45% panjang clip. Trigger yang tidak ada di controller jatuh ke
  `Skill`, lalu `Attack` (MC hanya punya `Attack`).
- Giliran berlanjut paling lambat 1,2 dtk setelah benturan terakhir; ekor clip yang lebih panjang
  tetap diputar sampai habis.
- **Tools > Battle > Pasang Timing Benturan (Animation Event)** memasang event di atas, membuat
  transisi controller party langsung (Idle -> aksi tanpa exit time/blend, aksi -> Idle setelah
  clip habis; sebelumnya clip terpotong sebelum selesai), dan memasang `BattleImpactRelay` di
  prefab. Event boleh digeser di jendela Animation; menu ini mengembalikan nilai tabel.
- Uji Play mode (`playtest-battle` di EditorTaskBridge): waktu clip saat damage masuk selalu
  dalam 1 frame dari tabel. Jaga jendela Unity tetap aktif saat menguji; editor yang tidak aktif
  memperlambat waktu game.

## VFX skill (POLYGON Particles)

**Tools > Battle > Konversi POLYGON Particles ke URP** mengubah 56 material pack
(`Assets/PolygonPackage/PolygonParticles`) dari shader Built-in ke URP:
- **Legacy Particles:** jadi URP Particles/Unlit dengan rumus warna yang sama (Tint x2, blend Additive/Alpha/Multiply).
- **Standard:** jadi URP Lit, atau Particles/Unlit emissive untuk material Fade/Transparent.

Menu ini juga mengisi **174 slot material yang kosong di 81 prefab**. Material itu memang tidak ikut di salinan pack ini,
jadi bagian itu magenta di pipeline mana pun. FX_Fire_Explosion_01 dan FX_Nuke_* kehilangan mesh/material, jadi tidak dipakai.

**Tools > Battle > Pasang VFX Skill** membuat efek sendiri di `VFX/`:
- tebasan bergaya Octopath yang selalu menghadap kamera, dan tebasan berat;
- cakaran musuh;
- percikan benturan;
- ledakan api.

Menu yang sama mengisi `VFX/Resources/BattleVfxLibrary.asset`:
- **Cast:** efek di penyerang saat aksi mulai.
- **Hit:** efek di tiap sasaran **tepat di frame benturan**, bersama damage/heal.
- **Entri per skill ID:** semua skill party, monster Octopath, dan jurus musuh SkillDatabase.
- **Default per jenis:** fisik, sihir, heal, buff, debuff, serangan musuh.

Library bisa diedit di Inspector: prefab, skala, tinggi (0 = lantai), jeda, getar kamera, dan "Special" untuk sudut kamera dramatis.
Skill baru tanpa entri otomatis memakai default jenisnya. Efek di monster besar ikut membesar.

Preview tanpa Play mode:
- `capture-vfx-library` merender efek tiap skill ke `Artifacts/BattleVfx/Library`;
- `capture-battle-showcase` merender adegan battle lengkap (kamera + VFX) ke `Artifacts/BattleShowcase`.

## Kamera battle ala Octopath

`BattleCameraDirector` dipasang otomatis oleh BattleSetup pada Battle Camera. Pose kamera di scene menjadi pose "rumah".

| Momen | Gerak kamera |
|---|---|
| Diam | bergoyang pelan, tidak pernah benar-benar statis |
| Memilih perintah | mendekat sedikit ke anggota party yang sedang giliran |
| Aksi | maju ke penyerang; skill spesial (QTE, sekali per battle, atau ditandai Special) zoom dekat sambil berputar |
| Benturan | pindah ke sasaran, FOV menghentak, getar; hit berat diberi hit-stop 0,06 dtk |
| Menang | 0,8 dtk setelah pukulan terakhir, kamera turun dan mengorbit party |

Kamera juga menyalakan post-processing ringan bergaya HD-2D: bloom (efek emissive menyala), vignette, dan sedikit kontras/saturasi.
Depth of field sengaja tidak dipakai. Sprite transparan tidak menulis depth, sehingga badan monster ikut kabur bersama dinding di belakangnya.

Semua nilai (zoom, sudut, kehalusan, getar, hit-stop, bloom) bisa disetel di komponen. Untuk menyimpan setelan permanen, tambahkan
komponen `BattleCameraDirector` ke kamera di scene Battle.

## Battle Canvas

**Tools > Battle > Buat Battle Canvas**. Tata letak proposal (Gambar 3.30) dengan gaya panel biru
gelap berbingkai emas (sprite di `UI/Sprites`):

- Atas-tengah: ronde, urutan giliran ronde ini dan berikutnya (chip biru = party, merah = musuh,
  emas = yang sedang jalan, redup = sudah jalan), banner "Turn: ...".
- Teks UI battle berbahasa Inggris, seperti istilah mekaniknya: Round, Turn, Back, Cancel,
  Select a target, FIRST STRIKE!/AMBUSHED!, Victory!, Game Over. Teks bawaan canvas di scene Battle
  sudah ikut diganti. Nama tampilan party di prefab battle: Ivo, Wren, Corin.
- Kanan-atas: HUD musuh (sampai 5) dengan bar HP + jejak damage; bingkai emas = sasaran.
- Kiri-bawah: HUD party dalam satu baris di tepi bawah supaya tidak menutupi karakter;
  MC menampilkan cooldown skill dukungan.
- Kanan-bawah: Attack / Skill / Defend; panel skill punya deskripsi skill yang disorot.
- Memilih sasaran: panel di atas menggantikan banner giliran, kursor emas melayang di atas
  sasaran yang disorot.
- Banner "FIRST STRIKE!" / "AMBUSHED!" di awal ronde 1; panel Victory / Game Over.

Canvas asli tidak dihapus: menjadi `BattleCanvas (lama)` (nonaktif). Hapus bila canvas baru
sudah cocok. Preview tanpa Play mode: `BattleCanvasPreview` (`capture-battle-ui`) ke
`Artifacts/BattleUI/`.

## Glow, End Turn, dan Lanternworks

Sistem battle versi proposal Lanternworks (`Assets/Script/Battle/Lanternworks/`).

- **Glow**: persediaan energi bersama party (`BattleLantern`, dibuat otomatis di objek
  BattleManager). Tiap ronde +2 Glow (+1 kalau Ivo pingsan), sisa disimpan sampai kapasitas 6.
  Attack dan Defend ½ Glow, skill sesuai `SkillData.glowCost` (lihat `SkillDatabase`). Skill
  tidak memakai QTE, tetapi punya cooldown sesuai kekuatannya (bagian "Cooldown skill" di
  bawah). Coreflame Resonance dibayar dengan Warmth penuh
  (+1 tiap 1 Glow yang dipakai, penuh di 12).
- **Giliran**: karakter boleh beraksi berkali-kali selama Glow cukup, lalu menekan **End Turn**.
  Giliran berakhir sendiri kalau Glow tidak cukup ("Out of Glow").
- **Defend**: damage masuk -30% sampai giliran karakter itu berikutnya; dikali Guard Order,
  total pengurangan maksimal 60%. Ivo (MC) sekarang punya HP dan bisa diserang.
- **Lanternworks** (mesin ala Finspan): sebelum berangkat (konfirmasi gerobak) pemain memilih
  maksimal 3 charm di **Lantern Satchel** (`LanternSatchelPanel`, hanya muncul kalau charm yang
  dimiliki > 3). Di battle hanya Ivo yang memakai lentera:
  - **Install** (harga per charm, ½–2 Glow) memasang charm ke slot kosong berikutnya di
    frame-nya. Kalau frame penuh, charm boleh **menimpa** charm yang lebih murah (yang termurah,
    seri: slot teratas); charm lama kembali ke satchel dan **token di slot itu pindah** ke charm
    baru (seperti ikan yang memakan ikan lebih pendek).
  - **Brighten** (1 Glow, ½ di Ivo Lv 16) = dive satu frame dari slot atas ke bawah: di tiap
    slot berisi, charm **Pulse** aktif lalu **bonus slot** yang tercetak di frame. Setelah slot
    terakhir, nyala pertama frame itu di battle ini memberi **Flare**. Setiap frame hanya bisa
    dinyalakan **sekali per ronde**, jadi mengisi banyak frame = lebih banyak aksi mesin.

    | Frame | Slot 1 | Slot 2 | Slot 3 | Slot 4 (Lv 7) | Flare (sekali per battle) |
    |---|---|---|---|---|---|
    | Base | +½ Glow | Spark | Ignite all | +½ Glow | +1 Glow |
    | Lens | Spark | Ignite all | – | – | DEF semua musuh −10% ronde ini |
    | Shield | Spark | Ignite all | – | – | Pulihkan HP terendah 10% |
    | Reflector | Spark | Ignite all | – | – | Kembalikan ½ harga skill terakhir |

  - **Token** (seperti telur → anak ikan → school): **Spark** (maks. 1 per charm) →
    **Ignite** jadi **Flame** → Flame ketiga di charm yang sama membentuk **Blaze**. Tiap Blaze
    memberi **+½ Glow setiap awal ronde**; charm yang sudah Blaze tidak menampung token lagi.
    Beberapa charm menguat dengan token (Heat = Flame + 3 untuk Blaze).
  - **Jenis kekuatan**: Kindle (awal battle dan saat dipasang), Pulse (saat frame-nya
    di-Brighten), Echo (reaksi, sekali per ronde), Steady (selalu), **Vigil** (setiap kali
    battle dimenangkan, menyiapkan battle berikutnya).
  - Charm terpasang, **token-nya**, dan **Afterglow** (sisa Glow, maks. 2) bertahan ke battle
    berikutnya pada malam yang sama; baru disimpan saat menang, jadi Retry memakai keadaan
    sebelum battle. Kunci simpanannya memakai hari cerita, jadi lentera kosong lagi esok malam.
    Mesin tumbuh sepanjang malam: battle ketiga biasanya sudah punya Blaze.
- **Charm** (`LanternCharmCatalog`, 14 buah, urutan = Tabel 3.12) punya dua sumber:
  - **Village (7)**: dimiliki begitu side quest-nya Completed; notifikasi quest selesai
    menyebut "Lantern Charm didapat: ...". Dari sini pemain membawa maksimal 3 di satchel.
  - **Vault (7)**: hadiah battle, diisi di encounter lewat **Reward Charm Id** (dropdown di
    `BattleEncounterData`). Didapat saat battle itu **pertama kali** dimenangkan, dimiliki
    permanen, dan langsung masuk satchel malam itu sebagai bonus di luar jatah 3 (bisa
    di-Install di battle berikutnya). Malam berikutnya ikut jadi pilihan 3 charm di village.
    Panel hasil battle menampilkan "Lantern Charm found". Status ditemukan disimpan di
    PlayerPrefs `Lanternworks_Found_<generation>_<id>`.

  | Charm | Sumber | Frame / jenis | Harga | Efek |
  |---|---|---|---|---|
  | Lunchbox Charm | Quest D1 The Good Container (Mara) | Base / Kindle | ½ | +½ Glow, Spark charm ini |
  | Sunset Poem | Battle Night III, Shelf Junction | Lens / Pulse | 1 | Spark setiap charm di frame ini |
  | Festival Flag | Battle Night II, Reception Hall battle 1 | Base / Pulse | 1 | +½ Glow, +½ lagi kalau punya Flame/Blaze |
  | Gossip Notebook | Quest D2 Intel for the Aunties (Lotte) | Lens / Kindle | 1 | Dua intent musuh terlihat, Spark charm ini |
  | Post Stamp | Battle Night V, Windhaven Shelves battle 3 | Reflector / Vigil | 1 | Spark setiap charm di frame ini, lalu Ignite charm ini |
  | Fenn's Spare Glasses | Quest D3 Grandpa's Glasses | Lens / Pulse | 1 | DEF musuh −10%, −10% lagi per Heat (maks. −40%) |
  | Bram's Wristband | Quest D4 Heroes Drum | Reflector / Steady | 1½ | Attack 1,2x, +0,1x per Blaze (maks. 1,5x) |
  | Lucky Horseshoe | Quest D4 The Fourth Horseshoe | Shield / Steady | 1 | Defend pertama tiap ronde gratis dan Spark charm ini |
  | Hilde's Thank-You Note | Battle Night IV, Wet Room battle 2 | Shield / Echo | 1 | Sekutu Defend terkena: +½ Glow, Ignite charm ini |
  | Oil Flask | Battle Night I, tutorial (`N1_11 Tutorial.asset` sudah diisi) | Base / Steady | ½ | Kapasitas +1, +½ per Blaze |
  | Tobin's Lock | Quest D5 (Tobin) | Reflector / Pulse | 1 | Kembalikan ½ harga skill terakhir, Spark charm ini |
  | Paper Lantern | Battle Night IV, Wet Room battle 3 | Shield / Pulse | 1½ | Pulihkan HP terendah 10%, +5% per Heat di frame (maks. 30%) |
  | Fenn's Old Medal | Quest D6 (Fenn) | Reflector / Echo | 1 | Sekali per battle: sekutu tumbang, +2 Glow, Ignite semua Spark |
  | Festival Lantern | Battle Night VI, Furnace Room | Base / Kindle | 2 | +½ Glow per Flame, +1 per Blaze di lentera |

  Encounter lain belum ada asetnya; isi Reward Charm Id saat membuatnya. Encounter tutorial
  baru dipakai setelah **Tools > Battle > Sambungkan Battle Tutorial N1_11 -> N1_12** dijalankan
  di Dungeon 1.1 (sekarang Ambush Monster masih memakai encounter Forest Moth bawaan prefab).
  Frame Lens/Shield/Reflector terbuka lewat item relik (Wisdom/Death/Time) atau story stage
  3/4/5. Untuk mencoba semua charm: `Lanternworks.DebugOwnAllCharms = true`.
- Satchel yang terisi otomatis (bukan dipilih di panel) ditambah charm yang baru dimiliki
  saat berangkat/battle berikutnya (frame terbuka didahulukan), jadi menyalakan debug di
  tengah malam tetap mengisi satchel.
- **UI** (`BattleLanternUI`, `LanternBoardUI`) dibuat saat runtime dari gaya canvas yang ada:
  Glow Meter (pip Glow, isi frame, jumlah Spark/Flame/Blaze), tombol Brighten/Install (khusus
  Ivo) dan End Turn, panel Lanternworks, dan **papan lentera** (empat kolom frame, slot berisi
  charm + pip token + bonus slot, Flare di dasar kolom) yang tampil di atas Glow Meter selama
  panel Brighten/Install terbuka. Brighten/Install selalu bisa dibuka pada giliran Ivo;
  panelnya menjelaskan kenapa belum bisa dipakai. Scene Battle tidak perlu dibangun ulang.
- Tes tanpa Play mode: `test-lanternworks` (49 cek logika) dan `capture-lanternworks-ui`
  (render ke `Artifacts/Lanternworks/`), atau menu **Tools > Battle > Lanternworks**.

## Skill tambahan dan syarat pembukanya

Tabel 3.3–3.6 proposal (`SkillDatabase`). Skill yang belum terbuka tidak muncul di panel. Syarat pembuka:
- **Level** pemilik skill (`SkillData.requiredLevel`).
- **Quest** kota yang sudah Completed (`requiredQuestId`).
- **Item relik** sebagai pengganti Lantern Part (`requiredItemId`): Wind Shield = Coreflame Death, Full Lantern = Coreflame World.

| Karakter | Skill | Glow | Terbuka | Efek |
|---|---|---|---|---|
| Ivo | Analyze | ½ | Lv 3 | Label HP/DEF di atas satu musuh; intent musuh itu menampilkan dua aksi berikutnya; titik lemah: damage ke musuh itu +30% selama 2 ronde (31 Okt) |
| Ivo | Rekindle | 3 | Lv 9 | Membangunkan satu sekutu yang pingsan dengan 30% HP; hanya bisa dipakai kalau ada yang pingsan |
| Ivo | Double Wick | 2 | Oil for the Committee | Brighten dua frame yang belum menyala ronde ini sekaligus (yang charm-nya paling banyak) |
| Wren | Stoke the Bellows | 0 | Lv 5 | Wren −10% HP maks., tim +1 Glow; sekali per giliran; tidak bisa membuat Wren pingsan |
| Wren | Temper | 1 | Lv 9 | Skill damage Wren berikutnya +60% (Attack biasa tidak memakainya) |
| Wren | Quench | 3 | Lv 14 | 1,5× ATK dan membatalkan aksi berikutnya musuh itu (intent "Quenched"); aksi bersiap yang batal harus diulang |
| Wren | Spark Shower | 4 | Well Street | 3 hit 3,0× ATK, tiap hit ke musuh acak |
| Corin | Night Watch | 1 | Lv 1 (sejak 30 Okt; dulu Lv 5) | Serangan satu sasaran diarahkan ke Corin sampai gilirannya lagi; Corin −30% damage (31 Okt; dulu −20%) |
| Corin | Hold the Line | 2 | Lv 9 | Corin dan sekutu ber-HP terendah −30% damage sampai giliran Corin berikutnya (≈1 ronde) |
| Corin | Watchman's Counter | 1 | Lv 14 | Jika diserang sebelum gilirannya lagi, Corin membalas sekali 1,5× ATK |
| Corin | Sweeping Staff | 3 | Lv 18 | 2,6× ATK ke seluruh musuh |
| Corin | Last Patrol | 2 | Four Years Late | HP Corin tidak bisa turun di bawah 1 sampai gilirannya lagi |

- Semua pengurangan damage (Defend, Guard Order, Hold the Line, Night Watch, QTE) dikalikan, maksimal −60%.
- **Panel skill** kini berhalaman, 5 skill per halaman; pindah halaman dengan tombol ← → di judul "Skill 1/2". Attack biasa (Firebolt, Slash) tidak lagi diulang di daftar skill karena sudah punya tombol Attack.
- Karakter yang dibangunkan Rekindle ikut lagi di urutan ronde berikutnya.
- **Tes tanpa Play mode**:
  - `test-skills`: 36 cek.
  - `capture-skills-ui`: render ke `Artifacts/Skills/`.
  - Atau lewat menu **Tools > Battle > Skills**.

## Intent musuh dan QTE bertahan

Proposal subbab 3.1.2.2.2 dan Tabel 3.15 (`Assets/Script/Battle/Intents/`).

- **Pola jurus**: musuh memakai jurusnya berurutan sesuai daftar Moves lalu mengulang; tidak lagi acak. Isi pola diatur `EnemyBattle.BuildPattern`:
  - List Moves kosong: pola penuh dari `SkillDatabase` menurut Role.
  - Satu jurus (serangan dasar monster Octopath): jurus itu tetap jadi serangan dasar, dengan animasi dan VFX miliknya. Sisanya diambil dari pola musuh proposal yang setara:
    - Lajackal dan Forest Moth memakai pola Shadow Warden.
    - Grotesque Monster memakai pola Monarch.
    - Emerald Direwolf memakai pola Snowolf.
    - Cateracta, Heavenwing, dan Tyrannodrake memakai polanya sendiri.
  - Dua jurus atau lebih: susunan manual di Inspector dipakai apa adanya.
- **Intent**: chip kecil di atas tiap musuh berisi aksi berikutnya. Jenisnya Attack, Heavy (pengali ≥ 1,5), "2 Hits", All (seluruh tim), dan Charging.
  - Jurus yang bisa ditahan diberi tanda "· QTE".
  - **Gossip Notebook** menampilkan dua intent berikutnya ("Heavy · QTE › Attack").
- **Wind-up** (`SkillData.windUp`): Freezing Howl dan Drake Charge didahului satu aksi bersiap (intent Charging, tanpa serangan). Ini memberi kesempatan untuk Defend atau Guard Order.
- **QTE bertahan** (`SkillData.qteTemplate` pada jurus musuh) muncul sebelum serangan mengenai sasaran:
  - **Timing**: tekan arah yang diminta (panah atau WASD) saat penanda ada di area hijau; penanda lewat sekali dalam 1,3 detik.
  - **Sequence**: tekan urutan arah dalam 0,9 + 0,55 detik per tombol.
  - Berhasil: damage seluruh hit dan sasaran serangan itu −50%, dikalikan dengan Defend dan Guard Order, total tetap maksimal −60%, minimal 1 per hit.
  - Gagal (salah tombol, meleset, atau waktu habis): damage normal tanpa penalti. QTE tidak memakai Glow.
- Jurus ber-QTE: Heavy Slam, Royal Smash, Freezing Howl, Inverted Chant, dan Drake Charge (Timing); Coiling Strike dan Feather Sweep (Sequence).
- Keroco (anjing liar tutorial N1_11) memakai Role Shadow Warden, sesuai tutorial proposal (2 Shadow Warden).

### Dream Dragon (bos Far End)

Tiga fase menurut sisa HP (FSM Gambar 3.18). Pergantian fase memakai satu giliran bos, dengan intent "Enrage"/"Frenzy" yang tampil begitu HP melewati batas. Fase hanya naik.

| Fase | Mulai | Pola |
|---|---|---|
| 1 | awal | Resonant Echo, Inverted Chant (QTE), Relentless Strikes |
| 2 Enrage | HP ≤ 50% | Inverted Chant, Relentless Strikes, Inverted Chant, Resonant Echo |
| 3 Frenzy | HP ≤ 35% | Relentless Strikes, Inverted Chant |

- **Falling Shelves** (`FallingShelvesUI` + `FallingShelvesSim`) adalah minigame menghindar. Tampilannya mengikuti Gambar 3.22: jendela gelap, waktu di kiri-atas, jumlah benturan di kanan-atas, petunjuk di bawah.
  - Muncul saat bos pertama kali masuk fase 2, termasuk kalau satu serangan besar langsung melompat ke fase 3.
  - Kontrol: cahaya lentera digerakkan dengan WASD/panah; Shift untuk bergerak pelan. Hindari rak (balok cokelat, didahului tanda merah berkedip 0,7 dtk) dan berkas surat yang jatuh selama 15 detik. Setelah separuh waktu, rak jatuh berdua dengan celah.
  - Tiap benturan: semua yang berdiri −10% HP maksimum (dibulatkan ke atas), tidak dikurangi Defend, dan HP boleh mencapai 0. Setelah terkena ada jeda kebal 1 detik.
  - Kalau seluruh tim ber-HP 0, minigame berhenti dan battle kalah. Kalau tidak, battle berlanjut dengan HP hasil minigame. HUD HP party tetap terlihat di bawah jendela.
  - Dream Bullet Hell yang lama tidak dipakai; itu minigame cerita yang terpisah (nyawa, diulang kalau gagal).
- Quench tidak bisa membatalkan pergantian fase; yang batal adalah serangan sesudahnya.
- **Pemasangan di Far End**: `Dream Dragon Symbol.prefab` (varian Roaming Monster dengan sprite dan idle naga, tinggi ±3,6 m, diam) berdiri di sarang Dungeon 5.1 (room U, titik `Point_Boss_DreamDragon`) dengan nama `Boss_DreamDragon`.
  - Menyentuhnya memulai battle Dream Dragon; menebasnya dengan R memberi First Strike. Setelah menang, simbol hilang permanen.
  - DungeonBuilder Area 5 memasangnya otomatis saat area dibangun ulang. Untuk scene yang sudah ada: **Tools > Battle > Intents > Wire Far End** atau bridge `wire-far-end`, yang juga merender `Artifacts/FarEnd/`.
  - Story stage atau cutscene setelah menang belum diisi di encounter (`Story Stage After Victory` / `Cutscene After Victory`); isi sesuai alur ending.
- **Prefab** `Monster/prefabs/Dream Dragon.prefab` adalah varian Grotesque Monster dengan HP 1200, ATK 40, DEF 12, SPD 9, dan 900 EXP. **Encounter** `Monster/encounters/Dream Dragon.asset` memakai level saran 15. Keduanya dibuat ulang lewat **Tools > Battle > Intents > Create Dream Dragon** atau bridge `build-dream-dragon`.
- **Tes tanpa Play mode**:
  - `test-intents`: 42 cek.
  - `capture-intents-ui`: render ke `Artifacts/Intents/`.
  - Atau lewat menu **Tools > Battle > Intents**.

## Level, EXP, dan HP tetap

Sistem level proposal (subbab 3.1.2.2.1 dan 3.1.2.2.4), di `Assets/Script/Battle/Progression/`.

- **Level per karakter**: `PartyProgress` menyimpan EXP total Ivo, Wren, dan Corin (maks. Lv 20).
  - Ambang mengikuti Tabel 3.7 (Corin Early Bloomer, Ivo Steady, Wren Late Bloomer).
  - HP/ATK/DEF mengikuti rumus Tabel 3.8–3.10 dan diterapkan ke prefab party di awal tiap battle.
  - Nama bawaan prefab (MC/Female Friend/Male Friend) tampil sebagai Ivo/Wren/Corin. HUD party menampilkan "Lv".
- **EXP pertarungan** hanya saat menang. Semua `EnemyBattle.expValue` dijumlahkan jadi satu pool (-1 = otomatis dari Tabel 3.16).
  - Monster Octopath disetarakan: Emerald Direwolf 120, Grotesque Monster 180, lainnya 90.
  - **Glow Share**: 30% dibagi rata ke yang masih berdiri, 70% menurut Glow yang dibayar tiap karakter.
  - Karakter di atas level saran area mendapat -10% per level, minimal 40%. Level saran diambil dari `BattleEncounterData.recommendedLevel`; 0 = ikut malam (1, 3, 6, 8, 11, 14, 15).
- **Panel EXP** (`BattleResultsUI`) muncul di bawah banner Menang.
  - Isinya: EXP tiap karakter dengan rincian (Even, Glow, Over-level), bar EXP yang terisi, serta LEVEL UP dengan kenaikan HP/ATK/DEF.
  - Battle baru kembali ke room setelah **Continue** (Enter/Space/klik). Tekanan pertama melewati animasi bar.
- **HP tetap**: HP disimpan persis seperti akhir battle yang dimenangkan.
  - Naik level hanya menaikkan HP maksimum. Karakter ber-HP 0 memulai battle berikutnya dalam keadaan pingsan; kalau Ivo, lenteranya meredup.
  - Kalah lalu Retry memakai HP sebelum battle.
  - Kalah lalu **Retreat to Village** (tombol baru 21 Okt, `BattleManager.RetreatToVillage`): pulang ke rumah Ivo dengan HP penuh, malam belum selesai (`ExpeditionFlow.Retreat`), lalu bisa berangkat lagi. Mencegah buntu saat HP habis di tengah ekspedisi.
  - HP pulih penuh lewat **Rest** di kasur rumah Ivo (`SleepInteraction`, sebelum ekspedisi, bila ada yang terluka). Tidur ganti hari dan api unggun tidak memulihkan HP.
  - Menang battle **tidak** memulihkan HP (Second Wind dihapus 21 Okt atas permintaan pengguna). Yang gugur tetap gugur sampai Rekindle atau Rest.
  - Jaga-jaga: kalau seluruh tim ber-HP 0 saat battle dimulai, HP dipulihkan supaya tidak langsung Game Over.
- **EXP quest** diberikan ke satu karakter lewat `reward.expTo` di `Resources/Story/NoctisAlba_TownNPCs.json`, dengan nilai Tabel 3.72. Hang the Lanterns memakai `"All"`.
- **Milestone Ivo**: Lv 7 Base Frame 4 slot, Lv 12 kapasitas Glow 7, Lv 16 Brighten ½ Glow, Lv 20 kapasitas 8 dan +1 Glow di awal battle.
- **Menu debug** (Tools > Battle > Leveling): Show Party Progress, Give 100 EXP to Each, Rest (Full HP), Reset Party Progress.
- **Tes tanpa Play mode**:
  - `test-leveling`: 36 cek.
  - `capture-leveling-ui`: render ke `Artifacts/Leveling/results.png`.

## Ukuran sprite party di battle

Sprite party berasal dari sheet berbeda, dengan ukuran piksel dan Pixels Per Unit berbeda:

| Karakter | Sumber sprite | Penanganan |
|---|---|---|
| Ivo | Octopath II, 64 PPU | Acuan tinggi 1,17 m |
| Wren | `female.png` | Idle memakai salinan 32 PPU |
| Corin | Octopath I, 64 PPU | Spritenya hanya 33 px, jadi diperbesar |

- **Corin**: `Male.prefab` diberi skala root 2,25, sehingga tingginya 1,16 m, sama dengan Ivo. Sebelumnya 0,52 m. Piksel Corin tetap lebih kasar karena sprite aslinya beresolusi rendah.
- **Wren**: klip `battle attack` dan satu frame `battle skill` memakai potongan langsung dari `female.png` (64 PPU), jadi Wren menyusut setengah saat menyerang. Frame-frame itu sekarang diganti salinan 32 PPU di `Assets/Character/Sprite/Female/Battle/*_32ppu.asset`.
- **Kaki menapak lantai**: `BattleSetup.GroundOnFloor` meletakkan bagian bawah sprite tepat di lantai saat spawn. Sebelumnya kaki Ivo dan Wren tenggelam 0,1–0,2 m (terpotong lantai) dan Corin melayang.
- **Alat**:
  - Ukur ulang: bridge `report-battle-sprites`. Mengukur tinggi piksel terlihat per prefab dan per klip, plus tinggi di layar.
  - Perbaiki otomatis: `normalize-battle-sprites`. Memperbesar anggota party yang tingginya di bawah 85% Ivo dan menyamakan PPU frame dengan idle.
  - Render: `capture-battle-party`, hasilnya di `Artifacts/BattleSprites`.
- **Musuh tidak diubah.** Semua musuh 1,6–3,4 m di battle.

## Formasi musuh (battle builder)

Tiap encounter bisa menyimpan posisi musuhnya sendiri (`Formation`, relatif ke Formation Anchor
= parent Enemy Spawns) dan `Formation Scale`. Kosong = Enemy Spawns seperti dulu. Dengan formasi,
encounter boleh berisi lebih dari 3 musuh.

**Tools > Battle > Formasi Musuh (Battle Builder)** (buka scene Battle):
1. Pilih encounter. Musuh dan party tampil sebagai preview (tidak tersimpan ke scene).
2. **Susun Otomatis**: dihitung dari kamera battle 16:9. Monster paling tinggi di belakang,
   tidak saling menutupi (baris depan boleh sedikit menutupi baris belakang), tidak masuk area
   party, tidak tertutup HUD. Grup dikecilkan seperlunya karena monster Octopath dibuat seukuran
   boss; kaki tetap menapak lantai.
3. Geser lingkaran emas di Scene view untuk menyetel manual, atur Skala musuh.
4. **Render Preview** lalu **Simpan ke Encounter**.

Semua encounter yang ada sudah disusun otomatis (render di `Artifacts/BattleFormation/`).
`Enemy.prefab` dan `Keroco.prefab` lama masih melayang ~0,6 m karena sprite-nya di root.

**Batas tinggi musuh** (`BattleFormationBuilder.EnemyHeightToParty` / `BossHeightToParty`, 22 Okt):
- Musuh biasa paling tinggi 1,3x tinggi party (Ivo 1,17 m), bos (`EnemyBattle.HasPhases`) 2,1x.
- Contoh skala: Keroco 0,40, Snowolf 0,58, Heavenwing 0,49, Dream Dragon 0,66.
- Susun ulang semua encounter: bridge `rearrange-formations`.

## Arena battle (Vault dan Forest)

`Battle Arenas` di Battle.unity dibangun `BattleArenaBuilder` (bridge `setup-battle-arena`;
render cek `capture-battle-arena` ke `Artifacts/BattleArena/`). `BattleArena` memilih arena saat
battle dimuat dari `BattleState.returnScene`:

| Asal battle | Arena | Isi |
|---|---|---|
| Dungeon 1.1 – 5.1 | **Vault** | Aula batu PolygonDungeon: dinding dua tingkat, pilar, gerbang besar, panji merah, anglo, lilin, obor, karpet ke gerbang, rak buku, peti, tong |
| Forest, Village | **Forest** | Terrain lapangan (rumput, serasah, tanah), pohon Fantasy Forest mengelilingi lapangan, semak, batu, jamur, bunga, pagar, lentera; skybox Forest |
| lainnya | Vault (cadangan) | |

- **Suasana ikut area asal:** `BattleState.fieldMood` mencatat warna kabut dan ambient scene field saat battle dimulai. Warna kabut arena dan obor Vault ikut bergeser, misalnya ungu di Dungeon 5.1 dan hijau-biru di 2.1.
- **Post-processing ringan per arena:** Volume global berisi bloom (threshold 1,05), vignette, dan sedikit kontras/saturasi.
- **Lantai:** collider lantai berada di tinggi yang sama dengan ruangan lama, jadi titik muncul party/musuh dan kamera battle tidak berubah.
- **Ruangan lama:** `Room 5` disimpan nonaktif sebagai cadangan.

## Musuh makin kuat, muncul lagi, dan lebih banyak (mode sadis)

- **Level musuh** (`EnemyScaling`, dipanggil `BattleSetup`).
  - Statistik prefab musuh = level 1.
  - Di battle, statistik dinaikkan ke level encounter: level saran malam itu (1, 3, 6, 8, 11, 14, 15) ditambah `levelBonus` (elite +2).
  - Kenaikan per level: HP +8%, ATK +12%, DEF +6%. ATK sengaja naik jauh lebih cepat daripada DEF party.
    - Contoh Shadow Warden: Lv 1 100/15/5, Lv 14 204/38/9.
    - Contoh Snowolf Lv 14: Freezing Howl ±88 damage ke Ivo (separuh HP-nya) tanpa Defend/QTE.
  - **Encounter dengan `recommendedLevel` terisi** (hanya Dream Dragon, Lv 15) dianggap sudah disetel untuk level itu, jadi statistiknya tidak diskalakan lagi. Yang bisa menaikkannya hanya `levelBonus`.
  - HUD musuh menampilkan "Lv". Prefab lama bernama "Enemy" tampil sebagai Shadow Warden.
  - Encounter cerita Elite (N3_E1, N5_K5) mendapat `levelBonus` +1.
- **Fury**: mulai ronde 5, damage semua musuh naik 10% per ronde, maksimal x2.
  - Ada notifikasi dan label "Fury +X%" di atas musuh.
  - Bos berfase (Dream Dragon) tidak terkena Fury karena sudah punya Enrage/Frenzy sendiri.
- **Simbol di field makin agresif tiap malam** (`RoamingEnemy.ApplyNightAggression`).
  - Jarak lihat 5 m + 0,4 m per malam.
  - Kecepatan kejar 3,4 + 0,15 per malam; Malam VI 4,15, hampir secepat MC berlari (4,5).
  - Tidak cepat menyerah.
  - **Elite**: +1,5 m jarak lihat dan +0,5 kecepatan, jadi lebih cepat dari MC berlari. Tebas duluan dengan R.
  - **Tertangkap saat dikejar = Ambushed**, kecuali MC sedang menghadap simbol itu.
- **Muncul lagi tiap pindah area** (`AreaVisit`).
  - Simbol biasa yang kalah hilang selama kunjungan itu.
  - Pindah scene lalu kembali memulai kunjungan baru, dan semua simbol muncul lagi.
  - **Simbol cerita tetap hilang permanen.** Termasuk di sini simbol yang:
    - encounter-nya menaikkan Story Stage atau memutar cutscene,
    - bos,
    - tidak berkeliling,
    - punya `disableWhenCleared`.
  - Charm Vault hanya didapat saat menang pertama kali.
- **Zona musuh** (`EnemySpawnZone` + `FieldEncounterTable`).
  - **Pemasangan**: bridge `setup-field-enemies` (menu Tools > Expedition > Dungeon > Pasang Zona Musuh). Satu zona per ruangan, di root `EnemyZones`.
    - Ruang bos (U), rahasia (EX, N), ruang kecil, dan ruang penghubung antar-scene tidak diberi zona.
  - **Aktif** mulai Malam II.
  - **Jumlah**: 0,0075 simbol/m² di Malam II, +0,0014 per malam. Batasnya 2/3/5 menurut luas ruangan, dikurangi simbol yang sudah dipasang manual. Sisa pecahan menjadi peluang tambahan per kunjungan.
    - Rata-rata per scene pada malam pertama area itu dikunjungi: 2.1 ±10,5, 3.1 ±11, 4.1 ±12,4, 5.1 ±11,7.
    - Laporan dan simulasi penempatan: `report-field-enemies`.
  - **Encounter acak**: 17 kelompok di `Assets/Battle/Encounters/Field/FieldEncounterTable.asset`, tiap baris punya rentang malam dan bobot.
    - Malam II sudah ada 3 Shadow Warden dan Snowolf.
    - Mulai Malam IV: Monarch.
    - Mulai Malam V: Tyrannodrake dan Snowolf x2 + Warden.
    - Malam VI–VII: 4 Shadow Warden, Tyrannodrake + Heavenwing, Monarch + Snowolf.
  - **Elite** mulai Malam III (35%): merah, besar, cepat, musuhnya +2 level.
  - Susunan acak tetap sama selama satu kunjungan.
- **Flee** (kiri atas, hanya simbol biasa).
  - Peluang: 45% +15% per percobaan gagal, ±5% per selisih level, +25% First Strike / -15% Ambushed di ronde 1. Batas 20–95%.
  - Gagal = giliran karakter itu habis.
- **Speed x1/x2** (kiri atas atau Tab), hanya selama battle. QTE tetap memakai waktu nyata.
- **Tuning cepat**:
  - `EnemyScaling` (per level), `BattleManager.Fury*` dan `FleeBaseChance`.
  - Density/elite di komponen zona atau `SceneSetupDifficulty`.
- **Tes**: `test-field` (27 cek) dan `capture-pause-menu` (`Artifacts/PauseMenu`). Render formasi: `arrange-formations` (`Artifacts/BattleFormation/Field *.png`).

## Cooldown skill

Diminta 21 Okt: setiap skill punya cooldown tergantung seberapa kuat skill itu. Angkanya ada di
`SkillDatabase` (`cooldownTurns`).

- **Cara kerja**: setelah dipakai, angka cooldown berkurang 1 di akhir tiap ronde
  (`PlayerBattle.TickCooldowns`). Selama masih ada sisa, skill tidak bisa dipakai lagi, termasuk
  di giliran yang sama meskipun Glow masih ada. Cooldown direset di awal setiap battle.
  - 1 = sekali per ronde.
  - 2 = lewati 1 ronde.
  - 3 = lewati 2 ronde, dan seterusnya.
- **Tampilan**: tombol skill menulis `CD n` selama skill istirahat. Deskripsi skill menulis
  `(2 Glow · Cooldown 3)`, ditambah "Ready in n rounds" kalau sedang istirahat. Kartu tutorial
  Glow juga menjelaskannya.
- **Attack dasar** (Slash, Firebolt, Attack) tanpa cooldown. **Coreflame Resonance** tetap sekali
  per battle dan butuh Warmth penuh.

| Karakter | Skill | Glow | Cooldown |
|---|---|---|---|
| Ivo | Analyze | ½ | 1 |
| Ivo | Tactical Order | 1 | 2 |
| Ivo | Heal | 2 | 2 |
| Ivo | Emergency Support | 2 | 2 |
| Ivo | Guard Order | 2 | 3 |
| Ivo | Double Wick | 2 | 3 |
| Ivo | Rekindle | 3 | 4 |
| Wren | Frost Lance | 1 | 2 |
| Wren | Cinder Mark | 1 | 2 |
| Wren | Ashen Veil | 2 | 3 |
| Wren | Stoke the Bellows | 0 | 2 |
| Wren | Temper | 1 | 2 |
| Wren | Twin Bolt | 2 | 2 |
| Wren | Quench | 3 | 3 |
| Wren | Chain Lightning | 3 | 3 |
| Wren | Spark Shower | 4 | 4 |
| Wren | Meteor | 5 | 5 |
| Corin | Heavy Strike | 1 | 1 |
| Corin | Night Watch | 1 | 2 |
| Corin | Watchman's Counter | 1 | 2 |
| Corin | Double Edge | 2 | 2 |
| Corin | Hold the Line | 2 | 3 |
| Corin | Break Guard | 2 | 3 |
| Corin | Sweeping Staff | 3 | 3 |
| Corin | Last Patrol | 2 | 4 |
| Corin | Finishing Blow | 4 | 5 |

Patokannya: skill 1 Glow biasa = 1; dua serangan, buff/heal ringan = 2; serangan area, pertahanan
party, Quench, dan Double Wick = 3; revive, kebal 1 HP, dan Spark Shower = 4; Finishing Blow dan
Meteor = 5. Tes: `test-skills` (cek cooldown ditambahkan) dan `test-lanternworks`.

## Nerf party, debuff Wren, menu di samping karakter (22 Okt)

**Nerf ~20-30%** (`SkillDatabase`; tes `test-skills` ikut diperbarui)

| Karakter | Skill | Dulu | Sekarang |
|---|---|---|---|
| Corin | Heavy Strike | 2,2× | 1,8× |
| Corin | Double Edge | 2 × 2,4× | 2 × 1,7× |
| Corin | Break Guard | 2,0×, DEF -40% 3 ronde | 1,6×, DEF -25% 2 ronde |
| Corin | Sweeping Staff | 3,75× semua | 2,6× semua |
| Corin | Finishing Blow | 8,8× (17,6× eksekusi) | 6,0× (12,0×) |
| Corin | Hold the Line | -30% | -20% |
| Corin | Watchman's Counter | 1,5× | 1,2× |
| Wren | Twin Bolt | 2 × 2,4× | 2 × 1,7× |
| Wren | Temper | +60% | +40% |
| Wren | Quench | 1,5× | 1,3× |
| Wren | Chain Lightning | 3,75× | 2,6× |
| Wren | Spark Shower | 3 × 3,0× | 3 × 2,0× |
| Wren | Meteor | 6,25× (10,4×) | 4,5× (7,5×) |
| Ivo | Heal | 35% HP terendah | 28%, pilih sekutu |
| Ivo | Tactical Order | ATK +50% | +30% |
| Ivo | Guard Order | -25% | -18% |
| Ivo | Emergency Support | 15% | 12% |
| Ivo | Coreflame Resonance | 4,0× | 3,2× |

**Debuff Wren** (efek baru `DebuffAtk`: `EnemyBattle.CurrentAtk`, tidak saling menimpa seperti debuff DEF)
- **Frost Lance:** 1,6×, ATK musuh -20% selama 2 ronde (cooldown 2).
- **Cinder Mark** (Lv 3): 1,0×, DEF musuh -20% selama 2 ronde.
- **Ashen Veil** (Lv 12): ATK semua musuh -15% selama 2 ronde, tanpa damage.

**Menu perintah ala Octopath** (`BattleUIController.FollowActor`)
- Panel Attack/Skill/Defend, daftar skill, dan panel Brighten/Install muncul di kanan barisan party, sejajar karakter yang giliran.
  - Panel dijaga di bawah urutan giliran dan di atas kartu HP.
- Kamera mendekat ke karakter itu (`commandFocus` 0,62, `commandZoom` 0,64, yaw -7°). Saat memilih sasaran, kamera mundur.
- Meter Glow tetap di kanan-bawah.

**Memilih sasaran langsung di arena**
- Klik sprite musuh, atau sekutu untuk Heal, Tactical Order, dan Rekindle. Klik pada nama di HUD tetap bisa.
- ←/→ (A/D) untuk ganti sasaran, Enter untuk memilih, klik kanan atau Backspace untuk kembali. Esc tetap membuka Pause.

**Tinggi musuh** (`BattleFormation.Ground`, dipanggil saat spawn dan di render cek)
- Musuh darat: titik terbawah sprite tepat di lantai.
- Musuh terbang melayang: Heavenwing 1,25 m, Forest Moth 1,3 m, Cateracta 0,9 m, Dream Dragon 0,8 m.

**QTE bertahan** (`DefensiveQteUI`): keycap besar berisi huruf W/A/S/D dengan panah kecil.
- Tombol sekarang berdenyut emas, yang sudah benar hijau, yang gagal merah.
- QTE panah di minigame dan ikon prompt juga diberi lencana huruf tombol.

## Petunjuk tombol, charm latihan, QTE di tengah (23 Okt)

**Gelembung petunjuk** (`BattleCoach`, dibuat oleh `BattleUIController` setelah tombol skill siap)
- Saat memilih perintah, gelembung dengan panah muncul di kanan tombol yang belum pernah ditekan, dan tombolnya berdenyut pelan. Urutannya: Attack, Install, Brighten, Skill, End Turn.
- Tombol yang tidak aktif atau tersembunyi dilewati.
- Tersimpan per New Game di PlayerPrefs `BattleCoach_<Generation>_<id>`. Gelembung tidak tampil selama halaman Guide terbuka.

**Charm latihan** (`Lanternworks.StarterCharms`): Lunchbox Charm, Festival Flag, Oil Flask.
- Masuk tas hanya saat tas masih kosong, supaya pemain baru bisa mencoba Install lalu Brighten.
- Tidak masuk koleksi. Begitu charm pertama didapat, tas memakai charm pilihan pemain.

**QTE bertahan:** bar timing sekarang berada di tengah panel (lebar 560).

**Bahasa:** seluruh teks UI battle dan field memakai bahasa Inggris. Dialog cerita juga bahasa Inggris.


## Peran party: Wren penyerang, Corin penjaga (31 Okt, playtest)

**Masalah:** Corin memberi damage paling besar, padahal ia penjaga. Skill serangannya setara Wren (Double Edge 2 × 1,7× sama persis dengan Twin Bolt), ATK-nya sama dengan Ivo, dan sejak 30 Okt ia bergerak paling awal. Sementara itu, satu pukulan musuh Lv 1 hanya ±7% HP, jadi peran penjaga tidak terasa perlu.

| Bagian | Dulu | Sekarang |
|---|---|---|
| Corin HP/ATK/DEF Lv 1 (+pertumbuhan s.d. Lv 20) | 120/20/12 (+144/+18/+18) | 130/16/14 (+160/+14/+20) |
| Wren ATK Lv 1 (+pertumbuhan) | 22 (+27) | 24 (+30) |
| Corin Heavy Strike | 1,8× | 1,3× |
| Corin Double Edge | 2 × 1,7× | 2 × 1,1× |
| Corin Break Guard | 1,6× | 1,2× (DEF -25% tetap) |
| Corin Sweeping Staff | 2,6× semua | 1,6× semua |
| Corin Finishing Blow | 6,0× (12,0×) | 4,0× (8,0×) |
| Corin Night Watch | −20% damage | −30% damage |
| Wren Frost Lance | 1,6× | 1,8× |
| Wren Twin Bolt | 2 × 1,7× | 2 × 2,0× |
| Ivo Analyze | hanya info (HP, DEF, 2 intent) | + **titik lemah**: musuh menerima damage +30% selama 2 ronde |
| Serangan musuh | ATK × pengali − DEF | ATK × pengali × **1,5** − DEF (`EnemyBattle.DamageScale`) |

- Pada Lv 10, skill 2-hit Wren memberi ±152 damage mentah, sedangkan Corin ±51.
- Tes: `test-skills` (titik lemah Analyze, peran Wren/Corin, pengali musuh, Night Watch −30%), `test-leveling` (stat baru).
- **Proposal:** Tabel 3.4, 3.5, 3.9, dan 3.10 masih memakai angka lama.
- Tes bridge (`test-*`) kini mematikan cheat One Hit sementara. Cheat itu tersimpan di PlayerPrefs editor setelah dipakai di menu Select Day, dan membuat tes damage gagal.

## Penjelasan Glow dan Lanternworks, popup tidak bertumpuk (31 Okt)

- **Battle Guide** (`BattleTutorial`):
  - Halaman Glow ditulis ulang (id `glow2`, jadi muncul lagi untuk pemain lama). Isinya: +2 Glow tiap ronde (+1 saat Ivo tumbang), sisa terbawa sampai batas meter (6 di awal), Afterglow maks. 2 ke battle berikutnya, daftar harga (Attack/Defend ½, Brighten 1, Install ½ to 2, skill 1 to 5), dan End Turn untuk menyimpan Glow.
  - Lanternworks dipecah menjadi:
    - **Install** dan **Brighten**: muncul di giliran pertama Ivo.
    - **Spark, Flame, Blaze** dan **Charm Powers** (Kindle/Pulse/Echo/Steady/Vigil): muncul begitu lentera pertama kali punya token.
  - `ShowFrom(id)` membuka panduan di halaman tertentu.
- **Meter Glow:**
  - Baris baru "Next round: +2 Glow (Blaze +½, Ivo down)" (`BattleLantern.NextRoundIncomeHalves`).
  - Token ditulis sebagai urutan "Spark > Flame > Blaze".
  - Kotak "?" di samping judul GLOW membuka panduan Glow. Kotak ini sengaja bukan Button, karena `MedievalUITheme.Apply` mengganti sprite Button dengan bingkai berukir.
- **Papan lentera:** legenda di bawah: kotak pucat = Spark, kotak oranye = Flame, BLAZE = 3 Flame (+½ Glow tiap ronde), nama emas = Pulse (menyala saat Brighten).
- **Popup** (`BattlePopup`):
  - Dulu label di titik yang sama tampil bersamaan, misalnya "Installed ..." dengan efek Kindle charm itu, atau rangkaian slot Brighten.
  - Sekarang popup baru di karakter yang sama naik satu baris (0,42 m) dan muncul 0,22 detik setelah yang sebelumnya.
  - Label teks tampil 1,6 detik (angka tetap 0,95 detik).
- **Pratinjau:** `capture-battle-ui` kini juga merender `guide_install`, `guide_brighten`, `guide_tokens`, `guide_powers`.
- **Tes:** `test-lanternworks` menambah 2 cek baris "Next round".

## Token dan pip Glow berbentuk api (1 Nov)

- **Sprite:** `Assets/UI/WhiteNights/Source~/make_tokens.py` membuat `wn_token_*` dari ikon Wenrexa di E:\WHITE.
  - Spark = kepala api Torch (krem pucat), Flame = Fire 2 (oranye), Blaze = Fire 1 (merah besar).
  - Glow = nyala lilin emas (Drop Water, lubangnya diisi).
  - Slot kosong memakai `wn_token_flame_empty` dan pip Glow kosong `wn_token_glow_empty` (siluet redup).
- **Tema:** `build-ui-theme` mendaftarkan kunci `token_spark`, `token_flame`, `token_blaze`, `token_glow`, `token_flame_empty`, dan `token_glow_empty`.
- **Papan lentera** (`LanternBoardUI`):
  - Kotak token diganti api 21 px, dan Blaze memakai ikon api besar di samping tulisan BLAZE.
  - Api terisi dari kiri: Flame dulu (menuju Blaze), lalu Spark, sisanya api kosong. Dulu slot 1 khusus Spark, jadi Flame tampak mulai dari tengah.
  - Api yang menyala bergoyang pelan (`Flicker`, pivot di dasar).
  - Legenda ikut memakai ikon api.
- **Meter Glow:** pip kotak diganti nyala lilin.
  - ½ Glow = nyala terisi separuh dari bawah (fill vertikal).
  - Nyala yang terisi ikut bergoyang.
  - Bila tema belum punya sprite api, kedua tampilan kembali ke kotak lama.
- **Guide:** halaman "Spark, Flame, Blaze" memakai ikon api, dan teksnya menyebut "flame" alih-alih "square".
- **Pratinjau:** `capture-lanternworks-ui` membuat satu charm Base menjadi Blaze supaya ketiga bentuk token terlihat.

## Select Day dan VFX serangan field (1 Nov)

- **Cahaya Litany hari 1 tertinggal:** Select Day hari 2 ke atas membuat LootGlow minigame Litany (`ChantTyping_Scene1_OneLevel`) di alun-alun tetap bersinar, karena minigame itu belum ditandai selesai.
  - `DayJump.StoryFlags` kini menandai `CompletedMinigame_` untuk Litany (hari 1), Odell Safe (3), Bram Drums (4), dan Tobin Door (5).
- **VFX tebasan kosong di field:** dulu titiknya dari pusat sprite + 0,35 sampai 0,6 m, jadi efeknya setinggi kepala atau mencuat di atas kepala.
  - `FieldStrike.SwingPoint(bounds, facing, reach, camera)` kini menaruhnya di setengah tinggi sprite MC.
  - Saat menyamping, efek berjarak 0,85 × Reach di sisi MC. Saat maju atau ke kamera, efek hanya 0,3 m ke depan (Placement menggeser 0,4 m ke kamera), jadi tergambar di depan badan.
  - Pratinjau: bridge `capture-field-strike` (`FieldStrikePreview`) merender `Artifacts/FieldStrike/strike_*.png` untuk empat arah hadap.
- **Potret battle dicerminkan:** potret di kartu HP dan chip giliran (party dan musuh) kini menghadap kanan, ke arah nama.
  - `BattleUIController.Portrait` memakai pivot tengah dan `localScale.x = -1`, jadi posisinya tetap sama.
- **VFX tebasan field diatur di Inspector:** pilih aset `Assets/Resources/FieldAttack_MC`, bagian "VFX Tebasan".
  - `Custom Hit Vfx`: kosong = efek hit Attack dari BattleVfxLibrary; bila diisi, prefab di sini yang dipakai.
  - `Vfx Scale`, `Vfx Height`, `Vfx Side Distance`, `Vfx Forward Distance`, `Vfx Screen Offset` (X kanan, Y atas, Z ke kamera).
  - `Vfx On Miss` dan `Vfx On Enemy` mengatur kapan efek muncul.
  - Perubahan berlaku langsung saat Play. Komponen `FieldStrike` juga menampilkan aset ini di field `Attack Set`.
- **Jangkauan serangan field 2 m ke segala arah** (`FieldAttackSet.hitRange`, header "Jangkauan Serangan").
  - Simbol terdekat dalam jarak itu kena dari arah mana pun, dan yang di depan didahulukan.
  - Dulu ke depan sampai 2,8 m (bidikan otomatis) tetapi ke samping/belakang hanya 1,4 m.
  - Field `reach`, `radius`, `aimRange`, `aimAngle`, `closeRange` di `FieldStrike` dihapus.
