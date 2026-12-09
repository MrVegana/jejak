-- ============================================================
-- 08 — Komponen gaji fleksibel (payroll)
--
-- Menambah tabel komponen gaji yang bisa ditambah/dikurangi HR
-- tanpa mengubah kode. Setiap baris tbl_komponen_gaji menjadi
-- satu kolom di tabel payroll HR.
--
-- Aturan default yang diminta:
--   • Gaji pokok              Rp1.000.000 / bulan
--   • Uang ongkos / transport Rp60.000 / hari masuk
--                             (hari dengan check-in pertama)
--   • Insentif kunjungan      Rp20.000 / kunjungan valid
--                             (jumlah kunjungan bisa dikoreksi HR)
--   • Potongan izin/cuti      gaji pokok / 22 hari kerja x hari izin
--
-- Jalankan SEKALI di phpMyAdmin. Aman dijalankan berulang.
-- ============================================================

SET NAMES utf8mb4;

-- ------------------------------------------------------------
-- Master komponen gaji
-- ------------------------------------------------------------
CREATE TABLE IF NOT EXISTS tbl_komponen_gaji (
    id_komponen INT AUTO_INCREMENT PRIMARY KEY,
    kode VARCHAR(50) NOT NULL UNIQUE,
    nama VARCHAR(150) NOT NULL,
    jenis ENUM('Pendapatan', 'Potongan') NOT NULL DEFAULT 'Pendapatan',
    tipe ENUM('Nominal', 'Per_hari', 'Per_kunjungan', 'Persen_gaji_pokok', 'Potongan_izin')
        NOT NULL DEFAULT 'Nominal',
    nilai DECIMAL(15,2) NOT NULL DEFAULT 0.00,
    sumber ENUM('Manual', 'Hari_hadir', 'Kunjungan_valid', 'Izin')
        NOT NULL DEFAULT 'Manual',
    bisa_diedit TINYINT(1) NOT NULL DEFAULT 1,
    urutan INT NOT NULL DEFAULT 0,
    aktif TINYINT(1) NOT NULL DEFAULT 1,
    keterangan VARCHAR(255) NULL,
    periode_berlaku DATE NULL,
    created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    INDEX idx_komponen_aktif (aktif, urutan)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- ------------------------------------------------------------
-- Rincian komponen per slip gaji (snapshot saat rekap diproses)
-- ------------------------------------------------------------
CREATE TABLE IF NOT EXISTS tbl_penggajian_detail (
    id_detail INT AUTO_INCREMENT PRIMARY KEY,
    id_gaji INT NOT NULL,
    id_komponen INT NULL,
    kode_komponen VARCHAR(50) NOT NULL,
    nama_komponen VARCHAR(150) NOT NULL,
    jenis ENUM('Pendapatan', 'Potongan') NOT NULL,
    qty DECIMAL(12,2) NOT NULL DEFAULT 0.00,
    satuan VARCHAR(30) NULL,
    nilai_satuan DECIMAL(15,2) NOT NULL DEFAULT 0.00,
    subtotal DECIMAL(15,2) NOT NULL DEFAULT 0.00,
    keterangan VARCHAR(255) NULL,
    created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
    UNIQUE KEY uk_detail_gaji_komponen (id_gaji, kode_komponen),
    CONSTRAINT fk_detail_gaji FOREIGN KEY (id_gaji)
        REFERENCES tbl_penggajian(id_gaji) ON DELETE CASCADE,
    CONSTRAINT fk_detail_komponen FOREIGN KEY (id_komponen)
        REFERENCES tbl_komponen_gaji(id_komponen) ON DELETE SET NULL,
    INDEX idx_detail_gaji (id_gaji)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- ------------------------------------------------------------
-- Koreksi manual HR per sales/periode/komponen
-- Contoh: jumlah kunjungan insentif diturunkan dari 40 menjadi 35.
-- ------------------------------------------------------------
CREATE TABLE IF NOT EXISTS tbl_penggajian_override (
    id_override INT AUTO_INCREMENT PRIMARY KEY,
    id_sales INT NOT NULL,
    periode VARCHAR(10) NOT NULL,
    id_komponen INT NOT NULL,
    qty DECIMAL(12,2) NULL,
    nilai_satuan DECIMAL(15,2) NULL,
    keterangan VARCHAR(255) NULL,
    updated_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    UNIQUE KEY uk_override_sales_periode_komponen (id_sales, periode, id_komponen),
    CONSTRAINT fk_override_sales FOREIGN KEY (id_sales)
        REFERENCES tbl_sales(id_sales) ON DELETE CASCADE,
    CONSTRAINT fk_override_komponen FOREIGN KEY (id_komponen)
        REFERENCES tbl_komponen_gaji(id_komponen) ON DELETE CASCADE,
    INDEX idx_override_periode (periode)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- ------------------------------------------------------------
-- Kolom ringkasan tambahan di tbl_penggajian
-- ------------------------------------------------------------
ALTER TABLE tbl_penggajian
    ADD COLUMN IF NOT EXISTS hari_hadir INT NOT NULL DEFAULT 0 AFTER total_kunjungan_valid,
    ADD COLUMN IF NOT EXISTS total_uang_ongkos DECIMAL(15,2) NOT NULL DEFAULT 0.00 AFTER gaji_pokok,
    ADD COLUMN IF NOT EXISTS total_pendapatan DECIMAL(15,2) NOT NULL DEFAULT 0.00 AFTER total_insentif;

-- ------------------------------------------------------------
-- Kolom pendukung di pengaturan gaji lama (tetap dipakai sebagai fallback)
-- ------------------------------------------------------------
ALTER TABLE tbl_pengaturan_gaji
    ADD COLUMN IF NOT EXISTS uang_ongkos_per_hari DECIMAL(15,2) NOT NULL DEFAULT 60000.00 AFTER insentif_per_kunjungan,
    ADD COLUMN IF NOT EXISTS hari_kerja_bulanan INT NOT NULL DEFAULT 22 AFTER uang_ongkos_per_hari;

-- Pastikan selalu ada satu baris pengaturan untuk FK id_pengaturan.
INSERT INTO tbl_pengaturan_gaji (gaji_pokok, insentif_per_kunjungan, periode_berlaku)
SELECT 1000000.00, 20000.00, '2026-01-01'
FROM DUAL
WHERE NOT EXISTS (SELECT 1 FROM tbl_pengaturan_gaji);

-- ------------------------------------------------------------
-- Seed komponen default.
-- ON DUPLICATE KEY UPDATE kode = kode sengaja TIDAK menimpa nilai
-- yang sudah diubah HR saat file ini dijalankan ulang.
-- ------------------------------------------------------------
INSERT INTO tbl_komponen_gaji
    (kode, nama, jenis, tipe, nilai, sumber, bisa_diedit, urutan, aktif, keterangan)
VALUES
    ('gaji_pokok', 'Gaji pokok', 'Pendapatan', 'Nominal', 1000000.00, 'Manual', 0, 1, 1,
        'Gaji pokok bulanan'),
    ('uang_ongkos', 'Uang ongkos / transport', 'Pendapatan', 'Per_hari', 60000.00, 'Hari_hadir', 0, 2, 1,
        'Rp60.000 per hari masuk (check-in pertama)'),
    ('insentif_kunjungan', 'Insentif kunjungan', 'Pendapatan', 'Per_kunjungan', 20000.00, 'Kunjungan_valid', 1, 3, 1,
        'Rp20.000 per kunjungan valid; jumlah bisa dikoreksi HR'),
    ('potongan_izin', 'Potongan izin / cuti', 'Potongan', 'Potongan_izin', 0.00, 'Izin', 0, 4, 1,
        'Gaji pokok / 22 hari kerja x hari izin')
ON DUPLICATE KEY UPDATE kode = VALUES(kode);
