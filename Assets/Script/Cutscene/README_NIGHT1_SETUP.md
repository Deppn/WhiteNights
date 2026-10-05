# Pemasangan lengkap cutscene Night 1

Panduan ini memakai naskah `Assets/Story/NoctisAlba_Cutscenes.json` dan karakter yang sudah ada. Nomor step di bawah mengikuti naskah tersebut, sebelum menambahkan step sendiri. Tidak perlu membuat scene Night1 dan Night2: gunakan scene berdasarkan lokasi, lalu batasi cutscene melalui Story Stage dan Required Cutscene Ids.

## 1. Alur tanpa Entry

Entry / Actor Starts tidak lagi dipakai untuk memindahkan karakter. Tombol pembuatannya sudah dihapus. Objek Entry lama boleh diabaikan; tidak perlu membangun ulang semua cutscene.

- Posisi awal MC: posisi pemain saat itu, atau SceneSpawnPoint ketika masuk scene.
- Posisi awal NPC: posisi NPC saat itu. Jika TownNPC mempunyai Day Spots, posisi harian itulah yang berlaku saat Play, bukan sekadar posisi prefab di Edit Mode.
- Route Points: titik lewat berurutan untuk belokan, pintu, dan tangga.
- Destination Point: tempat aktor berhenti. Kosongkan untuk dialog tanpa berjalan.
- Look At Target: karakter/objek yang ditatap setelah sampai. Jika kosong, gunakan Look Direction.

Contoh Mara: taruh NPC Mara atau titik Day 1 miliknya di dekat pintu. Pada step kedatangannya, pasang Destination di ambang pintu. Mara berjalan dari tempatnya menuju ambang pintu. Tidak ada titik spawn khusus cutscene.

## 2. Scene dan aktor yang disiapkan

Pemasangan yang disarankan:

| Lokasi | Scene Unity | Cutscene |
|---|---|---|
| Kota | `Village Day` | N1_01, N1_04, N1_05, N1_06, N1_07, N1_08, N1_09 |
| Perjalanan gerobak | `Cart`, buat jika belum ada | N1_10, N1_13 |
| Dungeon malam pertama | Scene `1` jika sesuai map, atau scene dungeon baru | N1_11, N1_12 |
| Pertarungan | `Battle` | Dijalankan lewat encounter |

Label lokasi pada JSON tidak otomatis membuat file scene. Nama tujuan ScenePortal harus sama persis dengan nama scene yang benar-benar dibuat. Masukkan scene tersebut ke daftar scene Build Profiles.

Di Village Day, siapkan karakter berikut:

| Karakter | Slot / ID | Posisi awal Night 1 |
|---|---|---|
| Ivo | MC | Di pintu luar rumah, di atas lantai yang memiliki collider |
| Mara | SceneNPC, `mara` | Dekat pintu rumah Ivo |
| Wren | FemaleFriend | Bengkel / jalan samping rumah |
| Corin | MaleFriend | Pos jaga / tepi alun-alun |
| Aldric | SceneNPC, `aldric` | Panggung alun-alun |
| Nesta | SceneNPC, `nesta` | Batu di alun-alun |
| Greta | SceneNPC, `greta` | Kedai minyak dekat gerbang |

Halm belum hadir pada Night 1. Kuda dan gerobak pada adegan kepulangannya adalah objek visual terpisah.

Untuk NPC yang sudah tersebar, gunakan NPC Builder > Pasang ke Terpilih bila komponen dialog belum ada. Pastikan NPC ID sesuai tabel. Sesuaikan titik harian melalui Day Spots. Untuk pemasangan awal, matikan patroli karakter yang harus berdiri di lokasi tertentu. Aktifkan patroli lagi setelah rute cutscene diuji.

Wren menggunakan prefab eksplorasi Female dan Corin menggunakan Male. Jangan membuat pendamping tambahan untuk setiap scene. Gunakan Tools > Party > Party Builder > Simpan Sistem Party, lalu Hubungkan Wren / Corin di Scene. NPC Builder hanya diperlukan bila mereka perlu dialog atau jadwal saat berada di kota.

## 3. Membangun setiap cutscene

1. Buka scene lokasi yang benar.
2. Buka Tools > Cutscene > Cutscene Builder. Muat naskah lalu buka Night 1.
3. Klik Bangun di Scene Ini pada cutscene yang dibutuhkan. Bila director sudah ada, gunakan objek lama; jangan membuat ID yang sama dua kali.
4. Pada director, klik Pakai NPC di Tempatnya (Tanpa NavMesh). Periksa Console: semua aktor yang diperlukan harus ditemukan. Isi Actor Override jika NPC belum terhubung.
5. Klik Atur Titik Otomatis / Klik Lantai. Pilih nomor step, klik Klik tujuan di lantai, lalu klik tempat berhenti di Scene view.
6. Jika rute harus berbelok, gunakan Klik titik lewat. Klik berurutan dari dekat aktor menuju tujuan, lalu Escape. Titik berada di lantai, bukan di tengah badan karakter.
7. Isi Look At Target atau Look Direction. Atur Camera Focus bila kamera perlu menyorot lokasi lain.
8. Isi audio dan event yang dijelaskan di bagian tiap adegan. Simpan scene.

Susunan otomatis hanya membantu membentuk kelompok awal. Tool tidak mengetahui letak pintu, bengkel, atau arah tangga. Untuk Night 1, mode klik per step lebih tepat setelah membuat preview.

Mode tanpa NavMesh tidak menghitung jalan memutar. Setiap ruas dari aktor ke titik lewat dan tujuan harus bisa dilalui. Tambahkan titik sebelum belokan, di bawah tangga, dan di atas tangga. Periksa Ground Layers, collider lantai, serta Obstacle Layers jika gerakan berhenti. Jangan mengatasi lantai terputus dengan memindahkan waypoint ke udara.

## 4. Pengaturan semua director Night 1

- Play Only Once Per New Game: ON. Status selesai dipakai oleh adegan berikutnya.
- Play At Or After Story Stage: 0.
- Do Not Play At Or After Story Stage: 1. Artinya adegan tidak berjalan lagi mulai hari kedua.
- Set Story Stage When Finished: OFF, kecuali N1_13_CartDown.
- Restore Camera After Cutscene: ON, kecuali memang ingin mempertahankan sudut terakhir.
- Play Automatically On Scene Start dan Required Cutscene Ids: ikuti tabel berikut.

Builder mengisi prasyarat dan batas stage ketika membangun director baru. Director lama perlu diperiksa dan diisi manual. Perbarui Dialog hanya memperbarui teks; tombol itu tidak mengganti pengaturan pemicu yang sudah dibuat.

| ID lengkap | Auto Play | Required Cutscene Ids | Pemicu |
|---|---|---|---|
| N1_01_LeaveHouse | ON | Kosong | Scene kota dibuka pada awal permainan |
| N1_04_Opening | OFF | N1_01_LeaveHouse | Area di pintu masuk alun-alun |
| N1_05_Corin | OFF | N1_04_Opening | Minigame Chant Typing selesai |
| N1_06_Nesta | OFF | N1_05_Corin | Tekan F di dekat Nesta |
| N1_07_Horse | OFF | N1_06_Nesta | Area gerbang kota |
| N1_08_Invite | OFF | N1_07_Horse | N1_07 selesai |
| N1_09_Greta | OFF | N1_08_Invite | Tekan F di dekat Greta, opsional sebelum berangkat |
| N1_10_CartUp | ON | N1_08_Invite | Masuk Cart setelah konfirmasi berangkat |
| N1_11_Station | ON | N1_10_CartUp | Masuk dungeon |
| N1_12_AfterTutorial | OFF | N1_11_Station | Kembali setelah menang battle tutorial |
| N1_13_CartDown | ON | N1_12_AfterTutorial | Masuk Cart untuk pulang |

Nomor N1_02 dan N1_03 tidak hilang: adegannya sudah digabung ke N1_01_LeaveHouse. Total ada 11 cutscene Night 1.

Auto Play diperiksa ketika scene dimulai. Jika prasyarat selesai saat masih berada di scene yang sama, panggil PlayCutscene melalui event, NPC, atau trigger area. Jangan mengandalkan Auto Play untuk memantau prasyarat terus-menerus.

## 5. N1_01_LeaveHouse — keluar rumah, Mara, lalu Wren

Bangun di Village Day. Mulai MC di pintu luar rumah, bukan di kamar atau di dalam mesh bangunan. Jika MC memakai persistent rig, atur spawn awalnya melalui SceneSpawnPoint/alur New Game yang digunakan proyek.

| Step | Aktor dan pemasangan |
|---|---|
| 1 | MC menuju depan rumah. Route Points di ambang pintu dan kaki tangga bila diperlukan. Pasang suara pintu pada Sfx On Step. On Step Reached dapat menyalakan audio suasana festival. |
| 2 | MC melihat ke atas. Geser CameraFocus yang dibuat builder ke langit di atas atap; gunakan jeda kamera sekitar 1 detik. |
| 3 | Return Camera To Player aktif. |
| 4 | Actor = SceneNPC, NPC ID = mara, Visibility = Show. Destination = ambang pintu, Actor Override = StoryNPCActor milik Mara bila perlu. Letakkan Mara lebih dahulu di posisi harian dekat pintu. |
| 7 | Pasang suara bungkus roti. Hubungkan On Step Reached ke StoryCutsceneItemReward.GiveReward bila hadiah roti sudah disiapkan. |
| 13 | Suara pintu menutup. Label sembunyikan Mara perlu event manual. Untuk pemasangan awal, boleh biarkan Mara terlihat agar interaksi kota tetap tersedia. |
| 15 | Wren / FemaleFriend berlari dari posisinya di bengkel menuju samping Ivo. Destination adalah tempat berhenti di samping Ivo, meskipun nama step menyebut asal bengkel. Tambahkan titik lewat mengikuti jalan. |
| 22 | Wren menuju jalan ke alun-alun. Ini tujuan yang berbeda dari step 15. |

Step percakapan lain boleh tanpa Destination. Pilih arah saling menatap. Untuk hadiah roti, tambahkan StoryCutsceneItemReward, isi Reward Id unik seperti N1_Mara_Bread, Reward Item aset roti, Reward Amount 1, Give Only Once Per New Game ON. Matikan Show Item Popup jika tidak ingin memotong percakapan.

Setelah adegan selesai, pemain bebas bergerak. Wren belum menjadi pengikut pada tahap ini.

## 6. N1_04_Opening — pidato dan Chant Typing

Bangun di Village Day. Pada director klik Buat Trigger Area untuk Cutscene Ini. Geser objek Trigger ke jalan masuk alun-alun; atur BoxCollider agar meliputi jalan. Collider harus Is Trigger. Komponen baru memeriksa prasyarat sehingga adegan tidak mendahului adegan rumah.

- Step 1: MC berhenti di belakang kerumunan. Kamera menyorot panggung. Pasang audio keramaian.
- Tempatkan Aldric di panggung. Hubungkan actor kota `aldric` melalui tombol mode sederhana atau Actor Override.
- Bila Wren masih jauh setelah adegan rumah, isi Destination pada step Wren pertama, yaitu step 5, ke tempat di samping MC; berikan rute melalui jalan alun-alun.
- Step 13: suara tepuk tangan.
- Step 14 memuat catatan mulai minigame. Mulai minigame melalui On Cutscene Finished agar kontrol cutscene selesai dahulu.

Pada ChantTypingMinigame:

1. Required Start Item = None.
2. Isi Minigame Canvas Group, Target Phrase Text, Typing Input Field, dan daftar frasa. Gunakan ID minigame yang unik.
3. Hindari trigger interaksi minigame yang dapat dipakai sebelum pidato; untuk alur ini minigame dimulai lewat event.
4. N1_04 > On Cutscene Finished: tambah objek minigame, pilih ChantTypingMinigame.StartFromEvent().
5. Minigame > On Minigame Completed: tambah director N1_05, pilih StoryCutsceneDirector.PlayCutscene().
6. Minigame tidak boleh menaikkan Story Stage menjadi 1. Night 1 masih berlanjut.

StartFromEvent adalah metode yang ditambahkan untuk pemasangan ini. Panggil setelah cutscene selesai. Apabila popup hadiah tampil, director berikutnya dapat menunggu popup selesai sesuai pengaturan penundaan popupnya.

## 7. N1_05_Corin — Corin menghampiri

Bangun di Village Day. Auto Play OFF; dipanggil event minigame.

- Step 1 menggerakkan MaleFriend / Corin ke dekat Ivo dan Wren. Speaker pada step itu dapat tetap Wren: Actor menentukan siapa yang bergerak, Speaker menentukan nama di kotak dialog.
- Tambahkan titik lewat dari pos jaga menuju alun-alun, terutama jika jalurnya melalui tangga.
- Corin menatap Ivo setelah tiba. Pasang suara kerumunan bubar bila tersedia.
- Setelah selesai, pemain berjalan sendiri menemui Nesta. Tidak perlu menghubungkan On Finished langsung ke adegan Nesta.

## 8. N1_06_Nesta — berbicara di batu alun-alun

Bangun di Village Day. TownNPC Nesta harus memakai NPC ID `nesta` dan hadir pada Day 1. Data dialog Day 1 sudah menunjuk N1_06_Nesta.

- Step 1: Destination MC di depan batu, masih pada lantai yang bisa diinjak.
- Nesta tetap di tempatnya. Gunakan SceneNPC/npcId nesta atau Actor Override bila ada step yang perlu mengarahkannya.
- Tekan F di dekat Nesta setelah adegan Corin selesai. Sebelum prasyarat terpenuhi, dialog biasa masih dapat digunakan.
- Seusai adegan, pemain berjalan ke gerbang. Jangan memindahkan mereka otomatis melalui Entry.

## 9. N1_07_Horse dan N1_08_Invite — kuda kembali dan ajakan

Keduanya berada di Village Day.

N1_07:

1. Buat Trigger Area di gerbang, Required Cutscene Ids = N1_06_Nesta.
2. Step 1: tujuan MC di dekat kuda, Camera Focus ke kuda/gerobak kosong, Sfx On Step suara kuda. Bila objek kuda awalnya nonaktif, On Step Reached dapat memanggil GameObject.SetActive(true) pada objek visualnya.
3. Step 2: Wren berhenti di dekat tali kekang.
4. Step 4: Corin berhenti di sisi gerobak.
5. Beri rute mereka dari posisi kota sebelumnya; mereka belum mengikuti MC otomatis.
6. On Cutscene Finished → N1_08_Invite.PlayCutscene().

N1_08:

- Gunakan posisi aktor hasil N1_07 untuk percakapan.
- Step 11: Wren menuju gerobaknya. Tambahkan rute jika gerobak berbeda tempat.
- Selesainya ajakan membuka syarat konfirmasi keberangkatan. Jangan langsung merekrut party pada event dialog ini; pemain masih dapat menyelesaikan kegiatan kota.

## 10. N1_09_Greta — persiapan minyak

Bangun di Village Day. NPC ID Greta = `greta`; Day 1 pada katalog sudah menunjuk N1_09_Greta. Required Cutscene Ids = N1_08_Invite.

- Step 1: MC menuju depan meja kedai. Pasang suara bel jika tersedia.
- Step 4 berisi catatan membuka toko minyak. Hubungkan event ke panel toko hanya jika panel dan transaksi minyak memang sudah dibuat.
- Label pada step tidak otomatis membuat toko. Sistem saat ini mempunyai pencatatan LampOil; jangan menganggap UI pembelian sudah tersedia. Event toko boleh dikosongkan untuk menguji rangkaian cerita.

Rangkaian ini menjadikan Greta opsional. Jika ingin wajib membeli/berbicara sebelum berangkat, ubah Syarat Cutscene Selesai pada konfirmasi party menjadi N1_09_Greta.

## 11. Konfirmasi berangkat dan perpindahan lokasi

Di Village Day, siapkan ScenePortal ke Cart:

- Target Scene Name = Cart.
- Target Spawn Id = Cart_FromTown.
- Require Travel Party = ON.
- Untuk portal yang hanya dipanggil event, matikan BoxCollider miliknya; komponen ScenePortal tetap aktif. Ini mencegah perpindahan hanya karena tersentuh.

Di Party Builder:

1. Simpan Sistem Party dan Hubungkan Wren / Corin di Scene.
2. Syarat Cutscene Selesai = N1_08_Invite.
3. Cutscene Setelah Setuju = kosong, karena adegan perjalanan ada di scene lain.
4. Portal Dungeon = portal menuju Cart tadi.
5. Buat Titik Konfirmasi Berangkat; letakkan di gerobak.

Pemain menekan F, lalu memilih Let's go. Party menjadi Ivo → Wren → Corin; event konfirmasi mengaktifkan portal. Not yet membiarkan pemain tetap di kota.

## 12. N1_10_CartUp — perjalanan berangkat

Buat/buka Cart. Siapkan lantai sederhana, kamera, gerobak/latar, serta SceneSpawnPoint dengan Spawn ID Cart_FromTown. Tambahkan juga spawn Cart_FromDungeon untuk kedatangan saat pulang. Jangan menambahkan MC atau pendamping duplikat bila persistent rig sudah menyediakannya.

Bangun N1_10 dan N1_13 di Cart. Kedua Auto Play ON, tetapi prasyaratnya berbeda. Saat pertama berangkat, hanya N1_10 yang memenuhi syarat. Saat pulang, N1_10 sudah selesai dan N1_13 baru memenuhi syarat.

N1_10:

- Step 1: MC di bak gerobak. Destination boleh dihapus jika spawn sudah tepat dan tidak perlu gerakan. Pasang suara roda/kuda.
- Pada scene baru, pengikut awalnya dapat berada di posisi MC sampai MC bergerak. Agar tidak bertumpuk saat percakapan, isi Destination Corin pada step 2 ke sisi bak, dan Wren pada step 3 ke posisi di depan/sampingnya. Alternatifnya tambahkan step penataan sebelum dialog.
- Latar bergerak memerlukan animasi/komponen sendiri dan event untuk mengaktifkannya; tulisan [EVENT] belum menjalankan animasi.
- Buat ScenePortal event ke scene dungeon yang dipilih, misalnya `1`, Target Spawn Id Dungeon_FromCart. Matikan BoxCollider portal tersebut.
- On Cutscene Finished → portal tersebut, ScenePortal.EnterFromEvent().

## 13. N1_11_Station — masuk dungeon dan mulai battle

Di scene dungeon, buat SceneSpawnPoint Dungeon_FromCart. Bangun N1_11_Station dan N1_12_AfterTutorial di sini.

| Step | Penempatan |
|---|---|
| 1 | MC menuju depan stasiun/pintu masuk dungeon. |
| 2 | Corin menuju bagian belakang stasiun atau awal tangga. |
| 3 | Wren mendekati lentera Halm. |
| 4 | MC menuju kaki tangga. Hubungkan event menyalakan lampu bila objeknya tersedia. |
| 5 | MC menuju ruang peti. Tambahkan titik lewat sepanjang tangga dan lorong. |
| 7 | Audio geraman; tampilkan visual dua musuh bila ada. |

Jika tata letak aktual hanya ruangan dungeon, letakkan tujuan sesuai fungsi adegan: pintu masuk, tangga, lentera, lalu ruang pertemuan musuh. Sesuaikan nama titik agar mudah dibaca.

Buat objek dengan StoryBattleTrigger:

- Battle Scene Name = Battle, bukan nilai bawaan BattleScene.
- Required Story Stage = 0.
- Auto Trigger On Stage Already Reached = OFF.
- Encounter = aset encounter tutorial, isi dua prefab musuh yang sudah cocok dengan sistem battle.
- Return Position Override opsional: tempat aman di ruang pertemuan, bukan di dalam collider musuh.

Pada encounter:

- Story Stage After Victory = 0, artinya tidak mengganti hari.
- Cutscene After Victory = N1_12_AfterTutorial.
- Pastikan Enemy Spawns di BattleSetup cukup untuk jumlah musuh.

N1_11 > On Cutscene Finished → StoryBattleTrigger.TriggerNow(). Jangan memulai battle dari event tengah dialog.

## 14. N1_12_AfterTutorial — sesudah menang

Auto Play OFF. Saat kembali dari Battle, director menerima permintaan melalui Cutscene After Victory. ID harus persis N1_12_AfterTutorial dan director harus aktif di scene asal.

- Gunakan posisi kembali dari battle sebagai awal. Dialog tidak membutuhkan Entry.
- Step 3 dapat dihubungkan ke pengurangan cahaya lampu jika efek lampunya sudah ada.
- Buat portal pulang menuju Cart, Target Spawn Id = Cart_FromDungeon.
- Matikan BoxCollider portal pulang pada awal scene. Pada N1_12 > On Cutscene Finished, aktifkan kembali BoxCollider.enabled agar pemain dapat berjalan keluar setelah percakapan.
- Alternatif pulang langsung: panggil ScenePortal.EnterFromEvent dari On Cutscene Finished dan biarkan collider nonaktif. Pilih salah satu alur.

Apabila portal dikunci dengan collider, masukkan collider itu juga ke daftar collider yang diaktifkan setelah director selesai bila memakai fasilitas director tersebut. Periksa perilakunya ketika memuat save setelah adegan sudah selesai.

## 15. N1_13_CartDown — pulang dan menyelesaikan Night 1

Di Cart, gunakan spawn Cart_FromDungeon. Auto Play ON dan Required Cutscene Ids = N1_12_AfterTutorial.

- Step 1: MC di bak gerobak, audio roda.
- Isi tujuan Wren/Corin pada step mereka bila perlu memisahkan posisi setelah pindah scene, seperti perjalanan berangkat.
- Set Story Stage When Finished = ON.
- Story Stage After Cutscene = 1. Day 2 dimulai setelah adegan ini selesai.
- Return Party To Town When Finished = ON.
- On Cutscene Finished → portal pulang, ScenePortal.EnterFromEvent().

Portal pulang: Target Scene Name = Village Day, Target Spawn Id = Spawn_FromPass. Buat SceneSpawnPoint bernama ID tersebut di kota. Require Travel Party harus OFF pada portal pulang ini, karena party sudah dibubarkan sebelum event selesai dijalankan. BoxCollider boleh nonaktif untuk portal yang hanya dipanggil event.

Saat kembali, NPC memakai jadwal hari kedua. Cutscene Night 1 terblokir oleh batas Stage 1. Adegan Day 2 dapat dipasang kemudian di lokasi yang sesuai naskahnya.

## 16. SFX, kamera, dan event

Tulisan [SFX: ...] dan [EVENT: ...] pada nama step merupakan petunjuk pemasangan. Builder belum menyediakan klip suara, animasi kuda, toko, atau semua UnityEvent tersebut.

Untuk memasang event: buka daftar event, klik +, tarik objek target, lalu pilih metode/field dari dropdown. Pastikan memakai komponen yang tepat. Event pada step dijalankan setelah aktor tiba, sebelum dialog step tersebut. On Cutscene Finished dipakai untuk memulai minigame, cutscene berikutnya, battle, atau perpindahan scene.

- Camera Focus memakai Transform objek atau marker fokus, bukan teks nama lokasi.
- Look At Target untuk arah karakter; Camera Focus untuk arah perhatian kamera.
- Return Camera To Player mengembalikan fokus.
- Camera Side dapat memilih Front/Right/Back/Left; gunakan Keep jika tidak ingin mengubah sisi.
- Beri jeda kamera sekitar 0,3–1 detik sesuai jarak. Periksa framing dalam Game view.

## 17. Uji secara berurutan

Mulai New Game agar stage, status selesai, hadiah, dan minigame konsisten. Reset satu director saja tidak mereset seluruh prasyarat. Untuk tes sebagian, gunakan Reset Cutscene untuk Testing dan Reset Minigame Ini seperlunya, lalu pastikan adegan prasyarat memang sudah selesai.

1. MC keluar rumah; Mara mendekat dan Wren datang mengikuti jalan.
2. Masuk area alun-alun; pidato selesai sebelum minigame dimulai.
3. Menang minigame; Corin datang, kontrol kembali.
4. F pada Nesta; lalu masuk area gerbang. Horse → Invite berjalan berurutan.
5. Pilih Not yet pada gerobak; party belum mengikuti. Pilih Let's go; party ikut dan Cart terbuka.
6. CartUp → dungeon → Station → Battle.
7. Menang → AfterTutorial → portal pulang → CartDown.
8. Pulang ke kota pada Day 2; Night 1 tidak diputar lagi.

Jika trigger area sempat menjalankan cutscene lalu gerak gagal, perbaiki rute; keluar lalu masuk area lagi untuk mencoba. Trigger tidak terus memulai ulang setiap frame.

Kompilasi skrip runtime dan editor diperiksa terpisah. Penempatan titik, event Inspector, audio, serta keseluruhan rangkaian di atas tetap perlu diuji di Unity Play Mode pada map aktual.
