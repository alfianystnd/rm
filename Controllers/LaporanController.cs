using Microsoft.AspNetCore.Mvc;
using RM.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace RM.Controllers
{
    public class LaporanController : Controller
    {
        // Dummy data sementara sebelum database terintegrasi
        private static readonly List<Laporan> _dummyData = new()
        {
            new Laporan { Id = 1, NomorLaporan = "RM-2026-001", Judul = "Laporan Keuangan Q1 2026", Kategori = KategoriLaporan.Keuangan, Status = StatusLaporan.Disetujui, Pembuat = "Finance Team", Departemen = "Finance", TanggalBuat = new DateTime(2026, 1, 10), TanggalDisetujui = new DateTime(2026, 1, 18), NamaFile = "keuangan-q1-2026.pdf" },
            new Laporan { Id = 2, NomorLaporan = "RM-2026-002", Judul = "Laporan Operasional Januari", Kategori = KategoriLaporan.Operasional, Status = StatusLaporan.ReviewBerlangsung, Pembuat = "Ops Team", Departemen = "Operasional", TanggalBuat = new DateTime(2026, 2, 1), NamaFile = "ops-jan-2026.pdf" },
            new Laporan { Id = 3, NomorLaporan = "RM-2026-003", Judul = "Laporan Audit Internal Maret", Kategori = KategoriLaporan.Audit, Status = StatusLaporan.Revisi, Pembuat = "Audit Team", Departemen = "Internal Audit", TanggalBuat = new DateTime(2026, 3, 5), CatatanReviewer = "Data produksi bulan Februari perlu dilengkapi.", NamaFile = "audit-maret-2026.pdf" },
            new Laporan { Id = 4, NomorLaporan = "RM-2026-004", Judul = "Laporan SDM Rekrutmen Q1", Kategori = KategoriLaporan.SDM, Status = StatusLaporan.Disetujui, Pembuat = "HR Team", Departemen = "SDM", TanggalBuat = new DateTime(2026, 3, 20), TanggalDisetujui = new DateTime(2026, 4, 1), NamaFile = "sdm-rekrut-q1.pdf" },
            new Laporan { Id = 5, NomorLaporan = "RM-2026-005", Judul = "Laporan Produksi Maret 2026", Kategori = KategoriLaporan.Produksi, Status = StatusLaporan.Diajukan, Pembuat = "Produksi Team", Departemen = "Produksi", TanggalBuat = new DateTime(2026, 4, 2), NamaFile = "produksi-maret-2026.pdf" },
            new Laporan { Id = 6, NomorLaporan = "RM-2026-006", Judul = "Laporan Lingkungan Hidup Q1", Kategori = KategoriLaporan.Lingkungan, Status = StatusLaporan.Draft, Pembuat = "HSE Team", Departemen = "HSE", TanggalBuat = new DateTime(2026, 4, 8), NamaFile = null },
            new Laporan { Id = 7, NomorLaporan = "RM-2026-007", Judul = "Laporan Keuangan Interim Feb", Kategori = KategoriLaporan.Keuangan, Status = StatusLaporan.Disetujui, Pembuat = "Finance Team", Departemen = "Finance", TanggalBuat = new DateTime(2026, 2, 15), TanggalDisetujui = new DateTime(2026, 2, 22), NamaFile = "keuangan-interim-feb.pdf" },
            new Laporan { Id = 8, NomorLaporan = "RM-2026-008", Judul = "Laporan Operasional Februari", Kategori = KategoriLaporan.Operasional, Status = StatusLaporan.Ditolak, Pembuat = "Ops Team", Departemen = "Operasional", TanggalBuat = new DateTime(2026, 3, 1), CatatanReviewer = "Format tidak sesuai standar perusahaan.", NamaFile = "ops-feb-2026.pdf" },
        };

        public IActionResult Index(string? keyword, string? filterStatus, string? filterKategori)
        {
            var data = _dummyData.AsEnumerable();

            if (!string.IsNullOrWhiteSpace(keyword))
                data = data.Where(d => d.Judul.Contains(keyword, StringComparison.OrdinalIgnoreCase) || d.NomorLaporan.Contains(keyword, StringComparison.OrdinalIgnoreCase));

            if (!string.IsNullOrWhiteSpace(filterStatus) && Enum.TryParse<StatusLaporan>(filterStatus, out var status))
                data = data.Where(d => d.Status == status);

            if (!string.IsNullOrWhiteSpace(filterKategori) && Enum.TryParse<KategoriLaporan>(filterKategori, out var kategori))
                data = data.Where(d => d.Kategori == kategori);

            var vm = new LaporanIndexViewModel
            {
                DataLaporan = data.ToList(),
                Keyword = keyword,
                FilterStatus = filterStatus,
                FilterKategori = filterKategori,
                TotalLaporan = _dummyData.Count,
                TotalDisetujui = _dummyData.Count(d => d.Status == StatusLaporan.Disetujui),
                TotalMenunggu = _dummyData.Count(d => d.Status == StatusLaporan.ReviewBerlangsung || d.Status == StatusLaporan.Diajukan),
                TotalRevisi = _dummyData.Count(d => d.Status == StatusLaporan.Revisi),
            };

            return View(vm);
        }

        public IActionResult Detail(int id)
        {
            var laporan = _dummyData.FirstOrDefault(d => d.Id == id);
            if (laporan == null) return NotFound();

            var riwayat = new List<RiwayatLaporan>
            {
                new() { Aksi = "Laporan Dibuat", Pelaku = laporan.Pembuat, Waktu = laporan.TanggalBuat, Catatan = "Laporan baru diunggah ke sistem." },
                new() { Aksi = "Diajukan untuk Review", Pelaku = laporan.Pembuat, Waktu = laporan.TanggalBuat.AddHours(2), Catatan = "Dikirim ke tim reviewer." },
            };

            if (laporan.Status == StatusLaporan.Disetujui && laporan.TanggalDisetujui.HasValue)
                riwayat.Add(new() { Aksi = "Disetujui", Pelaku = "Manager", Waktu = laporan.TanggalDisetujui.Value, Catatan = "Laporan memenuhi standar dan disetujui." });
            else if (laporan.Status == StatusLaporan.Revisi)
                riwayat.Add(new() { Aksi = "Diminta Revisi", Pelaku = "Manager", Waktu = laporan.TanggalBuat.AddDays(3), Catatan = laporan.CatatanReviewer });
            else if (laporan.Status == StatusLaporan.Ditolak)
                riwayat.Add(new() { Aksi = "Ditolak", Pelaku = "Manager", Waktu = laporan.TanggalBuat.AddDays(4), Catatan = laporan.CatatanReviewer });

            return View(new LaporanDetailViewModel { Laporan = laporan, Riwayat = riwayat });
        }

        [HttpGet]
        public IActionResult Create()
        {
            return View(new LaporanCreateViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Create(LaporanCreateViewModel vm)
        {
            if (!ModelState.IsValid)
                return View(vm);

            // Placeholder — akan dihubungkan ke database
            TempData["SuccessMessage"] = $"Laporan <strong>{vm.Judul}</strong> berhasil diunggah dan sedang menunggu review.";
            return RedirectToAction(nameof(Index));
        }
    }
}
