<?php
/**
 * presensi.php — pengaturan jam presensi (clock in / clock out).
 *
 * GET  -> baca pengaturan. Semua pengguna yang login boleh membaca
 *         (aplikasi mobile butuh ini untuk menentukan jam buka clock in).
 * POST -> simpan pengaturan. Khusus HR.
 *
 * POST body:
 * {
 *   "jam_masuk": "08:00",       // HH:MM atau HH:MM:SS
 *   "jam_pulang": "17:00",      // opsional, boleh null/kosong
 *   "presensi_aktif": true      // false = fitur clock in/out dimatikan
 * }
 */

declare(strict_types=1);

require_once __DIR__ . '/auth.php';

$pengguna = wajibLogin($pdo);

/**
 * Pastikan tabel pengaturan ada. Ini membuat endpoint tetap berfungsi
 * walau 09_pengaturan_presensi.sql belum dijalankan di hosting.
 */
function pastikanTabelPresensi(PDO $pdo): void
{
    static $sudah = false;
    if ($sudah) {
        return;
    }

    $pdo->exec(
        "CREATE TABLE IF NOT EXISTS tbl_pengaturan_presensi (
            id_pengaturan TINYINT NOT NULL PRIMARY KEY,
            jam_masuk TIME NOT NULL DEFAULT '08:00:00',
            jam_pulang TIME NULL DEFAULT '17:00:00',
            presensi_aktif TINYINT(1) NOT NULL DEFAULT 1,
            diperbarui_pada TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP
        ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4"
    );

    $ada = (int)$pdo->query('SELECT COUNT(*) FROM tbl_pengaturan_presensi')->fetchColumn();
    if ($ada === 0) {
        $pdo->exec(
            "INSERT INTO tbl_pengaturan_presensi (id_pengaturan, jam_masuk, jam_pulang, presensi_aktif)
             VALUES (1, '08:00:00', '17:00:00', 1)"
        );
    }

    $sudah = true;
}

/** Normalisasi jam "8:5" / "08:00" / "08:00:00" -> "HH:MM:SS", atau null bila tidak valid. */
function normalisasiJam($nilai): ?string
{
    if ($nilai === null) {
        return null;
    }

    $teks = trim((string)$nilai);
    if ($teks === '') {
        return null;
    }

    if (!preg_match('/^(\d{1,2}):(\d{2})(?::(\d{2}))?$/', $teks, $m)) {
        return null;
    }

    $jam = (int)$m[1];
    $menit = (int)$m[2];
    $detik = isset($m[3]) ? (int)$m[3] : 0;

    if ($jam > 23 || $menit > 59 || $detik > 59) {
        return null;
    }

    return sprintf('%02d:%02d:%02d', $jam, $menit, $detik);
}

/** Konversi TIME MySQL ke "HH:MM" untuk tampilan klien. */
function jamTampil(?string $nilai): ?string
{
    if ($nilai === null || $nilai === '') {
        return null;
    }
    return substr((string)$nilai, 0, 5);
}

function ambilPengaturanPresensi(PDO $pdo): array
{
    $stmt = $pdo->query('SELECT * FROM tbl_pengaturan_presensi WHERE id_pengaturan = 1 LIMIT 1');
    $row = $stmt->fetch();

    if (!$row) {
        return [
            'jam_masuk'      => '08:00',
            'jam_pulang'     => '17:00',
            'presensi_aktif' => true,
            'diperbarui'     => null,
        ];
    }

    return [
        'jam_masuk'      => jamTampil($row['jam_masuk']),
        'jam_pulang'     => jamTampil($row['jam_pulang']),
        'presensi_aktif' => (bool)$row['presensi_aktif'],
        'diperbarui'     => $row['diperbarui_pada'],
    ];
}

$method = strtoupper($_SERVER['REQUEST_METHOD'] ?? 'GET');

pastikanTabelPresensi($pdo);

/* ============================================================
 * GET — baca pengaturan (semua pengguna login)
 * ============================================================ */
if ($method === 'GET') {
    sukses(ambilPengaturanPresensi($pdo), 'Pengaturan presensi.');
}

/* ============================================================
 * POST — simpan pengaturan (khusus HR)
 * ============================================================ */
wajibMethod('POST');
wajibRole($pengguna, 'HR');

$data = inputJson();

$jamMasuk = normalisasiJam(ambil($data, 'jam_masuk'));
if ($jamMasuk === null) {
    gagal('jam_masuk wajib diisi dengan format HH:MM.', 'JAM_MASUK_TIDAK_VALID', 400);
}

$jamPulangRaw = ambil($data, 'jam_pulang');
$jamPulang = normalisasiJam($jamPulangRaw);
if ($jamPulangRaw !== null && trim((string)$jamPulangRaw) !== '' && $jamPulang === null) {
    gagal('jam_pulang harus berformat HH:MM.', 'JAM_PULANG_TIDAK_VALID', 400);
}

$aktif = true;
$aktifRaw = ambil($data, 'presensi_aktif');
if ($aktifRaw !== null) {
    // Terima boolean JSON, "true"/"false", atau 1/0.
    if (is_bool($aktifRaw)) {
        $aktif = $aktifRaw;
    } elseif (is_numeric($aktifRaw)) {
        $aktif = (int)$aktifRaw === 1;
    } else {
        $aktif = filter_var($aktifRaw, FILTER_VALIDATE_BOOLEAN, FILTER_NULL_ON_FAILURE) ?? true;
    }
}

try {
    $stmt = $pdo->prepare(
        'UPDATE tbl_pengaturan_presensi
         SET jam_masuk = ?, jam_pulang = ?, presensi_aktif = ?
         WHERE id_pengaturan = 1'
    );
    $stmt->execute([$jamMasuk, $jamPulang, $aktif ? 1 : 0]);

    if ($stmt->rowCount() === 0) {
        // Baris belum ada (mungkin terhapus): buat baru.
        $stmt = $pdo->prepare(
            'INSERT INTO tbl_pengaturan_presensi (id_pengaturan, jam_masuk, jam_pulang, presensi_aktif)
             VALUES (1, ?, ?, ?)
             ON DUPLICATE KEY UPDATE jam_masuk = VALUES(jam_masuk),
                                     jam_pulang = VALUES(jam_pulang),
                                     presensi_aktif = VALUES(presensi_aktif)'
        );
        $stmt->execute([$jamMasuk, $jamPulang, $aktif ? 1 : 0]);
    }
} catch (PDOException $e) {
    error_log('[presensi:simpan] ' . $e->getMessage());
    gagal('Pengaturan presensi gagal disimpan.', 'PRESENSI_SAVE_FAILED', 500);
}

sukses(ambilPengaturanPresensi($pdo), 'Pengaturan presensi disimpan.');
