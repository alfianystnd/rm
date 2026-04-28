using Microsoft.AspNetCore.Mvc;
using Npgsql;
using RM.Models;

namespace RM.Controllers
{
    public class DevelopmenController : Controller
    {
        [HttpGet]
        public async Task<IActionResult> PrediksiFatik(DateTime? date, string? shift, string? depart, int take = 200)
        {
            take = Math.Clamp(take, 50, 1000);
            var targetDate = (date ?? DateTime.Today).Date;
            var vm = new FatiguePredictionViewModel
            {
                Date = targetDate,
                SelectedShift = shift ?? string.Empty,
                SelectedDepart = depart ?? string.Empty
            };
            SetWindow(vm);
            vm.FormulaText = "Sistem menggabungkan tidur hari ini (65%) dan tidur kemarin (35%), lalu menghitung durasi operator sudah terjaga dari jam bangun (`sleepend`). Jika tidur kurang dari 7 jam, sleep debt tinggi, dan waktu terjaga panjang, skor fatigue naik. Prediksi jam ngantuk dipercepat untuk shift malam dan otomatis digeser jika jatuh di jam istirahat.";

            var connString = HttpContext.RequestServices.GetRequiredService<IConfiguration>().GetConnectionString("SaveraData")
                ?? "Host=172.16.1.96;Port=5432;Database=saveradata;Username=postgres;Password=index.123;Command Timeout=30;";

            try
            {
                await using var conn = new NpgsqlConnection(connString);
                await conn.OpenAsync();
                await LoadFilterOptions(conn, vm);
                await LoadRows(conn, vm, take);
                ComputeKpis(vm);
            }
            catch (Exception ex)
            {
                vm.IsSimulation = false;
                vm.ErrorMessage = $"Gagal memuat data real: {ex.Message}";
                ComputeKpis(vm);
            }

            return View(vm);
        }

        private static async Task LoadFilterOptions(NpgsqlConnection conn, FatiguePredictionViewModel vm)
        {
            await using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT DISTINCT COALESCE(shift,'') FROM public.sleep_data_summaries ORDER BY 1";
                await using var rd = await cmd.ExecuteReaderAsync();
                while (await rd.ReadAsync())
                {
                    var v = rd.GetString(0).Trim();
                    if (!string.IsNullOrWhiteSpace(v)) vm.ShiftOptions.Add(v);
                }
            }

            await using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT DISTINCT COALESCE(depart,'') FROM public.sleep_data_summaries ORDER BY 1";
                await using var rd = await cmd.ExecuteReaderAsync();
                while (await rd.ReadAsync())
                {
                    var v = rd.GetString(0).Trim();
                    if (!string.IsNullOrWhiteSpace(v)) vm.DepartOptions.Add(v);
                }
            }
        }

        private static async Task LoadRows(NpgsqlConnection conn, FatiguePredictionViewModel vm, int take)
        {
            var shiftClass = NormalizeShiftClass(vm.SelectedShift);
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
WITH base AS (
    SELECT b.date, b.shift, b.roster, b.id_user, b.name, b.no_nik, b.depart, b.posisi,
           COALESCE(b.totalsleepduration_hour::text, b.total_period_sleep::text, '0') AS sleep_today_raw,
           COALESCE(y.totalsleepduration_hour::text, y.total_period_sleep::text, b.sleep_last_day::text, '0') AS sleep_last_day_raw,
           b.sleep_debt, b.kategori_eff_jam_tidur, b.note_upload, b.descrip,
           b.time_fingerawal, b.time_fingerakhir, b.send_time, b.sleepend,
           CASE
               WHEN lower(COALESCE(b.shift,'')) LIKE '%night%' OR lower(COALESCE(b.shift,'')) LIKE '%malam%' THEN 'night'
               WHEN lower(COALESCE(b.shift,'')) LIKE '%day%' OR lower(COALESCE(b.shift,'')) LIKE '%siang%' THEN 'day'
               ELSE ''
           END AS shift_class,
           b.date::timestamp + COALESCE(
               b.time_fingerawal::time,
               b.time_fingerakhir::time,
               b.send_time::time,
               time '07:00:00'
           ) AS op_ts
    FROM public.sleep_data_summaries b
    LEFT JOIN LATERAL (
        SELECT y.total_period_sleep, y.totalsleepduration_hour, y.send_time
        FROM public.sleep_data_summaries y
        WHERE NULLIF(TRIM(y.no_nik), '') = NULLIF(TRIM(b.no_nik), '')
          AND y.date = @yesterday_date::date
        ORDER BY y.send_time DESC NULLS LAST
        LIMIT 1
    ) y ON TRUE
)
SELECT date, shift, roster, id_user, name, no_nik, depart, posisi,
       sleep_today_raw, sleep_last_day_raw, sleep_debt, kategori_eff_jam_tidur, note_upload, descrip, time_fingerawal, sleepend
FROM base
WHERE op_ts >= @window_start
  AND op_ts <= @window_end
  AND COALESCE(kategori_eff_jam_tidur,'') <> 'Langsung dipulangkan'
  AND (
       @shift_class = '' OR shift_class = @shift_class
  )
  AND (@depart = '' OR depart = @depart)
  AND (
       (@shift_class = 'day' AND shift_class = 'day' AND op_ts::time <= time '16:00:00') OR
       (@shift_class = 'night' AND shift_class = 'night' AND (op_ts::time >= time '16:00:00' OR op_ts::time <= time '04:00:00')) OR
       (@shift_class = '' AND (
          (shift_class = 'day' AND op_ts::time <= time '16:00:00') OR
          (shift_class = 'night' AND (op_ts::time >= time '16:00:00' OR op_ts::time <= time '04:00:00'))
       ))
  )
ORDER BY op_ts ASC, id_user
LIMIT @take;";
            cmd.Parameters.AddWithValue("window_start", vm.WindowStart);
            cmd.Parameters.AddWithValue("window_end", vm.WindowEnd);
            cmd.Parameters.AddWithValue("yesterday_date", vm.Date.AddDays(-1));
            cmd.Parameters.AddWithValue("shift_class", shiftClass);
            cmd.Parameters.AddWithValue("depart", vm.SelectedDepart ?? string.Empty);
            cmd.Parameters.AddWithValue("take", take);

            await using var rd = await cmd.ExecuteReaderAsync();
            while (await rd.ReadAsync())
            {
                var row = new FatigueOperatorRowViewModel
                {
                    Date = rd.GetDateTime(0).Date,
                    Shift = rd.IsDBNull(1) ? string.Empty : rd.GetString(1),
                    Roster = rd.IsDBNull(2) ? string.Empty : rd.GetString(2),
                    IdUser = rd.IsDBNull(3) ? string.Empty : rd.GetValue(3).ToString() ?? string.Empty,
                    Name = rd.IsDBNull(4) ? string.Empty : rd.GetString(4),
                    NoNik = rd.IsDBNull(5) ? string.Empty : rd.GetString(5),
                    Depart = rd.IsDBNull(6) ? string.Empty : rd.GetString(6),
                    Posisi = rd.IsDBNull(7) ? string.Empty : rd.GetString(7),
                    SleepTodayHours = rd.IsDBNull(8) ? 0 : ParseDurationHours(rd.GetValue(8)),
                    SleepYesterdayHours = rd.IsDBNull(9) ? 0 : ParseDurationHours(rd.GetValue(9)),
                    SleepDebtHours = rd.IsDBNull(10) ? 0 : ParseDurationHours(rd.GetValue(10)),
                    KategoriEffJamTidur = rd.IsDBNull(11) ? "-" : rd.GetValue(11).ToString() ?? "-",
                    NoteUpload = rd.IsDBNull(12) ? string.Empty : rd.GetString(12),
                    Descrip = rd.IsDBNull(13) ? string.Empty : rd.GetString(13),
                    FingerStart = rd.IsDBNull(14) ? null : NormalizeFingerStart(rd.GetValue(14), rd.GetDateTime(0).Date),
                    WakeUpTime = rd.IsDBNull(15) ? null : NormalizeSleepEnd(rd.GetValue(15), rd.GetDateTime(0).Date)
                };

                PredictFatigue(row);
                vm.Rows.Add(row);
            }
        }

        private static void PredictFatigue(FatigueOperatorRowViewModel row)
        {
            var sleep2d = (0.65 * row.SleepTodayHours) + (0.35 * row.SleepYesterdayHours);
            var deficit = Math.Max(0, 7.0 - sleep2d);
            var debt = Math.Max(0, row.SleepDebtHours);
            var isNight = IsNightShift(row.Shift);
            var start = row.FingerStart ?? InferShiftStart(row.Date, row.Shift);
            var end = InferShiftEnd(start, row.Shift);
            var wake = ResolveWakeUpTime(row, start, isNight);
            row.WakeUpTime = wake;
            row.WakeHours = Math.Max(0, (DateTime.Now - wake).TotalHours);

            // Fatigue score memakai 4 faktor: tidur hari ini, tidur kemarin, debt tidur, dan durasi terjaga.
            var shiftPenaltyScore = isNight ? 12.0 : 4.0;
            var wakeLoad = row.WakeHours;
            var fatigueRaw = (deficit * 16.0) + (debt * 8.0) + (wakeLoad * 2.1) + shiftPenaltyScore;
            row.FatigueScore = Math.Clamp((int)Math.Round(fatigueRaw), 0, 100);

            var toleranceHours = isNight ? 10.0 : 12.0;
            var accelByDeficit = deficit * 1.25;
            var accelByDebt = debt * 0.65;
            var accelByWake = Math.Max(0, (wakeLoad - 6.0) * 0.22);
            var alertAfterWake = toleranceHours - (accelByDeficit + accelByDebt + accelByWake);
            alertAfterWake = Math.Clamp(alertAfterWake, 0.8, 12.5);

            var predicted = wake.AddHours(alertAfterWake);
            predicted = AdjustPredictionForRest(predicted, start, row.Shift);
            if (predicted > end.AddMinutes(-30)) predicted = end.AddMinutes(-30);
            if (predicted < start.AddMinutes(45)) predicted = start.AddMinutes(45);

            row.PredictedDrowsyTime = predicted;
            row.HoursToDrowsy = (row.PredictedDrowsyTime - DateTime.Now).TotalHours;

            row.RiskScore = row.FatigueScore;
            row.RiskLevel = row.RiskScore >= 70 ? "Tinggi" : row.RiskScore >= 45 ? "Sedang" : "Rendah";
        }

        private static void SetWindow(FatiguePredictionViewModel vm)
        {
            var dayStart = vm.Date.Date;
            var dayCutoff = vm.Date.Date.AddHours(16);
            var nightCutoff = vm.Date.Date.AddDays(1).AddHours(4);
            var selectedShift = (vm.SelectedShift ?? string.Empty).ToLowerInvariant();

            if (selectedShift == "day_shift")
            {
                vm.WindowStart = dayStart;
                vm.WindowEnd = dayCutoff;
                vm.WindowLabel = $"{vm.WindowStart:dd MMM yyyy HH:mm} - {vm.WindowEnd:dd MMM yyyy HH:mm} (Day Shift <= 16:00)";
                return;
            }

            if (selectedShift == "night_shift")
            {
                vm.WindowStart = dayCutoff;
                vm.WindowEnd = nightCutoff;
                vm.WindowLabel = $"{vm.WindowStart:dd MMM yyyy HH:mm} - {vm.WindowEnd:dd MMM yyyy HH:mm} (Night Shift <= 04:00+1)";
                return;
            }

            vm.WindowStart = dayStart;
            vm.WindowEnd = nightCutoff;
            vm.WindowLabel = $"{vm.WindowStart:dd MMM yyyy HH:mm} - {vm.WindowEnd:dd MMM yyyy HH:mm} (Day<=16:00 + Night<=04:00+1)";
        }

        private static DateTime InferShiftStart(DateTime date, string? shift)
        {
            return IsNightShift(shift)
                ? date.Date.AddHours(19)
                : date.Date.AddHours(7);
        }

        private static DateTime InferShiftEnd(DateTime shiftStart, string? shift)
        {
            return IsNightShift(shift)
                ? shiftStart.Date.AddDays(1).AddHours(5)   // 05:00 hari berikutnya
                : shiftStart.Date.AddHours(17);            // 17:00 hari berjalan
        }

        private static bool IsNightShift(string? shift)
        {
            return NormalizeShiftClass(shift) == "night";
        }

        private static DateTime AdjustPredictionForRest(DateTime predicted, DateTime shiftStart, string? shift)
        {
            if (IsNightShift(shift))
            {
                var restStart = shiftStart.Date.AddDays(1).AddHours(0);   // 00:00
                var restEnd = shiftStart.Date.AddDays(1).AddHours(1);     // 01:00
                if (predicted >= restStart && predicted <= restEnd) return restEnd.AddMinutes(15);
                return predicted;
            }

            var dayRestStart = shiftStart.Date.AddHours(12); // 12:00
            var dayRestEnd = shiftStart.Date.AddHours(13);   // 13:00
            if (predicted >= dayRestStart && predicted <= dayRestEnd) return dayRestEnd.AddMinutes(15);
            return predicted;
        }

        private static string NormalizeShiftClass(string? shift)
        {
            var v = (shift ?? string.Empty).Trim().ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(v)) return string.Empty;
            if (v.Contains("night") || v.Contains("malam")) return "night";
            if (v.Contains("day") || v.Contains("siang")) return "day";
            return string.Empty;
        }

        private static double ParseDurationHours(object raw)
        {
            if (raw is null || raw == DBNull.Value) return 0;
            if (raw is TimeSpan ts) return Math.Max(0, ts.TotalHours);
            if (raw is short s) return s;
            if (raw is int i) return i;
            if (raw is long l) return l;
            if (raw is float f) return f;
            if (raw is double d) return d;
            if (raw is decimal m) return (double)m;

            var text = raw.ToString()?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(text)) return 0;

            text = text.Replace("jam", "", StringComparison.OrdinalIgnoreCase)
                       .Replace("hours", "", StringComparison.OrdinalIgnoreCase)
                       .Trim();

            if (TimeSpan.TryParse(text, out var parsedTs))
                return Math.Max(0, parsedTs.TotalHours);

            if (double.TryParse(text, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var inv))
                return Math.Max(0, inv);

            text = text.Replace(",", ".");
            if (double.TryParse(text, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var comma))
                return Math.Max(0, comma);

            return 0;
        }

        private static DateTime? NormalizeFingerStart(object? rawValue, DateTime baseDate)
        {
            if (rawValue is null || rawValue == DBNull.Value) return null;
            if (rawValue is DateTime dt) return dt;
            if (rawValue is TimeSpan ts) return baseDate.Date + ts;
            if (rawValue is DateTimeOffset dto) return dto.LocalDateTime;

            var text = rawValue.ToString();
            if (string.IsNullOrWhiteSpace(text)) return null;
            if (DateTime.TryParse(text, out var parsedDt)) return parsedDt;
            if (TimeSpan.TryParse(text, out var parsedTs)) return baseDate.Date + parsedTs;
            return null;
        }

        private static DateTime? NormalizeSleepEnd(object? rawValue, DateTime baseDate)
        {
            if (rawValue is null || rawValue == DBNull.Value) return null;
            if (rawValue is DateTime dt) return dt;
            if (rawValue is TimeSpan ts) return baseDate.Date + ts;
            if (rawValue is DateTimeOffset dto) return dto.LocalDateTime;

            var text = rawValue.ToString();
            if (string.IsNullOrWhiteSpace(text)) return null;
            if (DateTime.TryParse(text, out var parsedDt)) return parsedDt;
            if (TimeSpan.TryParse(text, out var parsedTs)) return baseDate.Date + parsedTs;
            return null;
        }

        private static DateTime ResolveWakeUpTime(FatigueOperatorRowViewModel row, DateTime shiftStart, bool isNight)
        {
            if (row.WakeUpTime.HasValue)
            {
                row.WakeSource = "sleepend";
                return row.WakeUpTime.Value;
            }

            if (row.FingerStart.HasValue)
            {
                row.WakeSource = "time_fingerawal";
                return row.FingerStart.Value;
            }

            row.IsManualWake = true;
            row.WakeSource = "estimasi";
            return isNight ? shiftStart.AddHours(-2.0) : shiftStart.AddHours(-1.5);
        }

        private static void ComputeKpis(FatiguePredictionViewModel vm)
        {
            vm.TotalOperator = vm.Rows.Count;
            vm.HighRiskCount = vm.Rows.Count(x => x.RiskLevel == "Tinggi");
            vm.MediumRiskCount = vm.Rows.Count(x => x.RiskLevel == "Sedang");
            vm.LowRiskCount = vm.Rows.Count(x => x.RiskLevel == "Rendah");
            vm.DrowsyNext2Hours = vm.Rows.Count(x => x.HoursToDrowsy >= 0 && x.HoursToDrowsy <= 2);
            vm.DrowsyNext4Hours = vm.Rows.Count(x => x.HoursToDrowsy >= 0 && x.HoursToDrowsy <= 4);
            vm.DrowsyNext1Hour = vm.Rows.Count(x => x.HoursToDrowsy >= 0 && x.HoursToDrowsy <= 1);
            vm.AvgSleepToday = vm.Rows.Count == 0 ? 0 : vm.Rows.Average(x => x.SleepTodayHours);
            vm.AvgSleepYesterday = vm.Rows.Count == 0 ? 0 : vm.Rows.Average(x => x.SleepYesterdayHours);
            vm.AvgSleepDebt = vm.Rows.Count == 0 ? 0 : vm.Rows.Average(x => x.SleepDebtHours);
            vm.AvgHoursToDrowsy = vm.Rows.Any(x => x.HoursToDrowsy >= 0) ? vm.Rows.Where(x => x.HoursToDrowsy >= 0).Average(x => x.HoursToDrowsy) : 0;

            var upcoming = vm.Rows
                .Where(x => x.HoursToDrowsy >= 0)
                .OrderByDescending(x => IsNightShift(x.Shift))
                .ThenBy(x => x.HoursToDrowsy)
                .ToList();

            vm.NextWatchlist = upcoming.Any()
                ? upcoming.Take(10).ToList()
                : vm.Rows
                    .OrderByDescending(x => IsNightShift(x.Shift))
                    .ThenBy(x => Math.Abs(x.HoursToDrowsy))
                    .Take(10)
                    .ToList();

            var nearest = upcoming.Any()
                ? upcoming.FirstOrDefault()
                : vm.Rows
                    .OrderByDescending(x => IsNightShift(x.Shift))
                    .ThenBy(x => Math.Abs(x.HoursToDrowsy))
                    .FirstOrDefault();
            if (nearest is not null)
            {
                vm.NearestDrowsyOperator = $"{nearest.Name} || {nearest.KategoriEffJamTidur}";
                vm.NearestDrowsyLabel = $"{nearest.PredictedDrowsyTime:dd MMM yyyy HH:mm} (T-{nearest.HoursToDrowsy:N1} jam)";
            }

            vm.AccuracyText = "Akurasi persen belum bisa dihitung valid karena belum ada label ground truth waktu ngantuk aktual per operator. Setelah ada label observasi lapangan, metrik utama: MAE (jam) dan Recall operator high-risk.";
        }

        private static void LoadSimulation(FatiguePredictionViewModel vm)
        {
            var now = DateTime.Now;
            SetWindow(vm);
            vm.Rows = new List<FatigueOperatorRowViewModel>
            {
                new() { Date = vm.Date, Shift = "day_shift", Name = "Operator A", IdUser = "1001", Depart = "MINING OPERATION", SleepTodayHours = 4.8, SleepYesterdayHours = 5.6, SleepDebtHours = 2.2, FingerStart = now.AddHours(-7) },
                new() { Date = vm.Date, Shift = "day_shift", Name = "Operator B", IdUser = "1002", Depart = "MINING OPERATION", SleepTodayHours = 6.1, SleepYesterdayHours = 6.2, SleepDebtHours = 0.8, FingerStart = now.AddHours(-6) },
                new() { Date = vm.Date, Shift = "night_shift", Name = "Operator C", IdUser = "1003", Depart = "GA TRANSPORT", SleepTodayHours = 5.0, SleepYesterdayHours = 4.9, SleepDebtHours = 2.8, FingerStart = now.AddHours(-5) },
                new() { Date = vm.Date, Shift = "night_shift", Name = "Operator D", IdUser = "1004", Depart = "WORKSHOP", SleepTodayHours = 7.1, SleepYesterdayHours = 6.7, SleepDebtHours = 0.3, FingerStart = now.AddHours(-4) }
            };

            foreach (var row in vm.Rows) PredictFatigue(row);
        }
    }
}
