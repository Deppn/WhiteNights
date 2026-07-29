# Perbaikan Main Menu, Continue, New Game, dan Persistent System

Paket ini sudah disesuaikan dengan script proyek yang sebenarnya:

- `PersistentGameSystems`
- `PersistentPlayerRig`
- `InventoryManager`
- `GameHUD`
- `InventoryUIController`
- `PuzzleItemSocket`
- `WorldItemPickup`
- `DoorHingeFixed`
- `ScenePortal`

## Masalah yang diperbaiki

### Continue membuka scene tetapi Player dan kamera tidak ada

Sebelumnya Continue langsung membuka scene save. Player dan kamera hanya dibuat oleh scene gameplay awal, sehingga keduanya belum pernah ada ketika Continue langsung membuka Room atau Scene 5.

Sekarang `MainMenuController` membuat dua prefab berikut sebelum membuka scene tujuan:

1. `PersistentGameSystems` untuk Canvas, inventory, HUD, dan EventSystem.
2. `PersistentPlayerRig` untuk Player dan kamera.

### New Game tidak mereset puzzle dan item

Sebelumnya `PrepareNewGame()` memanggil reset ketika masih berada di Main Menu. Pada saat itu `InventoryManager.Instance` belum tersedia.

Sekarang urutannya:

```text
Main Menu
→ membuat PersistentGameSystems
→ membuat PersistentPlayerRig
→ InventoryManager tersedia
→ menjalankan ResetAllGameData()
→ menghapus PlayerPrefs puzzle, pickup, dan pintu
→ membuka scene pertama
```

### Tombol Reset Game di gameplay

`ResetAllScenesButton` sekarang hanya menjadi compatibility component dan otomatis menyembunyikan GameObject tombol saat runtime. Tombol tidak lagi dapat mereset permainan.

Setelah script berhasil terpasang, hapus GameObject tombol Reset Game secara manual dari Canvas gameplay.

## 1. Membuat prefab PersistentGameSystems

1. Buka scene gameplay awal yang saat ini memiliki Canvas dan inventory.
2. Pada Hierarchy, klik kanan area kosong.
3. Pilih `Create Empty`.
4. Beri nama `PersistentGameSystems`.
5. Pastikan object berada di root Hierarchy dan tidak memiliki parent.
6. Pilih object tersebut.
7. Klik `Add Component`.
8. Tambahkan script `PersistentGameSystems`.
9. Pindahkan object berikut menjadi child-nya:

```text
PersistentGameSystems
├── Canvas System
│   ├── GameHUD
│   └── InventoryUIController
├── InventorySystem
│   └── InventoryManager
└── EventSystem
```

10. Pada `InventoryManager`, aktifkan `Persist Between Scenes`.
11. Buat folder `Assets/Prefabs` jika belum ada.
12. Tarik root `PersistentGameSystems` dari Hierarchy ke folder `Assets/Prefabs`.
13. Prefab yang dihasilkan harus bernama `PersistentGameSystems`.

Jangan masukkan Player dan kamera ke prefab ini karena keduanya memakai `PersistentPlayerRig` tersendiri.

## 2. Membuat prefab PersistentPlayerRig

Gunakan object `PersistentPlayerRig` yang sudah ada di scene gameplay.

Struktur yang direkomendasikan:

```text
PersistentPlayerRig
├── Player
└── CameraRoot
    └── Main Camera
```

Pada root `PersistentPlayerRig`:

1. Pastikan script `PersistentPlayerRig` terpasang.
2. Isi `Player Root` dengan object Player.
3. Isi `Character Controller` dengan CharacterController Player.
4. Isi `Player Rigidbody` jika Player menggunakannya; jika tidak, boleh kosong.
5. Isi `Main Camera` dengan kamera gameplay.
6. Masukkan `PlayerWalk`, controller, atau script movement ke `Behaviours To Disable During Teleport`.
7. Pastikan Player menggunakan tag `Player`.
8. Pastikan kamera menggunakan tag `MainCamera`.
9. Tarik root `PersistentPlayerRig` ke `Assets/Prefabs`.

Prefab yang dihasilkan harus memiliki Player dan kamera sebagai child sehingga keduanya selalu dibuat saat New Game atau Continue.

## 3. Mengisi prefab pada MainMenuController

1. Buka scene `MainMenu`.
2. Pilih root `MainMenuManager`.
3. Cari komponen `MainMenuController`.
4. Pada bagian `Prefab Sistem Persistent`, isi:

```text
Persistent Systems Prefab   = prefab PersistentGameSystems
Persistent Player Rig Prefab = prefab PersistentPlayerRig
System Initialization Frames = 2
```

5. Isi `First Game Scene Name` dengan nama scene awal secara persis.
6. Isi `First Spawn Id` dengan Spawn ID awal jika digunakan.
7. Pastikan `Cleanup Old Gameplay Objects` aktif.

`MainMenuManager` harus merupakan root object karena dibawa sementara ketika loading dan fade.

## 4. Scene gameplay

Scene yang dapat dibuka oleh Continue tidak perlu lagi memiliki Player dan Canvas sendiri karena Main Menu akan membuat kedua prefab terlebih dahulu.

Jika prefab lama masih diletakkan di scene gameplay, singleton akan menghancurkan duplikat. Namun untuk hasil paling bersih, gunakan hanya versi prefab yang dibuat Main Menu.

Setiap scene tetap memerlukan:

- Map dan environment.
- `SceneSpawnPoint` yang diperlukan portal.
- Pintu, pickup, dan puzzle scene tersebut.

## 5. Menghapus tombol Reset Game dari gameplay

1. Buka setiap scene gameplay yang memiliki tombol Reset Game.
2. Buka Canvas pada Hierarchy.
3. Cari object seperti `ResetButton`, `ResetGameButton`, atau object yang memiliki komponen `ResetAllScenesButton`.
4. Pilih GameObject tombol tersebut.
5. Tekan `Delete`.
6. Simpan scene dengan `Ctrl + S`.

Jangan menghapus tombol New Game dari Main Menu. Reset progres sekarang hanya dilakukan melalui konfirmasi New Game.

## 6. Cara kerja reset New Game

`InventoryManager.ResetAllGameData()` sekarang dijalankan setelah persistent systems tersedia. Method tersebut:

- Mengosongkan inventory.
- Menghapus seluruh PlayerPrefs.
- Menghapus status `SolvedPuzzle_...`.
- Menghapus status `CollectedPickup_...`.
- Menghapus status `UnlockedDoor_...`.
- Membersihkan pilihan dan target Use pada inventory UI.
- Memperbarui GameHUD.

Karena menggunakan `PlayerPrefs.DeleteAll()`, pengaturan lain yang juga disimpan melalui PlayerPrefs ikut kembali ke default.

## 7. Cara kerja Continue

```text
Tekan Continue
→ baca savegame.json
→ buat PersistentGameSystems
→ buat PersistentPlayerRig
→ aktifkan dan hubungkan kamera ke Player aktif
→ buka scene yang tersimpan
→ restore posisi dan rotasi Player
→ simpan ulang progres scene
```

`PersistentPlayerRig.RestoreSavedPose()` memindahkan seluruh rig dengan benar sehingga posisi Player, kamera, CharacterController, dan Rigidbody tetap sinkron.

## 8. Build Profiles

Masukkan seluruh scene ke:

```text
File > Build Profiles > Scene List
```

Contoh:

```text
0 MainMenu
1 Prologue
2 Room1
3 Room2
4 Room3
5 Room4
6 Room5
7 BattleScene
```

Prefab tidak perlu dimasukkan ke Scene List.

## 9. Pengujian

### Continue

1. Mainkan game sampai Scene 5.
2. Keluar dari game.
3. Jalankan game dari Main Menu.
4. Tekan Continue.
5. Pastikan Player muncul.
6. Pastikan kamera mengikuti Player aktif.
7. Pastikan Canvas dan inventory muncul.
8. Pastikan posisi Player kembali ke posisi save.

### New Game

1. Selesaikan satu puzzle.
2. Ambil item dunia.
3. Buka satu pintu.
4. Kembali ke Main Menu.
5. Tekan New Game dan konfirmasi.
6. Pastikan inventory kosong.
7. Pastikan pickup muncul kembali.
8. Pastikan puzzle kembali belum selesai.
9. Pastikan pintu kembali terkunci.

### Tombol reset

1. Buka gameplay.
2. Pastikan tombol Reset Game tidak tampil.
3. Reset progres hanya tersedia melalui New Game di Main Menu.
