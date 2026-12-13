using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Nursari.Models;

namespace Nursari.Controllers
{
    [Authorize]
    public class MonsteraController : Controller
    {
        private readonly string _connStr;

        public MonsteraController(IConfiguration configuration)
        {
            _connStr = configuration.GetConnectionString("DefaultConnection") ?? string.Empty;
        }

        private async Task<List<MasterItemDto>> LoadMasterAsync(string sql)
        {
            var list = new List<MasterItemDto>();
            await using var conn = new SqlConnection(_connStr);
            await conn.OpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            await using var rdr = await cmd.ExecuteReaderAsync();
            while (await rdr.ReadAsync())
            {
                list.Add(new MasterItemDto
                {
                    Id = Convert.ToInt32(rdr[0]),
                    Code = rdr[1]?.ToString() ?? "",
                    Name = rdr[2]?.ToString() ?? "",
                    Extra = rdr.FieldCount > 3 ? (rdr[3]?.ToString() ?? "") : ""
                });
            }
            return list;
        }

        // ============================================================
        // 1. TRANSAKSI HARIAN NURSERY (Sync dengan Mobile Input Nursery Harian)
        // ============================================================
        [HttpGet]
        public async Task<IActionResult> DailyTransaction(int? week, int? month, int? jenisTxId, string? kategori, string? status)
        {
            var rows = new List<NurseryDailyRow>();
            await using var conn = new SqlConnection(_connStr);
            await conn.OpenAsync();

            var sql = @"
                SELECT TOP 300
                    n.tx_id, ISNULL(n.no_dokumen,''), n.tanggal, ISNULL(n.week_no,0), ISNULL(n.bulan,0),
                    ISNULL(jt.nama_tx,'-'), ISNULL(jt.arah,''),
                    ISNULL(NULLIF(n.perusahaan,''), ISNULL(pel.nama_pelaksana,'-')),
                    ISNULL(sp.nama_spesies,'-'), ISNULL(sp.kategori,'-'),
                    n.jumlah, ISNULL(lok.area + ' - ' + ISNULL(lok.sub_area,''), 'Nursery IPM'),
                    ISNULL(n.keterangan,''), ISNULL(n.status_approval,'PENDING_VERIFICATION'),
                    ISNULL(n.created_by_nik,'-'), ISNULL(n.spv_nama,'-'), ISNULL(n.catatan_revisi,'')
                FROM dbo.tbl_t_nursery_harian n
                LEFT JOIN dbo.tbl_m_jenis_transaksi_nursery jt ON n.jenis_tx_id = jt.jenis_tx_id
                LEFT JOIN dbo.tbl_m_pelaksana pel ON n.pelaksana_id = pel.pelaksana_id
                LEFT JOIN dbo.tbl_m_spesies sp ON n.spesies_id = sp.spesies_id
                LEFT JOIN dbo.tbl_m_lokasi_reklamasi lok ON n.lokasi_id = lok.lokasi_id
                WHERE (@week IS NULL OR n.week_no = @week)
                  AND (@month IS NULL OR n.bulan = @month)
                  AND (@jenisTxId IS NULL OR n.jenis_tx_id = @jenisTxId)
                  AND (@kategori IS NULL OR @kategori = '' OR UPPER(ISNULL(sp.kategori,'')) = UPPER(@kategori))
                  AND (@status IS NULL OR @status = '' OR n.status_approval = @status)
                ORDER BY n.tanggal DESC, n.tx_id DESC;";

            await using (var cmd = new SqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@week", (object?)week ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@month", (object?)month ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@jenisTxId", (object?)jenisTxId ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@kategori", (object?)kategori ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@status", (object?)status ?? DBNull.Value);
                await using var rdr = await cmd.ExecuteReaderAsync();
                while (await rdr.ReadAsync())
                {
                    rows.Add(new NurseryDailyRow
                    {
                        TxId = rdr.GetInt64(0),
                        NoDokumen = rdr.GetString(1),
                        Tanggal = rdr.GetDateTime(2),
                        WeekNo = rdr.GetInt32(3),
                        Bulan = rdr.GetInt32(4),
                        JenisTx = rdr.GetString(5),
                        Arah = rdr.GetString(6),
                        Pelaksana = rdr.GetString(7),
                        Spesies = rdr.GetString(8),
                        Kategori = rdr.GetString(9),
                        Jumlah = rdr.GetInt32(10),
                        Lokasi = rdr.GetString(11),
                        Keterangan = rdr.GetString(12),
                        StatusApproval = rdr.GetString(13),
                        CreatedByNik = rdr.GetString(14),
                        SpvNama = rdr.GetString(15),
                        CatatanRevisi = rdr.GetString(16)
                    });
                }
            }

            ViewBag.JenisTxList = await LoadMasterAsync("SELECT jenis_tx_id, kode_tx, nama_tx FROM dbo.tbl_m_jenis_transaksi_nursery WHERE is_active = 1 ORDER BY jenis_tx_id");
            ViewBag.SpesiesList = await LoadMasterAsync("SELECT spesies_id, kode_spesies, nama_spesies, ISNULL(kategori,'Pionir') FROM dbo.tbl_m_spesies WHERE is_active = 1 ORDER BY nama_spesies");
            ViewBag.PelaksanaList = await LoadMasterAsync("SELECT pelaksana_id, kode_pelaksana, nama_pelaksana FROM dbo.tbl_m_pelaksana WHERE is_active = 1 ORDER BY nama_pelaksana");
            ViewBag.LokasiList = await LoadMasterAsync("SELECT l.lokasi_id, ISNULL(p.kode_pit,'-'), ISNULL(l.area,'') + ' - ' + ISNULL(l.sub_area,'') FROM dbo.tbl_m_lokasi_reklamasi l LEFT JOIN dbo.tbl_m_pit p ON l.pit_id = p.pit_id ORDER BY p.kode_pit, l.area");
            ViewBag.SelectedWeek = week;
            ViewBag.SelectedMonth = month;
            ViewBag.SelectedJenisTx = jenisTxId;
            ViewBag.SelectedKategori = kategori;
            ViewBag.SelectedStatus = status;

            return View(rows);
        }

        [HttpGet]
        public async Task<IActionResult> SearchPerusahaan(string? q)
        {
            var items = new List<string>();
            await using var conn = new SqlConnection(_connStr);
            await conn.OpenAsync();
            var sql = @"
                SELECT DISTINCT TOP 30 nama_perusahaan
                FROM dbo.tbl_m_user
                WHERE nama_perusahaan IS NOT NULL AND LTRIM(RTRIM(nama_perusahaan)) <> ''
                  AND (@q IS NULL OR @q = '' OR nama_perusahaan LIKE '%' + @q + '%')
                ORDER BY nama_perusahaan;";
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@q", (object?)q?.Trim() ?? DBNull.Value);
            await using var rdr = await cmd.ExecuteReaderAsync();
            while (await rdr.ReadAsync())
            {
                items.Add(rdr.GetString(0));
            }
            return Json(items);
        }

        [HttpGet]
        public async Task<IActionResult> SearchKaryawan(string? q, string? perusahaan, bool onlySpvEnv = false)
        {
            var list = new List<object>();
            await using var conn = new SqlConnection(_connStr);
            await conn.OpenAsync();
            var sql = @"
                SELECT TOP 30
                    ISNULL(no_nik, ''),
                    ISNULL(nama_lengkap, ''),
                    ISNULL(nama_perusahaan, ''),
                    ISNULL(nama_jabatan, ''),
                    ISNULL(nama_departemen, '')
                FROM dbo.tbl_m_user
                WHERE ISNULL(status, 'Active') = 'Active'
                  AND (@onlySpvEnv = 0 OR (UPPER(ISNULL(nama_perusahaan,'')) = 'PT INDEXIM COALINDO' AND UPPER(ISNULL(nama_departemen,'')) IN ('ENVIRONMENTAL', 'ENVIROMENTAL')))
                  AND (@perusahaan IS NULL OR @perusahaan = '' OR nama_perusahaan = @perusahaan)
                  AND (@q IS NULL OR @q = '' OR nama_lengkap LIKE '%' + @q + '%' OR no_nik LIKE '%' + @q + '%' OR nama_jabatan LIKE '%' + @q + '%')
                ORDER BY nama_lengkap;";
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@onlySpvEnv", onlySpvEnv ? 1 : 0);
            cmd.Parameters.AddWithValue("@perusahaan", (object?)perusahaan?.Trim() ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@q", (object?)q?.Trim() ?? DBNull.Value);
            await using var rdr = await cmd.ExecuteReaderAsync();
            while (await rdr.ReadAsync())
            {
                list.Add(new
                {
                    nik = rdr.GetString(0),
                    nama = rdr.GetString(1),
                    perusahaan = rdr.GetString(2),
                    jabatan = rdr.GetString(3),
                    departemen = rdr.GetString(4)
                });
            }
            return Json(list);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateDailyTransaction(
            DateTime tanggal,
            int jenisTxId,
            int? pelaksanaId,
            string? perusahaan,
            string? picNik,
            int spesiesId,
            int jumlah,
            int? lokasiId,
            string? keterangan,
            string? spvNik,
            string? spvNama)
        {
            if (jumlah <= 0)
            {
                TempData["Error"] = "Jumlah bibit harus lebih dari 0.";
                return RedirectToAction(nameof(DailyTransaction));
            }

            var weekNo = ISOWeek.GetWeekOfYear(tanggal);
            var noDok = $"NRS-WEB-{DateTime.Now:yyyyMMddHHmmss}";
            var userName = User.Identity?.Name ?? "WEB_ADMIN";

            await using var conn = new SqlConnection(_connStr);
            await conn.OpenAsync();

            // Resolve created_by_nik if user exists in tbl_m_user
            string createdByNik = userName;
            await using (var uCmd = new SqlCommand("SELECT TOP 1 ISNULL(no_nik, username) FROM dbo.tbl_m_user WHERE nama_lengkap = @u OR username = @u OR no_nik = @u", conn))
            {
                uCmd.Parameters.AddWithValue("@u", userName);
                var res = await uCmd.ExecuteScalarAsync();
                if (res != null && res != DBNull.Value && !string.IsNullOrWhiteSpace(res.ToString()))
                    createdByNik = res.ToString()!;
            }

            // Resolve pelaksana_id if not explicitly passed
            int resolvedPelaksanaId = pelaksanaId ?? 0;
            if (resolvedPelaksanaId <= 0)
            {
                await using var pCmd = new SqlCommand("SELECT TOP 1 pelaksana_id FROM dbo.tbl_m_pelaksana WHERE is_active = 1 ORDER BY pelaksana_id", conn);
                var pRes = await pCmd.ExecuteScalarAsync();
                if (pRes != null && pRes != DBNull.Value) resolvedPelaksanaId = Convert.ToInt32(pRes);
            }

            await using var cmd = new SqlCommand(@"
                INSERT INTO dbo.tbl_t_nursery_harian
                    (no_dokumen, tanggal, week_no, bulan, tahun, jenis_tx_id, pelaksana_id, perusahaan, pic_nik, spesies_id, jumlah, lokasi_id, keterangan, status_approval, created_by_nik, spv_nik, spv_nama, created_at)
                VALUES
                    (@noDok, @tgl, @week, @bulan, @tahun, @jenisTxId, @pelId, @perusahaan, @picNik, @spId, @jumlah, @lokasiId, @ket, 'PENDING_VERIFICATION', @user, @spvNik, @spvNama, GETDATE());", conn);

            cmd.Parameters.AddWithValue("@noDok", noDok);
            cmd.Parameters.AddWithValue("@tgl", tanggal.Date);
            cmd.Parameters.AddWithValue("@week", weekNo);
            cmd.Parameters.AddWithValue("@bulan", tanggal.Month);
            cmd.Parameters.AddWithValue("@tahun", tanggal.Year);
            cmd.Parameters.AddWithValue("@jenisTxId", jenisTxId);
            cmd.Parameters.AddWithValue("@pelId", resolvedPelaksanaId > 0 ? resolvedPelaksanaId : (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@perusahaan", string.IsNullOrWhiteSpace(perusahaan) ? DBNull.Value : perusahaan.Trim());
            cmd.Parameters.AddWithValue("@picNik", string.IsNullOrWhiteSpace(picNik) ? DBNull.Value : picNik.Trim());
            cmd.Parameters.AddWithValue("@spId", spesiesId);
            cmd.Parameters.AddWithValue("@jumlah", jumlah);
            cmd.Parameters.AddWithValue("@lokasiId", lokasiId.HasValue && lokasiId.Value > 0 ? lokasiId.Value : (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@ket", string.IsNullOrWhiteSpace(keterangan) ? DBNull.Value : keterangan.Trim());
            cmd.Parameters.AddWithValue("@user", createdByNik);
            cmd.Parameters.AddWithValue("@spvNik", string.IsNullOrWhiteSpace(spvNik) ? DBNull.Value : spvNik.Trim());
            cmd.Parameters.AddWithValue("@spvNama", string.IsNullOrWhiteSpace(spvNama) ? DBNull.Value : spvNama.Trim());
            await cmd.ExecuteNonQueryAsync();

            var spvInfo = !string.IsNullOrWhiteSpace(spvNama) ? $" dan notifikasi dikirim ke SPV {spvNama}" : "";
            TempData["Success"] = $"Transaksi {noDok} berhasil diajukan{spvInfo} (sinkron ke Mobile).";
            return RedirectToAction(nameof(DailyTransaction));
        }

        // ============================================================
        // 2. STOK MATERIAL (PDF Page 16)
        // ============================================================
        [HttpGet]
        public async Task<IActionResult> StockMaterial(string? kelas, int? bulan)
        {
            var targetMonth = bulan ?? 11; // default November 2026 (latest in 2026 Excel)
            var items = new List<StockMaterialItem>();

            await using var conn = new SqlConnection(_connStr);
            await conn.OpenAsync();
            var sql = @"
                SELECT m.material_id, m.kode_material, m.nama_material, ISNULL(m.kelas,'Umum'), ISNULL(m.satuan,'Kg'),
                       ISNULL(m.threshold_min,0), ISNULL(m.alert_threshold,0),
                       ISNULL(s.bulan, @bulan), ISNULL(s.stok_awal,0), ISNULL(s.pemakaian_nursery,0),
                       ISNULL(s.pemakaian_revegetasi,0), ISNULL(s.stok_akhir,0)
                FROM dbo.tbl_m_material m
                LEFT JOIN dbo.tbl_r_stok_material_bulanan s
                    ON m.material_id = s.material_id AND s.tahun = 2026 AND s.bulan = @bulan
                WHERE m.is_active = 1
                  AND (@kelas IS NULL OR @kelas = '' OR UPPER(ISNULL(m.kelas,'')) = UPPER(@kelas))
                ORDER BY m.kelas, m.material_id;";

            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@bulan", targetMonth);
            cmd.Parameters.AddWithValue("@kelas", (object?)kelas ?? DBNull.Value);
            await using var rdr = await cmd.ExecuteReaderAsync();
            while (await rdr.ReadAsync())
            {
                items.Add(new StockMaterialItem
                {
                    MaterialId = rdr.GetInt32(0),
                    KodeMaterial = rdr.GetString(1),
                    NamaMaterial = rdr.GetString(2),
                    Kelas = rdr.GetString(3),
                    Satuan = rdr.GetString(4),
                    ThresholdMin = rdr.GetDecimal(5),
                    AlertThreshold = rdr.GetDecimal(6),
                    Bulan = rdr.GetInt32(7),
                    StokAwal = rdr.GetDecimal(8),
                    PemakaianNursery = rdr.GetDecimal(9),
                    PemakaianRevegetasi = rdr.GetDecimal(10),
                    StokAkhir = rdr.GetDecimal(11)
                });
            }

            ViewBag.SelectedKelas = kelas;
            ViewBag.SelectedBulan = targetMonth;
            return View(items);
        }

        // ============================================================
        // 3. FORM & DAFTAR PERMINTAAN BIBIT (Sync dengan Mobile Permintaan Bibit)
        // ============================================================
        [HttpGet]
        public async Task<IActionResult> BibitRequests(string? status)
        {
            var list = new List<BibitRequestRow>();
            await using var conn = new SqlConnection(_connStr);
            await conn.OpenAsync();

            var sql = @"
                SELECT TOP 150
                    req_id, ISNULL(request_no,''), tanggal_pengajuan, ISNULL(nama_pemohon,'-'),
                    ISNULL(pemohon_nik,'-'), ISNULL(perusahaan_instansi,'-'),
                    ISNULL(kategori_program,'-'), ISNULL(rencana_lokasi,'-'),
                    estimasi_luas_ha, ISNULL(titik_koordinat,'-'), tanggal_rencana_ambil,
                    ISNULL(status_approval,'PENDING_SPV'), ISNULL(spv_nama,'-'),
                    ISNULL(approved_nama,'-'), ISNULL(catatan_approval,'')
                FROM dbo.tbl_t_permintaan_bibit
                WHERE (@status IS NULL OR @status = '' OR status_approval = @status)
                ORDER BY tanggal_pengajuan DESC, req_id DESC;";

            await using (var cmd = new SqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@status", (object?)status ?? DBNull.Value);
                await using var rdr = await cmd.ExecuteReaderAsync();
                while (await rdr.ReadAsync())
                {
                    list.Add(new BibitRequestRow
                    {
                        ReqId = rdr.GetInt64(0),
                        RequestNo = rdr.GetString(1),
                        TanggalPengajuan = rdr.GetDateTime(2),
                        NamaPemohon = rdr.GetString(3),
                        PemohonNik = rdr.GetString(4),
                        PerusahaanInstansi = rdr.GetString(5),
                        KategoriProgram = rdr.GetString(6),
                        RencanaLokasi = rdr.GetString(7),
                        EstimasiLuasHa = rdr.IsDBNull(8) ? null : rdr.GetDecimal(8),
                        TitikKoordinat = rdr.GetString(9),
                        TanggalRencanaAmbil = rdr.IsDBNull(10) ? null : rdr.GetDateTime(10),
                        StatusApproval = rdr.GetString(11),
                        SpvNama = rdr.GetString(12),
                        ApprovedNama = rdr.GetString(13),
                        CatatanApproval = rdr.GetString(14)
                    });
                }
            }

            if (list.Any())
            {
                var ids = string.Join(",", list.Select(x => x.ReqId));
                var detSql = $@"
                    SELECT d.req_id, ISNULL(d.jenis_aset,'Bibit'),
                           COALESCE(sp.nama_spesies, m.nama_material, 'Item'),
                           d.jumlah_diminta, ISNULL(d.satuan,'Btg')
                    FROM dbo.tbl_t_permintaan_bibit_detail d
                    LEFT JOIN dbo.tbl_m_spesies sp ON d.spesies_id = sp.spesies_id
                    LEFT JOIN dbo.tbl_m_material m ON d.material_id = m.material_id
                    WHERE d.req_id IN ({ids});";
                await using var dCmd = new SqlCommand(detSql, conn);
                await using var dRdr = await dCmd.ExecuteReaderAsync();
                var map = list.ToDictionary(x => x.ReqId);
                while (await dRdr.ReadAsync())
                {
                    var reqId = dRdr.GetInt64(0);
                    if (map.TryGetValue(reqId, out var parent))
                    {
                        parent.Details.Add(new BibitRequestDetailItem
                        {
                            JenisAset = dRdr.GetString(1),
                            NamaItem = dRdr.GetString(2),
                            JumlahDiminta = dRdr.GetDecimal(3),
                            Satuan = dRdr.GetString(4)
                        });
                    }
                }
            }

            ViewBag.SpesiesList = await LoadMasterAsync("SELECT spesies_id, kode_spesies, nama_spesies FROM dbo.tbl_m_spesies WHERE is_active = 1 ORDER BY nama_spesies");
            ViewBag.MaterialList = await LoadMasterAsync("SELECT material_id, kode_material, nama_material, ISNULL(satuan,'Kg') FROM dbo.tbl_m_material WHERE is_active = 1 ORDER BY nama_material");
            ViewBag.SelectedStatus = status;
            return View(list);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateBibitRequest(
            string namaPemohon,
            string? perusahaanInstansi,
            string? noHp,
            string? email,
            string kategoriProgram,
            string rencanaLokasi,
            decimal? estimasiLuasHa,
            string? titikKoordinat,
            DateTime? tanggalRencanaAmbil,
            List<string>? itemTypes,
            List<int>? itemIds,
            List<decimal>? itemQtys,
            int? spesiesId,
            int? materialId,
            decimal? jumlahDiminta,
            string? catatan,
            string? spvNik,
            string? spvNama)
        {
            var hasMulti = itemIds != null && itemQtys != null && itemIds.Where((id, idx) => id > 0 && idx < itemQtys.Count && itemQtys[idx] > 0).Any();
            var hasSingle = (spesiesId > 0 || materialId > 0) && (jumlahDiminta ?? 0) > 0;

            if (string.IsNullOrWhiteSpace(namaPemohon) || string.IsNullOrWhiteSpace(rencanaLokasi) || (!hasMulti && !hasSingle))
            {
                TempData["Error"] = "Nama pemohon, lokasi penanaman, dan minimal 1 item permintaan wajib diisi.";
                return RedirectToAction(nameof(BibitRequests));
            }

            var reqNo = $"REQ-NRS-{DateTime.Now:yyyyMMddHHmmss}";
            var userName = User.Identity?.Name ?? namaPemohon.Trim();

            await using var conn = new SqlConnection(_connStr);
            await conn.OpenAsync();

            string pemohonNik = userName;
            await using (var uCmd = new SqlCommand("SELECT TOP 1 ISNULL(no_nik, username) FROM dbo.tbl_m_user WHERE nama_lengkap = @u OR username = @u OR no_nik = @u", conn))
            {
                uCmd.Parameters.AddWithValue("@u", userName);
                var res = await uCmd.ExecuteScalarAsync();
                if (res != null && res != DBNull.Value && !string.IsNullOrWhiteSpace(res.ToString()))
                    pemohonNik = res.ToString()!;
            }

            await using var tx = conn.BeginTransaction();
            try
            {
                long reqId;
                await using (var cmd = new SqlCommand(@"
                    INSERT INTO dbo.tbl_t_permintaan_bibit
                        (request_no, tanggal_pengajuan, nama_pemohon, pemohon_nik, kategori_pemohon, perusahaan_instansi, no_hp, email, kategori_program, rencana_lokasi, estimasi_luas_ha, titik_koordinat, tanggal_rencana_ambil, kebutuhan_angkut, status_approval, spv_nik, spv_nama, created_at)
                    OUTPUT INSERTED.req_id
                    VALUES
                        (@reqNo, GETDATE(), @nama, @pemNik, 'Web Monstera', @perusahaan, @hp, @email, @program, @lokasi, @luas, @koordinat, @tglAmbil, @ket, 'PENDING_SPV', @spvNik, @spvNama, GETDATE());", conn, tx))
                {
                    cmd.Parameters.AddWithValue("@reqNo", reqNo);
                    cmd.Parameters.AddWithValue("@nama", namaPemohon.Trim());
                    cmd.Parameters.AddWithValue("@pemNik", pemohonNik);
                    cmd.Parameters.AddWithValue("@perusahaan", string.IsNullOrWhiteSpace(perusahaanInstansi) ? "PT INDEXIM COALINDO" : perusahaanInstansi.Trim());
                    cmd.Parameters.AddWithValue("@hp", string.IsNullOrWhiteSpace(noHp) ? DBNull.Value : noHp.Trim());
                    cmd.Parameters.AddWithValue("@email", string.IsNullOrWhiteSpace(email) ? DBNull.Value : email.Trim());
                    cmd.Parameters.AddWithValue("@program", kategoriProgram);
                    cmd.Parameters.AddWithValue("@lokasi", rencanaLokasi.Trim());
                    cmd.Parameters.AddWithValue("@luas", (object?)estimasiLuasHa ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@koordinat", string.IsNullOrWhiteSpace(titikKoordinat) ? DBNull.Value : titikKoordinat.Trim());
                    cmd.Parameters.AddWithValue("@tglAmbil", (object?)tanggalRencanaAmbil ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@ket", string.IsNullOrWhiteSpace(catatan) ? DBNull.Value : catatan.Trim());
                    cmd.Parameters.AddWithValue("@spvNik", string.IsNullOrWhiteSpace(spvNik) ? DBNull.Value : spvNik.Trim());
                    cmd.Parameters.AddWithValue("@spvNama", string.IsNullOrWhiteSpace(spvNama) ? DBNull.Value : spvNama.Trim());
                    reqId = Convert.ToInt64(await cmd.ExecuteScalarAsync());
                }

                if (hasMulti && itemTypes != null && itemIds != null && itemQtys != null)
                {
                    for (int i = 0; i < Math.Min(itemIds.Count, itemQtys.Count); i++)
                    {
                        if (itemIds[i] <= 0 || itemQtys[i] <= 0) continue;
                        var isBibit = i < itemTypes.Count && itemTypes[i] == "Bibit";
                        await using var dCmd = new SqlCommand(@"
                            INSERT INTO dbo.tbl_t_permintaan_bibit_detail (req_id, jenis_aset, spesies_id, material_id, jumlah_diminta, satuan)
                            VALUES (@reqId, @jenis, @spId, @matId, @jumlah, @satuan);", conn, tx);
                        dCmd.Parameters.AddWithValue("@reqId", reqId);
                        dCmd.Parameters.AddWithValue("@jenis", isBibit ? "Bibit" : "Pupuk / Material");
                        dCmd.Parameters.AddWithValue("@spId", isBibit ? itemIds[i] : DBNull.Value);
                        dCmd.Parameters.AddWithValue("@matId", !isBibit ? itemIds[i] : DBNull.Value);
                        dCmd.Parameters.AddWithValue("@jumlah", itemQtys[i]);
                        dCmd.Parameters.AddWithValue("@satuan", isBibit ? "Btg" : "Kg");
                        await dCmd.ExecuteNonQueryAsync();
                    }
                }
                else
                {
                    await using var dCmd = new SqlCommand(@"
                        INSERT INTO dbo.tbl_t_permintaan_bibit_detail (req_id, jenis_aset, spesies_id, material_id, jumlah_diminta, satuan)
                        VALUES (@reqId, @jenis, @spId, @matId, @jumlah, @satuan);", conn, tx);
                    dCmd.Parameters.AddWithValue("@reqId", reqId);
                    dCmd.Parameters.AddWithValue("@jenis", spesiesId.HasValue && spesiesId > 0 ? "Bibit" : "Pupuk / Material");
                    dCmd.Parameters.AddWithValue("@spId", spesiesId.HasValue && spesiesId > 0 ? spesiesId.Value : DBNull.Value);
                    dCmd.Parameters.AddWithValue("@matId", materialId.HasValue && materialId > 0 ? materialId.Value : DBNull.Value);
                    dCmd.Parameters.AddWithValue("@jumlah", jumlahDiminta ?? 0);
                    dCmd.Parameters.AddWithValue("@satuan", spesiesId.HasValue && spesiesId > 0 ? "Btg" : "Kg");
                    await dCmd.ExecuteNonQueryAsync();
                }

                await tx.CommitAsync();
                var spvInfo = !string.IsNullOrWhiteSpace(spvNama) ? $" & notifikasi dikirim ke SPV {spvNama}" : "";
                TempData["Success"] = $"Permintaan {reqNo} berhasil diajukan{spvInfo} (sinkron ke Mobile).";
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                TempData["Error"] = $"Gagal menyimpan permintaan: {ex.Message}";
            }

            return RedirectToAction(nameof(BibitRequests));
        }

        // ============================================================
        // 4. LAHAN SIAP TANAM (PDF Page 17 + Excel 2026_IC_REALISASI REKLAMASI)
        // ============================================================
        [HttpGet]
        public async Task<IActionResult> LahanSiapTanam(string? pit)
        {
            var rows = new List<LahanSiapTanamRow>();
            await using var conn = new SqlConnection(_connStr);
            await conn.OpenAsync();

            var sql = @"
                SELECT b.ba_id, ISNULL(b.lokasi_id, 0), ISNULL(l.pit_id, 0), ISNULL(b.pelaksana_id, 0),
                       b.tanggal_ba, ISNULL(b.triwulan,'-'), ISNULL(b.finished_month,'-'),
                       ISNULL(p.kode_pit,'-'), ISNULL(l.area,'-'), ISNULL(l.sub_area,''), ISNULL(l.blok,''),
                       ISNULL(b.remarks,'-'), ISNULL(pel.nama_pelaksana, ISNULL(pel.kode_pelaksana,'-')), ISNULL(b.status_area,'-'),
                       ISNULL(b.luas_pencapaian_ba_ha,0), ISNULL(b.luas_final_ha,0), ISNULL(b.note,''),
                       l.lat, l.lon, ISNULL(l.geojson_boundary,'')
                FROM dbo.tbl_t_realisasi_reklamasi_ba b
                LEFT JOIN dbo.tbl_m_lokasi_reklamasi l ON b.lokasi_id = l.lokasi_id
                LEFT JOIN dbo.tbl_m_pit p ON l.pit_id = p.pit_id
                LEFT JOIN dbo.tbl_m_pelaksana pel ON b.pelaksana_id = pel.pelaksana_id
                WHERE (@pit IS NULL OR @pit = '' OR p.kode_pit = @pit)
                ORDER BY b.tanggal_ba DESC, b.ba_id DESC;";

            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@pit", (object?)pit ?? DBNull.Value);
            await using var rdr = await cmd.ExecuteReaderAsync();
            while (await rdr.ReadAsync())
            {
                rows.Add(new LahanSiapTanamRow
                {
                    BaId = rdr.GetInt32(0),
                    LokasiId = rdr.GetInt32(1),
                    PitId = rdr.GetInt32(2),
                    PelaksanaId = rdr.GetInt32(3),
                    TanggalBa = rdr.IsDBNull(4) ? null : rdr.GetDateTime(4),
                    Triwulan = rdr.GetString(5),
                    FinishedMonth = rdr.GetString(6),
                    Pit = rdr.GetString(7),
                    Area = rdr.GetString(8),
                    SubArea = rdr.GetString(9),
                    Blok = rdr.GetString(10),
                    Remarks = rdr.GetString(11),
                    Mitra = rdr.GetString(12),
                    StatusArea = rdr.GetString(13),
                    LuasPencapaianBaHa = rdr.GetDecimal(14),
                    LuasFinalHa = rdr.GetDecimal(15),
                    Note = rdr.GetString(16),
                    Lat = rdr.IsDBNull(17) ? null : rdr.GetDecimal(17),
                    Lon = rdr.IsDBNull(18) ? null : rdr.GetDecimal(18),
                    GeojsonBoundary = rdr.GetString(19)
                });
            }

            ViewBag.Pits = await LoadMasterAsync("SELECT pit_id, kode_pit, nama_pit FROM dbo.tbl_m_pit ORDER BY kode_pit");
            ViewBag.PelaksanaList = await LoadMasterAsync("SELECT pelaksana_id, kode_pelaksana, nama_pelaksana FROM dbo.tbl_m_pelaksana WHERE is_active = 1 ORDER BY nama_pelaksana");
            ViewBag.SelectedPit = pit;
            ViewBag.TotalLuasFinal = rows.Sum(r => r.LuasFinalHa);
            ViewBag.TargetTahunan = 140m;
            return View(rows);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveLahanSiapTanam(
            int baId,
            int lokasiId,
            int pitId,
            string area,
            string? subArea,
            string? blok,
            int pelaksanaId,
            string statusArea,
            decimal luasPencapaianBaHa,
            decimal luasFinalHa,
            DateTime? tanggalBa,
            string? finishedMonth,
            string? triwulan,
            string? remarks,
            string? note,
            decimal? lat,
            decimal? lon,
            string? geojsonBoundary,
            IFormFile? fotoStl,
            IFormFile? shapefileStl)
        {
            if (string.IsNullOrWhiteSpace(area) || luasFinalHa <= 0)
            {
                TempData["Error"] = "Nama Area dan Luas Final (Ha) wajib diisi.";
                return RedirectToAction(nameof(LahanSiapTanam));
            }

            if (fotoStl != null && fotoStl.Length > 0)
            {
                var upDir = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", "stl");
                Directory.CreateDirectory(upDir);
                await using var fs = new FileStream(Path.Combine(upDir, $"{DateTime.Now:yyyyMMddHHmmss}_{Path.GetFileName(fotoStl.FileName)}"), FileMode.Create);
                await fotoStl.CopyToAsync(fs);
            }
            if (shapefileStl != null && shapefileStl.Length > 0)
            {
                var shpDir = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", "stl_shapefiles");
                Directory.CreateDirectory(shpDir);
                await using var fs = new FileStream(Path.Combine(shpDir, $"{DateTime.Now:yyyyMMddHHmmss}_{Path.GetFileName(shapefileStl.FileName)}"), FileMode.Create);
                await shapefileStl.CopyToAsync(fs);
            }

            var tgl = tanggalBa ?? DateTime.Today;
            var bulanTxt = string.IsNullOrWhiteSpace(finishedMonth) ? tgl.ToString("MMM") : finishedMonth.Trim();
            var twTxt = string.IsNullOrWhiteSpace(triwulan) ? $"Q{((tgl.Month - 1) / 3) + 1}" : triwulan.Trim();
            var remarksTxt = string.IsNullOrWhiteSpace(remarks) ? $"{area} {subArea}".Trim() : remarks.Trim();

            await using var conn = new SqlConnection(_connStr);
            await conn.OpenAsync();
            await using var tx = conn.BeginTransaction();
            try
            {
                int targetLokasiId = lokasiId;
                if (targetLokasiId > 0)
                {
                    await using var lUpd = new SqlCommand(@"
                        UPDATE dbo.tbl_m_lokasi_reklamasi
                        SET pit_id = @pitId, area = @area, sub_area = @subArea, blok = @blok,
                            luas_stl_ha = @luasFinal, status_area = @stArea,
                            lat = @lat, lon = @lon, geojson_boundary = @geo
                        WHERE lokasi_id = @lokId;", conn, tx);
                    lUpd.Parameters.AddWithValue("@pitId", pitId);
                    lUpd.Parameters.AddWithValue("@area", area.Trim());
                    lUpd.Parameters.AddWithValue("@subArea", string.IsNullOrWhiteSpace(subArea) ? DBNull.Value : subArea.Trim());
                    lUpd.Parameters.AddWithValue("@blok", string.IsNullOrWhiteSpace(blok) ? DBNull.Value : blok.Trim());
                    lUpd.Parameters.AddWithValue("@luasFinal", luasFinalHa);
                    lUpd.Parameters.AddWithValue("@stArea", statusArea);
                    lUpd.Parameters.AddWithValue("@lat", (object?)lat ?? DBNull.Value);
                    lUpd.Parameters.AddWithValue("@lon", (object?)lon ?? DBNull.Value);
                    lUpd.Parameters.AddWithValue("@geo", string.IsNullOrWhiteSpace(geojsonBoundary) ? DBNull.Value : geojsonBoundary.Trim());
                    lUpd.Parameters.AddWithValue("@lokId", targetLokasiId);
                    await lUpd.ExecuteNonQueryAsync();
                }
                else
                {
                    await using var lIns = new SqlCommand(@"
                        INSERT INTO dbo.tbl_m_lokasi_reklamasi
                            (pit_id, area, sub_area, blok, luas_stl_ha, tahun_reklamasi, status_area, lat, lon, geojson_boundary, is_active, created_at)
                        OUTPUT INSERTED.lokasi_id
                        VALUES
                            (@pitId, @area, @subArea, @blok, @luasFinal, @thn, @stArea, @lat, @lon, @geo, 1, GETDATE());", conn, tx);
                    lIns.Parameters.AddWithValue("@pitId", pitId);
                    lIns.Parameters.AddWithValue("@area", area.Trim());
                    lIns.Parameters.AddWithValue("@subArea", string.IsNullOrWhiteSpace(subArea) ? DBNull.Value : subArea.Trim());
                    lIns.Parameters.AddWithValue("@blok", string.IsNullOrWhiteSpace(blok) ? DBNull.Value : blok.Trim());
                    lIns.Parameters.AddWithValue("@luasFinal", luasFinalHa);
                    lIns.Parameters.AddWithValue("@thn", tgl.Year);
                    lIns.Parameters.AddWithValue("@stArea", statusArea);
                    lIns.Parameters.AddWithValue("@lat", (object?)lat ?? DBNull.Value);
                    lIns.Parameters.AddWithValue("@lon", (object?)lon ?? DBNull.Value);
                    lIns.Parameters.AddWithValue("@geo", string.IsNullOrWhiteSpace(geojsonBoundary) ? DBNull.Value : geojsonBoundary.Trim());
                    targetLokasiId = Convert.ToInt32(await lIns.ExecuteScalarAsync());
                }

                if (baId > 0)
                {
                    await using var bUpd = new SqlCommand(@"
                        UPDATE dbo.tbl_t_realisasi_reklamasi_ba
                        SET tanggal_ba = @tgl, triwulan = @tw, finished_month = @bln,
                            lokasi_id = @lokId, pelaksana_id = @pelId, remarks = @rem,
                            luas_pencapaian_ba_ha = @luasBa, luas_final_ha = @luasFinal,
                            status_area = @stArea, note = @note
                        WHERE ba_id = @baId;", conn, tx);
                    bUpd.Parameters.AddWithValue("@tgl", tgl.Date);
                    bUpd.Parameters.AddWithValue("@tw", twTxt);
                    bUpd.Parameters.AddWithValue("@bln", bulanTxt);
                    bUpd.Parameters.AddWithValue("@lokId", targetLokasiId);
                    bUpd.Parameters.AddWithValue("@pelId", pelaksanaId);
                    bUpd.Parameters.AddWithValue("@rem", remarksTxt);
                    bUpd.Parameters.AddWithValue("@luasBa", luasPencapaianBaHa > 0 ? luasPencapaianBaHa : luasFinalHa);
                    bUpd.Parameters.AddWithValue("@luasFinal", luasFinalHa);
                    bUpd.Parameters.AddWithValue("@stArea", statusArea);
                    bUpd.Parameters.AddWithValue("@note", string.IsNullOrWhiteSpace(note) ? DBNull.Value : note.Trim());
                    bUpd.Parameters.AddWithValue("@baId", baId);
                    await bUpd.ExecuteNonQueryAsync();
                }
                else
                {
                    await using var bIns = new SqlCommand(@"
                        INSERT INTO dbo.tbl_t_realisasi_reklamasi_ba
                            (tanggal_ba, triwulan, finished_month, lokasi_id, pelaksana_id, remarks, luas_pencapaian_ba_ha, luas_final_ha, status_area, note, created_at)
                        VALUES
                            (@tgl, @tw, @bln, @lokId, @pelId, @rem, @luasBa, @luasFinal, @stArea, @note, GETDATE());", conn, tx);
                    bIns.Parameters.AddWithValue("@tgl", tgl.Date);
                    bIns.Parameters.AddWithValue("@tw", twTxt);
                    bIns.Parameters.AddWithValue("@bln", bulanTxt);
                    bIns.Parameters.AddWithValue("@lokId", targetLokasiId);
                    bIns.Parameters.AddWithValue("@pelId", pelaksanaId);
                    bIns.Parameters.AddWithValue("@rem", remarksTxt);
                    bIns.Parameters.AddWithValue("@luasBa", luasPencapaianBaHa > 0 ? luasPencapaianBaHa : luasFinalHa);
                    bIns.Parameters.AddWithValue("@luasFinal", luasFinalHa);
                    bIns.Parameters.AddWithValue("@stArea", statusArea);
                    bIns.Parameters.AddWithValue("@note", string.IsNullOrWhiteSpace(note) ? DBNull.Value : note.Trim());
                    await bIns.ExecuteNonQueryAsync();
                }

                await tx.CommitAsync();
                TempData["Success"] = baId > 0
                    ? $"Data BA Lahan Siap Tanam ({area}) & titik GPS berhasil diperbarui."
                    : $"Data BA Lahan Siap Tanam baru ({area}) & titik GPS berhasil disimpan.";
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                TempData["Error"] = "Gagal menyimpan data STL: " + ex.Message;
            }

            return RedirectToAction(nameof(LahanSiapTanam));
        }

        // ============================================================
        // 5. PROGRES PENANAMAN (P0) & PEMELIHARAAN (P1/P2) - Sync Mobile
        // ============================================================
        [HttpGet]
        public async Task<IActionResult> RevegetasiProgress(string? tahap, int? week, string? pit, string? status)
        {
            var rows = new List<RevegetasiProgressRow>();
            await using var conn = new SqlConnection(_connStr);
            await conn.OpenAsync();

            var sql = @"
                SELECT TOP 300
                    r.rev_id, ISNULL(r.no_dokumen,''), r.tanggal, ISNULL(r.week_no,0),
                    ISNULL(p.kode_pit,'-'), ISNULL(l.area,'-'), ISNULL(l.sub_area,'-'),
                    ISNULL(l.luas_stl_ha,0), ISNULL(r.luas_dikerjakan_ha,0),
                    ISNULL(NULLIF(r.perusahaan,''), ISNULL(pel.nama_pelaksana,'-')),
                    ISNULL(r.crew,'-'), ISNULL(r.jumlah_pekerja,0), ISNULL(r.jam_kerja,0),
                    ISNULL(jp.nama_pekerjaan,'-'), ISNULL(r.tahap_pemeliharaan,'P0'),
                    ISNULL(r.status_approval,'PENDING_VERIFICATION'),
                    ISNULL(r.created_by_nik,'-'), ISNULL(r.spv_nama,'-'), ISNULL(r.catatan_revisi,''),
                    ISNULL((
                        SELECT STRING_AGG(COALESCE(sp.nama_spesies, m.nama_material) + ' (' + CAST(CAST(d.jumlah AS INT) AS NVARCHAR(20)) + ' ' + ISNULL(d.satuan,'Btg') + ')', ', ')
                        FROM dbo.tbl_t_revegetasi_detail_spesies d
                        LEFT JOIN dbo.tbl_m_spesies sp ON d.spesies_id = sp.spesies_id
                        LEFT JOIN dbo.tbl_m_material m ON d.material_id = m.material_id
                        WHERE d.rev_id = r.rev_id
                    ), '-') AS ringkasan_spesies
                FROM dbo.tbl_t_revegetasi_harian r
                LEFT JOIN dbo.tbl_m_lokasi_reklamasi l ON r.lokasi_id = l.lokasi_id
                LEFT JOIN dbo.tbl_m_pit p ON l.pit_id = p.pit_id
                LEFT JOIN dbo.tbl_m_pelaksana pel ON r.pelaksana_id = pel.pelaksana_id
                LEFT JOIN dbo.tbl_m_jenis_pekerjaan jp ON r.pekerjaan_id = jp.pekerjaan_id
                WHERE (@tahap IS NULL OR @tahap = '' OR
                       (@tahap = 'P0' AND UPPER(ISNULL(r.tahap_pemeliharaan,'P0')) = 'P0') OR
                       (@tahap = 'P1P2' AND UPPER(ISNULL(r.tahap_pemeliharaan,'P0')) IN ('P1','P2','PEMELIHARAAN')))
                  AND (@week IS NULL OR r.week_no = @week)
                  AND (@pit IS NULL OR @pit = '' OR p.kode_pit = @pit)
                  AND (@status IS NULL OR @status = '' OR r.status_approval = @status)
                ORDER BY r.tanggal DESC, r.rev_id DESC;";

            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@tahap", (object?)tahap ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@week", (object?)week ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@pit", (object?)pit ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@status", (object?)status ?? DBNull.Value);

            await using var rdr = await cmd.ExecuteReaderAsync();
            while (await rdr.ReadAsync())
            {
                rows.Add(new RevegetasiProgressRow
                {
                    RevId = rdr.GetInt64(0),
                    NoDokumen = rdr.GetString(1),
                    Tanggal = rdr.GetDateTime(2),
                    WeekNo = rdr.GetInt32(3),
                    Pit = rdr.GetString(4),
                    Area = rdr.GetString(5),
                    SubArea = rdr.GetString(6),
                    LuasStlHa = rdr.GetDecimal(7),
                    LuasDikerjakanHa = rdr.GetDecimal(8),
                    Pelaksana = rdr.GetString(9),
                    Crew = rdr.GetString(10),
                    JumlahPekerja = rdr.GetInt32(11),
                    JamKerja = rdr.GetDecimal(12),
                    JenisPekerjaan = rdr.GetString(13),
                    TahapPemeliharaan = rdr.GetString(14),
                    StatusApproval = rdr.GetString(15),
                    CreatedByNik = rdr.GetString(16),
                    SpvNama = rdr.GetString(17),
                    CatatanRevisi = rdr.GetString(18),
                    RingkasanSpesies = rdr.GetString(19)
                });
            }

            ViewBag.Pits = await LoadMasterAsync("SELECT pit_id, kode_pit, nama_pit FROM dbo.tbl_m_pit ORDER BY kode_pit");
            ViewBag.LokasiList = await LoadMasterAsync("SELECT l.lokasi_id, ISNULL(p.kode_pit,'-'), ISNULL(l.area,'') + ' • ' + ISNULL(l.sub_area,'') + ' (STL ' + CAST(ISNULL(l.luas_stl_ha,0) AS NVARCHAR(20)) + ' Ha)', ISNULL(NULLIF(l.blok,''), ISNULL(l.sub_area,'')) FROM dbo.tbl_m_lokasi_reklamasi l LEFT JOIN dbo.tbl_m_pit p ON l.pit_id = p.pit_id WHERE l.is_active = 1 ORDER BY p.kode_pit, l.area");
            ViewBag.PekerjaanList = await LoadMasterAsync("SELECT pekerjaan_id, kode_pekerjaan, nama_pekerjaan FROM dbo.tbl_m_jenis_pekerjaan WHERE is_active = 1 ORDER BY pekerjaan_id");
            ViewBag.SpesiesList = await LoadMasterAsync("SELECT spesies_id, kode_spesies, nama_spesies, ISNULL(kategori,'Pionir') FROM dbo.tbl_m_spesies WHERE is_active = 1 ORDER BY nama_spesies");
            ViewBag.MaterialList = await LoadMasterAsync("SELECT material_id, kode_material, nama_material, ISNULL(satuan,'Kg') FROM dbo.tbl_m_material WHERE is_active = 1 ORDER BY nama_material");
            ViewBag.PelaksanaList = await LoadMasterAsync("SELECT pelaksana_id, kode_pelaksana, nama_pelaksana FROM dbo.tbl_m_pelaksana WHERE is_active = 1 ORDER BY nama_pelaksana");
            ViewBag.SelectedTahap = tahap;
            ViewBag.SelectedWeek = week;
            ViewBag.SelectedPit = pit;
            ViewBag.SelectedStatus = status;
            return View(rows);
        }

        // ============================================================
        // 6. PUSAT VERIFIKASI & APPROVAL TERPADU (Mobile + Web Sync)
        // ============================================================
        [HttpGet]
        public async Task<IActionResult> ApprovalCenter(string? modul, string? status)
        {
            var queue = new List<ApprovalQueueItem>();
            await using var conn = new SqlConnection(_connStr);
            await conn.OpenAsync();

            var targetStatus = string.IsNullOrWhiteSpace(status) ? "ALL_PENDING" : status;

            if (string.IsNullOrWhiteSpace(modul) || modul == "REVEGETASI")
            {
                var sqlRev = @"
                    SELECT r.rev_id, ISNULL(r.no_dokumen,''), r.tanggal,
                           ISNULL(NULLIF(r.perusahaan,''), ISNULL(pel.nama_pelaksana,'-')),
                           ISNULL(p.kode_pit,'') + ' • ' + ISNULL(l.area,'') + ' • ' + ISNULL(l.sub_area,''),
                           ISNULL(jp.nama_pekerjaan,'Revegetasi') + ' (' + ISNULL(r.tahap_pemeliharaan,'P0') + ') • ' + CAST(ISNULL(r.luas_dikerjakan_ha,0) AS NVARCHAR(20)) + ' Ha',
                           ISNULL(r.status_approval,'PENDING_VERIFICATION'),
                           ISNULL(l.luas_stl_ha,0), ISNULL(r.luas_dikerjakan_ha,0),
                           ISNULL(r.created_by_nik,'-'), ISNULL(r.spv_nama,'-'),
                           ISNULL(r.verified_by_nik,''), r.verified_at,
                           ISNULL(r.approved_l1_by,''), ISNULL(r.approved_l2_by,''), r.approved_at,
                           ISNULL(r.crew,''), ISNULL(r.catatan_revisi,'')
                    FROM dbo.tbl_t_revegetasi_harian r
                    LEFT JOIN dbo.tbl_m_lokasi_reklamasi l ON r.lokasi_id = l.lokasi_id
                    LEFT JOIN dbo.tbl_m_pit p ON l.pit_id = p.pit_id
                    LEFT JOIN dbo.tbl_m_pelaksana pel ON r.pelaksana_id = pel.pelaksana_id
                    LEFT JOIN dbo.tbl_m_jenis_pekerjaan jp ON r.pekerjaan_id = jp.pekerjaan_id
                    WHERE (@st = 'ALL' OR (@st = 'ALL_PENDING' AND ISNULL(r.status_approval,'PENDING_VERIFICATION') IN ('PENDING_VERIFICATION','VERIFIED_SPV','APPROVED_L1')) OR r.status_approval = @st)
                    ORDER BY r.tanggal DESC, r.rev_id DESC;";
                await using var cmd = new SqlCommand(sqlRev, conn);
                cmd.Parameters.AddWithValue("@st", targetStatus);
                await using var rdr = await cmd.ExecuteReaderAsync();
                while (await rdr.ReadAsync())
                {
                    var luasStl = rdr.GetDecimal(7);
                    var luasKerja = rdr.GetDecimal(8);
                    var overStl = luasStl > 0 && luasKerja > luasStl;
                    queue.Add(new ApprovalQueueItem
                    {
                        Modul = "REVEGETASI",
                        Id = rdr.GetInt64(0),
                        NoDokumen = rdr.GetString(1),
                        Tanggal = rdr.GetDateTime(2),
                        Pelaksana = rdr.GetString(3),
                        Lokasi = rdr.GetString(4),
                        Ringkasan = rdr.GetString(5),
                        StatusApproval = rdr.GetString(6),
                        IsAlertWarning = overStl,
                        SmartAlert = overStl ? $"Melebihi STL ({luasKerja:0.##} > {luasStl:0.##} Ha)" : "Aman",
                        CreatedBy = rdr.GetString(9),
                        SpvNama = rdr.GetString(10),
                        VerifiedBy = rdr.GetString(11),
                        VerifiedAt = rdr.IsDBNull(12) ? null : rdr.GetDateTime(12),
                        ApprovedL1By = rdr.GetString(13),
                        ApprovedL2By = rdr.GetString(14),
                        ApprovedAt = rdr.IsDBNull(15) ? null : rdr.GetDateTime(15),
                        PicLapangan = rdr.GetString(16),
                        Catatan = rdr.GetString(17)
                    });
                }
            }

            if (string.IsNullOrWhiteSpace(modul) || modul == "NURSERY")
            {
                var sqlNrs = @"
                    SELECT n.tx_id, ISNULL(n.no_dokumen,''), n.tanggal,
                           ISNULL(NULLIF(n.perusahaan,''), ISNULL(pel.nama_pelaksana,'-')),
                           ISNULL(lok.area + ' - ' + ISNULL(lok.sub_area,''), 'Nursery IPM'),
                           ISNULL(jt.nama_tx,'Transaksi') + ' • ' + ISNULL(sp.nama_spesies,'') + ' (' + CAST(n.jumlah AS NVARCHAR(20)) + ')',
                           ISNULL(n.status_approval,'PENDING_VERIFICATION'),
                           ISNULL(n.created_by_nik,'-'), ISNULL(n.spv_nama,'-'),
                           ISNULL(n.verified_by_nik,''), n.verified_at,
                           ISNULL(n.approved_l1_by,''), ISNULL(n.approved_l2_by,''), n.approved_l2_at,
                           ISNULL(n.pic_nik,''), ISNULL(n.catatan_revisi,'')
                    FROM dbo.tbl_t_nursery_harian n
                    LEFT JOIN dbo.tbl_m_jenis_transaksi_nursery jt ON n.jenis_tx_id = jt.jenis_tx_id
                    LEFT JOIN dbo.tbl_m_pelaksana pel ON n.pelaksana_id = pel.pelaksana_id
                    LEFT JOIN dbo.tbl_m_spesies sp ON n.spesies_id = sp.spesies_id
                    LEFT JOIN dbo.tbl_m_lokasi_reklamasi lok ON n.lokasi_id = lok.lokasi_id
                    WHERE (@st = 'ALL' OR (@st = 'ALL_PENDING' AND ISNULL(n.status_approval,'PENDING_VERIFICATION') IN ('PENDING_VERIFICATION','VERIFIED_SPV','APPROVED_L1')) OR n.status_approval = @st)
                    ORDER BY n.tanggal DESC, n.tx_id DESC;";
                await using var cmd = new SqlCommand(sqlNrs, conn);
                cmd.Parameters.AddWithValue("@st", targetStatus);
                await using var rdr = await cmd.ExecuteReaderAsync();
                while (await rdr.ReadAsync())
                {
                    queue.Add(new ApprovalQueueItem
                    {
                        Modul = "NURSERY",
                        Id = rdr.GetInt64(0),
                        NoDokumen = rdr.GetString(1),
                        Tanggal = rdr.GetDateTime(2),
                        Pelaksana = rdr.GetString(3),
                        Lokasi = rdr.GetString(4),
                        Ringkasan = rdr.GetString(5),
                        StatusApproval = rdr.GetString(6),
                        SmartAlert = "Aman",
                        CreatedBy = rdr.GetString(7),
                        SpvNama = rdr.GetString(8),
                        VerifiedBy = rdr.GetString(9),
                        VerifiedAt = rdr.IsDBNull(10) ? null : rdr.GetDateTime(10),
                        ApprovedL1By = rdr.GetString(11),
                        ApprovedL2By = rdr.GetString(12),
                        ApprovedAt = rdr.IsDBNull(13) ? null : rdr.GetDateTime(13),
                        PicLapangan = rdr.GetString(14),
                        Catatan = rdr.GetString(15)
                    });
                }
            }

            if (string.IsNullOrWhiteSpace(modul) || modul == "PERMINTAAN_BIBIT")
            {
                var sqlReq = @"
                    SELECT req_id, ISNULL(request_no,''), tanggal_pengajuan,
                           ISNULL(perusahaan_instansi,'-'), ISNULL(rencana_lokasi,'-'),
                           ISNULL(kategori_program,'Permintaan Bibit') + ' • Pemohon: ' + ISNULL(nama_pemohon,'-'),
                           ISNULL(status_approval,'PENDING_SPV'),
                           ISNULL(pemohon_nik, nama_pemohon), ISNULL(spv_nama,'-'),
                           ISNULL(verified_by_nik,''), ISNULL(approved_nama, ISNULL(approved_by_nik,'')), approved_at,
                           ISNULL(pic_lapangan_nama,''), ISNULL(catatan_approval,''),
                           ISNULL(foto_serah_terima,''), ISNULL(lampiran_surat_url,'')
                    FROM dbo.tbl_t_permintaan_bibit
                    WHERE (@st = 'ALL' OR (@st = 'ALL_PENDING' AND ISNULL(status_approval,'PENDING_SPV') IN ('PENDING_SPV','VERIFIED_SPV','APPROVED_L1','MENUNGGU_PENYIAPAN','SIAP_DIAMBIL')) OR status_approval = @st)
                    ORDER BY tanggal_pengajuan DESC, req_id DESC;";
                await using var cmd = new SqlCommand(sqlReq, conn);
                cmd.Parameters.AddWithValue("@st", targetStatus);
                await using var rdr = await cmd.ExecuteReaderAsync();
                while (await rdr.ReadAsync())
                {
                    queue.Add(new ApprovalQueueItem
                    {
                        Modul = "PERMINTAAN_BIBIT",
                        Id = rdr.GetInt64(0),
                        NoDokumen = rdr.GetString(1),
                        Tanggal = rdr.GetDateTime(2),
                        Pelaksana = rdr.GetString(3),
                        Lokasi = rdr.GetString(4),
                        Ringkasan = rdr.GetString(5),
                        StatusApproval = rdr.GetString(6),
                        SmartAlert = "Aman",
                        CreatedBy = rdr.GetString(7),
                        SpvNama = rdr.GetString(8),
                        VerifiedBy = rdr.GetString(9),
                        ApprovedL1By = rdr.GetString(10),
                        ApprovedAt = rdr.IsDBNull(11) ? null : rdr.GetDateTime(11),
                        PicLapangan = rdr.GetString(12),
                        Catatan = rdr.GetString(13),
                        FotoUrl = rdr.GetString(14),
                        LampiranUrl = rdr.GetString(15)
                    });
                }
            }

            ViewBag.SelectedModul = modul;
            ViewBag.SelectedStatus = targetStatus;
            return View(queue.OrderByDescending(q => q.Tanggal).ToList());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ProcessApproval(string modul, long id, string actionType, string? catatan, string? returnAction)
        {
            var actor = User.Identity?.Name ?? "WEB_APPROVER";
            await using var conn = new SqlConnection(_connStr);
            await conn.OpenAsync();

            string newStatus = actionType switch
            {
                "VERIFY" => "VERIFIED_SPV",
                "APPROVE_L1" => "APPROVED_L1",
                "APPROVE" => modul == "PERMINTAAN_BIBIT" ? "MENUNGGU_PENYIAPAN" : "APPROVED",
                "PREPARE" => "SIAP_DIAMBIL",
                "COMPLETE" => "COMPLETED",
                "REJECT" => "REJECTED",
                _ => "APPROVED"
            };

            string sql = modul switch
            {
                "REVEGETASI" => @"
                    UPDATE dbo.tbl_t_revegetasi_harian
                    SET status_approval = @st,
                        verified_by_nik = CASE WHEN @st = 'VERIFIED_SPV' THEN @actor ELSE COALESCE(verified_by_nik, @actor) END,
                        verified_at = CASE WHEN @st = 'VERIFIED_SPV' THEN GETDATE() ELSE COALESCE(verified_at, GETDATE()) END,
                        approved_l1_by = CASE WHEN @st = 'APPROVED_L1' THEN @actor ELSE approved_l1_by END,
                        approved_l2_by = CASE WHEN @st IN ('APPROVED','REJECTED') THEN @actor ELSE approved_l2_by END,
                        approved_at = CASE WHEN @st IN ('APPROVED','REJECTED') THEN GETDATE() ELSE approved_at END,
                        catatan_revisi = CASE WHEN @cat IS NOT NULL AND @cat <> '' THEN @cat ELSE catatan_revisi END
                    WHERE rev_id = @id;",
                "NURSERY" => @"
                    UPDATE dbo.tbl_t_nursery_harian
                    SET status_approval = @st,
                        verified_by_nik = CASE WHEN @st = 'VERIFIED_SPV' THEN @actor ELSE COALESCE(verified_by_nik, @actor) END,
                        verified_at = CASE WHEN @st = 'VERIFIED_SPV' THEN GETDATE() ELSE COALESCE(verified_at, GETDATE()) END,
                        approved_l1_by = CASE WHEN @st = 'APPROVED_L1' THEN @actor ELSE approved_l1_by END,
                        approved_l1_at = CASE WHEN @st = 'APPROVED_L1' THEN GETDATE() ELSE approved_l1_at END,
                        approved_l2_by = CASE WHEN @st IN ('APPROVED','REJECTED') THEN @actor ELSE approved_l2_by END,
                        approved_l2_at = CASE WHEN @st IN ('APPROVED','REJECTED') THEN GETDATE() ELSE approved_l2_at END,
                        catatan_revisi = CASE WHEN @cat IS NOT NULL AND @cat <> '' THEN @cat ELSE catatan_revisi END
                    WHERE tx_id = @id;",
                _ => @"
                    UPDATE dbo.tbl_t_permintaan_bibit
                    SET status_approval = @st,
                        verified_by_nik = CASE WHEN @st IN ('VERIFIED_SPV','APPROVED_L1') THEN COALESCE(verified_by_nik, @actor) ELSE verified_by_nik END,
                        approved_by_nik = CASE WHEN @st IN ('MENUNGGU_PENYIAPAN','SIAP_DIAMBIL','COMPLETED','REJECTED') THEN @actor ELSE approved_by_nik END,
                        approved_nama = CASE WHEN @st IN ('MENUNGGU_PENYIAPAN','SIAP_DIAMBIL','COMPLETED','REJECTED') THEN @actor ELSE approved_nama END,
                        approved_at = CASE WHEN @st IN ('MENUNGGU_PENYIAPAN','COMPLETED','REJECTED') THEN GETDATE() ELSE approved_at END,
                        pic_lapangan_nama = CASE WHEN @st = 'SIAP_DIAMBIL' THEN @actor ELSE pic_lapangan_nama END,
                        catatan_approval = CASE WHEN @cat IS NOT NULL AND @cat <> '' THEN @cat ELSE catatan_approval END
                    WHERE req_id = @id;"
            };

            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@st", newStatus);
            cmd.Parameters.AddWithValue("@actor", actor);
            cmd.Parameters.AddWithValue("@cat", (object?)catatan?.Trim() ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@id", id);
            await cmd.ExecuteNonQueryAsync();

            TempData["Success"] = $"Status {modul} #{id} diperbarui menjadi {newStatus} (tersinkron ke Mobile).";
            if (!string.IsNullOrWhiteSpace(returnAction))
            {
                return RedirectToAction(returnAction);
            }
            return RedirectToAction(nameof(ApprovalCenter));
        }

        // ============================================================
        // 7. EVALUASI PUP & NDVI (PDF Page 26)
        // ============================================================
        [HttpGet]
        public async Task<IActionResult> EvaluasiPup()
        {
            var rows = new List<EvaluasiPupRow>();
            await using var conn = new SqlConnection(_connStr);
            await conn.OpenAsync();

            var sql = @"
                SELECT e.pup_id, ISNULL(e.lokasi_id, 0), ISNULL(e.kode_pup,''), ISNULL(p.kode_pit,'-'),
                       ISNULL(l.area,'') + ' • ' + ISNULL(l.sub_area,''),
                       ISNULL(e.tahun_tanam, 2026), e.tanggal_audit,
                       ISNULL(e.survival_rate_pct,0), ISNULL(e.kerapatan_btg_ha,0),
                       ISNULL(e.tinggi_rata_m,0), ISNULL(e.dbh_rata_cm,0),
                       ISNULL(e.canopy_pct,0), ISNULL(e.lcc_cover_pct,0),
                       ISNULL(e.ndvi_score,0), ISNULL(e.rekomendasi_sistem,'-')
                FROM dbo.tbl_t_evaluasi_pup e
                LEFT JOIN dbo.tbl_m_lokasi_reklamasi l ON e.lokasi_id = l.lokasi_id
                LEFT JOIN dbo.tbl_m_pit p ON l.pit_id = p.pit_id
                ORDER BY e.tanggal_audit DESC, e.pup_id DESC;";

            await using var cmd = new SqlCommand(sql, conn);
            await using var rdr = await cmd.ExecuteReaderAsync();
            while (await rdr.ReadAsync())
            {
                rows.Add(new EvaluasiPupRow
                {
                    PupId = rdr.GetInt32(0),
                    LokasiId = rdr.GetInt32(1),
                    KodePup = rdr.GetString(2),
                    Pit = rdr.GetString(3),
                    Lokasi = rdr.GetString(4),
                    TahunTanam = rdr.GetInt32(5),
                    TanggalAudit = rdr.GetDateTime(6),
                    SurvivalRatePct = rdr.GetDecimal(7),
                    KerapatanBtgHa = rdr.GetInt32(8),
                    TinggiRataM = rdr.GetDecimal(9),
                    DbHRataCm = rdr.GetDecimal(10),
                    CanopyPct = rdr.GetDecimal(11),
                    LccCoverPct = rdr.GetDecimal(12),
                    NdviScore = rdr.GetDecimal(13),
                    RekomendasiSistem = rdr.GetString(14)
                });
            }

            ViewBag.LokasiList = await LoadMasterAsync("SELECT l.lokasi_id, ISNULL(p.kode_pit,'-'), ISNULL(l.area,'') + ' - ' + ISNULL(l.sub_area,'') FROM dbo.tbl_m_lokasi_reklamasi l LEFT JOIN dbo.tbl_m_pit p ON l.pit_id = p.pit_id WHERE l.is_active = 1 ORDER BY p.kode_pit, l.area");
            return View(rows);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveEvaluasiPup(int pupId, string kodePup, int lokasiId, int tahunTanam, DateTime tanggalAudit, decimal survivalRatePct, int kerapatanBtgHa, decimal tinggiRataM, decimal dbhRataCm, decimal canopyPct, decimal lccCoverPct, decimal ndviScore)
        {
            if (string.IsNullOrWhiteSpace(kodePup))
            {
                TempData["Error"] = "Kode PUP wajib diisi.";
                return RedirectToAction(nameof(EvaluasiPup));
            }

            string rekomendasi = survivalRatePct >= 80 && kerapatanBtgHa >= 625
                ? "Memenuhi Standar Audit (>=80% SR & >=625 Btg/Ha)"
                : (survivalRatePct < 70 ? "Perlu Penyulaman & Pemupukan Lanjutan" : "Monitoring Intensif / Sulam Parsial");

            await using var conn = new SqlConnection(_connStr);
            await conn.OpenAsync();

            if (pupId > 0)
            {
                await using var cmd = new SqlCommand(@"
                    UPDATE dbo.tbl_t_evaluasi_pup
                    SET kode_pup = @kode, lokasi_id = @lok, tahun_tanam = @thn, tanggal_audit = @tgl,
                        survival_rate_pct = @sr, kerapatan_btg_ha = @kerapatan, tinggi_rata_m = @tinggi,
                        dbh_rata_cm = @dbh, canopy_pct = @canopy, lcc_cover_pct = @lcc,
                        ndvi_score = @ndvi, rekomendasi_sistem = @rek
                    WHERE pup_id = @pupId;", conn);
                cmd.Parameters.AddWithValue("@pupId", pupId);
                cmd.Parameters.AddWithValue("@kode", kodePup.Trim().ToUpper());
                cmd.Parameters.AddWithValue("@lok", lokasiId);
                cmd.Parameters.AddWithValue("@thn", tahunTanam);
                cmd.Parameters.AddWithValue("@tgl", tanggalAudit.Date);
                cmd.Parameters.AddWithValue("@sr", survivalRatePct);
                cmd.Parameters.AddWithValue("@kerapatan", kerapatanBtgHa);
                cmd.Parameters.AddWithValue("@tinggi", tinggiRataM);
                cmd.Parameters.AddWithValue("@dbh", dbhRataCm);
                cmd.Parameters.AddWithValue("@canopy", canopyPct);
                cmd.Parameters.AddWithValue("@lcc", lccCoverPct);
                cmd.Parameters.AddWithValue("@ndvi", ndviScore);
                cmd.Parameters.AddWithValue("@rek", rekomendasi);
                await cmd.ExecuteNonQueryAsync();

                TempData["Success"] = $"Data Plot PUP {kodePup.Trim().ToUpper()} berhasil diperbarui.";
            }
            else
            {
                await using var cmd = new SqlCommand(@"
                    INSERT INTO dbo.tbl_t_evaluasi_pup
                        (kode_pup, lokasi_id, tahun_tanam, tanggal_audit, survival_rate_pct, kerapatan_btg_ha, tinggi_rata_m, dbh_rata_cm, canopy_pct, lcc_cover_pct, ndvi_score, rekomendasi_sistem, created_at)
                    VALUES
                        (@kode, @lok, @thn, @tgl, @sr, @kerapatan, @tinggi, @dbh, @canopy, @lcc, @ndvi, @rek, GETDATE());", conn);
                cmd.Parameters.AddWithValue("@kode", kodePup.Trim().ToUpper());
                cmd.Parameters.AddWithValue("@lok", lokasiId);
                cmd.Parameters.AddWithValue("@thn", tahunTanam);
                cmd.Parameters.AddWithValue("@tgl", tanggalAudit.Date);
                cmd.Parameters.AddWithValue("@sr", survivalRatePct);
                cmd.Parameters.AddWithValue("@kerapatan", kerapatanBtgHa);
                cmd.Parameters.AddWithValue("@tinggi", tinggiRataM);
                cmd.Parameters.AddWithValue("@dbh", dbhRataCm);
                cmd.Parameters.AddWithValue("@canopy", canopyPct);
                cmd.Parameters.AddWithValue("@lcc", lccCoverPct);
                cmd.Parameters.AddWithValue("@ndvi", ndviScore);
                cmd.Parameters.AddWithValue("@rek", rekomendasi);
                await cmd.ExecuteNonQueryAsync();

                TempData["Success"] = $"Data Plot PUP {kodePup.Trim().ToUpper()} berhasil ditambahkan.";
            }

            return RedirectToAction(nameof(EvaluasiPup));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteEvaluasiPup(int pupId)
        {
            await using var conn = new SqlConnection(_connStr);
            await conn.OpenAsync();
            await using var cmd = new SqlCommand("DELETE FROM dbo.tbl_t_evaluasi_pup WHERE pup_id = @id;", conn);
            cmd.Parameters.AddWithValue("@id", pupId);
            await cmd.ExecuteNonQueryAsync();

            TempData["Success"] = $"Data Plot PUP #{pupId} berhasil dihapus.";
            return RedirectToAction(nameof(EvaluasiPup));
        }

        // ============================================================
        // 8. EVALUASI NDVI (PDF Page 19)
        // ============================================================
        [HttpGet]
        public async Task<IActionResult> EvaluasiNdvi()
        {
            var rows = new List<EvaluasiPupRow>();
            await using var conn = new SqlConnection(_connStr);
            await conn.OpenAsync();
            var sql = @"
                SELECT e.pup_id, ISNULL(e.kode_pup,''), ISNULL(p.kode_pit,'-'),
                       ISNULL(l.area,'') + ' • ' + ISNULL(l.sub_area,''),
                       ISNULL(e.tahun_tanam, 2026), e.tanggal_audit,
                       ISNULL(e.survival_rate_pct,0), ISNULL(e.kerapatan_btg_ha,0),
                       ISNULL(e.tinggi_rata_m,0), ISNULL(e.dbh_rata_cm,0),
                       ISNULL(e.canopy_pct,0), ISNULL(e.lcc_cover_pct,0),
                       ISNULL(e.ndvi_score,0), ISNULL(e.rekomendasi_sistem,'-')
                FROM dbo.tbl_t_evaluasi_pup e
                LEFT JOIN dbo.tbl_m_lokasi_reklamasi l ON e.lokasi_id = l.lokasi_id
                LEFT JOIN dbo.tbl_m_pit p ON l.pit_id = p.pit_id
                ORDER BY e.ndvi_score DESC, e.pup_id DESC;";
            await using var cmd = new SqlCommand(sql, conn);
            await using var rdr = await cmd.ExecuteReaderAsync();
            while (await rdr.ReadAsync())
            {
                rows.Add(new EvaluasiPupRow
                {
                    PupId = rdr.GetInt32(0),
                    KodePup = rdr.GetString(1),
                    Pit = rdr.GetString(2),
                    Lokasi = rdr.GetString(3),
                    TahunTanam = rdr.GetInt32(4),
                    TanggalAudit = rdr.GetDateTime(5),
                    SurvivalRatePct = rdr.GetDecimal(6),
                    KerapatanBtgHa = rdr.GetInt32(7),
                    TinggiRataM = rdr.GetDecimal(8),
                    DbHRataCm = rdr.GetDecimal(9),
                    CanopyPct = rdr.GetDecimal(10),
                    LccCoverPct = rdr.GetDecimal(11),
                    NdviScore = rdr.GetDecimal(12),
                    RekomendasiSistem = rdr.GetString(13)
                });
            }
            return View(rows);
        }

        // ============================================================
        // 9. INPUT LAPORAN PENGAWAS (PDF Page 20 - Revegetasi & Nursery)
        // ============================================================
        [HttpGet]
        public async Task<IActionResult> InputLaporan()
        {
            ViewBag.LokasiList = await LoadMasterAsync("SELECT l.lokasi_id, ISNULL(p.kode_pit,'-'), ISNULL(l.area,'') + ' • ' + ISNULL(l.sub_area,'') + ' (STL ' + CAST(ISNULL(l.luas_stl_ha,0) AS NVARCHAR(20)) + ' Ha)' FROM dbo.tbl_m_lokasi_reklamasi l LEFT JOIN dbo.tbl_m_pit p ON l.pit_id = p.pit_id WHERE l.is_active = 1 ORDER BY p.kode_pit, l.area");
            ViewBag.PelaksanaList = await LoadMasterAsync("SELECT pelaksana_id, kode_pelaksana, nama_pelaksana FROM dbo.tbl_m_pelaksana WHERE is_active = 1 ORDER BY nama_pelaksana");
            ViewBag.PekerjaanList = await LoadMasterAsync("SELECT pekerjaan_id, kode_pekerjaan, nama_pekerjaan FROM dbo.tbl_m_jenis_pekerjaan WHERE is_active = 1 ORDER BY pekerjaan_id");
            ViewBag.SpesiesList = await LoadMasterAsync("SELECT spesies_id, kode_spesies, nama_spesies, ISNULL(kategori,'Pionir') FROM dbo.tbl_m_spesies WHERE is_active = 1 ORDER BY nama_spesies");
            ViewBag.JenisTxList = await LoadMasterAsync("SELECT jenis_tx_id, kode_tx, nama_tx FROM dbo.tbl_m_jenis_transaksi_nursery WHERE is_active = 1 ORDER BY jenis_tx_id");
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateRevegetasiHarian(
            DateTime tanggal,
            int lokasiId,
            int? pelaksanaId,
            string? perusahaan,
            string? team,
            string? crew,
            string? crewNiks,
            int jumlahPekerja,
            decimal jamKerja,
            string? jamStart,
            string? jamFinish,
            string? hasilKerja,
            int pekerjaanId,
            List<string>? detailAktivitas,
            decimal luasDikerjakanHa,
            string tahapPemeliharaan,
            List<int>? spesiesIds,
            List<decimal>? jumlahBibits,
            int? spesiesId,
            decimal? jumlahBibit,
            string? catatanTambahan,
            IFormFile? fotoDokumentasi,
            string? spvNik,
            string? spvNama,
            string? submitMode)
        {
            var weekNo = ISOWeek.GetWeekOfYear(tanggal);
            var noDok = $"REV-WEB-{DateTime.Now:yyyyMMddHHmmss}";
            var userName = User.Identity?.Name ?? "WEB_PENGAWAS";
            var isDraft = string.Equals(submitMode, "DRAFT", StringComparison.OrdinalIgnoreCase);
            var statusApproval = isDraft ? "DRAFT" : "PENDING_VERIFICATION";

            // Compute jamKerja from Start-Finish if provided
            if (jamKerja <= 0 && TimeSpan.TryParse(jamStart, out var ts1) && TimeSpan.TryParse(jamFinish, out var ts2) && ts2 > ts1)
            {
                jamKerja = (decimal)(ts2 - ts1).TotalHours;
            }
            if (jamKerja <= 0) jamKerja = 8.0m;

            // Optional foto upload
            if (fotoDokumentasi != null && fotoDokumentasi.Length > 0)
            {
                var upDir = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", "revegetasi");
                Directory.CreateDirectory(upDir);
                var fName = $"{noDok}_{Path.GetFileName(fotoDokumentasi.FileName)}";
                await using var fs = new FileStream(Path.Combine(upDir, fName), FileMode.Create);
                await fotoDokumentasi.CopyToAsync(fs);
            }

            var crewSummary = string.IsNullOrWhiteSpace(team)
                ? (string.IsNullOrWhiteSpace(crew) ? "Crew 1" : crew.Trim())
                : $"{team} • {(string.IsNullOrWhiteSpace(crew) ? "Crew" : crew.Trim())}";
            var aktivitasNote = detailAktivitas != null && detailAktivitas.Any(x => !string.IsNullOrWhiteSpace(x))
                ? "Aktivitas: " + string.Join("; ", detailAktivitas.Where(x => !string.IsNullOrWhiteSpace(x)))
                : "";
            var fullNote = string.Join(" | ", new[] { aktivitasNote, string.IsNullOrWhiteSpace(hasilKerja) ? "" : "Hasil: " + hasilKerja, catatanTambahan ?? "" }.Where(x => !string.IsNullOrWhiteSpace(x)));

            await using var conn = new SqlConnection(_connStr);
            await conn.OpenAsync();

            string createdByNik = userName;
            await using (var uCmd = new SqlCommand("SELECT TOP 1 ISNULL(no_nik, username) FROM dbo.tbl_m_user WHERE nama_lengkap = @u OR username = @u OR no_nik = @u", conn))
            {
                uCmd.Parameters.AddWithValue("@u", userName);
                var res = await uCmd.ExecuteScalarAsync();
                if (res != null && res != DBNull.Value && !string.IsNullOrWhiteSpace(res.ToString()))
                    createdByNik = res.ToString()!;
            }

            int resolvedPelaksanaId = pelaksanaId ?? 0;
            if (resolvedPelaksanaId <= 0)
            {
                await using var pCmd = new SqlCommand("SELECT TOP 1 pelaksana_id FROM dbo.tbl_m_pelaksana WHERE is_active = 1 ORDER BY pelaksana_id", conn);
                var pRes = await pCmd.ExecuteScalarAsync();
                if (pRes != null && pRes != DBNull.Value) resolvedPelaksanaId = Convert.ToInt32(pRes);
            }

            await using var tx = conn.BeginTransaction();
            try
            {
                long revId;
                await using (var cmd = new SqlCommand(@"
                    INSERT INTO dbo.tbl_t_revegetasi_harian
                        (no_dokumen, tanggal, week_no, lokasi_id, pelaksana_id, perusahaan, crew, crew_niks, jumlah_pekerja, jam_kerja, pekerjaan_id, luas_dikerjakan_ha, tahap_pemeliharaan, status_approval, created_by_nik, spv_nik, spv_nama, created_at)
                    OUTPUT INSERTED.rev_id
                    VALUES
                        (@noDok, @tgl, @week, @lok, @pel, @perusahaan, @crew, @crewNiks, @pekerja, @jam, @pekId, @luas, @tahap, @status, @user, @spvNik, @spvNama, GETDATE());", conn, tx))
                {
                    cmd.Parameters.AddWithValue("@noDok", noDok);
                    cmd.Parameters.AddWithValue("@tgl", tanggal.Date);
                    cmd.Parameters.AddWithValue("@week", weekNo);
                    cmd.Parameters.AddWithValue("@lok", lokasiId);
                    cmd.Parameters.AddWithValue("@pel", resolvedPelaksanaId > 0 ? resolvedPelaksanaId : (object)DBNull.Value);
                    cmd.Parameters.AddWithValue("@perusahaan", string.IsNullOrWhiteSpace(perusahaan) ? DBNull.Value : perusahaan.Trim());
                    cmd.Parameters.AddWithValue("@crew", crewSummary);
                    cmd.Parameters.AddWithValue("@crewNiks", string.IsNullOrWhiteSpace(crewNiks) ? DBNull.Value : crewNiks.Trim());
                    cmd.Parameters.AddWithValue("@pekerja", jumlahPekerja);
                    cmd.Parameters.AddWithValue("@jam", jamKerja);
                    cmd.Parameters.AddWithValue("@pekId", pekerjaanId);
                    cmd.Parameters.AddWithValue("@luas", luasDikerjakanHa);
                    cmd.Parameters.AddWithValue("@tahap", string.IsNullOrWhiteSpace(tahapPemeliharaan) ? "P0" : tahapPemeliharaan);
                    cmd.Parameters.AddWithValue("@status", statusApproval);
                    cmd.Parameters.AddWithValue("@user", createdByNik);
                    cmd.Parameters.AddWithValue("@spvNik", string.IsNullOrWhiteSpace(spvNik) ? DBNull.Value : spvNik.Trim());
                    cmd.Parameters.AddWithValue("@spvNama", string.IsNullOrWhiteSpace(spvNama) ? DBNull.Value : spvNama.Trim());
                    revId = Convert.ToInt64(await cmd.ExecuteScalarAsync());
                }

                // Multi-row species insert (from Mobile-style modal)
                if (spesiesIds != null && jumlahBibits != null)
                {
                    for (int i = 0; i < Math.Min(spesiesIds.Count, jumlahBibits.Count); i++)
                    {
                        if (spesiesIds[i] > 0 && jumlahBibits[i] > 0)
                        {
                            await using var dCmd = new SqlCommand(@"
                                INSERT INTO dbo.tbl_t_revegetasi_detail_spesies (rev_id, spesies_id, jumlah, satuan)
                                VALUES (@revId, @spId, @jml, 'Btg');", conn, tx);
                            dCmd.Parameters.AddWithValue("@revId", revId);
                            dCmd.Parameters.AddWithValue("@spId", spesiesIds[i]);
                            dCmd.Parameters.AddWithValue("@jml", jumlahBibits[i]);
                            await dCmd.ExecuteNonQueryAsync();
                        }
                    }
                }
                else if (spesiesId.HasValue && spesiesId > 0 && jumlahBibit.HasValue && jumlahBibit > 0)
                {
                    await using var dCmd = new SqlCommand(@"
                        INSERT INTO dbo.tbl_t_revegetasi_detail_spesies (rev_id, spesies_id, jumlah, satuan)
                        VALUES (@revId, @spId, @jml, 'Btg');", conn, tx);
                    dCmd.Parameters.AddWithValue("@revId", revId);
                    dCmd.Parameters.AddWithValue("@spId", spesiesId.Value);
                    dCmd.Parameters.AddWithValue("@jml", jumlahBibit.Value);
                    await dCmd.ExecuteNonQueryAsync();
                }

                await tx.CommitAsync();
                var spvInfo = !isDraft && !string.IsNullOrWhiteSpace(spvNama) ? $" ke SPV {spvNama}" : "";
                TempData["Success"] = isDraft
                    ? $"Draft Laporan Revegetasi {noDok} berhasil disimpan."
                    : $"Laporan Revegetasi {noDok} berhasil diajukan{spvInfo} (sinkron ke Mobile).";
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                TempData["Error"] = $"Gagal menyimpan laporan: {ex.Message}";
            }

            var redirTahap = string.Equals(tahapPemeliharaan, "P1", StringComparison.OrdinalIgnoreCase) || string.Equals(tahapPemeliharaan, "P2", StringComparison.OrdinalIgnoreCase)
                ? "P1P2"
                : "P0";
            return RedirectToAction(nameof(RevegetasiProgress), new { tahap = redirTahap });
        }

        // ============================================================
        // 10. MASTER DATA (Lokasi, Nama Bibit/Spesies, Pupuk/Material, Pelaksana)
        // ============================================================
        [HttpGet]
        public async Task<IActionResult> MasterData(string? tab)
        {
            await using var conn = new SqlConnection(_connStr);
            await conn.OpenAsync();

            var lokasiList = new List<MasterItemDto>();
            await using (var cmd = new SqlCommand(@"
                SELECT l.lokasi_id, ISNULL(p.kode_pit,'-'),
                       ISNULL(l.area,'') + '|' + ISNULL(l.sub_area,'') + '|' + ISNULL(l.blok,''),
                       CAST(ISNULL(l.luas_stl_ha,0) AS NVARCHAR(30)) + '|' + ISNULL(l.status_area,'PPKH') + '|' + CAST(ISNULL(l.pit_id,0) AS NVARCHAR(20)) + '|' + ISNULL(CAST(l.lat AS NVARCHAR(30)),'') + '|' + ISNULL(CAST(l.lon AS NVARCHAR(30)),'')
                FROM dbo.tbl_m_lokasi_reklamasi l
                LEFT JOIN dbo.tbl_m_pit p ON l.pit_id = p.pit_id
                WHERE l.is_active = 1
                ORDER BY p.kode_pit, l.area;", conn))
            await using (var rdr = await cmd.ExecuteReaderAsync())
            {
                while (await rdr.ReadAsync())
                    lokasiList.Add(new MasterItemDto { Id = rdr.GetInt32(0), Code = rdr.GetString(1), Name = rdr.GetString(2), Extra = rdr.GetString(3) });
            }

            ViewBag.Pits = await LoadMasterAsync("SELECT pit_id, kode_pit, nama_pit FROM dbo.tbl_m_pit ORDER BY kode_pit");
            ViewBag.LokasiList = lokasiList;
            ViewBag.SpesiesList = await LoadMasterAsync("SELECT spesies_id, kode_spesies, nama_spesies, ISNULL(kategori,'Pionir') FROM dbo.tbl_m_spesies WHERE is_active = 1 ORDER BY kategori, nama_spesies");
            ViewBag.MaterialList = await LoadMasterAsync("SELECT material_id, kode_material, nama_material, ISNULL(kelas,'Pupuk') + '|' + ISNULL(satuan,'Kg') + '|' + CAST(CAST(ISNULL(threshold_min,0) AS DECIMAL(18,2)) AS NVARCHAR(30)) + '|' + CAST(CAST(ISNULL(alert_threshold,0) AS DECIMAL(18,2)) AS NVARCHAR(30)) FROM dbo.tbl_m_material WHERE is_active = 1 ORDER BY kelas, nama_material");
            ViewBag.PelaksanaList = await LoadMasterAsync("SELECT pelaksana_id, kode_pelaksana, nama_pelaksana FROM dbo.tbl_m_pelaksana WHERE is_active = 1 ORDER BY nama_pelaksana");
            ViewBag.ActiveTab = string.IsNullOrWhiteSpace(tab) ? "lokasi" : tab;

            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveMasterLokasi(int id, int pitId, string area, string? subArea, string? blok, decimal luasStlHa, string statusArea, decimal? lat, decimal? lon)
        {
            if (string.IsNullOrWhiteSpace(area))
            {
                TempData["Error"] = "Nama Area wajib diisi.";
                return RedirectToAction(nameof(MasterData), new { tab = "lokasi" });
            }

            await using var conn = new SqlConnection(_connStr);
            await conn.OpenAsync();
            var sql = id > 0
                ? @"UPDATE dbo.tbl_m_lokasi_reklamasi
                    SET pit_id = @pit, area = @area, sub_area = @sub, blok = @blok, luas_stl_ha = @luas, status_area = @st, lat = @lat, lon = @lon
                    WHERE lokasi_id = @id;"
                : @"INSERT INTO dbo.tbl_m_lokasi_reklamasi (pit_id, area, sub_area, blok, luas_stl_ha, tahun_reklamasi, status_area, lat, lon, is_active, created_at)
                    VALUES (@pit, @area, @sub, @blok, @luas, @thn, @st, @lat, @lon, 1, GETDATE());";

            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@id", id);
            cmd.Parameters.AddWithValue("@pit", pitId);
            cmd.Parameters.AddWithValue("@area", area.Trim());
            cmd.Parameters.AddWithValue("@sub", string.IsNullOrWhiteSpace(subArea) ? DBNull.Value : subArea.Trim());
            cmd.Parameters.AddWithValue("@blok", string.IsNullOrWhiteSpace(blok) ? DBNull.Value : blok.Trim());
            cmd.Parameters.AddWithValue("@luas", luasStlHa);
            cmd.Parameters.AddWithValue("@thn", DateTime.Now.Year);
            cmd.Parameters.AddWithValue("@st", string.IsNullOrWhiteSpace(statusArea) ? "PPKH" : statusArea);
            cmd.Parameters.AddWithValue("@lat", (object?)lat ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@lon", (object?)lon ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync();

            TempData["Success"] = id > 0 ? $"Lokasi '{area}' berhasil diperbarui." : $"Lokasi '{area}' berhasil ditambahkan ke Master Data.";
            return RedirectToAction(nameof(MasterData), new { tab = "lokasi" });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveMasterSpesies(int id, string kodeSpesies, string namaSpesies, string kategori)
        {
            if (string.IsNullOrWhiteSpace(kodeSpesies) || string.IsNullOrWhiteSpace(namaSpesies))
            {
                TempData["Error"] = "Kode dan Nama Bibit / Spesies wajib diisi.";
                return RedirectToAction(nameof(MasterData), new { tab = "bibit" });
            }

            await using var conn = new SqlConnection(_connStr);
            await conn.OpenAsync();
            var sql = id > 0
                ? @"UPDATE dbo.tbl_m_spesies SET kode_spesies = @kode, nama_spesies = @nama, kategori = @kat WHERE spesies_id = @id;"
                : @"INSERT INTO dbo.tbl_m_spesies (kode_spesies, nama_spesies, kategori, is_active) VALUES (@kode, @nama, @kat, 1);";

            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@id", id);
            cmd.Parameters.AddWithValue("@kode", kodeSpesies.Trim().ToUpper());
            cmd.Parameters.AddWithValue("@nama", namaSpesies.Trim());
            cmd.Parameters.AddWithValue("@kat", string.IsNullOrWhiteSpace(kategori) ? "Pionir" : kategori);
            await cmd.ExecuteNonQueryAsync();

            TempData["Success"] = id > 0 ? $"Bibit '{namaSpesies}' berhasil diperbarui." : $"Bibit '{namaSpesies}' ({kategori}) berhasil ditambahkan.";
            return RedirectToAction(nameof(MasterData), new { tab = "bibit" });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveMasterMaterial(int id, string kodeMaterial, string namaMaterial, string kelas, string satuan, decimal thresholdMin, decimal alertThreshold)
        {
            if (string.IsNullOrWhiteSpace(kodeMaterial) || string.IsNullOrWhiteSpace(namaMaterial))
            {
                TempData["Error"] = "Kode dan Nama Pupuk / Material wajib diisi.";
                return RedirectToAction(nameof(MasterData), new { tab = "material" });
            }

            await using var conn = new SqlConnection(_connStr);
            await conn.OpenAsync();
            var sql = id > 0
                ? @"UPDATE dbo.tbl_m_material SET kode_material = @kode, nama_material = @nama, kelas = @kelas, satuan = @satuan, threshold_min = @min, alert_threshold = @alert WHERE material_id = @id;"
                : @"INSERT INTO dbo.tbl_m_material (kode_material, nama_material, kelas, satuan, threshold_min, alert_threshold, is_active) VALUES (@kode, @nama, @kelas, @satuan, @min, @alert, 1);";

            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@id", id);
            cmd.Parameters.AddWithValue("@kode", kodeMaterial.Trim().ToUpper());
            cmd.Parameters.AddWithValue("@nama", namaMaterial.Trim());
            cmd.Parameters.AddWithValue("@kelas", string.IsNullOrWhiteSpace(kelas) ? "Pupuk" : kelas);
            cmd.Parameters.AddWithValue("@satuan", string.IsNullOrWhiteSpace(satuan) ? "Kg" : satuan);
            cmd.Parameters.AddWithValue("@min", thresholdMin);
            cmd.Parameters.AddWithValue("@alert", alertThreshold);
            await cmd.ExecuteNonQueryAsync();

            TempData["Success"] = id > 0 ? $"Pupuk / Material '{namaMaterial}' berhasil diperbarui." : $"Pupuk / Material '{namaMaterial}' berhasil ditambahkan.";
            return RedirectToAction(nameof(MasterData), new { tab = "material" });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveMasterPelaksana(int id, string kodePelaksana, string namaPelaksana)
        {
            if (string.IsNullOrWhiteSpace(kodePelaksana) || string.IsNullOrWhiteSpace(namaPelaksana))
            {
                TempData["Error"] = "Kode dan Nama Perusahaan / Mitra wajib diisi.";
                return RedirectToAction(nameof(MasterData), new { tab = "mitra" });
            }

            await using var conn = new SqlConnection(_connStr);
            await conn.OpenAsync();
            var sql = id > 0
                ? @"UPDATE dbo.tbl_m_pelaksana SET kode_pelaksana = @kode, nama_pelaksana = @nama WHERE pelaksana_id = @id;"
                : @"INSERT INTO dbo.tbl_m_pelaksana (kode_pelaksana, nama_pelaksana, is_active) VALUES (@kode, @nama, 1);";

            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@id", id);
            cmd.Parameters.AddWithValue("@kode", kodePelaksana.Trim().ToUpper());
            cmd.Parameters.AddWithValue("@nama", namaPelaksana.Trim());
            await cmd.ExecuteNonQueryAsync();

            TempData["Success"] = id > 0 ? $"Perusahaan / Mitra '{namaPelaksana}' berhasil diperbarui." : $"Perusahaan / Mitra '{namaPelaksana}' berhasil ditambahkan.";
            return RedirectToAction(nameof(MasterData), new { tab = "mitra" });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeactivateMaster(string type, int id)
        {
            var (sql, tab) = type switch
            {
                "lokasi" => ("UPDATE dbo.tbl_m_lokasi_reklamasi SET is_active = 0 WHERE lokasi_id = @id;", "lokasi"),
                "bibit" => ("UPDATE dbo.tbl_m_spesies SET is_active = 0 WHERE spesies_id = @id;", "bibit"),
                "material" => ("UPDATE dbo.tbl_m_material SET is_active = 0 WHERE material_id = @id;", "material"),
                "mitra" => ("UPDATE dbo.tbl_m_pelaksana SET is_active = 0 WHERE pelaksana_id = @id;", "mitra"),
                _ => ("", "lokasi")
            };

            if (!string.IsNullOrEmpty(sql))
            {
                await using var conn = new SqlConnection(_connStr);
                await conn.OpenAsync();
                await using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@id", id);
                await cmd.ExecuteNonQueryAsync();
                TempData["Success"] = "Data master berhasil dinonaktifkan.";
            }

            return RedirectToAction(nameof(MasterData), new { tab });
        }
    }
}
