# Penempatan titik cutscene otomatis

Buka **Tools > Cutscene > Penataan Titik Otomatis**, atau klik **Atur Titik Otomatis / Klik Lantai** pada Inspector StoryCutsceneDirector/Cutscene Builder.

## Susunan awal otomatis

1. Bangun cutscene dari JSON seperti biasa.
2. Tempatkan aktor yang sudah ada pada posisi awal adegan: misalnya Mara dekat pintu rumah, Wren di sisi bengkel, dan MC dekat pintu keluar. Jika MC baru muncul saat Play, gunakan SceneSpawnPoint untuk posisi kedatangannya. Jangan membuat duplikat MC.
3. Pilih **Pilih pusat dengan klik lantai**, lalu klik tempat mereka berkumpul di Scene view. Lantai harus mempunyai collider dan masuk Ground Layers. Mode ini dapat digunakan sebelum bake NavMesh.
4. Atur Jarak Antaraktor dan Putar Susunan.
5. Untuk titik yang sudah dibuat builder, centang **Susun ulang titik yang sudah ada** jika memang ingin mengganti posisinya. Jika OFF, titik lama dipertahankan; tool hanya melengkapi titik yang belum ada.
6. Klik **1. Buat Preview Susunan Otomatis**. Lingkaran di Scene view menunjukkan usulan titik. Hijau berarti ada permukaan NavMesh; kuning berarti hanya menemukan collider lantai. Warna hijau belum menjamin ada jalur yang tersambung dari asal ke tujuan.
7. Klik **2. Terapkan Preview (bisa Undo)** jika susunannya sesuai. Ctrl+Z membatalkan satu penerapan. Simpan scene setelah selesai.

Aktor mulai dari posisi saat cutscene dipanggil. Tool tidak lagi membuat Entry / Actor Starts. Tujuan gerak membentuk kelompok di sekitar pusat adegan, berdasarkan urutan aktor muncul di steps. Semua tujuan untuk satu aktor memakai tempat kelompok yang sama. Adegan keluar rumah, pindah tempat, atau berjalan menjauh tetap perlu disesuaikan dengan mode klik per step.

Tool hanya menyusun tujuan yang sudah ada, atau gerakan yang mempunyai `point` pada naskah JSON bawaan dengan ID cutscene yang sesuai. Step dialog tanpa gerakan tidak diberi tujuan tambahan. Untuk naskah custom, gunakan klik tujuan bila belum memiliki titik tujuan. Dialog, kamera, audio, event, arah hadap, serta Route Points yang sudah diatur tetap dipertahankan.

## Koreksi satu titik dengan klik lantai

1. Isi Nomor step. Nama step muncul di bawahnya.
2. Klik **Klik tujuan di lantai**, kemudian klik tempat aktor berhenti di Scene view. Referensi Destination Point langsung terisi.
3. **Klik titik lewat** menambahkan Route Points berurutan. Klik beberapa titik bila diperlukan, lalu tekan Escape.
4. Alt tetap dapat digunakan untuk navigasi kamera Scene view. Escape membatalkan mode klik.

Klik lantai menggunakan collider dan Ground Layers milik aktor. Bila tidak muncul lingkaran cyan, periksa collider/layer, pastikan sedang di Scene view, dan klik bagian lantai dengan permukaan atas yang bisa dipijak.

## Ambil pose aktor yang sudah ditata

Jika lebih nyaman menata karakternya langsung di Edit Mode:

- Geser aktor sementara ke lokasi akhir.
- **Tujuan = posisi aktor** menyimpan tujuan untuk step yang dipilih.
- Kembalikan aktor ke posisi awal sebelum menyimpan scene; waypoint tujuannya tetap di tempat akhir.

Preview tidak memindahkan karakter. Penerapan hanya mengatur waypoint; referensi Transform di luar hierarki cutscene disalin menjadi waypoint lokal agar objek map/aktor tidak ikut digeser.

## Contoh N1_01_LeaveHouse

Setelah preview otomatis, rapikan step yang penting:

- Step 1: klik tujuan di depan rumah untuk MC.
- Step 4: tempatkan NPC Mara atau Day Spot miliknya dekat pintu; klik tujuan Mara di ambang pintu.
- Step 15: tempatkan Wren di bengkel; klik tujuan di samping MC.
- Step 22: klik tujuan Wren ke jalan alun-alun karena adegan ini membutuhkan tempat yang berbeda dari posisi percakapan.

Mode bawaan sekarang **tanpa NavMesh**. Gunakan **Pakai NPC di Tempatnya (Tanpa NavMesh)** pada director/tool titik: referensi NPC dihubungkan; aktor memakai posisi saat cutscene dimulai. Isi tujuan hanya untuk gerakan yang diperlukan. Tambahkan titik lewat di tikungan; karakter tidak mencari rute sendiri. Pastikan setiap ruas mempunyai lantai dan tidak menabrak bangunan. NavMesh tetap opsional bila diaktifkan dan di-bake secara sengaja.

Kompilasi editor/runtime diperiksa; interaksi klik dan preview perlu dicoba di Unity Scene view.


Panduan urutan lengkap: [Night 1](README_NIGHT1_SETUP.md).


Jika desa sudah mempunyai TownPathNetwork, NPC dengan **Use Shared Village Paths** aktif memakai jalan bersama untuk mencapai Destination. Route Points cukup diisi untuk tempat yang wajib dilewati. Lihat [jalur desa](../Town/README_JALUR_DESA.md) untuk Attach Distance dan Exit Distance. Gerakan MC tetap mengikuti pengaturan MC sendiri.
# Teleport kedatangan NPC (opsional)

Pada jendela **Atur Titik Otomatis / Klik Lantai**, pilih nomor step kedatangan NPC, klik **Klik Titik Teleport Kedatangan NPC**, lalu klik lantai di dekat adegan. Field **Arrival Teleport Point** terisi otomatis; **Destination Point** tetap menjadi tujuan jalan setelah teleport. Kosongkan Arrival Teleport Point jika ingin NPC berjalan dari posisi awal. Pakai **Visibility = Show** jika sebelumnya NPC disembunyikan.

Teleport hanya memindahkan NPC saat step dimulai. Tempat harian dan area patroli tetap menjadi tujuan pulang. Pilih tempat di luar pandangan kamera jika ingin teleport tidak terlihat. Simpan scene di luar Play Mode.

