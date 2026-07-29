# Chant Typing Minigame — Satu Level

Typing test bertema mantra medieval-fantasy. Semua kalimat chant bawaan merupakan kalimat fiksi original, bukan bahasa Latin yang benar dan bukan kutipan dari karya lain.

## Gameplay

```text
Jumlah bait      : 8 dari 12 bait acak
Waktu            : 75 detik
Akurasi minimum  : 80%
Input            : keyboard melalui TMP Input Field
Tujuan           : selesaikan seluruh bait sebelum waktu habis
```

Huruf yang sudah benar berubah hijau, huruf berikutnya berwarna emas, dan sisa mantra berwarna putih. Input pemain berubah merah ketika terdapat kesalahan. Backspace dapat digunakan untuk memperbaiki teks.

## Kalimat Chanting Bawaan

```text
vara lumen, etra solis.
nox velaris, somna quies.
astra venari, caelum aperi.
ignis aeter, rune vigila.
luna serena, memoria redi.
umbra cadat, aurora mane.
elyra ventis, porta revela.
solis arcanum, vincula solve.
aether lumina, draconis dormi.
tempus velora, sigillum audi.
anima clara, tenebrae recede.
orbis astralis, somnium fini.
```

Kapitalisasi tidak dinilai, tetapi spasi dan tanda baca tetap harus benar.

## Struktur Canvas

```text
Canvas
└── Chant Typing Panel (UI Panel + CanvasGroup)
    └── Chant Typing Window (UI Image)
        ├── Title Text (TMP)
        ├── Progress Text (TMP)
        ├── Timer Text (TMP)
        ├── Accuracy Text (TMP)
        ├── WPM Text (TMP)
        ├── Timer Slider (UI Slider)
        ├── Chant Display (UI Image)
        │   └── Target Phrase Text (TMP)
        ├── Typing Input Field (TMP Input Field)
        ├── Feedback Text (TMP)
        └── Countdown Text (TMP)
```

Canvas Scaler:

```text
UI Scale Mode        : Scale With Screen Size
Reference Resolution : 1920 × 1080
Match                : 0.5
```

## Posisi UI

| Object | X | Y | Width | Height |
|---|---:|---:|---:|---:|
| Chant Typing Window | 0 | 0 | 1450 | 820 |
| Title Text | 0 | 350 | 700 | 60 |
| Progress Text | -450 | 285 | 300 | 45 |
| Accuracy Text | 0 | 285 | 340 | 45 |
| Timer Text | 450 | 285 | 300 | 45 |
| WPM Text | 0 | 235 | 250 | 40 |
| Timer Slider | 0 | 195 | 1000 | 24 |
| Chant Display | 0 | 65 | 1200 | 170 |
| Target Phrase Text | 0 | 0 | 1120 | 130 |
| Typing Input Field | 0 | -95 | 1100 | 90 |
| Feedback Text | 0 | -205 | 1000 | 50 |
| Countdown Text | 0 | 0 | 500 | 200 |

## Membuat Panel

1. Klik kanan Canvas.
2. Pilih `UI > Panel`.
3. Nama: `Chant Typing Panel`.
4. Gunakan anchor stretch penuh dengan Left, Right, Top, Bottom bernilai 0.
5. Tambahkan `Canvas Group`.
6. Buat child `UI > Image`, nama `Chant Typing Window`, ukuran `1450 × 820`.

## Membuat Chant Display

1. Klik kanan Chant Typing Window.
2. Pilih `UI > Image`.
3. Nama: `Chant Display`.
4. Atur ukuran `1200 × 170`, posisi `X 0`, `Y 65`.
5. Gunakan warna gelap dengan outline atau frame buku.
6. Klik kanan Chant Display, pilih `UI > Text - TextMeshPro`.
7. Nama: `Target Phrase Text`.
8. Gunakan anchor stretch penuh dan margin sekitar 40.
9. Aktifkan `Rich Text`.
10. Alignment `Center`, Font Size sekitar 38.

## Membuat TMP Input Field

1. Klik kanan Chant Typing Window.
2. Pilih `UI > TextMeshPro - Input Field` atau `UI > TMP Input Field`.
3. Nama: `Typing Input Field`.
4. Atur ukuran `1100 × 90`, posisi `X 0`, `Y -95`.
5. Pada komponen TMP Input Field atur:

```text
Content Type : Standard
Line Type    : Single Line
Character Limit: 80
Rich Text    : tidak aktif pada Text Area/Text
```

6. Ubah Placeholder menjadi `ketik mantra di sini...`.
7. Atur font input sekitar 34 dan Alignment Center.

Jangan memakai TMP Text biasa untuk Typing Input Field karena pemain harus dapat mengetik dan menggunakan Backspace.

## Membuat HUD

Buat dengan `UI > Text - TextMeshPro`:

```text
Title Text    : LITANI GERBANG MIMPI
Progress Text : BAIT 1 / 8
Timer Text    : WAKTU 75.0
Accuracy Text : AKURASI 100.0%
WPM Text      : WPM 0
Feedback Text : Ketik mantra persis seperti teks di atas.
Countdown Text: 3
```

Buat `UI > Slider` untuk Timer Slider. Matikan Interactable dan hapus Handle Slide Area jika tidak diperlukan.

## Membuat Object Dunia

1. Klik kanan Hierarchy, pilih `Create Empty`.
2. Nama: `Chant_Typing_Altar`.
3. Tambahkan Box Collider dan aktifkan Is Trigger.
4. Tambahkan `ChantTypingMinigame`.
5. Tambahkan Audio Source jika memakai suara ketikan dan suara berhasil.

## Menghubungkan Inspector

```text
Required Start Item  : item pemulai
Required Start Amount: 1
Consume Start Item   : aktif
Reward Item          : item hadiah
Reward Amount        : 1

Phrases Per Level    : 8
Level Time Limit     : 75
Minimum Accuracy     : 80
Countdown From       : 3

Minigame Canvas Group: Chant Typing Panel
Countdown Text       : Countdown Text
Progress Text        : Progress Text
Target Phrase Text   : Target Phrase Text
Typing Input Field   : Typing Input Field
Timer Text           : Timer Text
Accuracy Text        : Accuracy Text
WPM Text             : WPM Text
Feedback Text        : Feedback Text
Timer Slider         : Timer Slider

Interaction Trigger : Box Collider altar
World Prompt Text    : Interaction Text persistent
```

## Pengujian

1. Tambahkan item pemulai ke inventory.
2. Dekati altar, tekan E, pilih item, lalu tekan Use.
3. Pastikan countdown berjalan dan Input Field otomatis aktif.
4. Ketik satu karakter benar dan periksa huruf target berubah hijau.
5. Ketik karakter salah dan periksa input berubah merah.
6. Gunakan Backspace untuk memperbaiki kesalahan.
7. Selesaikan bait dan pastikan bait berikutnya muncul otomatis.
8. Biarkan timer habis dan pastikan level mengulang tanpa mengambil item lagi.
9. Selesaikan delapan bait dengan akurasi minimal 80%.
10. Pastikan hadiah, popup selesai, dan save progress berjalan.
11. Pindah scene lalu kembali; altar yang selesai harus tetap nonaktif.
12. Jalankan New Game dan pastikan minigame dapat dimainkan kembali.

## Catatan

- Pastikan scene memiliki EventSystem aktif.
- Jika keyboard tidak masuk ke Input Field, klik Typing Input Field saat Play untuk memeriksa fokusnya.
- Script mencoba mengaktifkan Input Field otomatis selama permainan.
- Jangan memasukkan PlayerWalk ke Disable While Playing karena dicari otomatis.
- Kalimat dapat diganti dari array `Chanting Phrases` di Inspector.
