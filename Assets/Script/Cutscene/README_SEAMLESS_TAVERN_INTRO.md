# Seamless Tavern Intro Cutscene — Unity 6

Sistem ini membuat alur berikut tanpa berpindah ke scene cutscene terpisah:

1. Player masuk ke scene Tavern menggunakan `SceneSpawnPoint` seperti biasa.
2. Kontrol MC dan kamera gameplay dikunci sementara.
3. Kamera cutscene mulai tepat dari posisi kamera gameplay agar perpindahan tidak terlihat patah.
4. Kamera memperlihatkan MC, ruangan gelap, lalu buku sihir.
5. Kamera kembali membaur ke kamera gameplay.
6. Kontrol dikembalikan dan buku baru dapat diambil.
7. Mengambil buku membuka puzzle chanting.
8. Hadiah puzzle membuka sihir penerangan pada MC.

Cutscene menggunakan status:

```text
CompletedCutscene_Tavern_FirstArrival
```

Karena New Game proyek ini menghapus `PlayerPrefs`, cutscene otomatis dapat dimainkan lagi pada New Game. Continue tidak mengulangnya jika sudah selesai.

## 1. Masukkan script

Salin ketiga file berikut ke folder project, misalnya:

```text
Assets/Script/Cutscene/
├── SeamlessSceneIntroCutscene.cs
├── CutsceneSubtitlePresenter.cs
└── IlluminationSpellController.cs
```

Tunggu Unity selesai melakukan compile dan pastikan Console tidak memiliki error merah.

## 2. Buat hierarchy di scene Tavern

Jangan membuat Player kedua di scene Tavern. Player tetap berasal dari `PersistentPlayerRig`.

Di Hierarchy scene Tavern:

```text
TavernScene
├── Spawn_FromScene1
├── TavernIntroController
├── CutsceneCamera
├── CutscenePoints
│   └── IntroFirstCameraPoint
├── PlayerIntroAnchor
├── IlluminationBook
├── IlluminationPuzzle
└── TavernCutsceneCanvas
    └── SubtitlePanel
        ├── SpeakerText
        └── DialogueText
```

### TavernIntroController

1. Klik kanan Hierarchy.
2. Pilih **Create Empty**.
3. Ubah nama menjadi `TavernIntroController`.
4. Klik **Add Component**.
5. Tambahkan `Playable Director`.
6. Tambahkan `Seamless Scene Intro Cutscene`.
7. Pada `Playable Director`, matikan **Play On Awake**.

### CutsceneCamera

1. Klik kanan Hierarchy.
2. Pilih **Camera**.
3. Ubah nama menjadi `CutsceneCamera`.
4. Pada bagian Tag pilih **Untagged**, jangan `MainCamera`.
5. Matikan centang komponen `Camera`. Script akan menyalakannya ketika cutscene dimulai.
6. Hapus komponen `Audio Listener` dari kamera ini, atau biarkan karena script akan mengaturnya. Menghapusnya lebih sederhana.

Main Camera persistent tetap menjadi satu-satunya kamera dengan tag `MainCamera`.

### Titik kamera pertama

1. Klik kanan Hierarchy lalu pilih **Create Empty**.
2. Ubah namanya menjadi `CutscenePoints`.
3. Klik kanan `CutscenePoints`, pilih **Create Empty**.
4. Ubah nama child menjadi `IntroFirstCameraPoint`.
5. Atur Scene View sehingga terlihat MC dari sudut yang diinginkan.
6. Pilih `IntroFirstCameraPoint`.
7. Tekan `Ctrl + Shift + F` untuk menyamakan Transform object dengan Scene View.

Shot pertama disarankan menampilkan MC dan sedikit bagian Tavern agar pemain langsung memahami lokasi baru.

### PlayerIntroAnchor

Object ini opsional karena project sudah memakai Spawn ID.

1. Klik kanan Hierarchy lalu pilih **Create Empty**.
2. Ubah nama menjadi `PlayerIntroAnchor`.
3. Letakkan tepat di lokasi MC muncul.
4. Gunakan hanya jika posisi Spawn ID belum tepat.

Jika Spawn ID sudah benar, biarkan **Snap Player To Anchor** mati. Jangan memakai Spawn ID dan pemindahan anchor untuk tujuan berbeda secara bersamaan.

## 3. Buat subtitle cutscene

### Canvas

1. Klik kanan Hierarchy.
2. Pilih **UI > Canvas**.
3. Ubah nama menjadi `TavernCutsceneCanvas`.
4. Render Mode: `Screen Space - Overlay`.
5. Tambahkan atau pilih `Canvas Scaler`.
6. UI Scale Mode: `Scale With Screen Size`.
7. Reference Resolution: `1920 x 1080`.
8. Screen Match Mode: `Match Width Or Height`.
9. Match: `0.5`.
10. Sorting Order: `60`.

### SubtitlePanel

1. Klik kanan `TavernCutsceneCanvas`.
2. Pilih **UI > Panel**.
3. Ubah nama menjadi `SubtitlePanel`.
4. Tambahkan komponen `Canvas Group`.
5. Tambahkan komponen `Cutscene Subtitle Presenter`.
6. Gunakan Rect Tool dan pilih preset anchor **Bottom Center** sambil menahan `Alt + Shift`.
7. Isi nilai Rect Transform:

```text
Pos X   : 0
Pos Y   : 45
Width   : 1100
Height  : 155
Pivot   : X 0.5, Y 0
```

Warna Image yang disarankan:

```text
R 12, G 10, B 18, A 210
```

### SpeakerText

1. Klik kanan `SubtitlePanel`.
2. Pilih **UI > Text - TextMeshPro**.
3. Jika diminta, klik **Import TMP Essentials**.
4. Ubah nama menjadi `SpeakerText`.
5. Anchor: `Top Stretch`.
6. Left `28`, Right `28`, Top `15`, Height `32`.
7. Font Size `25`.
8. Alignment `Left`.
9. Warna yang disarankan: emas muda.

### DialogueText

1. Duplikat `SpeakerText` dengan `Ctrl + D`.
2. Ubah nama menjadi `DialogueText`.
3. Anchor: `Stretch Stretch`.
4. Left `28`, Right `28`, Top `52`, Bottom `18`.
5. Font Size `28`.
6. Alignment `Top Left`.
7. Aktifkan Word Wrapping.
8. Warna: putih.

### Isi CutsceneSubtitlePresenter

Pada `SubtitlePanel`:

```text
Subtitle Canvas Group : CanvasGroup milik SubtitlePanel
Speaker Text          : SpeakerText
Dialogue Text         : DialogueText
Use Typewriter        : ON
Characters Per Second : 45
```

## 4. Buat Timeline kamera

1. Pilih `TavernIntroController`.
2. Buka **Window > Sequencing > Timeline**.
3. Klik **Create**.
4. Simpan sebagai `TavernIntroTimeline.playable`.
5. Di Timeline klik tombol `+`.
6. Pilih **Animation Track**.
7. Seret `CutsceneCamera` dari Hierarchy ke binding Animation Track.
8. Buat Animation Clip pada track tersebut.
9. Aktifkan tombol Record merah.
10. Buat key posisi dan rotasi CutsceneCamera pada waktu berikut:

| Waktu | Shot |
|---:|---|
| 0 detik | MC baru muncul di Tavern |
| 3 detik | Shot lebih dekat: MC kebingungan |
| 6 detik | Kamera memperlihatkan Tavern yang gelap |
| 9 detik | Kamera bergerak ke buku sihir |
| 12 detik | Tahan shot buku |

11. Matikan Record setelah selesai.
12. Pada `Playable Director`, pastikan Timeline tadi masuk ke field **Playable**.

Tidak perlu membuat Signal Track. Waktu subtitle diatur pada daftar `Dialogue Cues` di script.

## 5. Isi SeamlessSceneIntroCutscene

Pilih `TavernIntroController`, lalu isi:

```text
Cutscene Id                    : Tavern_FirstArrival
Play Only Once                 : ON
Save Completed State           : ON
Scene Ready Delay              : 0.35

Playable Director              : PlayableDirector object ini
Gameplay Camera                : kosongkan (dicari dari PersistentPlayerRig)
Cutscene Camera                : CutsceneCamera
First Camera Point             : IntroFirstCameraPoint
Blend Into Cutscene Duration   : 0.75
Blend Back To Gameplay Duration: 1.00
Camera Follow Behaviours       : kosongkan jika rig baru muncul saat runtime

Player Cutscene Anchor         : PlayerIntroAnchor
Snap Player To Anchor          : OFF jika Spawn ID sudah benar
Arrival Effect Prefab          : VFX teleport, boleh None

Objects Hidden Until Finished  : penanda objektif, boleh kosong
Objects Visible Only During... : VFX portal scene, boleh kosong
Interaction Colliders...       : Collider milik IlluminationBook

Subtitle Presenter             : SubtitlePanel
```

Script otomatis mencari `OctopathCamera` pada Main Camera. Kalau prefab rig memang ada di scene saat edit, kamu juga boleh mengisi `Camera Follow Behaviours` secara manual dengan komponen `OctopathCamera`.

Tambahkan tiga `Dialogue Cues`:

| Time | Speaker | Dialogue |
|---:|---|---|
| 0.6 | MC | Di mana aku...? Tempat ini jelas bukan jalan yang tadi kulewati. |
| 4.0 | MC | Gelap sekali. Aku bahkan tidak dapat melihat ujung ruangan ini. |
| 8.0 | Narator | Sebuah buku tua memancarkan cahaya lemah dari atas meja. |
| 10.2 | MC | Mungkin buku itu menjelaskan cara menerangi tempat ini. |

Untuk narasi, isi Speaker dengan string kosong.

## 6. Siapkan buku sihir

Gunakan object buku yang sudah ada atau buat placeholder:

1. Klik kanan Hierarchy.
2. Pilih **3D Object > Cube** atau masukkan model buku.
3. Ubah nama menjadi `IlluminationBook`.
4. Tambahkan Collider.
5. Tambahkan Rigidbody.
6. Tambahkan `WorldItemPickup`.
7. `WorldItemPickup` otomatis mengatur collider sebagai Trigger dan Rigidbody sebagai Kinematic.

Buat item asset:

1. Klik kanan folder Project.
2. Pilih **Create > Game Skripsi > Inventory Item**.
3. Ubah nama asset menjadi `Item_GrimoireLumen`.
4. Isi:

```text
Item Id       : grimoire_lumen
Item Name     : Grimoire Lumen
Description   : Buku tua berisi susunan mantra cahaya.
Can Stack     : OFF
Is Quest Item : ON
```

Isi `WorldItemPickup` pada buku:

```text
Pickup Id              : Pickup_Tavern_IlluminationGrimoire
Save Collected State    : ON
Item Data               : Item_GrimoireLumen
Amount                  : 1
Pickup Automatically    : OFF
Require Interact Button : ON
Destroy After Pickup    : ON
```

Seret Collider buku ke `Interaction Colliders Disabled Until Finished` pada `TavernIntroController`. Buku tetap terlihat dalam shot kamera, tetapi tidak bisa diambil sebelum kontrol kembali.

## 7. Hubungkan buku ke puzzle penerangan

Pilihan yang paling cocok adalah `ChantTypingMinigame`, karena pemain membaca buku lalu menyusun chanting. Minigame tetap tampil sebagai UI pada scene Tavern, bukan membuka scene baru.

Pada object `IlluminationPuzzle`:

1. Pasang `ChantTypingMinigame` seperti setup minigame sebelumnya.
2. Pasang `MinigameUnlockGate`.
3. Isi `MinigameUnlockGate`:

```text
Gate Id                : Gate_Tavern_IlluminationChant
Save Unlocked State    : ON
Unlock Mode            : Pickup Collected
Required Progress Id   : Pickup_Tavern_IlluminationGrimoire
Interaction Trigger    : collider trigger milik ChantTypingMinigame
Unlock Notification    : Tulisan pada buku mulai dapat dibaca.
```

Pada `ChantTypingMinigame`:

```text
Consume Start Item : OFF
Reward Item        : Item_SpellLumen
Reward Amount      : 1
Completion Message: Mantra Lumen berhasil dipelajari.
```

Contoh chanting orisinal pendek:

```text
Lumen aster, buka jejak yang tertutup malam.
```

Atau gunakan puzzle lain. Yang wajib dipertahankan adalah:

```text
Pickup buku
→ MinigameUnlockGate terbuka
→ pemain menyelesaikan puzzle
→ mendapat Item_SpellLumen
```

## 8. Aktifkan sihir penerangan pada MC

Buat item hadiah:

```text
Item Id       : spell_lumen
Item Name     : Sihir Lumen
Description   : Mantra yang menghasilkan cahaya di sekitar MC.
Can Stack     : OFF
Is Quest Item : ON
```

Tambahkan cahaya pada MC persistent:

1. Buka prefab `PersistentPlayerRig`.
2. Buka hierarchy `Player > Player > Mc`.
3. Klik kanan `Mc`.
4. Pilih **Light > Point Light**.
5. Ubah nama menjadi `IlluminationLight`.
6. Atur contoh nilai:

```text
Color     : RGB 255, 226, 170
Intensity : 2.2
Range     : 8
Shadows   : Soft Shadows
```

7. Matikan centang komponen Light terlebih dahulu.
8. Pada object `Mc`, tambahkan `IlluminationSpellController`.
9. Isi:

```text
Illumination Spell Item            : Item_SpellLumen
Ability Id                         : IlluminationSpell
Illumination Light                 : IlluminationLight
Illumination Visual                : VFX opsional
Legacy Toggle Key                  : L
Turn On Immediately When Unlocked  : ON
Save Light On Off State            : ON
```

Setelah hadiah puzzle masuk ke inventory, script otomatis membuka sihir. Pemain dapat menekan `L` untuk mematikan atau menyalakannya kembali.

Pastikan `Item_GrimoireLumen` dan `Item_SpellLumen` dimasukkan ke **Item Database** pada `InventoryManager`, supaya Continue dapat memulihkan kedua item.

## 9. Pencahayaan Tavern

Agar kemampuan penerangan terasa berguna:

- Jangan membuat ruangan hitam sepenuhnya.
- Sisakan ambient light yang sangat redup agar bentuk pintu dan lantai masih terlihat.
- Gunakan beberapa cahaya lingkungan redup sebagai petunjuk arah.
- Point Light MC menjadi cahaya utama setelah puzzle selesai.

Contoh pengaturan awal:

```text
Window > Rendering > Lighting
Environment Lighting Source : Color
Ambient Color               : RGB 18, 20, 30
Intensity Multiplier        : 0.35
```

Nilai akhir perlu disesuaikan dengan material dan render pipeline project.

## 10. Urutan pengujian

### New Game

1. Tekan New Game.
2. Player muncul pada Spawn ID Tavern.
3. Kontrol langsung terkunci.
4. Cutscene berjalan.
5. Kamera kembali mengikuti child `Mc`.
6. Player dapat bergerak.
7. Buku baru dapat diambil.
8. Mengambil buku membuka puzzle chanting.
9. Menyelesaikan puzzle memberikan Sihir Lumen.
10. Point Light MC menyala.

### Continue

1. Selesaikan cutscene dan ambil buku.
2. Simpan atau pindah scene agar save diperbarui.
3. Kembali ke Main Menu lalu tekan Continue.
4. Cutscene tidak boleh terulang.
5. Buku yang sudah diambil tidak boleh muncul lagi.
6. Puzzle dan hadiah mengikuti progres yang sudah tersimpan.

### Mengulang cutscene saat testing

1. Pilih `TavernIntroController`.
2. Pada menu tiga titik komponen, pilih **Putar Ulang Cutscene Ini**.
3. Stop lalu Play kembali.

Jangan memasang tombol reset ini pada UI game; fungsi tersebut hanya Context Menu Inspector untuk pengujian developer.

## Masalah umum

### Kamera kembali tetapi tidak mengikuti MC

- Pastikan Main Camera persistent memiliki `OctopathCamera`.
- Pastikan target `PersistentPlayerRig` adalah child `Mc`, bukan root Player.
- Jangan beri tag `MainCamera` kepada `CutsceneCamera`.
- Jangan menonaktifkan seluruh GameObject Main Camera; script hanya perlu mematikan komponen Camera sementara.

### Ada dua Audio Listener

- Hapus `Audio Listener` dari `CutsceneCamera`.
- Biarkan hanya Main Camera persistent yang memilikinya.

### Buku dapat diambil selama cutscene

- Masukkan Collider buku ke `Interaction Colliders Disabled Until Finished`.
- Jangan hanya memasukkan visual bukunya.

### Cutscene terus terulang

- Pastikan `Play Only Once` dan `Save Completed State` aktif.
- Pastikan setiap cutscene memiliki `Cutscene Id` unik.
- Jangan menjalankan Context Menu reset saat build game.

### Cutscene tidak muncul saat New Game

- Pastikan New Game benar-benar menghapus PlayerPrefs melalui `GameProgressManager`.
- Pastikan `TavernIntroController` aktif di scene.
- Pastikan `Playable Director` memiliki Timeline pada field Playable.

