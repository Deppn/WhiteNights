# Enemy Octopath

Timing benturan animasi, Battle Canvas, dan formasi musuh per encounter: lihat `../README.md`.

Tujuh enemy battle dan satu simbol field:

| Prefab | Animasi | Catatan |
|---|---|---|
| Cateracta, Heavenwing, Tyrannodrake, Emerald Direwolf | Idle/Attack/Die dari data referensi video | `anim/<nama>/` |
| Grotesque Monster | `boss idle` + `boss attack` (buatan sendiri) + Die baru | controller `boss.controller` (juga dipakai `Assets/Battle/Enemy.prefab`) |
| Dream Dragon | varian Grotesque Monster | bos Far End: Role Dream Dragon, 1200/40/12, tiga fase (lihat `../README.md`) |
| Dream Dragon Symbol | varian Roaming Monster, sprite + idle naga | simbol bos diam di sarang Dungeon 5.1 (room U); disentuh = battle Dream Dragon |
| Lajackal of the Sorrowful Moon | `keroco idle` + `keroco attc` + Die baru | controller `keroco.controller` (juga dipakai `Assets/Battle/Keroco.prefab`) |
| Forest Moth (`Emd_Forest_0051_01_L_cl`) | `Kupu2` + Attack (kilatan putih + idle) + Die | `anim/Forest Moth/` |
| Roaming Monster (`Emd_B06_3_05_M_cl`) | `Roam` | simbol field, lihat di bawah |

- `prefabs/`: prefab siap dipasang pada daftar Enemy Prefabs di Battle Encounter.
- `encounters/` dan `skills/`: satu encounter dan satu serangan dasar per monster, tanpa perubahan story stage.
- `anim/MonsterSprite.mat` memakai shader `MonsterSpriteFlash.shader` (kilatan putih saat beraksi).
- Clip buatan sendiri (`boss *`, `keroco *`, `Kupu2`, `Roam`, `Serpent`) tidak diubah. Pada `boss.controller`
  dan `keroco.controller` hanya ditambah state Die, dan transisi Idle -> Attack dibuat langsung
  (sebelumnya memakai exit time, jadi serangan baru tampil sampai ~1 dtk setelah damage masuk).

Animator memakai trigger `Attack` dan `Die` sesuai EnemyBattle. Attack kembali ke Idle; Die menetap.
Sprite + Animator ada di child `Sprite`; root menyimpan EnemyBattle dan skala, jadi animasi boleh
menggeser sprite tanpa menimpa titik spawn. Enemy Spawns di scene Battle ada 2,48 m di atas lantai
(dibuat untuk sprite berpivot tengah), jadi child diturunkan supaya kaki menapak lantai
(Forest Moth melayang 0,8 m). `Enemy.prefab` dan `Keroco.prefab` lama belum diubah: sprite-nya
masih di root dan melayang ~0,6 m.

## Urutan giliran SPD (gaya Octopath)

BattleManager > **Turn Order Mode**:
- **Speed** (bawaan): tiap ronde MC, Wren, Corin, dan musuh diurutkan menurut **SPD** (field
  `speed` di PlayerBattle/EnemyBattle) dengan acakan +/- `Speed Variance` (10%). Bar urutan di atas
  layar menampilkan semua giliran (musuh merah, yang sudah jalan redup); isi `Next Turn Order Slots`
  bila ingin baris ronde berikutnya. Defend tidak lagi mengubah urutan (aturan Lanternworks: damage -30%).
- **Role Phases**: alur proposal subbab 2.2.6 (MC -> teman -> musuh, tanpa SPD).

SPD awal: Corin 14 (sejak 30 Okt; dulu 9, penjaga maju paling awal), MC 12, Wren 11, Keroco 11, Enemy 8, Cateracta 10, Heavenwing 14,
Tyrannodrake 7, Emerald Direwolf 15, Grotesque Monster 8, Lajackal 13, Forest Moth 12.

## Siapa menyerang duluan (ala Persona)

| Kejadian di field | Hasil di battle (ronde 1) |
|---|---|
| MC menebas simbol (tombol **R**) | **Serangan Pertama**: seluruh party jalan sebelum musuh |
| Simbol menabrak MC dari depan | Normal: urut SPD |
| Simbol menabrak MC dari belakang | **Disergap**: seluruh musuh jalan sebelum party |
| Ambush Monster menerjang MC di cutscene | **Disergap** |

Tebasan (`FieldStrike`) otomatis terpasang pada MC di scene yang punya simbol musuh; tombolnya
bisa diganti di komponen itu (Q/E dipakai kamera, F interaksi). BattleTrigger/StoryBattleTrigger
biasa tetap Normal.

## Simbol field (sistem roaming ala Persona)

`prefabs/Roaming Monster.prefab` + `Assets/Script/Battle/RoamingEnemy.cs`. Taruh prefab di scene
field (Forest, Dungeon, dll.) lalu isi **Encounter** per instance; di battle yang muncul adalah
musuh dari encounter itu, bukan bulu babinya.

- Berkeliling acak dalam `Wander Radius`, mengejar pemain dalam `Detect Radius` (muncul tanda "!"
  dan animasi lebih cepat), pulang bila melewati `Leash Radius`.
- Bersentuhan dengan pemain = `BattleState.BeginBattle`, sama seperti BattleTrigger. Setelah
  menang, simbol hilang permanen (`Respawn After Victory` = ON untuk area grinding).
- Diam saat cutscene, dialog, atau menu keberangkatan. `Start Grace` (2 dtk) mencegah battle
  langsung terpicu lagi begitu pemain kembali dari battle.
- Default encounter prefab: Forest Moth.

### Menaruh musuh roaming

1. Buka scene field, arahkan Scene view ke tempat musuh.
2. **Tools > Battle > Taruh Musuh Roaming di Scene** (atau seret `prefabs/Roaming Monster`).
3. Di komponen **Roaming Enemy**: isi **Encounter**, atur Wander/Detect/Leash Radius. Save scene.

Encounter berisi beberapa musuh: Project > Create > Battle > Battle Encounter, isi Enemy Prefabs,
lalu susun posisinya di Tools > Battle > Formasi Musuh (tanpa formasi: maksimal 3, sesuai Enemy
Spawns di scene Battle).

### Musuh cutscene: jalan ke MC lalu memukul

`prefabs/Ambush Monster.prefab` berisi simbol yang diam, area pemicu, dan cutscene 2 step:
monster melihat MC ("!") -> lari ke depan MC -> menerjang (sprite MC berkilat merah) -> battle.
Setelah menang, monster dan cutscene-nya hilang permanen. Kalau kalah lalu kembali, cutscene
tidak diulang; menyentuh monster langsung memulai battle.

1. **Tools > Battle > Taruh Musuh Cutscene (Serang MC) di Scene**. Menu ini memberi Cutscene Id
   unik; bila menyeret prefab manual, ganti Cutscene Id sendiri (ID sama = cutscene dianggap sudah
   dimainkan).
2. Pilih child **Monster** -> isi **Encounter**.
3. Child **Cutscene**: geser/ubah ukuran BoxCollider-nya = area yang memicu cutscene.
4. Opsional di Story Cutscene Director: dialog (Speaker/Dialogue), SFX pukulan (Sfx On Step pada
   step "Monster menyerang MC"), sisi kamera.

Untuk cutscene buatan sendiri: step dengan Actor = SceneNPC, Actor Override = monster
(StoryNPCActor), Destination Point = `PlayerMarker` dengan Approacher = monster, On Step Reached ->
`RoamingEnemy.StrikePlayer`, lalu On Cutscene Finished -> `RoamingEnemy.StartBattleNow`.
`PlayerMarker` tanpa Approacher = titik tepat di MC (untuk Look At Target / Camera Focus).

## Cara animasi diambil dari Octopath

Setiap slice sprite sheet dicocokkan (template matching) ke video gameplay YouTube frame per frame.
Dari situ didapat urutan frame, lama tiap frame (dibulatkan ke frame 60 fps), posisi tiap frame
(pergeseran kamera dikoreksi), kilatan saat musuh beraksi, dan gerak maju. Datanya ada di
`Assets/Script/Battle/Editor/OctopathEnemyBuilder.cs`.

| Enemy | Idle | Attack | Sumber |
|---|---|---|---|
| Cateracta | 8-7-5-2-4-3, ~0,31 dtk/frame (1,87 dtk) | 6-0-9-10, naik 15/16 lalu kembali melingkar (2,1 dtk) | [Ocean's Blessing, 7:52](https://www.youtube.com/watch?v=6BAyZC3s1tU&t=472s) |
| Heavenwing | 8-9-10-11-13-12, 13 frame tiap pose (1,3 dtk) | Feather Shot: kepak 2-0-5, tahan 4, bulu 17-22, kepak, turun ke idle (1,97 dtk) | [10:37](https://www.youtube.com/watch?v=iS85I5nQHIc&t=637s) |
| Tyrannodrake | 1-5-10-6-7-8-9-4 (1,8 dtk) | kilat 2x sambil maju, berdiri 2-3-0, mengaum 13-12-11, mundur (2,93 dtk) | [idle 10:00, serangan 12:19](https://www.youtube.com/watch?v=6BAyZC3s1tU&t=739s) |
| Emerald Direwolf | 0-1-5-6-10-11-15-16, 0,4 dtk/pose (3,2 dtk) | kilat putih 4 frame, idle tetap jalan | [Vicious Charge, 1:03](https://www.youtube.com/watch?v=TtTHyST1mc8&t=63s) |

Catatan:
- Cateracta tidak pernah jadi musuh di Octopath Traveler II; dia muncul sebagai summon Ochette
  (menghadap kiri), jadi datanya dicerminkan. Frame 10, 15, dan 16 tertutup cahaya di video,
  jadi posisinya disejajarkan dengan lingkaran tubuh idle.
- Di Octopath 0, Emerald Direwolf tidak ganti pose saat menyerang (dua video dicek); frame lain
  di sheet (lompat, gigit) tidak muncul di battle sehingga tidak dipakai.
- Auman Tyrannodrake di game diulang sepanjang efek jurus (~4 dtk); di sini dua kali.
- Die mengikuti kekalahan musuh di game: memerah 0,15 dtk lalu larut hilang (total 0,75 dtk),
  tanpa partikel.
- Kamera Octopath ikut bergerak/zoom saat jurus; itu tidak disalin.

## Statistik awal untuk proyek

| Enemy | HP | ATK | DEF |
|---|---:|---:|---:|
| Cateracta | 300 | 26 | 9 |
| Heavenwing | 220 | 23 | 7 |
| Tyrannodrake | 360 | 30 | 12 |
| Emerald Direwolf | 200 | 25 | 6 |
| Grotesque Monster | 340 | 28 | 11 |
| Lajackal of the Sorrowful Moon | 260 | 27 | 8 |
| Forest Moth | 160 | 20 | 5 |

Semua memakai Role Custom dan satu skill serangan dasar. Nilai ini titik awal balancing proyek,
bukan statistik asli Octopath; moveset khusus belum disalin.

Menu **Tools > Battle > Bangun Enemy Octopath (Referensi Video)** membangun ulang clip, controller,
dan visual prefab dari data, membuat prefab/encounter/skill yang belum ada (yang sudah ada tidak
diganti isinya), lalu memvalidasi Attack/Die. Monster buatan tangan dan simbol field ikut dibangun.
Laporan ada di `Artifacts/MonsterAnimations/validation.txt`, render preview per frame di
`Artifacts/MonsterAnimations/Preview/`, dan render scene Battle dengan musuh di Enemy Spawns
(`BattleLineupPreview`) di `Artifacts/MonsterAnimations/Lineup/`.
