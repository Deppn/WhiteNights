Script yang tidak dipakai lagi (diarsipkan 22 Okt 2026). Unity mengabaikan
folder yang namanya diakhiri "~", jadi file di sini tidak dikompilasi dan
tidak muncul di Project window. Untuk memakai lagi: pindahkan .cs beserta
.meta-nya kembali ke Assets/Script (GUID tetap sama).

- BattleSkillQTE.cs              stub 10 baris; QTE skill sekarang lewat QTEManager/DefensiveQteUI.
- ResetAllScenesButton.cs        komponen kompatibilitas tombol reset; tidak ada scene/prefab yang memakainya.
- SimplePersistentPlayerCutscene.cs  sistem cutscene lama, diganti StoryCutsceneDirector.
- CutsceneRouteBatch.cs          perbaikan rute N1_11 sekali jalan (sudah diterapkan).
