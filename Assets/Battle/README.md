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
  tidak lagi memakai cooldown maupun QTE. Coreflame Resonance dibayar dengan Warmth penuh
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
| Ivo | Analyze | ½ | Lv 3 | Label HP/DEF di atas satu musuh; intent musuh itu menampilkan dua aksi berikutnya |
| Ivo | Rekindle | 3 | Lv 9 | Membangunkan satu sekutu yang pingsan dengan 30% HP; hanya bisa dipakai kalau ada yang pingsan |
| Ivo | Double Wick | 2 | Oil for the Committee | Brighten dua frame yang belum menyala ronde ini sekaligus (yang charm-nya paling banyak) |
| Wren | Stoke the Bellows | 0 | Lv 5 | Wren −10% HP maks., tim +1 Glow; sekali per giliran; tidak bisa membuat Wren pingsan |
| Wren | Temper | 1 | Lv 9 | Skill damage Wren berikutnya +60% (Attack biasa tidak memakainya) |
| Wren | Quench | 3 | Lv 14 | 1,5× ATK dan membatalkan aksi berikutnya musuh itu (intent "Quenched"); aksi bersiap yang batal harus diulang |
| Wren | Spark Shower | 4 | Well Street | 3 hit 3,0× ATK, tiap hit ke musuh acak |
| Corin | Night Watch | 1 | Lv 5 | Serangan satu sasaran diarahkan ke Corin sampai gilirannya lagi; Corin −20% damage |
| Corin | Hold the Line | 2 | Lv 9 | Corin dan sekutu ber-HP terendah −30% damage sampai giliran Corin berikutnya (≈1 ronde) |
| Corin | Watchman's Counter | 1 | Lv 14 | Jika diserang sebelum gilirannya lagi, Corin membalas sekali 1,5× ATK |
| Corin | Sweeping Staff | 3 | Lv 18 | 3,75× ATK ke seluruh musuh |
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
  - HP hanya pulih lewat **Rest** di kasur rumah Ivo (`SleepInteraction`, sebelum ekspedisi, bila ada yang terluka). Tidur ganti hari dan api unggun tidak memulihkan HP.
  - Jaga-jaga: kalau seluruh tim ber-HP 0 saat battle dimulai, HP dipulihkan supaya tidak langsung Game Over.
- **EXP quest** diberikan ke satu karakter lewat `reward.expTo` di `Resources/Story/NoctisAlba_TownNPCs.json`, dengan nilai Tabel 3.72. Hang the Lanterns memakai `"All"`.
- **Milestone Ivo**: Lv 7 Base Frame 4 slot, Lv 12 kapasitas Glow 7, Lv 16 Brighten ½ Glow, Lv 20 kapasitas 8 dan +1 Glow di awal battle.
- **Menu debug** (Tools > Battle > Leveling): Show Party Progress, Give 100 EXP to Each, Rest (Full HP), Reset Party Progress.
- **Tes tanpa Play mode**:
  - `test-leveling`: 36 cek.
  - `capture-leveling-ui`: render ke `Artifacts/Leveling/results.png`.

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
