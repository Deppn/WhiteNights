# Dungeon 5.1 — Ruang Bakar, Lorong Sempit, dan Ujung

Scene: `Assets/Scenes/Dungeon 5.1.unity`.

## Status

12 Oktober 2026: scene berhasil dibuat melalui editor Unity aktif, setelah Area 4 dibuat sebagai penghubung. Sebelas ruang dan sepuluh lorong tersimpan bersama dekor/VFX, collider, rig pemain dan portal pulang ke Area 4. Scene terdaftar dalam Build Settings. Pemeriksaan ruangan, material, script, kaki dinding, portal, spawn dan jalur kapsul 0,56 meter lolos; Area 4 juga lolos pemeriksaan ulang sesudah koneksi Area 5 terpasang.

Log berhasil: `Artifacts/DungeonArea5/build-editor-success.log`. Laporan validasi: `Artifacts/DungeonArea5/validation.txt`. Preview Ruang Bakar dan Ujung telah diperiksa. Log batch lama tetap disimpan sebagai riwayat kegagalan; build terbaru berhasil melalui editor tanpa mengubah pengaturan keamanan Windows.

## Layout

Layout `ujung`, skala 1,5 (7,5 meter per unit). Sebelas ruang, sepuluh lorong. Ruang Bakar 37,5 × 30 meter, arena Ujung 37,5 × 37,5 meter; ruas lorong kecil 11,25 × 7,5 meter dengan koridor penghubung selebar 5 meter.

Rute utama: Dungeon 4.1 ↔ X3 → F1 (Ruang Bakar) → L1 → L2 → L3 (Simpang Angin) → L4 → L5 (Rakit Lentera) → U (Ujung).

Cabang utara L3 → L6 (Ceruk Sumbu). Cabang selatan L4 → L7 → L8 (Ceruk Surat). Ujung adalah akhir dungeon; tidak disiapkan portal ke Area 6.

## Dekor dan VFX yang tersedia

- Tiga tungku POLYGON Dungeon, tudung ventilasi, gerobak, meja sortir, bara/api, asap dan pencahayaan hangat di Ruang Bakar. Pintu masuk dan lantai tengah disisakan untuk pemain/encounter.
- Rak arsip di tepi lorong, pecahan kayu, jejak surat dan partikel kertas bergerak ke utara dari Simpang Angin menuju Ceruk Sumbu.
- Ceruk Sumbu dengan meja/peti perbekalan; Ceruk Surat dengan meja surat/peti; meja rakit lentera sebelum arena akhir.
- Sarang Ujung dibentuk oleh rak miring/roboh dan reruntuhan di tepi, kristal, debu bercahaya dan cahaya dingin. Tengah arena tetap lapang.
- Collider lantai/dinding/dekor, pondasi penutup celah, material URP, rig pemain, Build Settings, portal pulang-pergi Area 4 ↔ 5, fade 0,65 detik dan spawn di luar trigger.

## Batas tahap map

Encounter Monarch/Snowolf/Dream Dragon, cutscene N6_03_Furnace/N6_04_Nest/N6_05_Letters, Wick Set, minyak/surat, perakitan Full Lantern, skill unlock, tiga fase bos dan Falling Shelves belum terhubung ke gameplay. Semua berupa marker/titik penempatan. Gerbang diparkir terangkat untuk eksplorasi.

Partikel arah angin bersifat visual; tidak memeriksa kepemilikan Wick Set. Lorong terasa lebih rapat dibanding dua arena, tetapi belum memaksa party berjalan satu-satu atau mengubah kamera otomatis. Titik `Point_NarrowPassageCamera` disediakan untuk integrasi tersebut.

## Membangun ulang

Menu **Tools → Expedition → Dungeon → Bangun Area 5 (Ruang Bakar dan Ujung)**, atau entry point `DungeonBuilder.BuildArea5AndCapture`.

Jika scene Area 4 belum ada, prosedur membuat Area 4 dengan builder yang sudah disiapkan sebelumnya, menyambungkannya ke Area 3, lalu membangun Area 5. Jika Area 4 sudah ada, dekor Area 4 tidak dibangun ulang; hanya sambungan khusus `Area5_Connection` dan marker terkait yang diperbarui. Sambungan mengikuti posisi/rotasi tangga yang sudah ada.

Membangun ulang Area 5 mengganti root `Dungeon_Area_ujung`; backup dahulu bila root telah diedit manual. Dekor ada di `Room_<ID>_<nama>/Decor`, titik cerita dan portal di `Gameplay`.

Validasi yang sudah lolos: sebelas ruang/sepuluh lorong, material, script hilang, kaki dinding, spawn dan portal, jalur kapsul 0,56 meter, serta pemeriksaan Area 4 setelah koneksi baru dipasang. Preview tersimpan di `Artifacts/DungeonArea5/`. Pemeriksaan editor ini bukan playthrough quest lengkap.
