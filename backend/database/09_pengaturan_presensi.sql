-- ============================================================
-- 09 — Pengaturan jam presensi (clock in / clock out)
--
-- Satu baris global (id_pengaturan = 1) yang diatur HR:
--   jam_masuk      : jam paling awal sales boleh clock in
--   jam_pulang     : jam referensi pulang (informasi jam kerja)
--   presensi_aktif : 1 = fitur clock in/out aktif di aplikasi mobile,
--                    0 = disembunyikan dan sales bebas mencatat kunjungan
--
-- Status clock in/out tiap sales TIDAK disimpan di sini; aplikasi mobile
-- menyimpannya di perangkat dan mereset otomatis saat tanggal berganti.
--
-- Jalankan sekali di phpMyAdmin. Aman dijalankan berulang.
-- ============================================================

SET NAMES utf8mb4;

CREATE TABLE IF NOT EXISTS tbl_pengaturan_presensi (
    id_pengaturan TINYINT NOT NULL PRIMARY KEY,
    jam_masuk TIME NOT NULL DEFAULT '08:00:00',
    jam_pulang TIME NULL DEFAULT '17:00:00',
    presensi_aktif TINYINT(1) NOT NULL DEFAULT 1,
    diperbarui_pada TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Pastikan selalu ada satu baris pengaturan tanpa menimpa nilai HR.
INSERT INTO tbl_pengaturan_presensi (id_pengaturan, jam_masuk, jam_pulang, presensi_aktif)
VALUES (1, '08:00:00', '17:00:00', 1)
ON DUPLICATE KEY UPDATE id_pengaturan = id_pengaturan;
