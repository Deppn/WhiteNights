# Catatan trigger seluruh cutscene Noctis Alba

Panduan untuk 45 cutscene di katalog saat ini. Catatan yang sama tampil di Cutscene Builder dan Inspector StoryCutsceneDirector berdasarkan Cutscene ID. Ini rekomendasi pemasangan, bukan laporan bahwa semua event sudah terhubung di scene.

## Aturan pemasangan

- Gunakan scene berdasarkan lokasi; tidak perlu membuat scene Night 1, Night 2, dan seterusnya. Hari 1 memakai stage 0, hari 2 stage 1, sampai hari 7 stage 6. Stage 7 berarti tamat.
- Pada setiap director, isi Play At Or After Story Stage dan Do Not Play At Or After Story Stage sesuai catatan. Builder saat ini otomatis membatasi stage hanya untuk N1; N2–N7 perlu diperiksa manual. Required Cutscene Ids pada catatan di bawah juga merupakan rekomendasi; jangan menganggap semuanya sudah terisi.
- Play Only Once Per New Game ON. Required Cutscene Ids menyatakan syarat, bukan perintah untuk menjalankan adegan berikutnya. Auto Play hanya diperiksa saat Start, tidak memantau perubahan hari/prasyarat terus-menerus.
- AREA: pada director klik Buat Trigger Area untuk Cutscene Ini, lalu tempatkan BoxCollider di jalur masuk lokasi. Auto Play OFF. Jangan menaruh semua trigger area di spawn yang sama.
- CHAIN: isi On Cutscene Finished milik director sebelumnya dengan director tujuan → StoryCutsceneDirector.PlayCutscene. Berlaku untuk director yang sudah ada dalam scene termuat. Jangan gunakan On Step Reached untuk memulai cutscene lain karena director sebelumnya masih aktif.
- BATTLE: isi BattleEncounterData.cutsceneAfterVictory dengan ID tujuan. Director berada di scene eksplorasi tempat pemain kembali. Jalur permintaan post-battle memanggil PlayCutscene; ia bukan Auto Play biasa. Stage tetap harus konsisten dengan hari yang dituju.
- NPC/QUEST: katalog TownNPC sudah memiliki referensi ID yang disebutkan. NPC dan director tetap harus dibangun di scene. Tekan F untuk interaksi; penerimaan quest memulai cutscene quest setelah percakapan penerimaan selesai.
- Minigame/puzzle: event sukses dapat memanggil PlayCutscene berikutnya atau QuestObjectiveTrigger.Fire. Mulai minigame lewat On Cutscene Finished setelah dialog pengantar. Jangan menganggap catatan evt pada JSON sebagai event Unity yang sudah tersambung.
- Keberangkatan: PartyDepartureInteraction.onConfirmed dijalankan setelah pemain memilih berangkat. Bila ada dialog sebelum berangkat, event ini hanya memulai dialog; pindah scene pada On Cutscene Finished dialog itu. Konfigurasi per hari masih perlu pengatur hari atau objek interaksi yang diaktifkan sesuai hari; komponen ini sendiri tidak memilih cutscene harian otomatis.
- Cart: perjalanan naik dan turun berbagi lokasi, sehingga perlu stage dan prasyarat berbeda. Jika Cart tidak dimuat ulang, Auto Play tidak akan terpicu; panggil director perjalanan yang tepat dari event pergantian perjalanan. Hindari dua director yang memenuhi syarat Auto Play bersamaan.
- Nama Home, Cart, Dungeon, dan Village Night pada JSON adalah label lokasi. Sesuaikan dengan scene yang benar-benar ada di Build Profiles. Jika semua ruangan dungeon berada dalam satu scene, gunakan trigger area untuk adegan ruangan.
- Catatan kedatangan: Arrival Teleport Point pada step NPC bersifat opsional untuk mempercepat datang. Ini tidak memulai cutscene dan tidak mengubah tempat pulang. Trigger cutscene tetap mengikuti panduan di bawah.

## Daftar lengkap

### Malam I

#### N1_01_LeaveHouse — Keluar rumah

Lokasi: **Village Day**. Pemicu: **awal lokasi/hari**.

KAPAN: Awal permainan, ketika Ivo berada di pintu luar rumah.

TRIGGER: awal lokasi/hari. Auto Play yang disarankan: ON hanya saat lokasi adegan dimuat; OFF + event jika tetap dalam scene yang sama.

SYARAT: Stage minimum 0; batas atas 1 (hari 1). Required Cutscene Ids yang disarankan: kosong. Play Only Once Per New Game ON.

PASANG: Auto Play ON. Setelah selesai pemain berjalan sendiri ke alun-alun. Tidak perlu memanggil N1_04 langsung. Mara boleh memakai Arrival Teleport Point pada step kedatangannya; tempat pulangnya tetap Day Spot.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **ON**. Stage sesudah selesai: **-1** (-1 = tidak mengubah stage).

#### N1_04_Opening — Pembukaan festival

Lokasi: **Village Day**. Pemicu: **masuk area**.

KAPAN: Pemain masuk alun-alun untuk menyaksikan pembukaan festival.

TRIGGER: masuk area. Auto Play yang disarankan: OFF.

SYARAT: Stage minimum 0; batas atas 1 (hari 1). Required Cutscene Ids yang disarankan: N1_01_LeaveHouse. Play Only Once Per New Game ON.

PASANG: Pasang CutsceneAreaTrigger di jalur masuk alun-alun. Setelah pidato selesai, mulai Chant Typing. Catatan evt pada naskah belum memasang event minigame secara otomatis.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **OFF**. Stage sesudah selesai: **-1** (-1 = tidak mengubah stage).

#### N1_05_Corin — Penjaga yang mau pensiun

Lokasi: **Village Day**. Pemicu: **minigame selesai**.

KAPAN: Chant Typing sudah berhasil dan panel minigame telah ditutup.

TRIGGER: minigame selesai. Auto Play yang disarankan: OFF.

SYARAT: Stage minimum 0; batas atas 1 (hari 1). Required Cutscene Ids yang disarankan: N1_04_Opening. Play Only Once Per New Game ON.

PASANG: Hubungkan event selesai minigame ke PlayCutscene director ini. Jangan sekaligus memanggilnya dari On Cutscene Finished pembukaan, karena minigamenya belum tentu selesai.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **OFF**. Stage sesudah selesai: **-1** (-1 = tidak mengubah stage).

#### N1_06_Nesta — Nenek di atas batu

Lokasi: **Village Day**. Pemicu: **interaksi NPC [F]**.

KAPAN: Pemain menekan F untuk bicara dengan Nesta pada hari 1.

TRIGGER: interaksi NPC [F]. Auto Play yang disarankan: OFF.

SYARAT: Stage minimum 0; batas atas 1 (hari 1). Required Cutscene Ids yang disarankan: N1_05_Corin. Play Only Once Per New Game ON.

PASANG: TownNPC nesta, days hari 1, sudah menunjuk ID ini di katalog. Bangun director di scene yang sama. Percakapan ini wajib sebelum kejadian kuda di gerbang.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **OFF**. Stage sesudah selesai: **-1** (-1 = tidak mengubah stage).

#### N1_07_Horse — Kuda tanpa kusir

Lokasi: **Village Day**. Pemicu: **masuk area**.

KAPAN: Pemain mendekati gerbang setelah berbicara dengan Nesta.

TRIGGER: masuk area. Auto Play yang disarankan: OFF.

SYARAT: Stage minimum 0; batas atas 1 (hari 1). Required Cutscene Ids yang disarankan: N1_06_Nesta. Play Only Once Per New Game ON.

PASANG: Pasang CutsceneAreaTrigger di dalam gerbang. On Cutscene Finished → N1_08_Invite.PlayCutscene. Kuda/gerobak kosong dimunculkan melalui event adegan yang dipasang sendiri.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **OFF**. Stage sesudah selesai: **-1** (-1 = tidak mengubah stage).

#### N1_08_Invite — Ajakan Wren

Lokasi: **Village Day**. Pemicu: **cutscene sebelumnya selesai**.

KAPAN: Langsung setelah adegan kuda tanpa kusir selesai.

TRIGGER: cutscene sebelumnya selesai. Auto Play yang disarankan: OFF.

SYARAT: Stage minimum 0; batas atas 1 (hari 1). Required Cutscene Ids yang disarankan: N1_07_Horse. Play Only Once Per New Game ON.

PASANG: Dipanggil N1_07 melalui On Cutscene Finished. Setelah ajakan selesai, aktifkan interaksi gerobak; pemain bebas mengerjakan kegiatan kota. Jangan langsung memindahkan pemain ke dungeon.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **OFF**. Stage sesudah selesai: **-1** (-1 = tidak mengubah stage).

#### N1_09_Greta — Kedai minyak

Lokasi: **Village Day**. Pemicu: **interaksi NPC [F]**.

KAPAN: Bicara pertama kali dengan Greta pada hari 1; boleh sebelum berangkat.

TRIGGER: interaksi NPC [F]. Auto Play yang disarankan: OFF.

SYARAT: Stage minimum 0; batas atas 1 (hari 1). Required Cutscene Ids yang disarankan: N1_08_Invite. Play Only Once Per New Game ON.

PASANG: TownNPC greta, days hari 1, sudah menunjuk ID ini. Opsional; jangan jadikan prasyarat keberangkatan. Buka toko setelah dialog selesai melalui event yang sesuai.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **OFF**. Stage sesudah selesai: **-1** (-1 = tidak mengubah stage).

#### N1_10_CartUp — Perjalanan naik pertama

Lokasi: **Cart**. Pemicu: **konfirmasi berangkat → perjalanan naik**.

KAPAN: Pemain mengonfirmasi Go up the pass pada gerobak, bukan hanya mendekatinya.

TRIGGER: konfirmasi berangkat → perjalanan naik. Auto Play yang disarankan: ON hanya saat lokasi adegan dimuat; OFF + event jika tetap dalam scene yang sama.

SYARAT: Stage minimum 0; batas atas 1 (hari 1). Required Cutscene Ids yang disarankan: N1_08_Invite. Play Only Once Per New Game ON.

PASANG: PartyDepartureInteraction.onConfirmed memulai transisi ke Cart. Auto Play ON hanya jika Cart benar-benar dimuat untuk perjalanan ini. Setelah dialog selesai, pindah ke dungeon. Batalkan konfirmasi berarti tetap di kota.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **ON**. Stage sesudah selesai: **-1** (-1 = tidak mengubah stage).

#### N1_11_Station — Stasiun relai

Lokasi: **Dungeon**. Pemicu: **awal lokasi/hari**.

KAPAN: Rombongan pertama kali tiba di pintu masuk dungeon.

TRIGGER: awal lokasi/hari. Auto Play yang disarankan: ON hanya saat lokasi adegan dimuat; OFF + event jika tetap dalam scene yang sama.

SYARAT: Stage minimum 0; batas atas 1 (hari 1). Required Cutscene Ids yang disarankan: N1_10_CartUp. Play Only Once Per New Game ON.

PASANG: Auto Play ON jika spawn langsung di lokasi adegan. Jika pintu masuk harus dicapai dengan berjalan di scene yang sama, gunakan Auto Play OFF + trigger area. Setelah adegan selesai, mulai encounter tutorial.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **ON**. Stage sesudah selesai: **-1** (-1 = tidak mengubah stage).

#### N1_12_AfterTutorial — Sampai di sini dulu

Lokasi: **Dungeon**. Pemicu: **menang battle**.

KAPAN: Kembali ke dungeon setelah menang battle tutorial.

TRIGGER: menang battle. Auto Play yang disarankan: OFF.

SYARAT: Stage minimum 0; batas atas 1 (hari 1). Required Cutscene Ids yang disarankan: N1_11_Station. Play Only Once Per New Game ON.

PASANG: Isi encounter tutorial: cutsceneAfterVictory = N1_12_AfterTutorial. Director harus ada di scene kembali. Jangan mengubah story stage pada encounter ini; perubahan hari dilakukan penutup perjalanan. Permintaan post-battle memulai director melalui BattleState, bukan melalui Auto Play biasa.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **OFF**. Stage sesudah selesai: **-1** (-1 = tidak mengubah stage).

#### N1_13_CartDown — Perjalanan turun pertama

Lokasi: **Cart**. Pemicu: **pilih pulang → perjalanan turun**.

KAPAN: Pemain memilih pulang setelah tutorial, lalu masuk Cart untuk perjalanan turun.

TRIGGER: pilih pulang → perjalanan turun. Auto Play yang disarankan: ON hanya saat lokasi adegan dimuat; OFF + event jika tetap dalam scene yang sama.

SYARAT: Stage minimum 0; batas atas 1 (hari 1). Required Cutscene Ids yang disarankan: N1_12_AfterTutorial. Play Only Once Per New Game ON.

PASANG: Set Story Stage When Finished ON, nilai 1. Setelah adegan selesai, pulang ke lokasi awal hari 2. Jika Cart juga dipakai naik, isi prasyarat ini agar adegan turun tidak berjalan saat naik.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **ON**. Stage sesudah selesai: **1** (-1 = tidak mengubah stage).

### Malam II

#### N2_01_Home — Mara tahu

Lokasi: **Home**. Pemicu: **awal lokasi/hari**.

KAPAN: Awal hari 2 ketika Ivo menemui Mara di rumah.

TRIGGER: awal lokasi/hari. Auto Play yang disarankan: ON hanya saat lokasi adegan dimuat; OFF + event jika tetap dalam scene yang sama.

SYARAT: Stage minimum 1; batas atas 2 (hari 2). Required Cutscene Ids yang disarankan: N1_13_CartDown. Play Only Once Per New Game ON.

PASANG: Auto Play ON bila scene Home dimuat. Jika semua lokasi memakai satu scene desa, Auto Play OFF dan panggil melalui alur awal hari atau trigger depan rumah. Bukan otomatis hanya karena angka hari berubah.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **ON**. Stage sesudah selesai: **-1** (-1 = tidak mengubah stage).

#### N2_02_Pip — Papan Kerja dibuka

Lokasi: **Village Day**. Pemicu: **masuk area**.

KAPAN: Pemain mendekati Papan Kerja setelah percakapan Mara.

TRIGGER: masuk area. Auto Play yang disarankan: OFF.

SYARAT: Stage minimum 1; batas atas 2 (hari 2). Required Cutscene Ids yang disarankan: N2_01_Home. Play Only Once Per New Game ON.

PASANG: Disarankan Auto Play OFF + CutsceneAreaTrigger dekat papan. Katalog lama memakai Auto Play ON; pilihan itu hanya cocok jika pemain langsung masuk scene di depan papan. Setelah dialog, aktifkan Papan Kerja dan kegiatan kota.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **ON**. Stage sesudah selesai: **-1** (-1 = tidak mengubah stage).

#### N2_03_Workshop — Bengkel Wren

Lokasi: **Village Day**. Pemicu: **konfirmasi keberangkatan**.

KAPAN: Pemain mengonfirmasi keberangkatan hari 2 di gerobak/bengkel Wren.

TRIGGER: konfirmasi keberangkatan. Auto Play yang disarankan: OFF.

SYARAT: Stage minimum 1; batas atas 2 (hari 2). Required Cutscene Ids yang disarankan: N2_02_Pip. Play Only Once Per New Game ON.

PASANG: PartyDepartureInteraction.onConfirmed → PlayCutscene ini; On Cutscene Finished → transisi Cart. Jangan menaruh perpindahan scene sebagai listener kedua onConfirmed, karena akan memotong dialog.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **OFF**. Stage sesudah selesai: **-1** (-1 = tidak mengubah stage).

#### N2_04_CartUp — Kenapa Wren peduli

Lokasi: **Cart**. Pemicu: **konfirmasi berangkat → perjalanan naik**.

KAPAN: Perjalanan naik hari 2 setelah rencana di bengkel.

TRIGGER: konfirmasi berangkat → perjalanan naik. Auto Play yang disarankan: ON hanya saat lokasi adegan dimuat; OFF + event jika tetap dalam scene yang sama.

SYARAT: Stage minimum 1; batas atas 2 (hari 2). Required Cutscene Ids yang disarankan: N2_03_Workshop. Play Only Once Per New Game ON.

PASANG: Masuk Cart setelah N2_03 selesai. Auto Play ON jika memakai scene perjalanan terpisah; On Cutscene Finished → dungeon/Ruang Terima.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **ON**. Stage sesudah selesai: **-1** (-1 = tidak mengubah stage).

#### N2_05_Reception — Ruang Terima

Lokasi: **Dungeon**. Pemicu: **masuk area**.

KAPAN: Rombongan melewati pintu Ruang Terima.

TRIGGER: masuk area. Auto Play yang disarankan: OFF.

SYARAT: Stage minimum 1; batas atas 2 (hari 2). Required Cutscene Ids yang disarankan: N2_04_CartUp. Play Only Once Per New Game ON.

PASANG: Auto Play OFF + CutsceneAreaTrigger di pintu ruangan. Auto Play ON dari katalog hanya cocok jika ruangan merupakan scene terpisah dan adegan berada di titik spawn. Setelahnya, eksplorasi dan battle area dibuka.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **ON**. Stage sesudah selesai: **-1** (-1 = tidak mengubah stage).

#### N2_06_Hat — Topi Halm

Lokasi: **Dungeon**. Pemicu: **menang battle**.

KAPAN: Menang battle terakhir di Ruang Terima.

TRIGGER: menang battle. Auto Play yang disarankan: OFF.

SYARAT: Stage minimum 1; batas atas 2 (hari 2). Required Cutscene Ids yang disarankan: N2_05_Reception. Play Only Once Per New Game ON.

PASANG: Isi cutsceneAfterVictory encounter terakhir dengan N2_06_Hat. Jangan pasang pada semua encounter. Berikan quest item topi melalui event hadiah, lalu buka pilihan pulang. Permintaan post-battle memulai director melalui BattleState, bukan melalui Auto Play biasa.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **OFF**. Stage sesudah selesai: **-1** (-1 = tidak mengubah stage).

#### N2_07_CartDown — Pertanyaan yang ditunda

Lokasi: **Cart**. Pemicu: **pilih pulang → perjalanan turun**.

KAPAN: Pulang setelah menemukan topi Halm.

TRIGGER: pilih pulang → perjalanan turun. Auto Play yang disarankan: ON hanya saat lokasi adegan dimuat; OFF + event jika tetap dalam scene yang sama.

SYARAT: Stage minimum 1; batas atas 2 (hari 2). Required Cutscene Ids yang disarankan: N2_06_Hat. Play Only Once Per New Game ON.

PASANG: Masuk Cart arah turun. Selesai → story stage 2, lalu lokasi awal hari 3. Jangan dipicu oleh setiap kembali ke gerbang dungeon sebelum topi ditemukan.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **ON**. Stage sesudah selesai: **2** (-1 = tidak mengubah stage).

### Malam III

#### N3_01_PostOffice — Kantor pos

Lokasi: **Village Day**. Pemicu: **quest diterima**.

KAPAN: Pemain menerima quest Q_D3_OdellSafe dari Odell pada hari 3.

TRIGGER: quest diterima. Auto Play yang disarankan: OFF.

SYARAT: Stage minimum 2; batas atas 3 (hari 3). Required Cutscene Ids yang disarankan: N2_07_CartDown. Play Only Once Per New Game ON.

PASANG: Quest di katalog sudah menunjuk cutscene ini. Cutscene memperkenalkan Dial Combo Lock; mulai minigame setelah dialognya selesai. Event sukses minigame → QuestObjectiveTrigger.Fire untuk quest itu. Penerimaan quest, bukan sekadar melewati kantor pos, menjadi pemicu.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **OFF**. Stage sesudah selesai: **-1** (-1 = tidak mengubah stage).

#### N3_02_CartUp — Surat yang tidak sampai

Lokasi: **Cart**. Pemicu: **konfirmasi berangkat → perjalanan naik**.

KAPAN: Pemain mengonfirmasi keberangkatan hari 3.

TRIGGER: konfirmasi berangkat → perjalanan naik. Auto Play yang disarankan: ON hanya saat lokasi adegan dimuat; OFF + event jika tetap dalam scene yang sama.

SYARAT: Stage minimum 2; batas atas 3 (hari 3). Required Cutscene Ids yang disarankan: N2_07_CartDown. Play Only Once Per New Game ON.

PASANG: onConfirmed → transisi Cart. Quest kantor pos tetap kegiatan kota; jangan menjadikannya syarat wajib kecuali memang ingin mengunci cerita. Selesai perjalanan → area Simpang Rak.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **ON**. Stage sesudah selesai: **-1** (-1 = tidak mengubah stage).

#### N3_03_Shelves — Rak Windhaven

Lokasi: **Dungeon**. Pemicu: **masuk area**.

KAPAN: Pemain mencapai ruang tengah Simpang Rak dengan papan Windhaven.

TRIGGER: masuk area. Auto Play yang disarankan: OFF.

SYARAT: Stage minimum 2; batas atas 3 (hari 3). Required Cutscene Ids yang disarankan: N3_02_CartUp. Play Only Once Per New Game ON.

PASANG: Pasang trigger area tepat di ruang rak, Auto Play OFF untuk dungeon satu scene. Sorotan papan dilakukan dalam adegan. Eksplorasi dilanjutkan menuju encounter elite.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **ON**. Stage sesudah selesai: **-1** (-1 = tidak mengubah stage).

#### N3_04_FindHalm — Halm masih hidup

Lokasi: **Dungeon**. Pemicu: **menang battle**.

KAPAN: Menang encounter elite pada jalur wajib menuju Halm.

TRIGGER: menang battle. Auto Play yang disarankan: OFF.

SYARAT: Stage minimum 2; batas atas 3 (hari 3). Required Cutscene Ids yang disarankan: N3_03_Shelves. Play Only Once Per New Game ON.

PASANG: Isi cutsceneAfterVictory = N3_04_FindHalm pada encounter elite tersebut. Siapkan aktor Halm di scene kembali; ia ditemukan hidup dengan kaki patah. Buka akses pulang setelah penyelamatan. Permintaan post-battle memulai director melalui BattleState, bukan melalui Auto Play biasa.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **OFF**. Stage sesudah selesai: **-1** (-1 = tidak mengubah stage).

#### N3_05_CartDown — Satu amplop

Lokasi: **Cart**. Pemicu: **pilih pulang → perjalanan turun**.

KAPAN: Rombongan membawa Halm pulang setelah ia ditemukan.

TRIGGER: pilih pulang → perjalanan turun. Auto Play yang disarankan: ON hanya saat lokasi adegan dimuat; OFF + event jika tetap dalam scene yang sama.

SYARAT: Stage minimum 2; batas atas 3 (hari 3). Required Cutscene Ids yang disarankan: N3_04_FindHalm. Play Only Once Per New Game ON.

PASANG: Perjalanan Cart turun; selesai → story stage 3, lalu kota hari 4. Event membuka Surat Terlambat masih perlu dihubungkan; tulisan evt pada JSON bukan implementasi quest otomatis.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **ON**. Stage sesudah selesai: **3** (-1 = tidak mengubah stage).

### Malam IV

#### N4_01_Halm — Halm di rumah

Lokasi: **Village Day**. Pemicu: **masuk area**.

KAPAN: Pemain mendekati tempat Halm beristirahat pada awal hari 4.

TRIGGER: masuk area. Auto Play yang disarankan: OFF.

SYARAT: Stage minimum 3; batas atas 4 (hari 4). Required Cutscene Ids yang disarankan: N3_05_CartDown. Play Only Once Per New Game ON.

PASANG: Untuk desa satu scene, Auto Play OFF + trigger dekat rumah/tempat istirahat Halm. Katalog memakai Auto Play ON; gunakan hanya jika masuk scene langsung pada adegan ini. Selesai → kota kembali bebas dijelajahi.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **ON**. Stage sesudah selesai: **-1** (-1 = tidak mengubah stage).

#### N4_02_Bram — Drum festival

Lokasi: **Village Day**. Pemicu: **quest diterima**.

KAPAN: Pemain menerima quest Q_D4_BramDrums dari Bram.

TRIGGER: quest diterima. Auto Play yang disarankan: OFF.

SYARAT: Stage minimum 3; batas atas 4 (hari 4). Required Cutscene Ids yang disarankan: N3_05_CartDown. Play Only Once Per New Game ON.

PASANG: Quest sudah menunjuk cutscene ini. Setelah pengantar, mulai Taiko Rhythm. Event sukses → QuestObjectiveTrigger.Fire untuk quest drum. Opsional; jangan paksa mulai ketika pemain hanya masuk alun-alun.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **OFF**. Stage sesudah selesai: **-1** (-1 = tidak mengubah stage).

#### N4_03_NestaTalk — Nesta duduk untuk pertama kali

Lokasi: **Village Day**. Pemicu: **interaksi NPC [F]**.

KAPAN: Pemain berbicara dengan Nesta pada hari 4.

TRIGGER: interaksi NPC [F]. Auto Play yang disarankan: OFF.

SYARAT: Stage minimum 3; batas atas 4 (hari 4). Required Cutscene Ids yang disarankan: N4_01_Halm. Play Only Once Per New Game ON.

PASANG: TownNPC nesta, days hari 4, sudah menunjuk ID ini. Petunjuk Mill Lane wajib diketahui sebelum perjalanan N4_04. Gunakan adegan ini sebagai syarat keberangkatan hari 4; catatan jurnal perlu event sendiri.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **OFF**. Stage sesudah selesai: **-1** (-1 = tidak mengubah stage).

#### N4_04_CartUp — Rencana Ivo

Lokasi: **Cart**. Pemicu: **konfirmasi berangkat → perjalanan naik**.

KAPAN: Konfirmasi berangkat hari 4 setelah memperoleh petunjuk Mill Lane.

TRIGGER: konfirmasi berangkat → perjalanan naik. Auto Play yang disarankan: ON hanya saat lokasi adegan dimuat; OFF + event jika tetap dalam scene yang sama.

SYARAT: Stage minimum 3; batas atas 4 (hari 4). Required Cutscene Ids yang disarankan: N4_03_NestaTalk. Play Only Once Per New Game ON.

PASANG: Atur requiredCutscene gerobak ke N4_03_NestaTalk pada konfigurasi hari 4. onConfirmed → Cart, lalu dungeon. Quest drum Bram tidak harus selesai untuk berangkat.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **ON**. Stage sesudah selesai: **-1** (-1 = tidak mengubah stage).

#### N4_05_WetRoom — Ruang Basah

Lokasi: **Dungeon**. Pemicu: **masuk area**.

KAPAN: Pemain masuk Ruang Basah.

TRIGGER: masuk area. Auto Play yang disarankan: OFF.

SYARAT: Stage minimum 3; batas atas 4 (hari 4). Required Cutscene Ids yang disarankan: N4_04_CartUp. Play Only Once Per New Game ON.

PASANG: Gunakan trigger area pada pintu Ruang Basah, Auto Play OFF bila dungeon satu scene. Adegan memperkenalkan kondisi ruangan/serigala. Aktifkan encounter sesudah adegan sesuai rancangan level.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **ON**. Stage sesudah selesai: **-1** (-1 = tidak mengubah stage).

#### N4_06_CartDown — Keinginan Wren

Lokasi: **Cart**. Pemicu: **pilih pulang → perjalanan turun**.

KAPAN: Pemain memilih pulang setelah menyelesaikan target area Ruang Basah.

TRIGGER: pilih pulang → perjalanan turun. Auto Play yang disarankan: ON hanya saat lokasi adegan dimuat; OFF + event jika tetap dalam scene yang sama.

SYARAT: Stage minimum 3; batas atas 4 (hari 4). Required Cutscene Ids yang disarankan: N4_05_WetRoom. Play Only Once Per New Game ON.

PASANG: Prasyarat cutscene saja belum membuktikan battle/puzzle area selesai; aktifkan akses pulang lewat event penyelesaian target level. Perjalanan selesai → story stage 4 dan hari 5.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **ON**. Stage sesudah selesai: **4** (-1 = tidak mengubah stage).

### Malam V

#### N5_01_Tobin — Gudang Tobin

Lokasi: **Village Day**. Pemicu: **quest diterima**.

KAPAN: Pemain menerima quest Q_D5_TobinDoor dari Tobin.

TRIGGER: quest diterima. Auto Play yang disarankan: OFF.

SYARAT: Stage minimum 4; batas atas 5 (hari 5). Required Cutscene Ids yang disarankan: N4_06_CartDown. Play Only Once Per New Game ON.

PASANG: Quest sudah menunjuk cutscene ini. Mulai Lock Picking setelah pengantar; event sukses → QuestObjectiveTrigger.Fire. Old Iron Key diberikan melalui penyelesaian quest. Opsional untuk bos rahasia, bukan syarat perjalanan utama.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **OFF**. Stage sesudah selesai: **-1** (-1 = tidak mengubah stage).

#### N5_02_CartUp — Corin bercerita

Lokasi: **Cart**. Pemicu: **konfirmasi berangkat → perjalanan naik**.

KAPAN: Pemain mengonfirmasi keberangkatan hari 5.

TRIGGER: konfirmasi berangkat → perjalanan naik. Auto Play yang disarankan: ON hanya saat lokasi adegan dimuat; OFF + event jika tetap dalam scene yang sama.

SYARAT: Stage minimum 4; batas atas 5 (hari 5). Required Cutscene Ids yang disarankan: N4_06_CartDown. Play Only Once Per New Game ON.

PASANG: onConfirmed → Cart, lalu dungeon. Tidak wajib menyelesaikan quest Tobin untuk melanjutkan cerita utama.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **ON**. Stage sesudah selesai: **-1** (-1 = tidak mengubah stage).

#### N5_03_Map — Peta stasiun

Lokasi: **Dungeon**. Pemicu: **masuk area**.

KAPAN: Pemain mencapai ruang terakhir Rak Windhaven dan memeriksa peta.

TRIGGER: masuk area. Auto Play yang disarankan: OFF.

SYARAT: Stage minimum 4; batas atas 5 (hari 5). Required Cutscene Ids yang disarankan: N5_02_CartUp. Play Only Once Per New Game ON.

PASANG: Pasang trigger area di depan peta, Auto Play OFF untuk dungeon satu scene. Mulai Picture Rearrange setelah dialog pengantar. Buka jalan Ruang Bakar hanya dari event puzzle berhasil; jangan menganggap cutscene selesai berarti puzzle sudah selesai. Bagian dialog sesudah puzzle dapat dipisahkan saat memasang adegan jika diperlukan.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **ON**. Stage sesudah selesai: **-1** (-1 = tidak mengubah stage).

#### N5_04_CartDown — Keinginan Ivo

Lokasi: **Cart**. Pemicu: **pilih pulang → perjalanan turun**.

KAPAN: Pemain memilih pulang setelah puzzle peta selesai dan jalur lanjutan ditemukan.

TRIGGER: pilih pulang → perjalanan turun. Auto Play yang disarankan: ON hanya saat lokasi adegan dimuat; OFF + event jika tetap dalam scene yang sama.

SYARAT: Stage minimum 4; batas atas 5 (hari 5). Required Cutscene Ids yang disarankan: N5_03_Map. Play Only Once Per New Game ON.

PASANG: Kunci akses pulang/kemajuan utama dengan event puzzle berhasil selain prasyarat cutscene. Selesai perjalanan turun → story stage 5 dan hari 6.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **ON**. Stage sesudah selesai: **5** (-1 = tidak mengubah stage).

### Malam VI

#### N6_01_Home — Malam terakhir sebelum festival

Lokasi: **Home**. Pemicu: **awal lokasi/hari**.

KAPAN: Awal hari 6, Mara memberi bekal sebelum keberangkatan terakhir.

TRIGGER: awal lokasi/hari. Auto Play yang disarankan: ON hanya saat lokasi adegan dimuat; OFF + event jika tetap dalam scene yang sama.

SYARAT: Stage minimum 5; batas atas 6 (hari 6). Required Cutscene Ids yang disarankan: N5_04_CartDown. Play Only Once Per New Game ON.

PASANG: Auto Play ON di scene Home yang dimuat ulang. Dalam satu scene desa, panggil lewat alur awal hari atau trigger rumah dengan Auto Play OFF. Setelahnya pemain masih boleh menyiapkan barang di kota.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **ON**. Stage sesudah selesai: **-1** (-1 = tidak mengubah stage).

#### N6_02_Send — Kota mengantar

Lokasi: **Village Day**. Pemicu: **konfirmasi keberangkatan**.

KAPAN: Pemain mengonfirmasi keberangkatan terakhir pada hari 6.

TRIGGER: konfirmasi keberangkatan. Auto Play yang disarankan: OFF.

SYARAT: Stage minimum 5; batas atas 6 (hari 6). Required Cutscene Ids yang disarankan: N6_01_Home. Play Only Once Per New Game ON.

PASANG: onConfirmed → N6_02_Send.PlayCutscene. Setelah warga selesai mengantar, On Cutscene Finished → perjalanan/transisi dungeon. Tidak ada N6_CartUp dalam katalog; jangan memutar ulang adegan naik hari sebelumnya.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **OFF**. Stage sesudah selesai: **-1** (-1 = tidak mengubah stage).

#### N6_03_Furnace — Tungku yang bersih

Lokasi: **Dungeon**. Pemicu: **masuk area**.

KAPAN: Rombongan mencapai Ruang Bakar.

TRIGGER: masuk area. Auto Play yang disarankan: OFF.

SYARAT: Stage minimum 5; batas atas 6 (hari 6). Required Cutscene Ids yang disarankan: N6_02_Send. Play Only Once Per New Game ON.

PASANG: Auto Play OFF + trigger di depan tungku dalam dungeon satu scene. Setelah pengamatan, buka akses menuju lorong akhir. Memasuki dungeon saja belum berarti mencapai tungku.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **ON**. Stage sesudah selesai: **-1** (-1 = tidak mengubah stage).

#### N6_04_Nest — Sarang di Ujung

Lokasi: **Dungeon**. Pemicu: **masuk area**.

KAPAN: Pemain masuk ruang Ujung dan mendekati sarang, sebelum boss.

TRIGGER: masuk area. Auto Play yang disarankan: OFF.

SYARAT: Stage minimum 5; batas atas 6 (hari 6). Required Cutscene Ids yang disarankan: N6_03_Furnace. Play Only Once Per New Game ON.

PASANG: Trigger area satu kali di depan arena. On Cutscene Finished → StoryBattleTrigger.TriggerNow untuk encounter boss yang dipasang. Matikan autoTriggerOnStageAlreadyReached pada trigger battle ini. Panggil pertarungan setelah cutscene selesai agar scene tidak berganti saat dialog masih berjalan.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **ON**. Stage sesudah selesai: **-1** (-1 = tidak mengubah stage).

#### N6_05_Letters — Tidak dikenal di alamat ini

Lokasi: **Dungeon**. Pemicu: **menang battle**.

KAPAN: Kembali setelah mengalahkan boss utama.

TRIGGER: menang battle. Auto Play yang disarankan: OFF.

SYARAT: Stage minimum 5; batas atas 6 (hari 6). Required Cutscene Ids yang disarankan: N6_04_Nest. Play Only Once Per New Game ON.

PASANG: Isi encounter boss: cutsceneAfterVictory = N6_05_Letters, storyStageAfterVictory tidak menaikkan hari. Director ini ada di dungeon tempat pemain kembali. Setelah penemuan surat, buka perjalanan pulang terakhir. Permintaan post-battle memulai director melalui BattleState, bukan melalui Auto Play biasa.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **OFF**. Stage sesudah selesai: **-1** (-1 = tidak mengubah stage).

#### N6_06_CartDown — Perjalanan turun terakhir

Lokasi: **Cart**. Pemicu: **pilih pulang → perjalanan turun**.

KAPAN: Pemain memilih pulang setelah memperoleh surat Anselm.

TRIGGER: pilih pulang → perjalanan turun. Auto Play yang disarankan: ON hanya saat lokasi adegan dimuat; OFF + event jika tetap dalam scene yang sama.

SYARAT: Stage minimum 5; batas atas 6 (hari 6). Required Cutscene Ids yang disarankan: N6_05_Letters. Play Only Once Per New Game ON.

PASANG: Masuk Cart turun, selesai → story stage 6. Kembali ke Village Day untuk hari 7. Surat diberikan oleh event hadiah; jangan hanya mengandalkan teks dialog.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **ON**. Stage sesudah selesai: **6** (-1 = tidak mengubah stage).

### Malam VII

#### N7_01_Deliver — Mengantar surat

Lokasi: **Village Day**. Pemicu: **interaksi NPC [F]**.

KAPAN: Pemain berbicara dengan Nesta pada hari 7 setelah membawa surat.

TRIGGER: interaksi NPC [F]. Auto Play yang disarankan: OFF.

SYARAT: Stage minimum 6; batas atas 7 (hari 7). Required Cutscene Ids yang disarankan: N6_06_CartDown. Play Only Once Per New Game ON.

PASANG: TownNPC nesta, days hari 7, sudah menunjuk cutscene ini. On Cutscene Finished → N7_02_Sunset.PlayCutscene di scene yang sama. Jika surat harus menjadi syarat inventori, pasang pemeriksaan item pada interaksi; Required Cutscene Ids hanya memeriksa adegan selesai.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **OFF**. Stage sesudah selesai: **-1** (-1 = tidak mengubah stage).

#### N7_02_Sunset — Matahari terbenam

Lokasi: **Village Day**. Pemicu: **cutscene sebelumnya selesai**.

KAPAN: Langsung setelah surat diserahkan kepada Nesta.

TRIGGER: cutscene sebelumnya selesai. Auto Play yang disarankan: OFF.

SYARAT: Stage minimum 6; batas atas 7 (hari 7). Required Cutscene Ids yang disarankan: N7_01_Deliver. Play Only Once Per New Game ON.

PASANG: N7_01.onCutsceneFinished → PlayCutscene ini. Selesaikan transisi cahaya/sunset sebelum N7_03. Jika memakai Village Night terpisah, muat scene itu setelah adegan selesai; jangan menyeret referensi director dari scene yang belum dimuat.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **OFF**. Stage sesudah selesai: **-1** (-1 = tidak mengubah stage).

#### N7_03_Families — Lampu dari arah pass

Lokasi: **Village Night**. Pemicu: **transisi ke suasana malam selesai**.

KAPAN: Setelah sunset selesai dan suasana malam sudah aktif.

TRIGGER: transisi ke suasana malam selesai. Auto Play yang disarankan: sesuai transisi scene (lihat pemasangan).

SYARAT: Stage minimum 6; batas atas 7 (hari 7). Required Cutscene Ids yang disarankan: N7_02_Sunset. Play Only Once Per New Game ON.

PASANG: Jika Village Night adalah scene terpisah: bangun di sana, Auto Play ON, Required Cutscene Ids = N7_02_Sunset. Jika hanya mengganti pencahayaan dalam satu scene: Auto Play OFF, event transisi selesai → PlayCutscene. On Cutscene Finished → N7_04_NoWish.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **OFF**. Stage sesudah selesai: **-1** (-1 = tidak mengubah stage).

#### N7_04_NoWish — Tidak ada yang terkabul

Lokasi: **Village Night**. Pemicu: **cutscene sebelumnya selesai**.

KAPAN: Setelah rombongan keluarga terlihat turun dari pass.

TRIGGER: cutscene sebelumnya selesai. Auto Play yang disarankan: OFF.

SYARAT: Stage minimum 6; batas atas 7 (hari 7). Required Cutscene Ids yang disarankan: N7_03_Families. Play Only Once Per New Game ON.

PASANG: N7_03.onCutsceneFinished → PlayCutscene ini. Setelah percakapan selesai, On Cutscene Finished → N7_05_Ending.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **OFF**. Stage sesudah selesai: **-1** (-1 = tidak mengubah stage).

#### N7_05_Ending — Lihat langitnya

Lokasi: **Village Night**. Pemicu: **cutscene sebelumnya selesai**.

KAPAN: Langsung setelah percakapan penutup Wren dan Ivo.

TRIGGER: cutscene sebelumnya selesai. Auto Play yang disarankan: OFF.

SYARAT: Stage minimum 6; batas atas 7 (hari 7). Required Cutscene Ids yang disarankan: N7_04_NoWish. Play Only Once Per New Game ON.

PASANG: N7_04.onCutsceneFinished → PlayCutscene ini. Set Story Stage When Finished ON, nilai 7. Tampilkan kredit melalui On Cutscene Finished agar status tamat tersimpan sebelum berpindah scene.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **OFF**. Stage sesudah selesai: **7** (-1 = tidak mengubah stage).

### Setelah Kredit

#### EX_01_IronDoor — Pintu yang dikunci dari dalam

Lokasi: **Dungeon**. Pemicu: **interaksi pintu + syarat item**.

KAPAN: Setelah tamat, pemain menekan F di pintu besi dengan Old Iron Key.

TRIGGER: interaksi pintu + syarat item. Auto Play yang disarankan: OFF.

SYARAT: Stage minimum 7; batas atas -1 (tanpa batas, sesudah tamat). Required Cutscene Ids yang disarankan: N7_05_Ending. Play Only Once Per New Game ON.

PASANG: Auto Play OFF, stage minimum 7 tanpa batas atas. Interaksi pintu harus memeriksa item kunci; fitur Required Cutscene Ids tidak memeriksa inventori. Jika syarat lolos, panggil PlayCutscene; On Cutscene Finished → encounter boss rahasia. Jangan gunakan trigger masuk area tanpa pemeriksaan item.

CATATAN: Ini panduan pemasangan; pengaturan scene dan event tidak diubah otomatis.

Auto Play dalam katalog sekarang: **OFF**. Stage sesudah selesai: **-1** (-1 = tidak mengubah stage).

## Pemeriksaan sebelum Play

Pastikan satu ID hanya memiliki satu director aktif di scene, syarat hari dan prasyarat diisi, serta event pemicunya benar-benar terhubung. Untuk quest opsional, jangan menambah prasyarat ke cerita utama tanpa sengaja. Coba batal berangkat, masuk ulang area, kalah/menang battle, dan muat save pada hari berbeda agar cutscene tidak muncul pada waktu yang salah.
