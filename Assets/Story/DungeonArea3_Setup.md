# Dungeon 3.1 — Ruang Basah

Scene: `Assets/Scenes/Dungeon 3.1.unity`.

Map memakai layout `basah`, skala 1,5 (7,5 meter per unit layout), dengan lorong selebar 5 meter. Kolam Katup berukuran 30 × 22,5 meter.

## Rute

Dungeon 2.1 ↔ X1 (tangga masuk) → B1 (Tangga Basah) → B2 (Kolam Katup) → B3 (Lorong Tetes) → B4 (Atap Bolong) → X2 (tangga menuju Rak Windhaven).

Cabang dari B2 menuju D1 (Ruang Banjir); cabang dari B4 menuju D2 (Ruang Pompa). X2 sudah terhubung pulang-pergi ke Dungeon 4.1 melalui `Area4_Connection`. Spawn pulang berada di depan kaki tangga, di luar trigger portal.

## Sudah aktif

- Delapan ruang dan tujuh lorong dengan prefab POLYGON Dungeon, collider lantai/dinding/dekor serta pondasi penutup celah.
- Empat kolam berbingkai batu, roda katup dan pipa, arsip lembap, papan titian, atap runtuh, akar dan lumut.
- Air beriak memakai material URP khusus pada mesh air dari kit. Tetesan air dan kabut tipis memakai varian VFX kit; cahaya dingin dipadukan obor hangat.
- Portal pulang-pergi Dungeon 2.1 ↔ Dungeon 3.1, fade 0,65 detik dan spawn di luar trigger.
- Rig pemain untuk Play langsung dari scene. Scene terdaftar dalam Build Settings.

## Batas tahap map

Air adalah genangan visual di atas lantai yang bisa dilalui; belum ada mekanik tenggelam atau menguras air. Jalur tengah tetap terbuka untuk eksplorasi. Gerbang katup diparkir terangkat.

Urutan katup II–I–III, cutscene N4_05_WetRoom, tiga encounter Snowolf, Wind Shield, surat/minyak, dan Kunci Rak Selatan masih berupa dekor atau marker/titik penempatan. Katup belum interaktif, reward belum diberikan, dan pintu Rak Selatan di Area 2 belum dibuka oleh item. Papan titian belum memiliki mekanik radius lentera/reset posisi.

## Edit dan bangun ulang

Dekor tiap ruang berada di `Dungeon_Area_basah/Room_<ID>_<nama>/Decor`. Titik cerita/portal berada di `Gameplay`; koneksi di scene sebelumnya berada di `Room_X1_.../Area3_Connection`.

Menu **Tools → Expedition → Dungeon → Bangun Area 3 (Ruang Basah)** membangun ulang root `Dungeon_Area_basah`; backup dahulu jika root sudah diedit manual. Perubahan manual Area 2 dipertahankan, kecuali pembaruan objek khusus `Area3_Connection`.

Preview dan laporan pemeriksaan tersedia di `Artifacts/DungeonArea3/`. Pemeriksaan editor mencakup delapan ruang, tujuh lorong, material, script, kaki dinding, target portal, spawn, jalur kapsul 0,56 meter, serta regresi koneksi/jalan pintas Area 2. Ini bukan playthrough quest lengkap.
