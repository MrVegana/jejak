<?php
/**
 * komponen_gaji.php — kelola kolom/komponen gaji (khusus HR).
 *
 * GET
 *   Daftar semua komponen (aktif & nonaktif).
 *
 * POST
 * {
 *   "action": "create" | "update" | "delete" | "toggle",
 *   "id_komponen": 4,                    <- update/delete/toggle
 *   "kode": "bonus_target",
 *   "nama": "Bonus target",
 *   "jenis": "Pendapatan",               <- Pendapatan | Potongan
 *   "tipe": "Per_kunjungan",             <- Nominal | Per_hari |
 *                                           Per_kunjungan | Persen_gaji_pokok |
 *                                           Potongan_izin
 *   "nilai": 50000,
 *   "sumber": "Kunjungan_valid",         <- Manual | Hari_hadir |
 *                                           Kunjungan_valid | Izin
 *   "bisa_diedit": true,
 *   "urutan": 5,
 *   "aktif": true,
 *   "keterangan": "...",
 *   "periode_berlaku": "2026-11-01"      <- opsional
 * }
 *
 * Setiap komponen otomatis menjadi satu kolom di tabel payroll HR.
 */

declare(strict_types=1);

require_once __DIR__ . '/auth.php';

const JENIS_KOMPONEN = ['Pendapatan', 'Potongan'];
const TIPE_KOMPONEN = ['Nominal', 'Per_hari', 'Per_kunjungan', 'Persen_gaji_pokok', 'Potongan_izin'];
const SUMBER_KOMPONEN = ['Manual', 'Hari_hadir', 'Kunjungan_valid', 'Izin'];

$pengguna = wajibLogin($pdo);
wajibRole($pengguna, 'HR');

if ($pengguna['id_hr'] === null) {
    gagal('Profil HR tidak ditemukan untuk akun ini.', 'HR_PROFILE_NOT_FOUND', 400);
}

if (!tabelAda($pdo, 'tbl_komponen_gaji')) {
    gagal(
        'Tabel komponen gaji belum ada. Jalankan backend/database/08_komponen_gaji_fleksibel.sql.',
        'KOMPONEN_TABLE_MISSING',
        409
    );
}

function daftarKomponenGaji(PDO $pdo): array
{
    $stmt = $pdo->query(
        'SELECT id_komponen, kode, nama, jenis, tipe, nilai, sumber,
                bisa_diedit, urutan, aktif, keterangan, periode_berlaku
         FROM tbl_komponen_gaji
         ORDER BY urutan ASC, id_komponen ASC'
    );

    $rows = $stmt->fetchAll();
    foreach ($rows as &$row) {
        $row['id_komponen'] = (int)$row['id_komponen'];
        $row['nilai'] = (float)$row['nilai'];
        $row['bisa_diedit'] = (bool)$row['bisa_diedit'];
        $row['urutan'] = (int)$row['urutan'];
        $row['aktif'] = (bool)$row['aktif'];
    }
    unset($row);

    return $rows;
}

/** Validasi + normalisasi input komponen. */
function validasiKomponenGaji(array $data): array
{
    $kode = strtolower(trim((string)(ambil($data, 'kode', ''))));
    $nama = trim((string)(ambil($data, 'nama', '')));
    $jenis = trim((string)(ambil($data, 'jenis', 'Pendapatan')));
    $tipe = trim((string)(ambil($data, 'tipe', 'Nominal')));
    $sumber = trim((string)(ambil($data, 'sumber', 'Manual')));
    $nilaiMentah = ambil($data, 'nilai', 0);

    if (!preg_match('/^[a-z0-9_]{2,50}$/', $kode)) {
        gagal(
            'Kode komponen wajib 2-50 karakter: huruf kecil, angka, atau garis bawah.',
            'INVALID_KODE',
            400
        );
    }
    if ($nama === '') {
        gagal('Nama komponen wajib diisi.', 'MISSING_NAMA', 400);
    }
    if (!in_array($jenis, JENIS_KOMPONEN, true)) {
        gagal('Jenis komponen harus Pendapatan atau Potongan.', 'INVALID_JENIS', 400);
    }
    if (!in_array($tipe, TIPE_KOMPONEN, true)) {
        gagal('Tipe komponen tidak dikenal.', 'INVALID_TIPE', 400);
    }
    if (!in_array($sumber, SUMBER_KOMPONEN, true)) {
        gagal('Sumber komponen tidak dikenal.', 'INVALID_SUMBER', 400);
    }
    if (!is_numeric($nilaiMentah) || (float)$nilaiMentah < 0) {
        gagal('Nilai komponen harus berupa angka >= 0.', 'INVALID_NILAI', 400);
    }

    $periodeBerlaku = ambil($data, 'periode_berlaku');
    $periodeBerlaku = $periodeBerlaku !== null ? trim((string)$periodeBerlaku) : '';
    if ($periodeBerlaku !== '') {
        if (preg_match('/^\d{4}-(0[1-9]|1[0-2])$/', $periodeBerlaku)) {
            $periodeBerlaku .= '-01';
        } elseif (!preg_match('/^\d{4}-(0[1-9]|1[0-2])-(0[1-9]|[12]\d|3[01])$/', $periodeBerlaku)) {
            gagal(
                "Format periode_berlaku harus YYYY-MM atau YYYY-MM-DD.",
                'INVALID_PERIODE_BERLAKU',
                400
            );
        }
    }

    return [
        'kode'            => $kode,
        'nama'            => $nama,
        'jenis'           => $jenis,
        'tipe'            => $tipe,
        'nilai'           => round((float)$nilaiMentah, 2),
        'sumber'          => $sumber,
        'bisa_diedit'     => (int)(bool)(ambil($data, 'bisa_diedit', 1)),
        'urutan'          => (int)(ambil($data, 'urutan', 0)),
        'aktif'           => (int)(bool)(ambil($data, 'aktif', 1)),
        'keterangan'      => ambil($data, 'keterangan') !== null && ambil($data, 'keterangan') !== ''
            ? (string)ambil($data, 'keterangan')
            : null,
        'periode_berlaku' => $periodeBerlaku !== '' ? $periodeBerlaku : null,
    ];
}

$method = strtoupper($_SERVER['REQUEST_METHOD'] ?? 'GET');

if ($method === 'GET') {
    sukses(daftarKomponenGaji($pdo), 'Daftar komponen gaji.');
}

wajibMethod('POST');

$data = inputJson();
$action = strtolower((string)(ambil($data, 'action') ?? ''));

if ($action === 'create') {
    $komponen = validasiKomponenGaji($data);

    try {
        $stmt = $pdo->prepare(
            'INSERT INTO tbl_komponen_gaji
                (kode, nama, jenis, tipe, nilai, sumber, bisa_diedit,
                 urutan, aktif, keterangan, periode_berlaku)
             VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)'
        );
        $stmt->execute([
            $komponen['kode'],
            $komponen['nama'],
            $komponen['jenis'],
            $komponen['tipe'],
            $komponen['nilai'],
            $komponen['sumber'],
            $komponen['bisa_diedit'],
            $komponen['urutan'],
            $komponen['aktif'],
            $komponen['keterangan'],
            $komponen['periode_berlaku'],
        ]);
    } catch (PDOException $e) {
        if ($e->getCode() === '23000') {
            gagal('Kode komponen sudah dipakai. Gunakan kode lain.', 'KODE_DUPLIKAT', 409);
        }
        throw $e;
    }

    sukses(daftarKomponenGaji($pdo), 'Komponen gaji ditambahkan.', 201);
}

if ($action === 'update') {
    $idKomponen = (int)(ambil($data, 'id_komponen', 0));
    if ($idKomponen <= 0) {
        gagal('id_komponen wajib diisi.', 'MISSING_ID_KOMPONEN', 400);
    }

    $komponen = validasiKomponenGaji($data);

    try {
        $stmt = $pdo->prepare(
            'UPDATE tbl_komponen_gaji
             SET kode = ?, nama = ?, jenis = ?, tipe = ?, nilai = ?, sumber = ?,
                 bisa_diedit = ?, urutan = ?, aktif = ?, keterangan = ?,
                 periode_berlaku = ?
             WHERE id_komponen = ?'
        );
        $stmt->execute([
            $komponen['kode'],
            $komponen['nama'],
            $komponen['jenis'],
            $komponen['tipe'],
            $komponen['nilai'],
            $komponen['sumber'],
            $komponen['bisa_diedit'],
            $komponen['urutan'],
            $komponen['aktif'],
            $komponen['keterangan'],
            $komponen['periode_berlaku'],
            $idKomponen,
        ]);
    } catch (PDOException $e) {
        if ($e->getCode() === '23000') {
            gagal('Kode komponen sudah dipakai. Gunakan kode lain.', 'KODE_DUPLIKAT', 409);
        }
        throw $e;
    }

    sukses(daftarKomponenGaji($pdo), 'Komponen gaji diperbarui.');
}

if ($action === 'delete') {
    $idKomponen = (int)(ambil($data, 'id_komponen', 0));
    if ($idKomponen <= 0) {
        gagal('id_komponen wajib diisi.', 'MISSING_ID_KOMPONEN', 400);
    }

    $stmt = $pdo->prepare('DELETE FROM tbl_komponen_gaji WHERE id_komponen = ?');
    $stmt->execute([$idKomponen]);

    sukses(daftarKomponenGaji($pdo), 'Komponen gaji dihapus.');
}

if ($action === 'toggle') {
    $idKomponen = (int)(ambil($data, 'id_komponen', 0));
    if ($idKomponen <= 0) {
        gagal('id_komponen wajib diisi.', 'MISSING_ID_KOMPONEN', 400);
    }

    $stmt = $pdo->prepare(
        'UPDATE tbl_komponen_gaji SET aktif = 1 - aktif WHERE id_komponen = ?'
    );
    $stmt->execute([$idKomponen]);

    sukses(daftarKomponenGaji($pdo), 'Status komponen diperbarui.');
}

gagal(
    "Aksi tidak valid. Gunakan 'create', 'update', 'delete', atau 'toggle'.",
    'INVALID_ACTION',
    400
);
