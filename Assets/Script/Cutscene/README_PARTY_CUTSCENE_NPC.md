# Party, Cutscene, dan Rute NPC

Wren dan Corin **tidak perlu dibuat ulang melalui NPC Builder** untuk menjadi pendamping. Gunakan prefab eksplorasi yang sudah ada: `Assets/Character/Char Prefab/Female.prefab` untuk Wren dan `Male.prefab` untuk Corin. Jangan memakai prefab dari folder Battle.

NPC Builder dipakai untuk karakter kota yang mempunyai dialog, quest, dan jadwal. Wren/Corin boleh mempunyai komponen tersebut ketika sedang berada di kota. Saat perjalanan dimulai, versi kota disembunyikan, sedangkan versi pendamping menggunakan visual dan Animator dari prefab yang sama. Ini dua representasi satu tokoh; jangan menaruh pendamping perjalanan tambahan secara manual di setiap scene.

## 1. Pasang party dan konfirmasi berangkat

1. Tunggu Unity selesai mengimpor skrip. Buka **Tools > Party > Party Builder**.
2. Periksa Wren / Female dan Corin / Male. Keduanya sudah mempunyai pilihan bawaan yang sesuai proyek.
3. Klik **1. Simpan Sistem Party**. Konfigurasi tersimpan sebagai `Assets/Resources/Story/TravelParty.prefab`; sistem tersedia juga ketika memulai Play langsung dari scene lain. Tombol ini menempatkan objek konfigurasi Party di scene yang sedang dibuka, bukan membuat ulang karakter.
4. Bila di kota sudah ada Female/Male atau NPC_Wren/NPC_Corin, klik **2. Hubungkan Wren / Corin di Scene**. Ini menambahkan `PartyTownActor` ke aktor yang sudah ada. Tidak ada prefab karakter yang diganti. Lakukan pada scene kota lain bila memiliki representasi mereka sendiri.
5. `Syarat cutscene selesai`: isi cutscene ajakan/penjelasan yang harus selesai sebelum keberangkatan diperbolehkan. Boleh kosong untuk pengujian.
6. `Cutscene setelah setuju`: isi adegan perjalanan yang berjalan setelah pemain memilih **Let's go**. Boleh kosong bila pemain berjalan sendiri menuju portal.
7. `Portal dungeon`: opsional. Jika dipilih, builder mengaktifkan `Require Travel Party` pada portal tersebut. Tanpa cutscene setelah setuju, tombol Let's go langsung memanggil portal. Jika cutscene juga dipilih, party menjalankan cutscene terlebih dahulu; hubungkan event `On Cutscene Finished` ke `ScenePortal.EnterFromEvent` bila ingin otomatis pindah scene sesudahnya.
8. Klik **3. Buat Titik Konfirmasi Berangkat**, lalu geser `PartyDeparture_Gerobak` ke gerobak/gapura. Atur `Interaction Radius` sesuai ukuran karakter.
9. Saat Play, dekati titik tersebut dan tekan **F**. **Not yet** atau **Escape** menutup panel tanpa merekrut party. **Let's go** mengaktifkan urutan **Ivo > Wren > Corin**.

Jika UI konfirmasi sendiri sudah tersedia, gunakan `OpenConfirmation`, `Confirm`, dan `Cancel` dari `PartyDepartureInteraction`. Konfirmasi tidak dijalankan hanya karena pemain mendekat.

Pada `TravelParty`, `Spacing` mengatur jarak antaranggota. `Height Offset` adalah koreksi tambahan, biasanya 0. Pivot sprite dihitung otomatis: jejak menyimpan posisi kaki MC, lalu setiap pengikut menyesuaikan tinggi root terhadap kakinya sendiri. Pengikut memakai jejak kaki MC termasuk nilai Y, sehingga mengikuti rute tikungan dan tangga yang sudah dilalui. Mereka tidak menghitung jalur NavMesh. Collider pengikut dimatikan agar tidak mendorong MC atau memicu portal/battle sendiri.

Party tidak ditampilkan pada scene `Battle`, `Mainmenu`, atau ketika rig dibekukan untuk battle. Jika nama scene berbeda, ubah `Hidden Scenes`. Status perjalanan disimpan untuk hari yang sama. Pergantian hari/New Game mengakhiri perjalanan. Untuk mengakhiri perjalanan tanpa mengganti hari, centang **Return Party To Town When Finished** pada director cutscene pulang.

Ketika berpindah scene/teleport, jejak lama dibuang. Jika belum ada jalur yang pernah dilalui, pengikut mulai di posisi MC dan membentuk barisan setelah MC berjalan. Ini menghindari menempatkan mereka di balik dinding atau di luar lantai pada spawn baru.

## 2. Tujuan dan rute cutscene

Cutscene lama tetap bisa dipakai; tidak perlu menghapus semua director.

1. Buka **Tools > Cutscene > Cutscene Builder** dan bangun satu cutscene yang dibutuhkan, atau pilih cutscene yang sudah ada.
2. Klik **Atur Rute** atau **Atur Titik Otomatis / Klik Lantai**. Tentukan tujuan per step dan titik lewat pada jalan yang berbelok.
3. Entry / Actor Starts tidak dipakai lagi. Atur posisi awal NPC melalui objek kota atau Day Spots. MC mulai dari posisi pemain / spawn yang sedang berlaku.
4. Setiap step memiliki **Route Points** dan **Destination Point**. Aktor berjalan mengikuti Route Points secara berurutan, lalu menuju Destination. Taruh titik tambahan di tikungan, pintu, tangga, atau jalan sempit.
5. Pada bagian atas Inspector director, isi **Nomor step rute**, lalu klik **Tambah Titik Lewat untuk Step Ini**. Geser objek yang dibuat. Ulangi sesuai kebutuhan.
6. **Look At Target** membuat aktor menoleh ke objek/karakter tertentu setelah tiba. Jika kosong, **Look Direction** memakai arah relatif terhadap kamera. **Run** memilih jalan atau lari.
7. Pengaturan **Camera Focus**, **Camera Side**, **SFX On Step**, **On Step Reached**, dan jeda tetap tersedia di setiap step. Event dan SFX dijalankan sesudah aktor menyelesaikan rute dan sebelum dialog.
8. Pilih root director untuk melihat garis rute di Scene view. Titik lewat dan tujuan mempunyai label yang berbeda.

Contoh adegan MC keluar rumah:

- MC: atur spawn di pintu rumah, pada lantai yang bisa diinjak.
- Step MC: Route Points = ambang pintu, kaki tangga; Destination = depan rumah.
- Tempatkan Wren di jalan samping; Route Points = tikungan; Destination = dekat MC.
- Look At Target Wren = transform MC atau titik di posisi MC. MC menoleh ke Wren pada step berikutnya.
- Tambahkan SFX pintu dan event membuka pintu pada step yang sesuai, lalu lanjutkan dialog.

Untuk NPC selain Wren/Corin, pilih **Actor = SceneNPC** dan isi **Npc Id** sesuai NPC Builder, misalnya `mara`, `pip`, atau `nesta`. Bisa juga mengisi **Actor Override** dengan `StoryNPCActor` tertentu. Bila NPC lama belum memiliki komponen ini, gunakan **Pasang ke Terpilih** pada NPC Builder. Wren tetap memakai slot **FemaleFriend** dan Corin **MaleFriend**, sehingga director otomatis memilih versi party setelah keberangkatan.

Gerak cutscene sekarang memakai waypoint tanpa wajib NavMesh dan mengikuti collider lantai/tangga. Pengaturan Keep Current Y lama tidak lagi dipakai. Gunakan **Pakai NPC di Tempatnya (Tanpa NavMesh)** untuk memakai posisi aktor saat cutscene dimulai. Tentukan tujuan dengan klik lantai dan tambahkan Route Points pada tikungan; setiap ruas berjalan langsung ke titik berikutnya. Lihat [panduan titik](README_TITIK_OTOMATIS.md). NavMesh tetap tersedia sebagai mode opsional.

**Perbarui Dialog** sekarang memperbarui teks/nama step saja pada step lama. Rute, titik, kamera, suara, dan event yang sudah diatur tetap dipertahankan. Step baru perlu dilengkapi posisinya. **Sinkronkan Waypoint** tetap menyalin aktor, arah hadap, dan Run dari marker tujuan ke step.

Selama cutscene, pengikut dan patroli tidak mengambil alih gerak aktor. Saat skip, posisi akhir diterapkan dan event kedatangan setiap step hanya dipanggil sekali. Setelah selesai, party kembali mengikuti MC.

## 3. Titik masuk dan patroli NPC kota

1. Buka **Tools > Town > NPC Builder**.
2. NPC yang sudah ada: pilih objeknya, lalu gunakan **Pasang ke Terpilih**. NPC baru: gunakan **Bangun NPC**.
3. Klik **Titik per Hari**. Geser setiap titik ke tempat sesuai nama harinya. Titik ini adalah tempat kegiatan NPC pada hari tersebut.
4. Klik **Rute Masuk + Patroli**. Builder menambahkan asal masuk, satu titik lewat, dan tiga titik patroli pada setiap kelompok hari yang belum mempunyai rute.
5. Di `TownNPC > Day Spots`, pilih pengaturan berikut:
   - `Arrival Point`: tempat NPC mulai, misalnya pintu rumah. Kosongkan untuk langsung muncul di posisi harian.
   - `Arrival Route`: titik jalan menuju posisi harian, berurutan. Tujuan akhir otomatis memakai `Point`.
   - `Patrol Points`: rute setelah tiba di posisi harian.
   - `Patrol Mode`: Ping Pong = bolak-balik; Loop = kembali ke titik awal; Random = memilih salah satu titik.
6. Pilih titik patroli di Hierarchy. `TownRoutePoint` menyediakan **Wait Seconds**, **Use Facing**, serta **On Arrived**. Putar Transform untuk mengubah arah hadap saat NPC berhenti. Event hanya terpanggil jika benar-benar sampai, bukan ketika jalan terhalang.
7. `Use Schedule For Wandering` ON mengikuti nilai `wander` pada JSON tiap hari. OFF membolehkan patroli selama NPC hadir. Rute masuk tetap dapat berjalan pada hari NPC tidak berpatroli.
8. Atur `Ground Layers` agar hanya lantai/tangga yang dipakai untuk menempel ke tanah, dan `Obstacle Layers` untuk dinding/rintangan. Tempatkan titik pada lantai dan ruas jalan yang bisa dilewati. Sistem ini mengikuti waypoint, bukan pencarian jalan otomatis.

Titik rute harus tetap berada di luar objek NPC yang bergerak. Builder menaruhnya di kelompok `TownNPCSpots`; jangan memindahkan kelompok titik menjadi child NPC. Saat diajak bicara, NPC berhenti lalu melanjutkan target yang sama. Rute waypoint yang kosong membuat NPC menunggu, bukan berubah menjadi gerak acak.

## Pemeriksaan di Unity

Kompilasi runtime dan editor sudah diperiksa. Play Mode dan posisi titik di map masih perlu diuji:

- Pilih Not yet: Wren/Corin masih berada di kota dan portal tetap terkunci.
- Pilih Let's go: tidak ada duplikat tokoh yang terlihat; urutan Ivo, Wren, Corin benar.
- Jalan membentuk huruf L, naik/turun tangga, lari, dan ganti sisi kamera.
- Jalankan cutscene saat party aktif, lalu coba skip di tengah gerakan. Animasi dan kontrol harus kembali normal; event tidak berulang.
- Masuk battle dan kembali; pengikut tidak terlihat di battle dan muncul lagi di jalur MC.
- Akhiri perjalanan; NPC kota kembali hadir beserta dialog/jadwalnya.
- Coba NPC hari yang hadir/tidak hadir, dialog saat masuk rute, dan dinding yang menghalangi titik patroli.

Tes jalur mandiri lewat .NET tidak dapat dijalankan di sesi ini karena Windows Application Control memblokir assembly pengujian. Tidak ada kebijakan Windows yang diubah.


Pemasangan per adegan: [Night 1 lengkap](README_NIGHT1_SETUP.md).


## Rigidbody dan collider ngobrol NPC

NPC Builder sekarang menambahkan Rigidbody Kinematic (Use Gravity OFF), NPCGrounding untuk menempel ke lantai ketika diam, collider badan kecil yang solid, serta child TalkArea dengan SphereCollider trigger radius awal 3 unit. Rigidbody dinamis/gravitasi tidak dipakai karena gerak cutscene dan patroli dikendalikan skrip. Lantai tetap wajib memiliki collider dan masuk Ground Layers pada NPCGrounding.

Untuk NPC yang sudah terpasang, keluar dari Play Mode lalu buka Tools > Town > NPC Builder dan klik **Perbarui Rigidbody + Area Ngobrol Semua NPC di Scene**. Atau klik **Rigidbody + Area Ngobrol** pada satu NPC. Simpan scene. Tombol dapat dipakai lagi tanpa menambah TalkArea atau Rigidbody duplikat dan mempertahankan ukuran area yang sudah disetel. Hanya scene aktif yang diperbarui; scene lain perlu diperbarui ketika dibuka.

Untuk mengubah jangkauan, pilih child TalkArea dan atur SphereCollider > Radius. TownNPC > Talk Collider harus menunjuk collider ini. Talk Radius hanya dipakai ketika Talk Collider kosong. Tekan F dalam area untuk bicara; NPC terdekat dipilih jika area bertumpuk. Talk Height Tolerance membatasi perbedaan tinggi kaki pemain dan NPC. Area ngobrol tidak menahan pemain; collider badan yang menahan benturan. Prefab baru dari NPC Prefab Builder sudah mendapatkan pengaturan ini.


## Pulang mandiri lewat jalur desa

NPC dapat memakai satu jaringan titik jalan bersama untuk kembali ke tempat kegiatannya setelah bagian terakhir NPC selesai, meskipun cutscene karakter lain masih berjalan. Buka Tools > Town > Jalur Desa. Panduan: [Jalur desa bersama](../Town/README_JALUR_DESA.md). Jangan memasukkan gerakan pulang sebagai step cutscene bila ingin cutscene selesai lebih dahulu.
