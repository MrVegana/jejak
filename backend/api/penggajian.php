<?php
/**
 * penggajian.php — rekap & proses penggajian (khusus HR).
 *
 * GET  ?periode=2026-11
 *   Menghitung gaji dari komponen gaji fleksibel + kunjungan valid + izin.
 *
 * POST
 * {
 *   "action": "process",
 *   "periode": "2026-11"
 * }
 *   Menyimpan / memperbarui rekap ke tbl_penggajian + rincian komponen.
 *
 * POST
 * {
 *   "action": "update_item",
 *   "periode": "2026-11",
 *   "id_sales": 3,
 *   "id_komponen": 4,
 *   "qty": 35
 * }
 *   Mengoreksi qty/nilai satu komponen untuk satu sales (mis. jumlah
 *   kunjungan insentif diturunkan). Kirim qty & nilai_satuan null untuk
 *   mengembalikan ke hitungan otomatis.
 */

declare(strict_types=1);

require_once __DIR__ . '/auth.php';

const HARI_KERJA_BULANAN = 22;
const TARGET_KUNJUNGAN_BULANAN = 176;

function periodeValid(string $periode): bool
{
    return (bool)preg_match('/^\d{4}-(0[1-9]|1[0-2])$/', $periode);
}

/**
 * Komponen gaji aktif yang berlaku pada periode.
 * Kalau kode sama punya beberapa periode_berlaku, ambil yang terbaru.
 */
function ambilKomponenGaji(PDO $pdo, string $akhirPeriode): array
{
    if (!tabelAda($pdo, 'tbl_komponen_gaji')) {
        return [];
    }

    $stmt = $pdo->prepare(
        'SELECT id_komponen, kode, nama, jenis, tipe, nilai, sumber,
                bisa_diedit, urutan, aktif, keterangan, periode_berlaku
         FROM tbl_komponen_gaji
         WHERE aktif = 1
           AND (periode_berlaku IS NULL OR periode_berlaku <= ?)
         ORDER BY urutan ASC, id_komponen ASC'
    );
    $stmt->execute([$akhirPeriode]);

    $perKode = [];
    foreach ($stmt->fetchAll() as $row) {
        $kode = (string)$row['kode'];
        if (!isset($perKode[$kode])) {
            $perKode[$kode] = $row;
            continue;
        }

        $lama = $perKode[$kode]['periode_berlaku'];
        $baru = $row['periode_berlaku'];
        if ($baru !== null && ($lama === null || strcmp((string)$baru, (string)$lama) > 0)) {
            $perKode[$kode] = $row;
        }
    }

    $rows = array_values($perKode);
    usort($rows, static function (array $a, array $b): int {
        $urut = ((int)$a['urutan']) <=> ((int)$b['urutan']);
        return $urut !== 0 ? $urut : ((int)$a['id_komponen'] <=> (int)$b['id_komponen']);
    });

    return $rows;
}

/** Pengaturan gaji lama; dipakai sebagai fallback & untuk FK id_pengaturan. */
function ambilPengaturanGaji(PDO $pdo, string $akhirPeriode): ?array
{
    $stmt = $pdo->prepare(
        'SELECT id_pengaturan, gaji_pokok, insentif_per_kunjungan, periode_berlaku
         FROM tbl_pengaturan_gaji
         WHERE periode_berlaku <= ?
         ORDER BY periode_berlaku DESC
         LIMIT 1'
    );
    $stmt->execute([$akhirPeriode]);
    $pengaturan = $stmt->fetch();

    if (!$pengaturan) {
        $pengaturan = $pdo->query(
            'SELECT id_pengaturan, gaji_pokok, insentif_per_kunjungan, periode_berlaku
             FROM tbl_pengaturan_gaji
             ORDER BY periode_berlaku DESC
             LIMIT 1'
        )->fetch();
    }

    return $pengaturan ?: null;
}

/** Komponen cadangan kalau migrasi 08 belum dijalankan. */
function komponenCadangan(float $gajiPokok, float $insentifPerKunjungan): array
{
    return [
        [
            'id_komponen' => 0, 'kode' => 'gaji_pokok', 'nama' => 'Gaji pokok',
            'jenis' => 'Pendapatan', 'tipe' => 'Nominal', 'nilai' => $gajiPokok,
            'sumber' => 'Manual', 'bisa_diedit' => 0, 'urutan' => 1, 'aktif' => 1,
            'keterangan' => 'Gaji pokok bulanan', 'periode_berlaku' => null,
        ],
        [
            'id_komponen' => 0, 'kode' => 'insentif_kunjungan', 'nama' => 'Insentif kunjungan',
            'jenis' => 'Pendapatan', 'tipe' => 'Per_kunjungan', 'nilai' => $insentifPerKunjungan,
            'sumber' => 'Kunjungan_valid', 'bisa_diedit' => 0, 'urutan' => 2, 'aktif' => 1,
            'keterangan' => 'Insentif per kunjungan valid', 'periode_berlaku' => null,
        ],
        [
            'id_komponen' => 0, 'kode' => 'potongan_izin', 'nama' => 'Potongan izin / cuti',
            'jenis' => 'Potongan', 'tipe' => 'Potongan_izin', 'nilai' => 0,
            'sumber' => 'Izin', 'bisa_diedit' => 0, 'urutan' => 3, 'aktif' => 1,
            'keterangan' => 'Gaji pokok / hari kerja x hari izin', 'periode_berlaku' => null,
        ],
    ];
}

function labelSatuan(string $tipe): string
{
    switch ($tipe) {
        case 'Per_hari':
        case 'Potongan_izin':
            return 'hari';
        case 'Per_kunjungan':
            return 'kunjungan';
        case 'Persen_gaji_pokok':
            return '%';
        default:
            return 'bulan';
    }
}

/**
 * Hitung rekap gaji satu periode.
 * Mengembalikan null bila belum ada komponen/pengaturan gaji.
 */
function hitungRekapGaji(PDO $pdo, string $periode): ?array
{
    $awalPeriode = $periode . '-01';
    $akhirPeriode = date('Y-m-t', strtotime($awalPeriode));

    $pengaturan = ambilPengaturanGaji($pdo, $akhirPeriode);
    $komponen = ambilKomponenGaji($pdo, $akhirPeriode);

    $gajiPokok = 0.0;
    $insentifPerKunjungan = 0.0;
    $adaGajiPokok = false;
    $adaInsentif = false;

    foreach ($komponen as $k) {
        if ($k['kode'] === 'gaji_pokok') {
            $gajiPokok = (float)$k['nilai'];
            $adaGajiPokok = true;
        }
        if ($k['kode'] === 'insentif_kunjungan') {
            $insentifPerKunjungan = (float)$k['nilai'];
            $adaInsentif = true;
        }
    }

    if (!$komponen) {
        if (!$pengaturan) {
            return null;
        }
        $gajiPokok = (float)$pengaturan['gaji_pokok'];
        $insentifPerKunjungan = (float)$pengaturan['insentif_per_kunjungan'];
        $komponen = komponenCadangan($gajiPokok, $insentifPerKunjungan);
    } else {
        if (!$adaGajiPokok && $pengaturan) {
            $gajiPokok = (float)$pengaturan['gaji_pokok'];
        }
        if (!$adaInsentif && $pengaturan) {
            $insentifPerKunjungan = (float)$pengaturan['insentif_per_kunjungan'];
        }
    }

    // Kunjungan valid + hari masuk (check-in pertama tiap hari).
    $stmt = $pdo->prepare(
        "SELECT id_sales,
                COUNT(*) AS jumlah_kunjungan,
                COUNT(DISTINCT DATE(waktu_checkin)) AS jumlah_hari_hadir
         FROM tbl_kunjungan
         WHERE status_verifikasi = 'Valid'
           AND DATE_FORMAT(waktu_checkin, '%Y-%m') = ?
         GROUP BY id_sales"
    );
    $stmt->execute([$periode]);
    $kunjunganValid = [];
    $hariHadir = [];
    foreach ($stmt->fetchAll() as $row) {
        $idSales = (int)$row['id_sales'];
        $kunjunganValid[$idSales] = (int)$row['jumlah_kunjungan'];
        $hariHadir[$idSales] = (int)$row['jumlah_hari_hadir'];
    }

    // Izin/cuti disetujui yang beririsan dengan periode ini.
    $stmt = $pdo->prepare(
        "SELECT id_sales,
                COALESCE(SUM(
                    DATEDIFF(LEAST(tanggal_selesai, ?), GREATEST(tanggal_mulai, ?)) + 1
                ), 0) AS hari
         FROM tbl_permohonan
         WHERE status = 'Approved'
           AND tanggal_mulai <= ?
           AND tanggal_selesai >= ?
         GROUP BY id_sales"
    );
    $stmt->execute([$akhirPeriode, $awalPeriode, $akhirPeriode, $awalPeriode]);
    $hariIzin = [];
    foreach ($stmt->fetchAll() as $row) {
        $hariIzin[(int)$row['id_sales']] = (int)$row['hari'];
    }

    // Koreksi manual HR (kalau tabel migrasi 08 sudah ada).
    $override = [];
    if (tabelAda($pdo, 'tbl_penggajian_override')) {
        $stmt = $pdo->prepare(
            'SELECT id_sales, id_komponen, qty, nilai_satuan, keterangan
             FROM tbl_penggajian_override
             WHERE periode = ?'
        );
        $stmt->execute([$periode]);
        foreach ($stmt->fetchAll() as $row) {
            $override[(int)$row['id_sales']][(int)$row['id_komponen']] = $row;
        }
    }

    // Status proses yang sudah tersimpan.
    $stmt = $pdo->prepare(
        'SELECT id_sales, id_gaji, tanggal_proses
         FROM tbl_penggajian
         WHERE periode = ?'
    );
    $stmt->execute([$periode]);
    $tersimpan = [];
    foreach ($stmt->fetchAll() as $row) {
        $tersimpan[(int)$row['id_sales']] = $row;
    }

    $stmt = $pdo->query(
        'SELECT s.id_sales, s.nomor_sales, p.nama
         FROM tbl_sales s
         JOIN tbl_pengguna p ON p.id_pengguna = s.id_pengguna
         ORDER BY p.nama ASC'
    );
    $daftarSales = $stmt->fetchAll();

    $items = [];
    foreach ($daftarSales as $sales) {
        $idSales = (int)$sales['id_sales'];
        $jumlahKunjungan = $kunjunganValid[$idSales] ?? 0;
        $jumlahHariHadir = $hariHadir[$idSales] ?? 0;
        $jumlahHariIzin = $hariIzin[$idSales] ?? 0;
        $hariKerja = max(0, HARI_KERJA_BULANAN - $jumlahHariIzin);

        $rincian = [];
        $totalPendapatan = 0.0;
        $totalPotongan = 0.0;
        $nilaiGajiPokok = 0.0;
        $nilaiUangOngkos = 0.0;

        foreach ($komponen as $k) {
            $idKomponen = (int)$k['id_komponen'];
            $sumber = (string)$k['sumber'];
            $tipe = (string)$k['tipe'];
            $nilai = (float)$k['nilai'];

            $qty = 1.0;
            if ($sumber === 'Hari_hadir') {
                $qty = (float)$jumlahHariHadir;
            } elseif ($sumber === 'Kunjungan_valid') {
                $qty = (float)$jumlahKunjungan;
            } elseif ($sumber === 'Izin') {
                $qty = (float)$jumlahHariIzin;
            }

            $nilaiSatuan = $nilai;
            if ($tipe === 'Persen_gaji_pokok') {
                $nilaiSatuan = $gajiPokok * $nilai / 100.0;
            } elseif ($tipe === 'Potongan_izin') {
                $nilaiSatuan = HARI_KERJA_BULANAN > 0
                    ? $gajiPokok / HARI_KERJA_BULANAN
                    : 0.0;
            }

            $diedit = false;
            $keteranganOverride = null;
            if ($idKomponen > 0 && isset($override[$idSales][$idKomponen])) {
                $ov = $override[$idSales][$idKomponen];
                if ($ov['qty'] !== null) {
                    $qty = (float)$ov['qty'];
                    $diedit = true;
                }
                if ($ov['nilai_satuan'] !== null) {
                    $nilaiSatuan = (float)$ov['nilai_satuan'];
                    $diedit = true;
                }
                if ($ov['keterangan'] !== null && $ov['keterangan'] !== '') {
                    $keteranganOverride = (string)$ov['keterangan'];
                }
            }

            $subtotal = round($qty * $nilaiSatuan, 2);
            $jenis = (string)$k['jenis'];

            if ($jenis === 'Potongan') {
                $totalPotongan += $subtotal;
            } else {
                $totalPendapatan += $subtotal;
            }

            if ($k['kode'] === 'gaji_pokok') {
                $nilaiGajiPokok = $subtotal;
            }
            if ($k['kode'] === 'uang_ongkos') {
                $nilaiUangOngkos = $subtotal;
            }

            $rincian[] = [
                'id_komponen'  => $idKomponen,
                'kode'         => (string)$k['kode'],
                'nama'         => (string)$k['nama'],
                'jenis'        => $jenis,
                'tipe'         => $tipe,
                'qty'          => round($qty, 2),
                'satuan'       => labelSatuan($tipe),
                'nilai_satuan' => round($nilaiSatuan, 2),
                'subtotal'     => $subtotal,
                'bisa_diedit'  => (bool)$k['bisa_diedit'],
                'diedit'       => $diedit,
                'keterangan'   => $keteranganOverride ?? ($k['keterangan'] ?? null),
            ];
        }

        $totalPendapatan = round($totalPendapatan, 2);
        $totalPotongan = round($totalPotongan, 2);
        $totalGaji = max(0, round($totalPendapatan - $totalPotongan, 2));
        $totalInsentif = round($totalPendapatan - $nilaiGajiPokok, 2);

        $proses = $tersimpan[$idSales] ?? null;

        $items[] = [
            'id_sales'               => $idSales,
            'id_gaji'                => $proses ? (int)$proses['id_gaji'] : null,
            'nama_sales'             => $sales['nama'],
            'nomor_sales'            => $sales['nomor_sales'],
            'hari_kerja'             => $hariKerja,
            'hari_hadir'             => $jumlahHariHadir,
            'kunjungan_valid'        => $jumlahKunjungan,
            'jumlah_izin'            => $jumlahHariIzin,
            'gaji_pokok'             => round($nilaiGajiPokok, 2),
            'total_uang_ongkos'      => round($nilaiUangOngkos, 2),
            'insentif_per_kunjungan' => round($insentifPerKunjungan, 2),
            'total_insentif'         => $totalInsentif,
            'total_pendapatan'       => $totalPendapatan,
            'total_potongan'         => $totalPotongan,
            'total_gaji'             => $totalGaji,
            'status_target'          => $jumlahKunjungan >= TARGET_KUNJUNGAN_BULANAN
                ? 'Target tercapai'
                : 'Belum tercapai',
            'sudah_diproses'         => $proses !== null,
            'tanggal_proses'         => $proses['tanggal_proses'] ?? null,
            'rincian'                => $rincian,
        ];
    }

    $komponenResponse = [];
    foreach ($komponen as $k) {
        $komponenResponse[] = [
            'id_komponen'    => (int)$k['id_komponen'],
            'kode'           => (string)$k['kode'],
            'nama'           => (string)$k['nama'],
            'jenis'          => (string)$k['jenis'],
            'tipe'           => (string)$k['tipe'],
            'nilai'          => round((float)$k['nilai'], 2),
            'sumber'         => (string)$k['sumber'],
            'bisa_diedit'    => (bool)$k['bisa_diedit'],
            'urutan'         => (int)$k['urutan'],
            'aktif'          => (bool)$k['aktif'],
            'keterangan'     => $k['keterangan'] ?? null,
            'periode_berlaku'=> $k['periode_berlaku'] ?? null,
        ];
    }

    return [
        'periode'            => $periode,
        'pengaturan'         => [
            'id_pengaturan'          => $pengaturan ? (int)$pengaturan['id_pengaturan'] : 0,
            'gaji_pokok'             => round($gajiPokok, 2),
            'insentif_per_kunjungan' => round($insentifPerKunjungan, 2),
            'periode_berlaku'        => $pengaturan['periode_berlaku'] ?? null,
        ],
        'komponen'           => $komponenResponse,
        'hari_kerja_bulanan' => HARI_KERJA_BULANAN,
        'target_kunjungan'   => TARGET_KUNJUNGAN_BULANAN,
        'items'              => $items,
    ];
}

/** Pastikan ada baris pengaturan gaji agar FK id_pengaturan tidak gagal. */
function pastikanPengaturanGaji(PDO $pdo, float $gajiPokok, float $insentif): int
{
    $stmt = $pdo->query(
        'SELECT id_pengaturan FROM tbl_pengaturan_gaji
         ORDER BY periode_berlaku DESC LIMIT 1'
    );
    $id = $stmt->fetchColumn();
    if ($id !== false) {
        return (int)$id;
    }

    $stmt = $pdo->prepare(
        'INSERT INTO tbl_pengaturan_gaji (gaji_pokok, insentif_per_kunjungan, periode_berlaku)
         VALUES (?, ?, ?)'
    );
    $stmt->execute([$gajiPokok, $insentif, date('Y-m-01')]);

    return (int)$pdo->lastInsertId();
}

/** Simpan ringkasan + rincian komponen ke database. */
function simpanRekapGaji(PDO $pdo, array $rekap, int $idHr, string $periode): void
{
    $idPengaturan = (int)$rekap['pengaturan']['id_pengaturan'];
    if ($idPengaturan <= 0) {
        $idPengaturan = pastikanPengaturanGaji(
            $pdo,
            (float)$rekap['pengaturan']['gaji_pokok'],
            (float)$rekap['pengaturan']['insentif_per_kunjungan']
        );
    }

    $kolomGaji = kolomTabel($pdo, 'tbl_penggajian');
    $opsional = [];
    foreach ([
        'hari_hadir'         => 'hari_hadir',
        'total_uang_ongkos'  => 'total_uang_ongkos',
        'total_pendapatan'   => 'total_pendapatan',
    ] as $namaKolom => $kunci) {
        if (in_array($namaKolom, $kolomGaji, true)) {
            $opsional[$namaKolom] = $kunci;
        }
    }

    $field = [
        'id_sales', 'id_hr', 'id_pengaturan', 'periode', 'total_kunjungan_valid',
        'gaji_pokok', 'total_insentif', 'total_potongan', 'total_gaji', 'tanggal_proses',
    ];
    $placeholders = array_fill(0, count($field) - 1, '?');
    $placeholders[] = 'NOW()';

    foreach (array_keys($opsional) as $namaKolom) {
        $field[] = $namaKolom;
        $placeholders[] = '?';
    }

    $update = [];
    foreach ([
        'id_hr', 'id_pengaturan', 'total_kunjungan_valid', 'gaji_pokok',
        'total_insentif', 'total_potongan', 'total_gaji', 'tanggal_proses',
    ] as $namaKolom) {
        $update[] = $namaKolom . ' = VALUES(' . $namaKolom . ')';
    }
    foreach (array_keys($opsional) as $namaKolom) {
        $update[] = $namaKolom . ' = VALUES(' . $namaKolom . ')';
    }

    $sql = 'INSERT INTO tbl_penggajian (' . implode(', ', $field) . ')
            VALUES (' . implode(', ', $placeholders) . ')
            ON DUPLICATE KEY UPDATE id_gaji = LAST_INSERT_ID(id_gaji), '
            . implode(', ', $update);
    $stmt = $pdo->prepare($sql);

    $adaDetail = tabelAda($pdo, 'tbl_penggajian_detail');
    if ($adaDetail) {
        $hapusDetail = $pdo->prepare('DELETE FROM tbl_penggajian_detail WHERE id_gaji = ?');
        $simpanDetail = $pdo->prepare(
            'INSERT INTO tbl_penggajian_detail
                (id_gaji, id_komponen, kode_komponen, nama_komponen, jenis,
                 qty, satuan, nilai_satuan, subtotal, keterangan)
             VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?)'
        );
    }

    foreach ($rekap['items'] as $item) {
        $nilai = [
            (int)$item['id_sales'],
            $idHr,
            $idPengaturan,
            $periode,
            (int)$item['kunjungan_valid'],
            (float)$item['gaji_pokok'],
            (float)$item['total_insentif'],
            (float)$item['total_potongan'],
            (float)$item['total_gaji'],
        ];
        foreach ($opsional as $kunci) {
            $nilai[] = $kunci === 'hari_hadir'
                ? (int)$item['hari_hadir']
                : (float)$item[$kunci];
        }

        $stmt->execute($nilai);
        $idGaji = (int)$pdo->lastInsertId();

        if (!$adaDetail) {
            continue;
        }

        $hapusDetail->execute([$idGaji]);
        foreach ($item['rincian'] as $rincian) {
            $simpanDetail->execute([
                $idGaji,
                (int)$rincian['id_komponen'] > 0 ? (int)$rincian['id_komponen'] : null,
                (string)$rincian['kode'],
                (string)$rincian['nama'],
                (string)$rincian['jenis'],
                (float)$rincian['qty'],
                $rincian['satuan'] !== null ? (string)$rincian['satuan'] : null,
                (float)$rincian['nilai_satuan'],
                (float)$rincian['subtotal'],
                $rincian['keterangan'] !== null ? (string)$rincian['keterangan'] : null,
            ]);
        }
    }
}

$pengguna = wajibLogin($pdo);
wajibRole($pengguna, 'HR');

if ($pengguna['id_hr'] === null) {
    gagal('Profil HR tidak ditemukan untuk akun ini.', 'HR_PROFILE_NOT_FOUND', 400);
}

$method = strtoupper($_SERVER['REQUEST_METHOD'] ?? 'GET');

/* ============================================================
 * GET — rekap gaji terhitung
 * ============================================================ */
if ($method === 'GET') {
    $periode = trim((string)($_GET['periode'] ?? date('Y-m')));
    if (!periodeValid($periode)) {
        gagal("Format periode harus YYYY-MM, mis. '2026-11'.", 'INVALID_PERIODE', 400);
    }

    $rekap = hitungRekapGaji($pdo, $periode);
    if ($rekap === null) {
        gagal(
            'Komponen/pengaturan gaji belum ada. Jalankan 08_komponen_gaji_fleksibel.sql ' .
            'atau isi tbl_pengaturan_gaji terlebih dahulu.',
            'PENGATURAN_GAJI_KOSONG',
            409
        );
    }

    sukses($rekap, 'Rekap penggajian.');
}

/* ============================================================
 * POST — koreksi komponen / proses & simpan rekap
 * ============================================================ */
wajibMethod('POST');

$data = inputJson();
$action = strtolower((string)(ambil($data, 'action') ?? 'process'));
$periode = trim((string)(ambil($data, 'periode') ?? date('Y-m')));

if (!periodeValid($periode)) {
    gagal("Format periode harus YYYY-MM, mis. '2026-11'.", 'INVALID_PERIODE', 400);
}

if ($action === 'update_item') {
    if (!tabelAda($pdo, 'tbl_penggajian_override')) {
        gagal(
            'Tabel koreksi komponen belum ada. Jalankan backend/database/08_komponen_gaji_fleksibel.sql.',
            'OVERRIDE_TABLE_MISSING',
            409
        );
    }

    $idSales = (int)(ambil($data, 'id_sales', 0));
    $idKomponen = (int)(ambil($data, 'id_komponen', 0));
    $qtyMentah = ambil($data, 'qty');
    $nilaiMentah = ambil($data, 'nilai_satuan');
    $keterangan = ambil($data, 'keterangan');

    if ($idSales <= 0 || $idKomponen <= 0) {
        gagal('id_sales dan id_komponen wajib diisi.', 'MISSING_OVERRIDE_DATA', 400);
    }

    $stmt = $pdo->prepare(
        'SELECT id_komponen, nama, bisa_diedit
         FROM tbl_komponen_gaji WHERE id_komponen = ? LIMIT 1'
    );
    $stmt->execute([$idKomponen]);
    $komponen = $stmt->fetch();
    if (!$komponen) {
        gagal('Komponen gaji tidak ditemukan.', 'KOMPONEN_NOT_FOUND', 404);
    }
    if (!(bool)$komponen['bisa_diedit']) {
        gagal(
            'Komponen "' . $komponen['nama'] . '" tidak diizinkan untuk dikoreksi manual.',
            'KOMPONEN_TIDAK_BISA_DIEDIT',
            400
        );
    }

    $qty = null;
    if ($qtyMentah !== null && $qtyMentah !== '') {
        if (!is_numeric($qtyMentah) || (float)$qtyMentah < 0) {
            gagal('qty harus berupa angka >= 0.', 'INVALID_QTY', 400);
        }
        $qty = (float)$qtyMentah;
    }

    $nilaiSatuan = null;
    if ($nilaiMentah !== null && $nilaiMentah !== '') {
        if (!is_numeric($nilaiMentah) || (float)$nilaiMentah < 0) {
            gagal('nilai_satuan harus berupa angka >= 0.', 'INVALID_NILAI', 400);
        }
        $nilaiSatuan = (float)$nilaiMentah;
    }

    if ($qty === null && $nilaiSatuan === null) {
        $stmt = $pdo->prepare(
            'DELETE FROM tbl_penggajian_override
             WHERE id_sales = ? AND periode = ? AND id_komponen = ?'
        );
        $stmt->execute([$idSales, $periode, $idKomponen]);
        $pesan = 'Koreksi komponen direset ke hitungan otomatis.';
    } else {
        $stmt = $pdo->prepare(
            'INSERT INTO tbl_penggajian_override
                (id_sales, periode, id_komponen, qty, nilai_satuan, keterangan)
             VALUES (?, ?, ?, ?, ?, ?)
             ON DUPLICATE KEY UPDATE
                qty = VALUES(qty),
                nilai_satuan = VALUES(nilai_satuan),
                keterangan = VALUES(keterangan)'
        );
        $stmt->execute([
            $idSales,
            $periode,
            $idKomponen,
            $qty,
            $nilaiSatuan,
            $keterangan !== null && $keterangan !== '' ? (string)$keterangan : null,
        ]);
        $pesan = 'Komponen gaji berhasil dikoreksi.';
    }

    $rekap = hitungRekapGaji($pdo, $periode);
    if ($rekap === null) {
        gagal('Rekap gaji gagal dihitung ulang.', 'PENGGAJIAN_FAILED', 500);
    }

    sukses($rekap, $pesan);
}

if ($action !== 'process') {
    gagal("Aksi tidak valid. Gunakan 'process' atau 'update_item'.", 'INVALID_ACTION', 400);
}

$rekap = hitungRekapGaji($pdo, $periode);
if ($rekap === null) {
    gagal(
        'Komponen/pengaturan gaji belum ada. Jalankan 08_komponen_gaji_fleksibel.sql ' .
        'atau isi tbl_pengaturan_gaji terlebih dahulu.',
        'PENGATURAN_GAJI_KOSONG',
        409
    );
}

$idHr = (int)$pengguna['id_hr'];

try {
    $pdo->beginTransaction();
    simpanRekapGaji($pdo, $rekap, $idHr, $periode);
    $pdo->commit();
} catch (PDOException $e) {
    if ($pdo->inTransaction()) {
        $pdo->rollBack();
    }
    error_log('[penggajian:process] ' . $e->getMessage());
    gagal('Rekap penggajian gagal disimpan.', 'PENGGAJIAN_FAILED', 500);
}

$rekap = hitungRekapGaji($pdo, $periode) ?? $rekap;

sukses($rekap, 'Rekap penggajian periode ' . $periode . ' berhasil disimpan.');
