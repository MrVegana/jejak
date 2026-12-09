<?php
/**
 * upload_lampiran.php — simpan lampiran surat izin/cuti (khusus Sales).
 *
 * POST { "data": "<base64 PDF/JPG/PNG>" }
 *
 * Response sukses:
 * {
 *   "success": true,
 *   "message": "Lampiran tersimpan.",
 *   "data": { "file": "uploads/izin_1_20261203_081500_ab12cd34.pdf",
 *             "url": "https://domain/uploads/..." }
 * }
 *
 * Nilai "file" inilah yang dikirim ke permohonan.php sebagai "lampiran".
 * Yang disimpan di database hanya path relatif tersebut, bukan isi berkas.
 */

declare(strict_types=1);

require_once __DIR__ . '/auth.php';

wajibMethod('POST');
$pengguna = wajibLogin($pdo);
wajibRole($pengguna, 'Sales');

if ($pengguna['id_sales'] === null) {
    gagal('Profil sales tidak ditemukan untuk akun ini.', 'SALES_PROFILE_NOT_FOUND', 400);
}

$data = inputJson();
$base64 = (string)(ambil($data, 'data') ?? '');

if ($base64 === '') {
    gagal('Data lampiran wajib dikirim.', 'MISSING_LAMPIRAN', 400);
}

// Buang prefix data URI kalau ada ("data:application/pdf;base64,...").
if (str_contains($base64, ',')) {
    $base64 = substr($base64, strpos($base64, ',') + 1);
}

$biner = base64_decode($base64, true);
if ($biner === false || $biner === '') {
    gagal('Data lampiran bukan Base64 yang valid.', 'INVALID_LAMPIRAN_DATA', 400);
}

$maksByte = 10 * 1024 * 1024;
if (strlen($biner) > $maksByte) {
    gagal('Ukuran lampiran terlalu besar (maksimal 10 MB).', 'LAMPIRAN_TOO_LARGE', 413);
}

// Deteksi tipe berkas dari isinya, bukan dari nama/header yang dikirim klien.
$mime = '';
if (class_exists('finfo')) {
    $finfo = new finfo(FILEINFO_MIME_TYPE);
    $mime = (string)$finfo->buffer($biner);
}

if ($mime === '' || $mime === 'application/octet-stream') {
    if (strncmp($biner, '%PDF-', 5) === 0) {
        $mime = 'application/pdf';
    } else {
        $info = @getimagesizefromstring($biner);
        if ($info !== false) {
            $mime = (string)($info['mime'] ?? '');
        }
    }
}

$ekstensi = match ($mime) {
    'application/pdf' => 'pdf',
    'image/jpeg'      => 'jpg',
    'image/png'       => 'png',
    default           => null,
};

if ($ekstensi === null) {
    gagal('Format lampiran harus PDF, JPG, atau PNG.', 'UNSUPPORTED_LAMPIRAN', 400);
}

if ($ekstensi === 'pdf' && strncmp($biner, '%PDF-', 5) !== 0) {
    gagal('Berkas PDF tidak valid.', 'INVALID_PDF', 400);
}

$folder = __DIR__ . '/uploads';
if (!is_dir($folder) && !@mkdir($folder, 0755, true) && !is_dir($folder)) {
    gagal('Folder penyimpanan lampiran tidak dapat dibuat.', 'UPLOAD_DIR_FAILED', 500);
}

$namaFile = sprintf(
    'izin_%d_%s_%s.%s',
    (int)$pengguna['id_sales'],
    date('Ymd_His'),
    bin2hex(random_bytes(4)),
    $ekstensi
);

$tujuan = $folder . '/' . $namaFile;
if (@file_put_contents($tujuan, $biner, LOCK_EX) === false) {
    gagal('Lampiran gagal disimpan di server.', 'UPLOAD_FAILED', 500);
}

// URL absolut (berguna untuk ditampilkan di panel HR).
$skema = (!empty($_SERVER['HTTPS']) && $_SERVER['HTTPS'] !== 'off') ? 'https' : 'http';
$host = $_SERVER['HTTP_HOST'] ?? 'localhost';
$folderUrl = rtrim(str_replace('\\', '/', dirname($_SERVER['SCRIPT_NAME'] ?? '/api')), '/');

sukses([
    'file' => 'uploads/' . $namaFile,
    'url'  => $skema . '://' . $host . $folderUrl . '/uploads/' . $namaFile,
], 'Lampiran tersimpan.', 201);
