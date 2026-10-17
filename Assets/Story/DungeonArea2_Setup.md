# Dungeon 2.1 — Simpang Rak

Scene: `Assets/Scenes/Dungeon 2.1.unity`.

Area 2 mengikuti layout `simpang` dalam `NoctisAlba_DungeonLayout.json`, dengan skala 1,5 seperti Area 1. Satu unit layout = 7,5 meter. Ruang Tengah berukuran 30 × 22,5 meter; lorong utama selebar 5 meter.

## Rute

Dungeon 1.2 → E0 (tangga masuk) → C (Ruang Tengah) → W1 (Longsoran Surat) → W2 (Rak Barat) → E1 (Ruang Jaga) → E2 (tempat Halm) → X1 (tangga lanjutan).

E1 terhubung kembali ke C lewat Ec (Lorong Timur). Rak penghalang dapat didorong dengan F dari timur, bergerak selama 1,2 detik, lalu menyimpan kondisi terbuka. LS (Rak Selatan) tetap berada di balik pintu terkunci.

## Sudah aktif

- Prefab POLYGON Dungeon, collider lantai/dinding/dekor, pondasi penutup celah, material URP.
- Rak arsip, papan arah, meja sortir, longsoran buku, ruang jaga, ceruk Halm, lampu api/lilin, debu, berkas cahaya.
- Rig pemain untuk memulai Play langsung dari scene.
- Portal pulang-pergi Dungeon 1.2 ↔ Dungeon 2.1, fade 0,65 detik, spawn di luar trigger portal.
- Jalan pintas timur satu arah, tersimpan dengan key `UnlockedDoor_Dungeon2_EastShelf` mengikuti pola penyimpanan pintu proyek.

## Tempat cerita yang disiapkan

Cutscene N3_03_Shelves dan N3_04_FindHalm, dua encounter, Shelf Label Match, Sorting Rush, Brass Lens, minyak dan surat masih berupa marker/titik penempatan. Tidak ada battle atau cutscene otomatis dari marker tersebut. Halm belum dipasang sebagai NPC.

Rak barat diparkir terbuka agar map bisa dieksplorasi; puzzle Shelf Label Match belum menggerakkannya. Gerbang Vault Key di Dungeon 1.2 mempertahankan pengaturan sebelumnya: portal ke Area 2 berada setelah gerbang itu. Pintu Rak Selatan juga belum dihubungkan ke item kunci dari Area 3.

X1 terhubung pulang-pergi ke Dungeon 3.1 / Ruang Basah melalui `Area3_Connection`. Titik pulang berada di depan kaki tangga dan di luar trigger portal.

## Membangun ulang dan pemeriksaan

Menu: **Tools → Expedition → Dungeon → Bangun Area 2 (Simpang Rak)**. Membangun ulang mengganti root `Dungeon_Area_simpang`; jangan gunakan pada root yang sudah diedit manual tanpa backup.

Preview Unity dan hasil pemeriksaan: `Artifacts/DungeonArea2/`. Pemeriksaan mengecek daftar ruang, material, script, kaki dinding, tujuan portal, spawn, arah buka rak, dan jalur kapsul berdiameter 0,56 meter sebelum/sesudah jalan pintas terbuka. Ini pemeriksaan geometri di editor; bukan playthrough quest lengkap.
