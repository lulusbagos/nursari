namespace Nursari.Models
{
    public class MasterItemDto
    {
        public int Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Extra { get; set; } = string.Empty;
    }

    public class NurseryDailyRow
    {
        public long TxId { get; set; }
        public string NoDokumen { get; set; } = string.Empty;
        public DateTime Tanggal { get; set; }
        public int WeekNo { get; set; }
        public int Bulan { get; set; }
        public string JenisTx { get; set; } = string.Empty;
        public string Arah { get; set; } = string.Empty;
        public string Pelaksana { get; set; } = string.Empty;
        public string Spesies { get; set; } = string.Empty;
        public string Kategori { get; set; } = string.Empty;
        public int Jumlah { get; set; }
        public string Lokasi { get; set; } = string.Empty;
        public string Keterangan { get; set; } = string.Empty;
        public string StatusApproval { get; set; } = "PENDING_VERIFICATION";
        public string CreatedByNik { get; set; } = string.Empty;
        public string SpvNama { get; set; } = string.Empty;
        public string CatatanRevisi { get; set; } = string.Empty;
    }

    public class StockMaterialItem
    {
        public int MaterialId { get; set; }
        public string KodeMaterial { get; set; } = string.Empty;
        public string NamaMaterial { get; set; } = string.Empty;
        public string Kelas { get; set; } = string.Empty;
        public string Satuan { get; set; } = string.Empty;
        public decimal ThresholdMin { get; set; }
        public decimal AlertThreshold { get; set; }
        public int Bulan { get; set; }
        public decimal StokAwal { get; set; }
        public decimal PemakaianNursery { get; set; }
        public decimal PemakaianRevegetasi { get; set; }
        public decimal StokAkhir { get; set; }
    }

    public class BibitRequestRow
    {
        public long ReqId { get; set; }
        public string RequestNo { get; set; } = string.Empty;
        public DateTime TanggalPengajuan { get; set; }
        public string NamaPemohon { get; set; } = string.Empty;
        public string PemohonNik { get; set; } = string.Empty;
        public string PerusahaanInstansi { get; set; } = string.Empty;
        public string KategoriProgram { get; set; } = string.Empty;
        public string RencanaLokasi { get; set; } = string.Empty;
        public decimal? EstimasiLuasHa { get; set; }
        public string TitikKoordinat { get; set; } = string.Empty;
        public DateTime? TanggalRencanaAmbil { get; set; }
        public string StatusApproval { get; set; } = string.Empty;
        public string SpvNama { get; set; } = string.Empty;
        public string ApprovedNama { get; set; } = string.Empty;
        public string CatatanApproval { get; set; } = string.Empty;
        public List<BibitRequestDetailItem> Details { get; set; } = new();
    }

    public class BibitRequestDetailItem
    {
        public string JenisAset { get; set; } = string.Empty;
        public string NamaItem { get; set; } = string.Empty;
        public decimal JumlahDiminta { get; set; }
        public string Satuan { get; set; } = string.Empty;
    }

    public class LahanSiapTanamRow
    {
        public int BaId { get; set; }
        public int LokasiId { get; set; }
        public int PitId { get; set; }
        public int PelaksanaId { get; set; }
        public DateTime? TanggalBa { get; set; }
        public string Triwulan { get; set; } = string.Empty;
        public string FinishedMonth { get; set; } = string.Empty;
        public string Pit { get; set; } = string.Empty;
        public string Area { get; set; } = string.Empty;
        public string SubArea { get; set; } = string.Empty;
        public string Blok { get; set; } = string.Empty;
        public string Remarks { get; set; } = string.Empty;
        public string Mitra { get; set; } = string.Empty;
        public string StatusArea { get; set; } = string.Empty;
        public decimal LuasPencapaianBaHa { get; set; }
        public decimal LuasFinalHa { get; set; }
        public string Note { get; set; } = string.Empty;
        public decimal? Lat { get; set; }
        public decimal? Lon { get; set; }
        public string GeojsonBoundary { get; set; } = string.Empty;
    }

    public class RevegetasiProgressRow
    {
        public long RevId { get; set; }
        public string NoDokumen { get; set; } = string.Empty;
        public DateTime Tanggal { get; set; }
        public int WeekNo { get; set; }
        public string Pit { get; set; } = string.Empty;
        public string Area { get; set; } = string.Empty;
        public string SubArea { get; set; } = string.Empty;
        public decimal LuasStlHa { get; set; }
        public decimal LuasDikerjakanHa { get; set; }
        public string Pelaksana { get; set; } = string.Empty;
        public string Crew { get; set; } = string.Empty;
        public int JumlahPekerja { get; set; }
        public decimal JamKerja { get; set; }
        public string JenisPekerjaan { get; set; } = string.Empty;
        public string TahapPemeliharaan { get; set; } = "P0";
        public string StatusApproval { get; set; } = string.Empty;
        public string CreatedByNik { get; set; } = string.Empty;
        public string SpvNama { get; set; } = string.Empty;
        public string CatatanRevisi { get; set; } = string.Empty;
        public string RingkasanSpesies { get; set; } = string.Empty;
    }

    public class EvaluasiPupRow
    {
        public int PupId { get; set; }
        public int LokasiId { get; set; }
        public string KodePup { get; set; } = string.Empty;
        public string Pit { get; set; } = string.Empty;
        public string Lokasi { get; set; } = string.Empty;
        public int TahunTanam { get; set; }
        public DateTime TanggalAudit { get; set; }
        public decimal SurvivalRatePct { get; set; }
        public int KerapatanBtgHa { get; set; }
        public decimal TinggiRataM { get; set; }
        public decimal DbHRataCm { get; set; }
        public decimal CanopyPct { get; set; }
        public decimal LccCoverPct { get; set; }
        public decimal NdviScore { get; set; }
        public string RekomendasiSistem { get; set; } = string.Empty;
    }

    public class ApprovalQueueItem
    {
        public string Modul { get; set; } = string.Empty; // REVEGETASI | NURSERY | PERMINTAAN_BIBIT
        public long Id { get; set; }
        public string NoDokumen { get; set; } = string.Empty;
        public DateTime Tanggal { get; set; }
        public string Pelaksana { get; set; } = string.Empty;
        public string Lokasi { get; set; } = string.Empty;
        public string Ringkasan { get; set; } = string.Empty;
        public string StatusApproval { get; set; } = string.Empty;
        public string SmartAlert { get; set; } = "Aman";
        public bool IsAlertWarning { get; set; }
        public string CreatedBy { get; set; } = string.Empty;
        public string SpvNama { get; set; } = string.Empty;
        public string VerifiedBy { get; set; } = string.Empty;
        public DateTime? VerifiedAt { get; set; }
        public string ApprovedL1By { get; set; } = string.Empty;
        public string ApprovedL2By { get; set; } = string.Empty;
        public DateTime? ApprovedAt { get; set; }
        public string PicLapangan { get; set; } = string.Empty;
        public string Catatan { get; set; } = string.Empty;
        public string FotoUrl { get; set; } = string.Empty;
        public string LampiranUrl { get; set; } = string.Empty;
    }

    public class MonsteraSyncSummary
    {
        public int PendingRevegetasi { get; set; }
        public int PendingNursery { get; set; }
        public int PendingBibitRequests { get; set; }
        public int TotalBibitRequests { get; set; }
        public decimal TotalStlBaHa { get; set; }
        public decimal TotalRevegHa { get; set; }
        public int TotalRevegRecords { get; set; }
        public int TotalNurseryRecords { get; set; }
    }
}
