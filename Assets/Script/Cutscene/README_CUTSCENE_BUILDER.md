# Cutscene Builder

Tool untuk membangun cutscene satu per satu di scene yang sedang terbuka.
Naskah dibaca dari `Assets/Story/NoctisAlba_Cutscenes.json` (45 cutscene).

## Cara pakai

1. Buka scene tujuan, misalnya Village Day untuk adegan keluar rumah pada Malam I.
2. Buka menu **Tools > Cutscene > Cutscene Builder**.
3. Buka malam yang diinginkan, lalu klik **Bangun di Scene Ini** pada satu
   cutscene. Cutscene lain dibangun terpisah, kapan pun dibutuhkan.
4. Tool membuat:
   - `Cutscene_<id>` berisi `StoryCutsceneDirector` yang sudah terisi
     cutsceneId, seluruh dialog, arah hadap, dan story stage akhir.
   - `Points` berisi satu titik `CutsceneWaypoint` untuk tiap step yang
     memerlukan perpindahan, sudah tersambung ke `Destination Point`.
   - Referensi kotak dialog dan NPC teman diisi otomatis bila ditemukan
     di scene.
5. Geser titik-titik itu di Scene view. Gizmo menampilkan nomor step,
   keterangan, warna aktor (MC kuning, Wren merah muda, Corin biru), dan
   panah arah hadap.
6. Isi sendiri yang perlu aset: `Sfx On Step` dan `On Step Reached` pada
   step yang namanya diberi tanda `[SFX: ...]` dan `[EVENT: ...]`.

## Tombol lain

- **Perbarui Dialog**: menyamakan teks dengan JSON tanpa menghapus titik
  dan SFX yang sudah dipasang.
- **Sinkronkan Waypoint**: menyalin arah hadap, lari, dan aktor dari
  waypoint ke step, supaya bisa diatur langsung dari Scene view.

## Field baru pada step

- `Sfx On Step`, `Sfx Volume`, `Sfx At Actor Position`: SFX berbunyi
  setelah aktor sampai dan sebelum dialog muncul.
- `On Step Reached`: UnityEvent untuk membuka pintu, menyalakan lampu,
  memberi item, dan sejenisnya. Mulai minigame melalui On Cutscene Finished agar kontrol tidak bertabrakan.
- `Wait Before Step`: jeda sebelum step dijalankan.

Urutan tiap step: jeda awal, visibility, gerak ke titik, arah hadap,
trigger animasi, SFX, event, dialog, jeda akhir.

## Kamera empat sisi

`OctopathCamera` sekarang punya empat sisi yang mengelilingi karakter:
Front, Right, Back, Left. Front adalah sudut yang sudah diatur di scene,
sisanya berputar kelipatan 90 derajat.

- Pemain memutar dengan **Q** dan **E** (bisa diganti di Inspector, atau
  dimatikan lewat `Allow Player Rotation`).
- Kontrol ikut berputar. Tekan atas selalu berarti menjauh dari kamera.
- Arah sprite dihitung dalam ruang layar, jadi animasi hadap tetap benar
  di semua sisi, termasuk saat cutscene berjalan.
- Putaran dikunci selama cutscene berlangsung.
- Pasang `CameraFacingBillboard` pada sprite supaya tidak terlihat dari
  samping saat kamera berputar. Menu **Tools > Camera > Pasang Billboard
  ke Sprite di Scene Ini** memasangnya sekaligus.

## Kamera di dalam cutscene

Tiap step punya field kamera:

- `Camera Focus`: objek yang disorot kamera, misalnya NPC, pintu, atau
  penanda kosong di `CameraFocus`. Kosong berarti kamera tidak berpindah.
- `Return Camera To Player`: kembali menyorot MC.
- `Camera Side`: ganti sisi sudut pandang pada step itu. Keep berarti
  tidak diubah.
- `Camera Instant`: pindah langsung tanpa geser halus.
- `Wait For Camera Seconds`: jeda supaya gerak kameranya sempat terlihat
  sebelum dialog muncul.

Setelah cutscene selesai, kamera otomatis kembali menyorot MC dan kembali
ke sisi semula. Matikan lewat `Restore Camera After Cutscene` bila ingin
sisi barunya dipertahankan.

Di JSON, field yang dipakai adalah `camera`, `cameraBack`, `side`, dan
`cameraWait`. Tool membuat penanda fokusnya di child `CameraFocus`.

## Catatan

- MC, Wren, Corin, dan NPC kota dapat bergerak. NPC kota memakai slot `SceneNPC`, NPC ID yang cocok, atau Actor Override. Entry tidak diperlukan; aktor mulai dari posisi saat itu.
- Naskah JSON boleh diedit langsung. Tambah cutscene baru di sana, lalu
  klik Muat Ulang di jendela tool.


Panduan pemasangan lengkap: [Night 1](README_NIGHT1_SETUP.md).
