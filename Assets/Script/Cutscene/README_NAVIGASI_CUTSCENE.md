# Navigasi dan lantai saat cutscene

**Mode saat ini:** gerakan waypoint tanpa NavMesh menjadi bawaan. Tombol **Pakai NPC di Tempatnya (Tanpa NavMesh)** menggunakan aktor yang sudah ada, tanpa memindahkan ke Actor Starts. Bagian bake di bawah hanya untuk mode NavMesh opsional. Dalam mode waypoint, lantai tetap diperiksa dan ruas yang terhalang menghentikan gerakan; tambahkan titik lewat untuk mengitari penghalang.

Jika Use Navigation diaktifkan, MC dan StoryNPCActor mencari jalan dengan NavMesh. Mereka mengikuti lantai/tangga, bukan mempertahankan Y awal atau terbang lurus menuju tinggi waypoint. Perubahan berlaku untuk StoryCutsceneDirector; sistem patroli TownNPC dan jejak party di luar cutscene tetap memakai sistem masing-masing.

## Persiapan setiap scene lokasi

1. Di luar Play Mode, buka scene kota/dungeon yang memuat cutscene.
2. Buka Tools > Cutscene > Navigasi Cutscene, atau tombol Siapkan / Bake Navigasi Cutscene di Inspector director.
3. Layer geometri bake harus mencakup lantai, tangga, dinding, bangunan, dan benda yang menghalangi jalan. Layer lantai karakter sebaiknya hanya mencakup collider lantai dan tangga. Bawaan Everything boleh untuk pemeriksaan awal, tetapi hindari atap sebagai lantai jika waypoint berada di atas bangunan.
4. Klik 1. Siapkan Navigasi Scene. Tool menambahkan NavMeshSurface bila belum ada, memakai collider fisik, dan mengecualikan karakter dari bake. Tidak mengubah mesh atau material map. Surface bawaan memakai tipe Humanoid (ID 0). Pastikan tipe agent pada semua aktor sama, termasuk StoryNPCActor dalam prefab Female/Male untuk party perjalanan bila memakai tipe lain.
5. Klik 2. Bake Jalur Berjalan. Tunggu bake Unity selesai, lalu simpan scene. Data jalur disimpan oleh tool AI Navigation Unity. Jalur biru harus menyambung dari asal ke tujuan. Bake perlu diulang setelah collider/layout berubah atau menambahkan NPC baru yang perlu dikecualikan melalui langkah 4.
6. Klik 3. Periksa Titik Cutscene. Baca Console untuk titik yang tidak menemukan permukaan. Pemeriksaan ini memeriksa posisi masing-masing titik, bukan menjamin koneksi setiap pasang titik.
7. Reset cutscene untuk testing lalu Play.

Tanpa NavMesh atau bila rutenya terputus, gerak dihentikan, kontrol dikembalikan, dan cutscene tidak ditandai selesai. Event kedatangan pada step yang gagal tidak dijalankan. Console menyebutkan penyebabnya. Dialog/event dari step sebelumnya yang sudah dijalankan tidak dibatalkan.

## Contoh Mara

- NPC Mara / Day Spot hari pertama: tempatkan di lantai dekat pintu yang terhubung ke area luar. Jangan menaruhnya di dalam mesh dinding atau ruangan yang tidak mempunyai collider lantai.
- Points / 04_Mara_AmbangPintu: tempat Mara berhenti untuk berbicara.
- Entry tidak dipakai lagi; Mara mulai dari posisinya saat itu.
- Route Points boleh kosong; jalur dicari otomatis. Isilah jika Mara harus melewati tempat tertentu sebelum tujuan. Setiap ruas antarwaypoint tetap memakai pencarian jalan.
- Tidak perlu menambah NavMeshAgent pada prefab. Gerak memakai query NavMesh dan animasi karakter yang sudah ada.

## Tangga dan ketinggian

- Lantai dan tangga harus memiliki collider, masuk layer geometri bake, dan menghasilkan NavMesh yang menyambung.
- Anak tangga melebihi Step Offset CharacterController dapat membuat MC tertahan. Bila diperlukan, tambahkan collider ramp yang mengikuti permukaan tangga, lalu bake ulang. Jangan menutup seluruh jalur dengan collider kotak setinggi tangga.
- Tinggi waypoint diproyeksikan ke lantai di bawahnya. Untuk kota bertingkat, tetap letakkan titik dekat lantai tingkat yang dimaksud; sistem tidak bisa menebak tingkat yang ingin dipilih dari titik yang berada di atap.
- Pengaturan Keep Current Y lama tidak lagi mengunci ketinggian saat cutscene.
- Auto Controller Foot Offset aktif secara bawaan: tinggi kaki dihitung dari center, height, dan skala CharacterController. Biarkan Foot Offset = 0 kecuali memang perlu koreksi tambahan. Untuk NPC tanpa CharacterController, Auto Sprite Foot Offset menghitung jarak root ke kaki dari sprite, termasuk pivot tengah dan skala. Foot Offset tetap menjadi koreksi tambahan. Waypoint ditempatkan pada lantai, bukan di tengah badan.
- Pengecekan lantai memakai titik tengah dan beberapa titik di sekitar kaki untuk menghindari salah deteksi pada tepi tangga/celah collider kecil. MC tanpa NavMesh memakai gravitasi dan Step Offset CharacterController yang sama dengan gerak normal. Celah besar atau lantai yang tidak mempunyai collider tetap menghentikan gerakan.
- Sample Radius hanya untuk mencari permukaan dekat titik. Jangan memperbesarnya untuk menutupi jalur yang terputus atau lantai salah tingkat.
- Jika perjalanan jauh, sesuaikan Maximum Move Duration pada aktor/MC (bawaan lama 15 detik).

## Penghalang

Bangunan/dinding statis dibaca saat bake. Untuk pintu atau benda yang berpindah saat bermain, pasang NavMeshObstacle dan aktifkan Carving agar NavMesh ikut berubah. Benda tanpa Carving tidak otomatis masuk perhitungan rute setelah bake. Jalur diperiksa ulang secara berkala. Pencarian jalan gagal jika tidak ada alternatif yang terhubung. Sistem ini untuk berjalan; tidak menyediakan animasi lompat atau traversal NavMeshLink.

## Pemeriksaan di Play Mode

- Letakkan tujuan di balik sudut tembok: karakter memutar melalui jalan terbuka.
- Letakkan waypoint sedikit di atas lantai: kaki tetap berada di permukaan lantai.
- Coba naik dan turun tangga, serta lantai berbeda yang terhubung melalui tangga.
- Coba tujuan pada lantai terpisah tanpa akses: cutscene berhenti tanpa memberi event hadiah atau menyimpan status selesai.
- Coba skip dan ulangi cutscene: posisi akhir berada di lantai, kontrol kembali, event yang sudah dijalankan tidak diulang pada skip.
- Buka/tutup pintu dengan obstacle carving: jalur diperbarui atau cutscene berhenti jika semua akses tertutup.

Kompilasi runtime dan editor diperiksa. Bake map dan pengujian Play Mode belum dijalankan pada sesi perubahan ini.
