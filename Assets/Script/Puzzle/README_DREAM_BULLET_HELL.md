# Dream Bullet Hell — Satu Level

Minigame ini menggunakan arena kotak dan gerakan menghindar seperti game RPG bullet-dodge, dengan pola proyektil padat seperti bullet-hell. Nama, karakter, pola, sprite, dan suara harus menggunakan aset original.

## Gameplay

```text
Durasi level : 45 detik
Nyawa        : 3
Pola         : 4
Gerakan      : WASD atau Arrow
Mode fokus   : tahan Shift
Tujuan       : bertahan sampai timer habis
```

Empat pola otomatis:

1. `Hujan Embun`: proyektil turun acak dari atas.
2. `Kipas Pemburu`: lima proyektil diarahkan ke posisi pemain.
3. `Lingkaran Rune`: proyektil menyebar melingkar dari sumber sihir.
4. `Dinding Cahaya`: barisan proyektil dengan celah, diselingi kipas pemburu.

Jika seluruh nyawa habis, level diulang tanpa mengambil item pemulai lagi.

## Struktur Canvas

Gunakan Canvas Scaler:

```text
UI Scale Mode        : Scale With Screen Size
Reference Resolution : 1920 × 1080
Match                : 0.5
```

Struktur:

```text
Canvas
└── Dream Bullet Hell Panel (UI Panel + CanvasGroup)
    └── Dream Bullet Hell Window (UI Image)
        ├── Title Text (TMP)
        ├── Phase Text (TMP)
        ├── Lives Text (TMP)
        ├── Timer Text (TMP)
        ├── Timer Slider (UI Slider)
        ├── Arena (UI Image + RectMask2D)
        │   ├── Spell Emitter (UI Image)
        │   ├── Bullet Parent (Empty RectTransform)
        │   └── Player Icon (UI Image)
        ├── Feedback Text (TMP)
        ├── Focus Text (TMP)
        └── Countdown Text (TMP)
```

## Posisi UI

| Object | X | Y | Width | Height |
|---|---:|---:|---:|---:|
| Dream Bullet Hell Window | 0 | 0 | 1450 | 920 |
| Title Text | 0 | 410 | 700 | 60 |
| Phase Text | 0 | 350 | 650 | 45 |
| Lives Text | -470 | 350 | 300 | 45 |
| Timer Text | 470 | 350 | 300 | 45 |
| Timer Slider | 0 | 305 | 900 | 24 |
| Arena | 0 | -30 | 1050 | 620 |
| Spell Emitter | 0 | 245 | 70 | 70 |
| Player Icon | 0 | -150 | 48 | 48 |
| Feedback Text | 0 | -380 | 1000 | 45 |
| Focus Text | 450 | -320 | 200 | 40 |
| Countdown Text | 0 | 0 | 500 | 200 |

## Membuat Panel

1. Klik kanan Canvas.
2. Pilih `UI > Panel`.
3. Nama: `Dream Bullet Hell Panel`.
4. Gunakan anchor stretch penuh dan nilai Left/Right/Top/Bottom `0`.
5. Tambahkan `Canvas Group`.
6. Buat child `UI > Image`, nama `Dream Bullet Hell Window`, ukuran `1450 × 920`.

## Membuat Arena

1. Klik kanan `Dream Bullet Hell Window`.
2. Pilih `UI > Image`.
3. Nama: `Arena`.
4. Atur ukuran `1050 × 620`, posisi `X 0`, `Y -30`.
5. Anchor dan Pivot harus tengah (`0.5`, `0.5`).
6. Tambahkan `Rect Mask 2D` agar peluru tidak terlihat di luar kotak.
7. Gunakan warna background sangat gelap.

## Membuat Bullet Parent

1. Klik kanan Arena.
2. Pilih `Create Empty`.
3. Nama: `Bullet Parent`.
4. Pada RectTransform pilih preset stretch penuh sambil menahan Alt.
5. Atur Left, Right, Top, dan Bottom menjadi `0`.

Bullet Parent tidak memakai Image, Text, Layout Group, Collider, atau script.

## Membuat Player Icon

1. Klik kanan Arena.
2. Pilih `UI > Image`.
3. Nama: `Player Icon`.
4. Atur ukuran `48 × 48`.
5. Anchor dan Pivot harus tengah.
6. Pasang sprite original berupa rune, kristal, atau cahaya jiwa.
7. Matikan `Raycast Target`.

## Membuat Spell Emitter

1. Klik kanan Arena.
2. Pilih `UI > Image`.
3. Nama: `Spell Emitter`.
4. Atur ukuran `70 × 70`, posisi `X 0`, `Y 245`.
5. Gunakan sprite original berupa kristal atau lingkaran rune.
6. Matikan `Raycast Target`.

Spell Emitter hanya menjadi sumber visual dan titik awal pola kipas serta lingkaran.

## Membuat Bullet Prefab

1. Klik kanan Arena.
2. Pilih `UI > Image`.
3. Nama: `Dream Bullet Template`.
4. Atur ukuran `22 × 22`.
5. Gunakan sprite lingkaran putih atau kristal putih.
6. Pada Image, gunakan `Material: None` dan matikan `Raycast Target`.
7. Tarik object ini ke `Assets/Prefabs/UI`.
8. Namakan prefab `DreamBullet`.
9. Hapus template dari Hierarchy.

Sprite harus putih agar script dapat memberi warna biru, merah, ungu, dan emas.

## Membuat HUD

Buat menggunakan `UI > Text - TextMeshPro`:

```text
Title Text    : RITUAL HUJAN MIMPI
Phase Text    : POLA 1 / 4
Lives Text    : NYAWA 3
Timer Text    : WAKTU 45.0
Feedback Text : WASD bergerak — tahan SHIFT untuk fokus
Focus Text    : kosong
Countdown Text: 3
```

Buat `UI > Slider` untuk Timer Slider. Hapus Handle Slide Area jika pemain tidak boleh mengubah slider, lalu matikan Interactable.

## Object Interaksi Dunia

1. Klik kanan Hierarchy, pilih `Create Empty`.
2. Nama: `Dream_Bullet_Hell_Altar`.
3. Tambahkan `Box Collider`, lalu aktifkan `Is Trigger`.
4. Tambahkan `DreamBulletHellMinigame`.
5. Tambahkan `Audio Source` jika ingin memakai SFX.

## Menghubungkan Inspector

```text
Required Start Item  : item pemulai
Required Start Amount: 1
Consume Start Item   : aktif
Reward Item          : item hadiah
Reward Amount        : 1

Minigame Canvas Group: Dream Bullet Hell Panel
Arena                 : Arena
Bullet Parent         : Bullet Parent
Player Icon           : Player Icon
Spell Emitter         : Spell Emitter
Bullet Prefab         : DreamBullet prefab

Countdown Text        : Countdown Text
Phase Text            : Phase Text
Lives Text            : Lives Text
Timer Text            : Timer Text
Feedback Text         : Feedback Text
Focus Text            : Focus Text
Timer Slider          : Timer Slider

Interaction Trigger  : Box Collider altar
World Prompt Text     : Interaction Text persistent
```

## Nilai Rekomendasi

```text
Level Duration           : 45
Phase Two Start          : 10
Phase Three Start        : 21
Phase Four Start         : 33
Starting Lives           : 3
Countdown From           : 3
Failed Attempt Delay     : 2

Player Move Speed        : 470
Focus Speed Multiplier   : 0.45
Player Hit Radius        : 12
Player Invulnerability   : 1.15

Normal Bullet Size       : X 22, Y 22
Normal Bullet Hit Radius : 8
Slow Bullet Speed        : 235
Fast Bullet Speed        : 330
Radial Bullet Count      : 18
Wall Columns             : 11
```

## Checklist Pengujian

1. Dekati altar dan tekan E.
2. Pilih item pemulai lalu tekan Use.
3. Pastikan countdown muncul.
4. Pastikan WASD dan Arrow menggerakkan Player Icon ke empat arah.
5. Tahan Shift dan pastikan gerak melambat serta tulisan FOCUS tampil.
6. Pastikan pola berubah pada detik 10, 21, dan 33.
7. Pastikan terkena proyektil mengurangi satu nyawa.
8. Pastikan proyektil dibersihkan sesaat setelah terkena serangan.
9. Habiskan seluruh nyawa dan pastikan level mengulang tanpa mengambil item lagi.
10. Bertahan 45 detik dan pastikan popup serta hadiah tampil.
11. Pindah scene lalu kembali; altar yang selesai harus tetap nonaktif.
12. Jalankan New Game dan pastikan status minigame kembali belum selesai.

## Catatan

- Semua gameplay menggunakan UI; tidak membutuhkan Rigidbody atau Collider 2D.
- Bullet Parent dan Player Icon harus berada di Arena yang sama dengan anchor tengah.
- Jangan memasang Layout Group pada Bullet Parent.
- Jangan memakai sprite, musik, nama karakter, atau efek suara yang disalin dari game referensi.
