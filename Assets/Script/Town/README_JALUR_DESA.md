# Jalur desa bersama dan NPC pulang setelah cutscene

Satu jaringan jalan statis dipakai NPC untuk datang ke tujuan cutscene dan untuk pulang. NPC masuk melalui titik terdekat yang aman dan tersambung, mengikuti jalur, lalu keluar dari jalur ketika sudah dekat tujuan dan ruas langsungnya aman. NPC mulai pulang begitu bagian terakhirnya dalam cutscene selesai, sementara dialog karakter lain tetap berjalan. Untuk obrolan biasa, kepulangan dimulai saat percakapan selesai. Ini tidak memerlukan bake NavMesh.

## Cara memasang

1. Keluar dari Play Mode dan buka scene desa.
2. Buka **Tools > Town > Jalur Desa**, atau tombol **Jalur Desa Bersama / NPC Pulang Sendiri** di NPC Builder.
3. Klik **1. Buat / Pilih Jaringan di Scene**. Objek `VillagePaths` dibuat bila belum ada.
4. Klik **2. Klik Lantai untuk Menaruh Titik**. Klik titik di jalan yang bisa diinjak. Escape mengakhiri mode penempatan.
5. Dengan **Sambung ke titik sebelumnya** aktif, setiap titik baru tersambung ke titik sebelumnya. Untuk cabang baru, isi **Titik sebelumnya / cabang** dengan titik simpang yang sudah ada lalu lanjutkan menaruh titik.
6. Untuk menyambungkan dua titik lama, pilih kedua objek titik di Hierarchy dan klik **Hubungkan Dua Titik Terpilih**. Sambungan berlaku dua arah. Hapus referensi di daftar Links pada kedua titik jika ingin memutusnya.
7. Klik **3. Aktifkan Jalur Datang + Pulang untuk NPC Scene Ini**. Ini memasang/menghubungkan WanderingNPC pada NPC kota yang sudah ada, tanpa membuat NPC baru.
8. Simpan scene.

Jika sudah memiliki objek titik jalan: pilih objek tersebut, klik **Jadikan Objek Terpilih Titik Jalan**, lalu hubungkan titik-titiknya. Objek tetap di tempatnya. Pilih penanda statis di luar hierarki karakter; jangan memakai titik yang ikut bergerak bersama NPC.

Titik baru disimpan di bawah VillagePaths. Titik yang dikonversi dari objek lama boleh tetap di kelompoknya sendiri, tetapi harus tercantum di daftar Nodes milik jaringan.

## Penempatan jalur pada desa bertingkat

Letakkan titik di simpang, tikungan, pintu area kegiatan, serta bagian bawah dan atas tangga. Untuk tangga lurus, cukup titik sebelum dan sesudah tangga meskipun terdapat lantai datar atau bordes di antaranya. Tidak perlu titik pada setiap anak tangga. Tangga yang berbelok tetap memerlukan titik pada belokannya agar ruas mengikuti jalan.

Pemeriksaan ruas mengikuti X/Z jalan dan mengambil tinggi dari collider lantai secara berurutan, dengan jarak pemeriksaan paling besar 0,1 unit. Tinggi lantai berikutnya dibandingkan dengan pijakan sebelumnya, bukan dengan garis miring antara kedua node. `Max Floor Difference` membatasi tinggi satu pijakan, bukan total ketinggian tangga. Ruas dua arah diperiksa naik dan turun, dan harus mencapai lantai tujuan yang benar. Gerakan cutscene juga mengambil tinggi dari lantai di depan kaki.

Contoh sambungan:

Rumah Mara — Jalan depan rumah — Simpang alun-alun — Gerbang

Simpang alun-alun — Kaki tangga — Bordes — Ujung tangga — Kedai Greta

Jangan menghubungkan dua titik dengan garis yang menembus rumah atau melompati beda lantai. NPC memilih rute terpendek dari sambungan yang tersedia. Lantai dan penghalang diperiksa sebelum rute dipakai; ruas tidak layak dilewati akan ditolak.

- `Floor Layers` pada VillagePaths menentukan permukaan untuk menaruh titik dengan klik.
- `Ground Layers` pada StoryNPCActor > Navigation (kedatangan cutscene) dan WanderingNPC (kepulangan) harus mencakup collider lantai dan tangga.
- `Obstacle Layers` harus mencakup dinding serta penghalang.
- `Attach Distance` pada VillagePaths membatasi jarak pencarian titik masuk dari NPC; bawaan 4 unit. `Exit Distance` membatasi jarak keluar dari jalur menuju tujuan; bawaan 2 unit. Tambahkan titik dekat lokasi cutscene dan tempat kegiatan NPC bila belum ada sambungan yang aman. Pemilihan mempertimbangkan rute yang terhubung, jadi titik paling dekat di balik tembok atau di lantai lain tidak dipaksakan.
- **Periksa Sambungan** menampilkan jumlah kelompok titik yang terpisah. Ini memeriksa struktur sambungan; bukan pengganti uji jalan di Play Mode.
- Matikan `Open` pada sebuah TownPathNode untuk mengecualikannya dari pencarian rute berikutnya.

## Menentukan tujuan setiap NPC

Pada WanderingNPC:

- `Shared Paths`: jaringan VillagePaths. Boleh kosong untuk mencari jaringan di scene yang sama; isi langsung jika ada beberapa jaringan.
- `Return After Cutscene`: aktif untuk pulang otomatis. Matikan jika karakter harus tetap di tempat terakhir untuk kebutuhan cerita.
- `Wandering Home`: tujuan khusus, opsional. Taruh marker ini di lantai di luar hierarki NPC.

Urutan pemilihan tujuan: **Wandering Home**, lalu **Day Spot aktif**, lalu **posisi NPC saat awal scene** jika tidak mempunyai jadwal tempat.

Pada TownNPC, **Day Spots > Point** tetap menentukan tempat kegiatan per hari. **Patrol Points** menentukan rute mondar-mandir lokal setelah pulang. Ketika jadwal JSON hari itu tidak mengizinkan patroli, NPC tetap pulang lalu diam di tempatnya. Jaringan jalan desa digunakan untuk perjalanan datang saat cutscene dan perjalanan pulang; rute patroli lokal tetap memakai titik patroli masing-masing NPC.

Gunakan posisi harian yang sesuai: Mara ke rumah/kedai, Greta ke toko, Nesta ke batu alun-alun. Tidak perlu membuat jalur pulang lengkap untuk setiap NPC; mereka memakai jaringan yang sama.

## Datang ke tujuan cutscene melalui jaringan

1. Tetap isi **Destination Point** pada step cutscene dengan posisi akhir tempat NPC berdiri.
2. Pada **StoryNPCActor**, aktifkan **Use Shared Village Paths** (bawaan ON).
3. Jaringan diambil dari **WanderingNPC > Shared Paths**; jika kosong, sistem mencari jaringan di scene yang sama.
4. NPC mencari sambungan masuk yang aman dalam Attach Distance, lalu berjalan mengikuti titik jalan.
5. Ketika mendekati tujuan dalam Exit Distance, NPC memeriksa lantai dan penghalang. Jika aman, ia bisa langsung meninggalkan jalur, termasuk ketika sedang berjalan di antara dua titik.
6. Setelah benar-benar tiba, step cutscene melanjutkan arah hadap, suara, event, dan dialog seperti sebelumnya.

Contoh: Mara di rumah → simpang terdekat → jalan desa → titik dekat Ivo → langsung mendekati Destination di samping Ivo. Setelah bagiannya selesai, sistem yang sama mengantar Mara pulang.

Route Points per cutscene boleh kosong. Isi hanya untuk lokasi yang wajib dilewati; masing-masing tujuan tersebut juga dicapai melalui jaringan. Jika suatu adegan harus memakai rute manual/NavMesh lama, matikan Use Shared Village Paths pada aktornya. Scene tanpa jaringan tetap memakai sistem gerakan sebelumnya. Jika jaringan tersedia tetapi jalurnya terputus, sistem tidak beralih ke jalan lurus menembus bangunan.

Kedatangan masih ditunggu oleh step yang membutuhkan NPC tersebut. Kepulangannya setelah bagian terakhir tetap berjalan bersamaan dengan dialog tokoh lain.

## NPC pulang segera setelah bagiannya selesai

### Kedatangan cepat dengan teleport opsional

Pilih director cutscene, klik **Atur Titik Otomatis / Klik Lantai**, lalu pilih nomor step pertama ketika NPC datang (misalnya step Mara menuju ambang pintu). Klik **Klik Titik Teleport Kedatangan NPC**, kemudian klik lantai dekat lokasi adegan. Tool membuat penanda di kelompok **ArrivalTeleports** dan mengisi **Arrival Teleport Point** pada step itu.

Saat step dimulai, NPC dipindah ke titik tersebut dengan ketinggian kaki disesuaikan lantai, lalu berjalan melalui Route Points/jaringan jalan menuju Destination Point seperti biasa. Jika NPC sedang disembunyikan, gunakan **Visibility = Show** pada step kedatangannya. Titik teleport sebaiknya di luar pandangan kamera agar perpindahan tidak terlihat; fitur ini tidak menambahkan fade atau otomatis menyembunyikan teleport dari kamera.

Isi hanya pada step kedatangan yang memerlukan perpindahan cepat. Kosongkan field untuk berjalan dari posisi sekarang. Setiap step yang diberi titik teleport akan memindahkan NPC pada step tersebut, sekali per pemutaran cutscene. Tidak perlu membuat ulang NPC. NPC yang sudah dilepas dan pulang tidak diteleport kembali ketika cutscene di-skip.

**Day Spots, Wandering Home, dan area patroli tidak diubah.** Setelah bagiannya selesai, NPC tetap berjalan pulang ke tempat biasa melalui jaringan jalan. Pastikan lokasi adegan terhubung dengan jalur pulang. Wren/Corin yang sedang menjadi pendamping tetap mengikuti aturan party.

1. Director mencatat step terakhir yang memakai setiap NPC, termasuk baris ketika nama Speaker berbeda dari Actor gerakan.
2. Setelah pemain menutup dialog terakhir NPC tersebut dan tindakan pada step itu selesai, NPC dilepas dari kendali director.
3. NPC langsung mencari rute pulang. Dialog Ivo atau NPC lain dapat terus berjalan pada cutscene yang sama.
4. Setiba di tempatnya, NPC diam atau melanjutkan patroli sesuai jadwalnya.
5. Kontrol pemain baru kembali ketika seluruh cutscene selesai. Kepulangan NPC tidak menunda penyelesaian itu.

Contoh N1_01_LeaveHouse: Mara selesai di step 13, lalu pulang. Step 14 dan percakapan Ivo–Wren tetap berjalan. Mara tidak perlu menunggu sampai step 22. Dialog dianggap selesai setelah barisnya ditutup, bukan hanya setelah efek mengetik selesai.

Pengaturan:

- **StoryCutsceneDirector > Release NPCs After Last Step**: ON secara bawaan.
- **WanderingNPC > Return After Cutscene**: ON. Nama field dipertahankan; sekarang juga berlaku ketika bagian NPC selesai lebih awal.
- **Speaker Actor** pada step: opsional untuk menghubungkan pembicara secara tegas bila nama tampilannya berbeda dari ID/nama katalog. Misalnya Actor = MC yang berjalan, tetapi Speaker = Mara: isi Speaker Actor dengan StoryNPCActor Mara jika nama tidak dapat dicocokkan otomatis.

NPC tetap menunggu jika masih mempunyai dialog, gerakan, atau referensi look/camera pada step berikutnya. Hapus step pulang manual dari Steps bila ingin perjalanan pulangnya dikerjakan oleh jaringan jalan. Matikan Return After Cutscene pada NPC yang memang harus tetap berada di lokasi adegan.

Pelepasan hanya berlaku untuk cutscene yang melepas NPC tersebut. Cutscene baru atau interaksi lain dapat menghentikan perjalanan sementara; sesudahnya NPC melanjutkan dari posisi terakhir. Pendamping perjalanan Wren/Corin tetap dikendalikan sistem party, bukan disuruh pulang ke kota.

NPC yang tidak ikut berakting melanjutkan patroli ketika cutscene berakhir. NPC yang terlibat memerlukan StoryNPCActor dan WanderingNPC pada root yang sama. Tombol aktivasi pada Jalur Desa melengkapi komponen tersebut. Tidak perlu menghapus atau membangun ulang NPC.

## Jika NPC tidak kembali

### Periksa rute Mara sebelum Play

1. Buka **Tools > Town > Jalur Desa** dan isi **Jaringan** dengan VillagePaths di scene.
2. Pada **Periksa Rute NPC ke Tujuan**, isi **NPC** dengan Mara dari Hierarchy.
3. Isi **Destination Point** dengan `04_Mara_AmbangPintu`.
4. Klik **Periksa Rute dan Tampilkan Penyebab**. Rute yang tersedia digambar hijau di Scene; rute gagal menampilkan alasan di jendela dan Console.
5. Jika titik masuk/keluar terlalu jauh, tambahkan titik jalan di dekat NPC/tujuan lalu hubungkan ke jaringan. Jika Links terputus, sambungkan ruas melalui jalan atau tangga. Jika ada collider yang menghalangi, periksa objek yang disebutkan dan geser rute mengelilinginya.
6. Periksa lagi setelah mengubah titik, lalu simpan scene di luar Play Mode.

Perhitungan rute memproyeksikan posisi titik ke collider lantai menggunakan Ground Layers dan jarak probe milik NPC, sama seperti gerakan cutscene. Marker sedikit di atas lantai tidak lagi ditolak hanya karena tinggi marker. Tetap taruh titik dekat lantai yang dimaksud, terutama pada desa bertingkat; proyeksi tidak bisa menebak lantai tujuan pembuat scene.

**Periksa Sambungan** hanya memeriksa Links. Tombol **Periksa Rute dan Tampilkan Penyebab** juga memeriksa lantai dan penghalang untuk NPC yang dipilih. Hasil berlaku untuk posisi saat pemeriksaan; jadwal harian dan NPC yang bergerak saat Play dapat mengubah keadaan.

- Lihat peringatan `[NPC Return]` di Console.
- Pastikan posisi akhir cutscene dan tujuan harian dekat salah satu titik jalan serta terhubung melalui lantai yang bisa dilewati.
- Periksa Ground Layers, collider lantai, sambungan tangga, dan ukuran collider badan.
- NPC tidak melakukan teleport atau menembus dinding untuk menyelesaikan rute. Jika jalur tidak tersedia atau terhalang, ia menunggu lalu mencoba kembali; pemain tetap bisa bergerak.
- Penghalang dinamis seperti pemain/NPC lain dapat membuat NPC menunggu. Sistem ini belum mengatur antrean atau saling menghindar di jalan sempit; beri ruang yang cukup pada jalur.
- Scene lama tanpa jaringan tetap menggunakan perilaku patroli lama. Untuk menggunakan kepulangan mandiri, pasang jaringan dan aktifkan NPC melalui tool di atas.

## Pemeriksaan yang sudah dijalankan

Skrip runtime dan editor berhasil dikompilasi. Delapan pemeriksaan pada algoritme pencarian rute lulus, termasuk cabang buntu, biaya rute, arah balik, jaringan terputus, dan titik berjarak nol. Penempatan node di desa, perpindahan setelah cutscene, pelepasan tiap NPC di tengah cutscene, pause/resume percakapan, dan benturan di tangga perlu diuji melalui Unity Play Mode.

Lima belas pemeriksaan tambahan pada penentuan step terakhir dan izin bergerak selama cutscene juga lulus. Pengujian ini tidak menggantikan Play Mode.

Tujuh pemeriksaan tambahan pada coroutine gerak bersama lulus dengan gerakan simulasi: kedatangan, pelepasan di tengah ruas, rute yang harus tetap diikuti, pembatalan, jalur tidak tersedia, pengaturan NavMesh, dan arah pulang. Tabrakan/lantai nyata tetap memerlukan Play Mode.
