# Dungeon 4.1 — Rak Windhaven

Scene: `Assets/Scenes/Dungeon 4.1.unity`.

## Status build

12 Oktober 2026: scene berhasil dibuat melalui editor Unity aktif. Sebelas ruang, sepuluh lorong, material URP, collider dan rig pemain tersimpan. Koneksi pulang-pergi dengan Area 3 dan Area 5 terpasang; scene terdaftar dalam Build Settings. Pemeriksaan editor untuk ruangan, material, script, kaki dinding, portal, spawn dan jalur kapsul 0,56 meter lolos. Preview Ruang Peta dan rak kosong Mill Lane telah diperiksa.

Hasil pemeriksaan terbaru: `Artifacts/DungeonArea4/validation.txt`. Log batch lama merekam kegagalan sebelum build berhasil melalui editor; lihat `Artifacts/DungeonArea5/build-editor-success.log` untuk hasil build kedua scene yang berhasil. Tidak ada pengaturan keamanan Windows yang diubah.

Layout `windhaven` memakai skala 1,5: satu unit layout = 7,5 meter dan lorong selebar 5 meter. Total sebelas ruang (sembilan ruang arsip dan dua ruang tangga), sepuluh lorong. Ruang terkecil pada rute utama 15 × 15 meter; Ruang Peta 22,5 × 22,5 meter.

## Rute

Dungeon 3.1 ↔ X2 → K1 (Lorong Masuk) → K2 (Simpang Sempit) → K3 (Papan Pudar) → K4 (Rak Mill Lane) → K5 (Rak Tinggi) → K6 (Ruang Peta) → X3 (tangga ke Ruang Bakar).

Cabang selatan dari K2 menuju K7 (Arsip Buku Besar), lalu K8 (Rak Tertahan). Cabang utara dari K4 menuju K9 (Jejak Kertas). X3 terhubung pulang-pergi ke Dungeon 5.1 melalui `Area5_Connection`.

## Sudah tersedia

- Scene siap dieksplorasi dengan rig pemain, collider lantai/dinding/dekor, pondasi penutup celah, material URP dan Build Settings.
- Portal pulang-pergi Dungeon 3.1 ↔ Dungeon 4.1 dengan fade 0,65 detik; spawn terpisah dari trigger.
- Rak arsip POLYGON Dungeon, meja sortir, peti, tangga rak, label kota, kertas berserakan, serta rak Mill Lane yang benar-benar kosong.
- Ruang Peta dengan papan sembilan fragmen diagram stasiun; Ruang Jejak Kertas dengan dua dekor cermin logam.
- Obor, lilin, chandelier, debu dan berkas cahaya. Jalur tengah disisakan untuk party/kamera.

## Batas tahap map

Hidden Clue Reveal, Picture Rearrange, Nomor Rak (1-4-3), dan Pantulan Cahaya belum dihubungkan ke interaksi/minigame. Dua gerbang diparkir terbuka agar seluruh map dapat dieksplorasi. Papan peta dan cermin merupakan dekor; cermin belum memantulkan scene atau mengarahkan sinar puzzle.

Cutscene N5_03_Map, empat encounter, Reflector Plate, Ledger Page, surat dan minyak masih berupa marker/titik penempatan. Marker tidak menjalankan battle, memberikan item, atau memajukan cerita.

## Edit dan bangun ulang

Root: `Dungeon_Area_windhaven`. Dekor berada di `Room_<ID>_<nama>/Decor`, titik cerita dan portal di `Gameplay`. Sambungan dari scene sebelumnya berada di `Room_X2_.../Area4_Connection`.

Menu **Tools → Expedition → Dungeon → Bangun Area 4 (Rak Windhaven)** mengganti root Area 4 saat dibangun ulang. Backup dahulu jika sudah melakukan edit manual. Scene Area 3 hanya diperbarui pada sambungan khusus Area 4 dan marker terkait; arah tangga mengikuti transform scene yang sudah ada.

Preview Unity dan laporan pemeriksaan berada di `Artifacts/DungeonArea4/`. Validasi memeriksa ruang/lorong, material, script, kaki dinding, portal dua arah, spawn, dan jalur kapsul berdiameter 0,56 meter. Validasi Area 3 dan Area 2 juga telah lolos. Ini pemeriksaan editor, bukan playthrough quest lengkap.
