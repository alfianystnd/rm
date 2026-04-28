using System;
using System.Collections.Generic;

namespace RM.Models
{
    public enum StatusLaporan
    {
        Draft,
        Diajukan,
        ReviewBerlangsung,
        Disetujui,
        Revisi,
        Ditolak
    }

    public enum KategoriLaporan
    {
        Keuangan,
        Operasional,
        Audit,
        SDM,
        Produksi,
        Lingkungan
    }

    public class Laporan
    {
        public int Id { get; set; }
        public string NomorLaporan { get; set; } = string.Empty;
        public string Judul { get; set; } = string.Empty;
        public KategoriLaporan Kategori { get; set; }
        public StatusLaporan Status { get; set; }
        public string Pembuat { get; set; } = string.Empty;
        public string Departemen { get; set; } = string.Empty;
        public DateTime TanggalBuat { get; set; }
        public DateTime? TanggalDisetujui { get; set; }
        public string? CatatanReviewer { get; set; }
        public string? NamaFile { get; set; }
    }

    public class RiwayatLaporan
    {
        public string Aksi { get; set; } = string.Empty;
        public string Pelaku { get; set; } = string.Empty;
        public DateTime Waktu { get; set; }
        public string? Catatan { get; set; }
    }
}
