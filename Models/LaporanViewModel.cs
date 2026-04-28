using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace RM.Models
{
    public class LaporanIndexViewModel
    {
        public IEnumerable<Laporan> DataLaporan { get; set; } = new List<Laporan>();
        public string? FilterStatus { get; set; }
        public string? FilterKategori { get; set; }
        public string? Keyword { get; set; }
        public int TotalLaporan { get; set; }
        public int TotalDisetujui { get; set; }
        public int TotalMenunggu { get; set; }
        public int TotalRevisi { get; set; }
    }

    public class LaporanCreateViewModel
    {
        [Required(ErrorMessage = "Judul laporan wajib diisi.")]
        [StringLength(200, MinimumLength = 5, ErrorMessage = "Judul minimal 5 karakter.")]
        public string Judul { get; set; } = string.Empty;

        [Required(ErrorMessage = "Kategori wajib dipilih.")]
        public KategoriLaporan Kategori { get; set; }

        [Required(ErrorMessage = "Departemen wajib diisi.")]
        public string Departemen { get; set; } = string.Empty;

        [StringLength(1000, ErrorMessage = "Deskripsi maksimal 1000 karakter.")]
        public string? Deskripsi { get; set; }

        [Required(ErrorMessage = "File laporan wajib diunggah.")]
        public IFormFile? FileLaporan { get; set; }
    }

    public class LaporanDetailViewModel
    {
        public Laporan Laporan { get; set; } = new();
        public IEnumerable<RiwayatLaporan> Riwayat { get; set; } = new List<RiwayatLaporan>();
    }
}
