# SISTEM CUTSCENE 3 AKTOR DAN DIALOG NPC PROGRESIF — UNITY 6

Paket ini menambahkan lima script:

```text
StoryProgressManager.cs
StoryProgressSetter.cs
StoryNPCActor.cs
StoryCutsceneDirector.cs
ProgressiveNPCDialogue.cs
```

Sistem menggunakan `CutsceneSubtitlePresenter`, `GameHUD`, `PlayerWalk`,
`PersistentPlayerRig`, `GameProgressManager`, `InventoryUIController`, dan
`IInteractable` yang sudah ada pada proyek.

## 1. Masukkan script

1. Buat folder `Assets/Script/Story`.
2. Masukkan kelima file `.cs` ke folder tersebut.
3. Tunggu Unity selesai compile.
4. Jangan hapus `CutsceneSubtitlePresenter` dari Canvas persistent.
5. Hapus komponen `NPCDialogueInteractable` dari NPC perempuan dan laki-laki
   yang akan memakai sistem baru. File script lamanya boleh tetap ada.

## 2. Tambahkan StoryProgressManager

Gunakan object persistent yang sudah ada:

```text
PersistentGameSystems
├── GameManager
├── EventSystem
└── Canvas
```

1. Pilih `PersistentGameSystems`.
2. Klik `Add Component`.
3. Tambahkan `StoryProgressManager`.
4. `Show Debug Log` boleh dicentang.

Tidak perlu membuat object persistent baru. Story Stage disimpan menggunakan
PlayerPrefs dan ikut terhapus ketika sistem New Game proyek menjalankan
`PlayerPrefs.DeleteAll()`.

## 3. Urutan Story Stage yang disarankan

```text
0 = MC baru bangun di Room 1
1 = Hub Room 2 ditemukan; Room 3 menjadi tujuan
2 = Teman perempuan ditemukan di Room 3
3 = Item pertama didapat; perempuan pindah ke Room 1
4 = Teman laki-laki ditemukan di Room 4
5 = Item kedua didapat; laki-laki pindah ke Room 1
6 = Ketiganya berkumpul dan mencari komponen tambahan
7 = Item ketiga didapat; Room 5 terbuka
8 = Item keempat didapat; party kembali ke Room 1
9 = Item kelima didapat; pintu keluar terbuka
10 = Pintu keluar membawa party ke Room 5 versi boss
```

Gunakan angka yang sama di semua scene. Jangan membuat urutan Story Stage
berbeda untuk setiap scene.

## 4. Hierarchy prefab NPC

Buat prefab perempuan dan laki-laki dengan struktur berikut:

```text
FemaleFriend_Root
├── VisualRoot
│   ├── Sprite
│   └── Shadow (opsional)
└── InteractionMarker (opsional)
```

Komponen pada `FemaleFriend_Root`:

```text
Box Collider
Story NPC Actor
Progressive NPC Dialogue
```

Komponen pada `VisualRoot` atau child `Sprite`:

```text
Sprite Renderer
Animator
```

Pengaturan Box Collider:

```text
Is Trigger : ON
Size       : kira-kira 2.5 x 2 x 2.5
```

PENTING: jangan menonaktifkan `FemaleFriend_Root`. Script berada pada root dan
harus tetap aktif agar dapat menampilkan NPC kembali. Sistem hanya
menyalakan/mematikan child `VisualRoot` dan collider NPC.

Lakukan struktur yang sama untuk `MaleFriend_Root`.

## 5. Isi StoryNPCActor

Contoh NPC perempuan di Room 3:

```text
Actor Id                 : Female_Room3
Visual Root              : VisualRoot
Animator                 : Animator perempuan
Sprite Renderer          : SpriteRenderer perempuan
NPC Colliders Size       : 1
NPC Colliders Element 0  : BoxCollider pada root

Use Story Stage Visibility: ON
Visible From Stage        : 1
Hidden From Stage         : 3
Default Visible           : OFF

Walk Speed                : 2.5
Run Speed                 : 4.5
Stopping Distance         : 0.08
Maximum Move Duration     : 15
Keep Current Y            : ON

Move X Parameter          : MoveX
Move Y Parameter          : MoveY
Speed Parameter           : Speed
Walk Animator Value       : 0.5
Run Animator Value        : 1
```

Artinya NPC Room 3 muncul mulai Stage 1, kemudian hilang ketika Stage 3
tercapai.

Untuk salinan NPC perempuan di Room 1:

```text
Actor Id                  : Female_Room1
Use Story Stage Visibility: ON
Visible From Stage        : 3
Hidden From Stage         : -1
```

NPC tidak perlu dibuat persistent. Letakkan salinan prefab di scene yang
dibutuhkan lalu atur rentang Story Stage. Pemain akan melihat NPC yang tepat
setelah pindah scene atau Continue.

Contoh NPC laki-laki:

```text
Male_Room4
Visible From Stage : 3
Hidden From Stage  : 5

Male_Room1
Visible From Stage : 5
Hidden From Stage  : -1
```

## 6. Animator jalan dan lari

Animator kedua NPC memakai parameter yang sama seperti MC:

```text
MoveX : Float
MoveY : Float
Speed : Float
```

Nilai yang dikirim script:

```text
Speed = 0   → Idle
Speed = 0.5 → Walk
Speed = 1   → Run
```

Jika Animator hanya memiliki satu clip berjalan, fungsi `Run` tetap membuat
NPC bergerak lebih cepat. Clip lari dapat ditambahkan nanti.

## 7. Membuat titik gerakan cutscene

Pada scene Room 3:

1. Klik kanan Hierarchy.
2. Pilih `Create Empty`.
3. Namakan `Room3_CutscenePoints`.
4. Klik kanan object tersebut, lalu `Create Empty`.
5. Buat titik-titik berikut:

```text
Room3_CutscenePoints
├── Point_MC_Enter
├── Point_Female_Approach
└── Point_Female_Exit
```

Letakkan point sedikit di atas lantai dan jangan berada di dalam collider
meja/dinding. Kamera baru tidak diperlukan; kamera persistent tetap mengikuti
child `Mc`.

## 8. Membuat cutscene pertemuan perempuan

1. Klik kanan Hierarchy → `Create Empty`.
2. Namakan `Cutscene_MeetFemale`.
3. Tambahkan `StoryCutsceneDirector`.
4. Isi:

```text
Cutscene Id                    : Room3_MeetFemale
Play Automatically On Start   : ON
Play Only Once Per New Game    : ON
Scene Ready Delay              : 0.35
Play At Or After Story Stage   : 1
Do Not Play At Or After Stage  : 2

Female Friend                 : FemaleFriend_Root
Male Friend                   : None
Player Root                   : None
Player Animator               : None
Player Sprite Renderer        : None
Dialogue Presenter            : None

Set Story Stage When Finished : ON
Story Stage After Cutscene     : 2
```

Referensi MC dan Canvas boleh kosong karena dicari otomatis dari object
persistent.

Pada `Steps`, buat contoh berikut:

### Element 0 — perempuan muncul

```text
Actor             : Female Friend
Visibility        : Show
Destination Point : None
Run               : OFF
Speaker           : Teman Perempuan
Dialogue          : Akhirnya. Aku sudah mencari jalan keluar sejak tadi.
```

### Element 1 — perempuan mendekat

```text
Actor             : Female Friend
Visibility        : No Change
Destination Point : Point_Female_Approach
Run               : OFF
Speaker           : MC
Dialogue          : Bagaimana kau bisa berada di tempat ini?
```

### Element 2 — MC bergerak

```text
Actor             : MC
Visibility        : No Change
Destination Point : Point_MC_Enter
Run               : OFF
Speaker           : Teman Perempuan
Dialogue          : Kita bisa bingung nanti. Sekarang bantu aku memeriksa ruangan ini.
```

Saat cutscene berjalan, kedua NPC menjadi `busy`, prompt `[E] Bicara` hilang,
dan PlayerWalk MC dikunci.

## 9. Cutscene NPC berjalan keluar dan menghilang

Buat controller kedua bernama `Cutscene_FemaleLeaveRoom3`.

Pengaturan:

```text
Play Automatically On Start  : OFF
Play At Or After Story Stage  : 2
Do Not Play At Or After Stage : 3
Set Story Stage When Finished: ON
Story Stage After Cutscene    : 3
```

Steps:

```text
Element 0
Actor             : Female Friend
Visibility        : No Change
Destination Point : Point_Female_Exit
Run               : OFF
Speaker           : Teman Perempuan
Dialogue          : Aku akan memeriksa perapian di Room 1. Cari ruangan lainnya.

Element 1
Actor             : Female Friend
Visibility        : Hide
Destination Point : None
Run               : OFF
Speaker           : kosong
Dialogue          : kosong
```

Pada event puzzle/item pertama selesai:

1. Tambahkan event baru.
2. Seret `Cutscene_FemaleLeaveRoom3`.
3. Pilih `StoryCutsceneDirector → PlayCutscene()`.

Jangan menaikkan Stage ke 3 sebelum cutscene keluar dimainkan karena NPC akan
langsung disembunyikan oleh aturan `Hidden From Stage = 3`. Biarkan
`StoryCutsceneDirector` menaikkan Stage setelah NPC selesai berjalan keluar.

Gunakan pola yang sama untuk NPC laki-laki di Room 4.

## 10. Mengatur ProgressiveNPCDialogue

Pilih root NPC lalu isi:

```text
NPC Dialogue Id     : Female_Room1_Dialogue
Actor Controller    : StoryNPCActor pada object yang sama
Use Trigger Input   : ON
Interaction Prompt  : [E] Bicara
Player Tag          : Player
Face Player When Talking: ON
Dialogue Presenter  : None
```

Karena `Use Trigger Input = ON`, sistem tidak membutuhkan `PlayerInteractor`.
Player cukup masuk ke BoxCollider NPC lalu menekan E.

Pada `Dialogue Stages`, buat satu Element:

```text
Stage Id             : SearchFireplace
Required Story Stage : 3
```

Isi `First Conversation`, misalnya Size = 3:

```text
Element 0
Speaker : Teman Perempuan
Dialogue: Aku menemukan ukiran yang sama dengan item dari Room 3.

Element 1
Speaker : MC
Dialogue: Jadi perapian ini terhubung dengan mekanisme ruangan lain?

Element 2
Speaker : Teman Perempuan
Dialogue: Sepertinya begitu. Periksa bagian belakang perapian dan cari simbol yang hilang.
```

Isi `Summary Line` dengan satu kalimat:

```text
Speaker : Teman Perempuan
Dialogue: Periksa bagian belakang perapian di Room 1 dan cari simbol yang hilang.
```

Hasilnya:

```text
Interaksi pertama → percakapan lengkap tiga baris
Interaksi kedua   → hanya satu kalimat rangkuman
Pindah scene/Continue → tetap hanya rangkuman
New Game          → percakapan lengkap dapat dimainkan lagi
```

## 11. Dialog baru setelah progres berubah

Tambahkan Element baru pada `Dialogue Stages`:

```text
Stage Id             : GoToRoom5
Required Story Stage : 7
```

Isi percakapan utama dan rangkuman baru. Ketika Story Stage mencapai 7, sistem
otomatis memilih Element Stage 7 karena angkanya lebih tinggi daripada Stage 3.
Percakapan lengkap Stage 7 hanya dimainkan sekali, lalu berubah menjadi
rangkuman Stage 7.

## 12. Jika dialog utama sudah tampil di cutscene

Jika instruksi sudah diucapkan selama cutscene dan setelah cutscene pemain
seharusnya langsung mendapat rangkuman:

1. Buka `On Cutscene Finished` pada `StoryCutsceneDirector`.
2. Tambahkan event.
3. Seret NPC yang memiliki `ProgressiveNPCDialogue`.
4. Pilih:

```text
ProgressiveNPCDialogue
→ MarkCurrentDialogueStageCompleted()
```

Interaksi berikutnya langsung menampilkan `Summary Line` dan tidak mengulang
percakapan cutscene.

## 13. Menaikkan progres dari puzzle/minigame

Jika tidak ada cutscene keluar:

1. Pilih object puzzle.
2. Tambahkan `StoryProgressSetter`.
3. Isi `Target Story Stage`, misalnya `7` untuk item ketiga.
4. Biarkan `Only Move Forward` ON.
5. Pada event puzzle selesai, seret object tersebut.
6. Pilih:

```text
StoryProgressSetter → ApplyConfiguredStage()
```

Jika puzzle selesai harus memulai cutscene, panggil `PlayCutscene()` dan biarkan
cutscene mengatur Story Stage setelah selesai.

## 14. Contoh lokasi NPC berdasarkan stage

```text
Female Room3 : Visible 1, Hidden 3
Female Room1 : Visible 3, Hidden -1

Male Room4   : Visible 3, Hidden 5
Male Room1   : Visible 5, Hidden -1

Female Room5 : Visible 7, Hidden 9 (sesuaikan kebutuhan)
Male Room5   : Visible 7, Hidden 9 (sesuaikan kebutuhan)
```

Setiap salinan NPC harus mempunyai `Actor Id` dan `NPC Dialogue Id` yang unik
agar status percakapan antar lokasi tidak tertukar.

## 15. Pengujian

1. Jalankan New Game.
2. Pastikan `Story Stage = 0`.
3. Naikkan progres melalui puzzle atau `StoryProgressSetter`.
4. Masuk Room 3 dan periksa cutscene perempuan.
5. Pastikan Walk memakai Speed 0.5 dan Run memakai Speed 1.
6. Pastikan NPC tidak dapat diajak bicara ketika bergerak/cutscene.
7. Selesaikan puzzle dan lihat NPC berjalan ke point keluar.
8. Pastikan sprite dan collider NPC Room 3 hilang.
9. Masuk Room 1 dan pastikan salinan NPC Room 1 muncul.
10. Bicara sekali untuk percakapan lengkap.
11. Bicara lagi dan pastikan hanya rangkuman satu kalimat.
12. Pindah scene lalu kembali; rangkuman harus tetap tersimpan.
13. Continue; lokasi NPC dan dialog harus mengikuti Story Stage.
14. New Game; seluruh status kembali dari awal.

Menu klik kanan komponen yang tersedia untuk testing:

```text
StoryProgressManager
├── Debug Story Stage
└── Reset Story Stage untuk Testing

StoryCutsceneDirector
├── Play Cutscene
└── Reset Cutscene untuk Testing

ProgressiveNPCDialogue
└── Reset Semua Dialog NPC Ini

StoryNPCActor
├── Show NPC
├── Hide NPC
└── Debug Kondisi Visual NPC
```

## 16. Jika cutscene berjalan tetapi sprite NPC tidak muncul

Periksa secara berurutan:

1. `FemaleFriend_Root` dan seluruh parent-nya harus dicentang aktif di
   Hierarchy. Jangan menyembunyikan NPC dengan mematikan root.
2. `Visual Root` pada `StoryNPCActor` harus berisi child `VisualRoot`, bukan
   `FemaleFriend_Root`.
3. `Sprite Renderer` harus mengarah ke SpriteRenderer perempuan dan kolom
   `Sprite` pada komponen tersebut tidak boleh `None`.
4. Pada `StoryCutsceneDirector`, isi `Female Friend` dengan
   `FemaleFriend_Root` yang berada di scene tersebut.
5. Pada Step pertama perempuan, pilih:

```text
Actor      : Female Friend
Visibility : Show
```

6. Pastikan Sorting Layer dan Order in Layer sprite tidak berada di belakang
   lantai atau dinding.
7. Pastikan posisi Y NPC sesuai lantai dan Scale tidak bernilai 0.

Untuk melihat penyebabnya, klik tiga titik komponen `StoryNPCActor`, lalu pilih
`Debug Kondisi Visual NPC`. Hasil yang benar:

```text
RootActiveHierarchy=True
VisualActive=True
SpriteEnabled=True
SpriteAssigned=True
AnimatorEnabled=True
IsVisible=True
```

## 17. Mengganti cutscene awal Room 1 dengan script gabungan

`StoryCutsceneDirector` sudah mendukung cutscene MC saja maupun cutscene dengan
dua NPC. Karena itu, `SimplePersistentPlayerCutscene` lama tidak perlu dipakai.

Pada Room 1:

1. Pilih controller cutscene lama.
2. Hapus atau nonaktifkan `SimplePersistentPlayerCutscene`.
3. Tambahkan `StoryCutsceneDirector`.
4. Isi pengaturan berikut:

```text
Cutscene Id                   : Room1_FirstArrival
Play Automatically On Start  : ON
Play Only Once Per New Game   : ON
Play At Or After Story Stage  : 0
Do Not Play At Or After Stage : 1

Female Friend : None
Male Friend   : None

Set Story Stage When Finished: OFF
```

Stage tetap 0 setelah cutscene Room 1. Stage baru menjadi 1 melalui cutscene
pertama ketika MC masuk Room 2.

Contoh Steps Room 1:

```text
Element 0 — MC bangun
Actor             : MC
Visibility        : No Change
Destination Point : None
Run               : OFF
Speaker           : MC
Dialogue          : Di mana aku...? Tadi aku sedang menghadapi naga.

Element 1 — memeriksa pintu
Actor             : MC
Visibility        : No Change
Destination Point : Point_Door
Run               : OFF
Speaker           : MC
Dialogue          : Pintunya terkunci. Aku harus memeriksa ruangan ini.

Element 2 — menuju buku
Actor             : MC
Visibility        : No Change
Destination Point : Point_Book
Run               : ON atau OFF
Speaker           : MC
Dialogue          : Buku itu... sebelumnya tidak ada di sana.
```

Masukkan collider buku ke `Colliders Enabled After Cutscene`. Buku baru dapat
diinteraksikan setelah cutscene Room 1 selesai. Kamera baru tetap tidak
diperlukan karena kamera persistent mengikuti MC.
