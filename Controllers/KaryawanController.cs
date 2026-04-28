using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using RM.Models;
using System.Globalization;

namespace RM.Controllers
{
    public class KaryawanController : Controller
    {
        private readonly IConfiguration _configuration;

        public KaryawanController(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        [HttpGet]
        public async Task<IActionResult> OnedbEvolution(DateTime? startDate, DateTime? endDate)
        {
            var today = DateTime.Today;
            var firstDay = new DateTime(today.Year, today.Month, 1);

            startDate ??= firstDay;
            endDate ??= today;
            if (endDate < startDate) (startDate, endDate) = (endDate, startDate);

            var vm = new OnedbEvolutionViewModel
            {
                StartDate = startDate.Value,
                EndDate = endDate.Value
            };

            var connString = _configuration.GetConnectionString("OneDbMitra")
                ?? "Server=172.16.1.93;Database=ONE_DB_MITRA;User Id=sa;Password=technical.indexim.123;TrustServerCertificate=True;Encrypt=False;";

            try
            {
                await using var conn = new SqlConnection(connString);
                await conn.OpenAsync();

                await LoadTotalSnapshot(conn, vm);
                await LoadRangeSummary(conn, vm);
                await LoadTrend(conn, vm);
                await LoadDailyRows(conn, vm);
                await LoadCompanyMovement30d(conn, vm);
            }
            catch (Exception ex)
            {
                vm.IsSimulation = true;
                vm.ErrorMessage = $"Koneksi ONE_DB_MITRA gagal, menampilkan simulasi. Detail: {ex.Message}";
                LoadSimulation(vm);
            }

            return View(vm);
        }

        private static async Task LoadTotalSnapshot(SqlConnection conn, OnedbEvolutionViewModel vm)
        {
            await using var cmd = new SqlCommand("SELECT TOP 1 * FROM dbo.vw_m_summary_total", conn);
            await using var rd = await cmd.ExecuteReaderAsync();
            if (await rd.ReadAsync())
            {
                vm.TotalKaryawanAktif = rd["total_karyawan_aktif"] as int? ?? Convert.ToInt32(rd["total_karyawan_aktif"]);
                vm.TotalKaryawanNonaktif = rd["total_karyawan_nonaktif"] as int? ?? Convert.ToInt32(rd["total_karyawan_nonaktif"]);
                vm.TotalPerusahaanAktif = rd["total_perusahaan_aktif"] as int? ?? Convert.ToInt32(rd["total_perusahaan_aktif"]);
                vm.TotalPerusahaanNonaktif = rd["total_perusahaan_nonaktif"] as int? ?? Convert.ToInt32(rd["total_perusahaan_nonaktif"]);
                vm.ReaktivasiApproved30d = rd["reaktivasi_approved_30d"] as int? ?? Convert.ToInt32(rd["reaktivasi_approved_30d"]);
                vm.ReaktivasiPending30d = rd["reaktivasi_pending_30d"] as int? ?? Convert.ToInt32(rd["reaktivasi_pending_30d"]);
            }
        }

        private static async Task LoadRangeSummary(SqlConnection conn, OnedbEvolutionViewModel vm)
        {
            const string sql = @"
SELECT
    ISNULL(SUM(karyawan_masuk),0) AS sum_masuk,
    ISNULL(SUM(karyawan_keluar),0) AS sum_keluar,
    ISNULL(SUM(perusahaan_baru),0) AS sum_perusahaan_baru,
    ISNULL(SUM(reaktivasi_approved),0) AS sum_reaktivasi,
    COUNT(*) AS active_days,
    SUM(CASE WHEN (ISNULL(karyawan_masuk,0)-ISNULL(karyawan_keluar,0)) > 0 THEN 1 ELSE 0 END) AS netto_pos_days,
    SUM(CASE WHEN (ISNULL(karyawan_masuk,0)-ISNULL(karyawan_keluar,0)) < 0 THEN 1 ELSE 0 END) AS netto_neg_days
FROM dbo.vw_m_summary
WHERE tanggal >= @startDate AND tanggal <= @endDate;";

            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@startDate", vm.StartDate.Date);
            cmd.Parameters.AddWithValue("@endDate", vm.EndDate.Date);
            await using (var rd = await cmd.ExecuteReaderAsync())
            {
                if (await rd.ReadAsync())
                {
                    vm.SumKaryawanMasuk = Convert.ToInt32(rd["sum_masuk"]);
                    vm.SumKaryawanKeluar = Convert.ToInt32(rd["sum_keluar"]);
                    vm.SumPerusahaanBaru = Convert.ToInt32(rd["sum_perusahaan_baru"]);
                    vm.SumReaktivasiApproved = Convert.ToInt32(rd["sum_reaktivasi"]);
                    vm.ActiveDays = Convert.ToInt32(rd["active_days"]);
                    vm.NettoPositiveDays = Convert.ToInt32(rd["netto_pos_days"]);
                    vm.NettoNegativeDays = Convert.ToInt32(rd["netto_neg_days"]);
                    vm.SumNetto = vm.SumKaryawanMasuk - vm.SumKaryawanKeluar;
                }
            }

            vm.AvgNettoPerDay = vm.ActiveDays > 0 ? Math.Round(vm.SumNetto / (double)vm.ActiveDays, 1) : 0;
            var flow = vm.SumKaryawanMasuk + vm.SumKaryawanKeluar;
            vm.TurnoverPressureRate = flow > 0 ? Math.Round(vm.SumKaryawanKeluar * 100d / flow, 1) : 0;

            const string headSql = @"
SELECT
    ISNULL(MAX(total_aktif),0) AS max_hc,
    ISNULL(MIN(total_aktif),0) AS min_hc
FROM dbo.vw_m_summary_headcount_daily
WHERE tanggal >= @startDate AND tanggal <= @endDate;";

            await using var headCmd = new SqlCommand(headSql, conn);
            headCmd.Parameters.AddWithValue("@startDate", vm.StartDate.Date);
            headCmd.Parameters.AddWithValue("@endDate", vm.EndDate.Date);
            await using var hrd = await headCmd.ExecuteReaderAsync();
            if (await hrd.ReadAsync())
            {
                vm.HeadcountHighest = Convert.ToInt32(hrd["max_hc"]);
                vm.HeadcountLowest = Convert.ToInt32(hrd["min_hc"]);
            }
        }

        private static async Task LoadTrend(SqlConnection conn, OnedbEvolutionViewModel vm)
        {
            const string sql = @"
SELECT 
    k.tanggal,
    ISNULL(k.karyawan_masuk,0) AS karyawan_masuk,
    ISNULL(k.karyawan_keluar,0) AS karyawan_keluar,
    ISNULL(k.netto,0) AS netto,
    ISNULL(h.total_aktif,0) AS total_aktif
FROM dbo.vw_m_summary_karyawan k
LEFT JOIN dbo.vw_m_summary_headcount_daily h ON h.tanggal = k.tanggal
WHERE k.tanggal >= @startDate AND k.tanggal <= @endDate
ORDER BY k.tanggal;";

            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@startDate", vm.StartDate.Date);
            cmd.Parameters.AddWithValue("@endDate", vm.EndDate.Date);
            DateTime? lastTrendDate = null;
            await using var rd = await cmd.ExecuteReaderAsync();
            while (await rd.ReadAsync())
            {
                var tanggal = Convert.ToDateTime(rd["tanggal"]);
                lastTrendDate = tanggal;
                vm.TrendLabels.Add(tanggal.ToString("dd MMM", CultureInfo.InvariantCulture));
                vm.TrendMasuk.Add(Convert.ToInt32(rd["karyawan_masuk"]));
                vm.TrendKeluar.Add(Convert.ToInt32(rd["karyawan_keluar"]));
                vm.TrendNetto.Add(Convert.ToInt32(rd["netto"]));
                vm.TrendHeadcount.Add(Convert.ToInt32(rd["total_aktif"]));
            }

            if (vm.TrendHeadcount.Count > 0)
            {
                vm.HeadcountLatest = vm.TrendHeadcount[^1];
                vm.HeadcountLatestDate = lastTrendDate;
            }
            vm.ActiveVsHeadcountGap = vm.TotalKaryawanAktif - vm.HeadcountLatest;
        }

        private static async Task LoadDailyRows(SqlConnection conn, OnedbEvolutionViewModel vm)
        {
            const string sql = @"
SELECT TOP 100
    s.tanggal,
    ISNULL(s.karyawan_masuk,0) AS karyawan_masuk,
    ISNULL(s.karyawan_keluar,0) AS karyawan_keluar,
    ISNULL(s.perusahaan_baru,0) AS perusahaan_baru,
    ISNULL(s.reaktivasi_approved,0) AS reaktivasi_approved,
    ISNULL(h.total_aktif,0) AS total_aktif
FROM dbo.vw_m_summary s
LEFT JOIN dbo.vw_m_summary_headcount_daily h ON h.tanggal = s.tanggal
WHERE s.tanggal >= @startDate AND s.tanggal <= @endDate
ORDER BY s.tanggal DESC;";

            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@startDate", vm.StartDate.Date);
            cmd.Parameters.AddWithValue("@endDate", vm.EndDate.Date);
            await using var rd = await cmd.ExecuteReaderAsync();
            while (await rd.ReadAsync())
            {
                var masuk = Convert.ToInt32(rd["karyawan_masuk"]);
                var keluar = Convert.ToInt32(rd["karyawan_keluar"]);
                vm.DailyRows.Add(new OnedbDailyRowViewModel
                {
                    Tanggal = Convert.ToDateTime(rd["tanggal"]),
                    KaryawanMasuk = masuk,
                    KaryawanKeluar = keluar,
                    Netto = masuk - keluar,
                    PerusahaanBaru = Convert.ToInt32(rd["perusahaan_baru"]),
                    ReaktivasiApproved = Convert.ToInt32(rd["reaktivasi_approved"]),
                    TotalAktif = Convert.ToInt32(rd["total_aktif"])
                });
            }
        }

        private static void LoadSimulation(OnedbEvolutionViewModel vm)
        {
            vm.TotalKaryawanAktif = 16200;
            vm.TotalKaryawanNonaktif = 9051;
            vm.TotalPerusahaanAktif = 184;
            vm.TotalPerusahaanNonaktif = 74;
            vm.ReaktivasiApproved30d = 84;
            vm.ReaktivasiPending30d = 8;

            vm.SumKaryawanMasuk = 141;
            vm.SumKaryawanKeluar = 368;
            vm.SumNetto = -227;
            vm.SumPerusahaanBaru = 2;
            vm.SumReaktivasiApproved = 46;
            vm.ActiveDays = 7;

            vm.HeadcountLatest = 15872;
            vm.HeadcountHighest = 16075;
            vm.HeadcountLowest = 15870;
            vm.HeadcountLatestDate = vm.EndDate;
            vm.ActiveVsHeadcountGap = vm.TotalKaryawanAktif - vm.HeadcountLatest;

            vm.TrendLabels.AddRange(new[] { "06 Apr", "07 Apr", "08 Apr", "09 Apr", "10 Apr", "11 Apr", "12 Apr" });
            vm.TrendMasuk.AddRange(new[] { 18, 52, 16, 10, 24, 18, 3 });
            vm.TrendKeluar.AddRange(new[] { 8, 23, 99, 56, 93, 86, 3 });
            vm.TrendNetto.AddRange(new[] { 10, 29, -83, -46, -69, -68, 0 });
            vm.TrendHeadcount.AddRange(new[] { 16044, 16075, 16018, 15977, 15915, 15870, 15872 });

            for (int i = 0; i < vm.TrendLabels.Count; i++)
            {
                vm.DailyRows.Add(new OnedbDailyRowViewModel
                {
                    Tanggal = vm.StartDate.AddDays(i),
                    KaryawanMasuk = vm.TrendMasuk[i],
                    KaryawanKeluar = vm.TrendKeluar[i],
                    Netto = vm.TrendNetto[i],
                    PerusahaanBaru = i == 4 ? 2 : 0,
                    ReaktivasiApproved = i == 1 ? 10 : 1,
                    TotalAktif = vm.TrendHeadcount[i]
                });
            }
            vm.DailyRows = vm.DailyRows.OrderByDescending(x => x.Tanggal).ToList();

            vm.CompanyMovementRows.AddRange(new[]
            {
                new CompanyMovementRowViewModel { PerusahaanId = 4, NamaPerusahaan = "PT KALIMANTAN PRIMA PERSADA", KaryawanMasuk = 48, KaryawanKeluar = 216, PergerakanBersih = -168 },
                new CompanyMovementRowViewModel { PerusahaanId = 341, NamaPerusahaan = "PT NAWAKARA PERKASA NUSANTARA", KaryawanMasuk = 166, KaryawanKeluar = 1, PergerakanBersih = 165 },
                new CompanyMovementRowViewModel { PerusahaanId = 107, NamaPerusahaan = "PT UNITED TRACTORS TBK", KaryawanMasuk = 1, KaryawanKeluar = 79, PergerakanBersih = -78 },
                new CompanyMovementRowViewModel { PerusahaanId = 88, NamaPerusahaan = "PT BERLIAN DUTA ENERGI", KaryawanMasuk = 1, KaryawanKeluar = 37, PergerakanBersih = -36 },
                new CompanyMovementRowViewModel { PerusahaanId = 51, NamaPerusahaan = "PT JAKARTA PRIMA CRANES", KaryawanMasuk = 34, KaryawanKeluar = 5, PergerakanBersih = 29 }
            });
            foreach (var x in vm.CompanyMovementRows.Take(10))
            {
                vm.CompanyMovementLabels.Add(x.NamaPerusahaan);
                vm.CompanyMovementMasuk.Add(x.KaryawanMasuk);
                vm.CompanyMovementKeluar.Add(x.KaryawanKeluar);
                vm.CompanyMovementNetto.Add(x.PergerakanBersih);
            }
        }

        private static async Task LoadCompanyMovement30d(SqlConnection conn, OnedbEvolutionViewModel vm)
        {
            const string sql = @"
SELECT TOP 15 perusahaan_id, nama_perusahaan, karyawan_masuk, karyawan_keluar, pergerakan_bersih
FROM dbo.vw_m_summary_company_movement_30d
ORDER BY ABS(pergerakan_bersih) DESC, karyawan_masuk DESC;";

            await using var cmd = new SqlCommand(sql, conn);
            await using var rd = await cmd.ExecuteReaderAsync();
            while (await rd.ReadAsync())
            {
                var row = new CompanyMovementRowViewModel
                {
                    PerusahaanId = Convert.ToInt32(rd["perusahaan_id"]),
                    NamaPerusahaan = Convert.ToString(rd["nama_perusahaan"]) ?? "-",
                    KaryawanMasuk = Convert.ToInt32(rd["karyawan_masuk"]),
                    KaryawanKeluar = Convert.ToInt32(rd["karyawan_keluar"]),
                    PergerakanBersih = Convert.ToInt32(rd["pergerakan_bersih"])
                };
                vm.CompanyMovementRows.Add(row);
            }

            foreach (var x in vm.CompanyMovementRows.Take(10))
            {
                vm.CompanyMovementLabels.Add(x.NamaPerusahaan);
                vm.CompanyMovementMasuk.Add(x.KaryawanMasuk);
                vm.CompanyMovementKeluar.Add(x.KaryawanKeluar);
                vm.CompanyMovementNetto.Add(x.PergerakanBersih);
            }
        }
    }
}
