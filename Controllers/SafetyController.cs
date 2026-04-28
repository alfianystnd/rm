using Microsoft.AspNetCore.Mvc;
using Npgsql;
using NpgsqlTypes;
using RM.Models;
using System.Globalization;
using System.Text.Json;

namespace RM.Controllers
{
    public class SafetyController : Controller
    {
        private readonly IConfiguration _configuration;

        public SafetyController(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        [HttpGet]
        public async Task<IActionResult> Savera(DateTime? startDate, DateTime? endDate, string? shift, string? depart)
        {
            var today = DateTime.Today;
            var firstDay = new DateTime(today.Year, today.Month, 1);
            var lastDay = firstDay.AddMonths(1).AddDays(-1);

            startDate ??= firstDay;
            endDate ??= lastDay;

            if (endDate < startDate)
            {
                (startDate, endDate) = (endDate, startDate);
            }

            var vm = new SaveraAnalyticsViewModel
            {
                StartDate = startDate.Value,
                EndDate = endDate.Value,
                Shift = shift,
                Depart = depart
            };

            var connString = _configuration.GetConnectionString("SaveraData")
                ?? "Host=172.16.1.96;Port=5432;Database=saveradata;Username=postgres;Password=index.123;Command Timeout=30;";

            try
            {
                await using var conn = new NpgsqlConnection(connString);
                await conn.OpenAsync();

                await LoadFilters(conn, vm);
                await LoadKpis(conn, vm);
                await LoadTrend(conn, vm);
                await LoadShiftDistribution(conn, vm);
                await LoadCategoryDistribution(conn, vm);
                await LoadDepartTop(conn, vm);
                await LoadSleepDurationCategory(conn, vm);
                await LoadNotAllowedByShift(conn, vm);
                await LoadDescripBreakdown(conn, vm);
                await LoadShiftStats(conn, vm);
                await LoadLatestRows(conn, vm);
            }
            catch (Exception ex)
            {
                vm.IsSimulation = true;
                vm.ErrorMessage = $"Koneksi Savera gagal, menampilkan data simulasi. Detail: {ex.Message}";
                LoadSimulation(vm);
            }

            return View(vm);
        }

        [HttpGet]
        public async Task<IActionResult> LenzguardMap()
        {
            var vm = new LenzguardMapViewModel();
            var connString = _configuration.GetConnectionString("DbGeneral")
                ?? "Host=172.16.1.96;Port=5432;Database=DB_GENERAL;Username=postgres;Password=index.123;Command Timeout=30;";

            try
            {
                await using var conn = new NpgsqlConnection(connString);
                await conn.OpenAsync();
                await using var cmd = conn.CreateCommand();
                cmd.CommandText = @"
SELECT DISTINCT ON (COALESCE(unit_id,''))
    COALESCE(unit_id,'') AS unit_id,
    COALESCE(unit_number,'') AS unit_number,
    COALESCE(unit_type,'') AS unit_type
FROM public.tbl_m_unggul_unit
WHERE COALESCE(unit_id,'') <> ''
ORDER BY COALESCE(unit_id,''), created_at DESC;";

                await using var rd = await cmd.ExecuteReaderAsync();
                while (await rd.ReadAsync())
                {
                    vm.UnitOptions.Add(new LenzguardUnitOptionViewModel
                    {
                        UnitId = rd.GetString(0),
                        UnitNumber = rd.GetString(1),
                        UnitType = rd.GetString(2)
                    });
                }
            }
            catch (Exception ex)
            {
                vm.ErrorMessage = $"Gagal memuat daftar unit: {ex.Message}";
            }

            return View(vm);
        }

        [HttpGet]
        public async Task<IActionResult> LenzguardUnitTracks(string[] unitIds, int historyHours = 24, bool includeApi = true)
        {
            var result = new LenzguardMapResponseViewModel();
            var ids = (unitIds ?? Array.Empty<string>())
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(50)
                .ToArray();

            if (ids.Length == 0)
            {
                result.ErrorMessage = "Pilih minimal 1 unit.";
                return Json(result);
            }

            historyHours = Math.Clamp(historyHours, 1, 168);

            var connString = _configuration.GetConnectionString("DbGeneral")
                ?? "Host=172.16.1.96;Port=5432;Database=DB_GENERAL;Username=postgres;Password=index.123;Command Timeout=30;";

            try
            {
                await using var conn = new NpgsqlConnection(connString);
                await conn.OpenAsync();

                var map = ids.ToDictionary(
                    id => id,
                    id => new LenzguardUnitTrackViewModel { UnitId = id },
                    StringComparer.OrdinalIgnoreCase);

                await using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = @"
SELECT COALESCE(unit_id,'') AS unit_id, COALESCE(unit_number,'') AS unit_number, COALESCE(unit_type,'') AS unit_type,
       mlat, mlng, created_at
FROM public.tbl_m_unggul_unit
WHERE unit_id = ANY(@ids)
ORDER BY created_at DESC;";
                    cmd.Parameters.Add("@ids", NpgsqlDbType.Array | NpgsqlDbType.Text).Value = ids;
                    await using var rd = await cmd.ExecuteReaderAsync();
                    while (await rd.ReadAsync())
                    {
                        var uid = rd.GetString(0);
                        if (!map.TryGetValue(uid, out var unit)) continue;
                        if (string.IsNullOrWhiteSpace(unit.UnitNumber)) unit.UnitNumber = rd.GetString(1);
                        if (string.IsNullOrWhiteSpace(unit.UnitType)) unit.UnitType = rd.GetString(2);
                        if (unit.LatestLat is null || unit.LatestLng is null)
                        {
                            unit.LatestLat = ParseDouble(rd.GetValue(3));
                            unit.LatestLng = ParseDouble(rd.GetValue(4));
                            unit.LatestTime = rd.IsDBNull(5) ? null : rd.GetFieldValue<DateTime?>(5);
                        }
                    }
                }

                await using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = @"
SELECT COALESCE(unit_id,'') AS unit_id, mlat, mlng, speed, gps_time, created_at
FROM public.tbl_m_unggul_unit_log
WHERE unit_id = ANY(@ids)
  AND COALESCE(gps_time, created_at) >= (NOW() - make_interval(hours => @history_hours))
ORDER BY unit_id, COALESCE(gps_time, created_at);";
                    cmd.Parameters.Add("@ids", NpgsqlDbType.Array | NpgsqlDbType.Text).Value = ids;
                    cmd.Parameters.AddWithValue("@history_hours", historyHours);
                    await using var rd = await cmd.ExecuteReaderAsync();
                    while (await rd.ReadAsync())
                    {
                        var uid = rd.GetString(0);
                        if (!map.TryGetValue(uid, out var unit)) continue;

                        var point = new LenzguardTrackPointViewModel
                        {
                            Lat = ParseDouble(rd.GetValue(1)),
                            Lng = ParseDouble(rd.GetValue(2)),
                            Speed = ParseDouble(rd.GetValue(3)),
                            Time = rd.IsDBNull(4) ? (rd.IsDBNull(5) ? null : rd.GetFieldValue<DateTime?>(5)) : rd.GetFieldValue<DateTime?>(4)
                        };

                        if (point.Lat is not null && point.Lng is not null)
                        {
                            unit.History.Add(point);
                            unit.LatestLat = point.Lat;
                            unit.LatestLng = point.Lng;
                            unit.LatestTime = point.Time;
                        }
                    }
                }

                result.Units = map.Values.ToList();

                if (includeApi)
                {
                    await LoadApiStatus(result.Units);
                }
            }
            catch (Exception ex)
            {
                result.ErrorMessage = $"Gagal memuat histori unit: {ex.Message}";
            }

            return Json(result);
        }

        private async Task LoadApiStatus(List<LenzguardUnitTrackViewModel> units)
        {
            var baseUrl = _configuration["LenzguardApi:BaseUrl"] ?? "http://103.245.39.218:8080/StandardApiAction_getDeviceStatus.action";
            var session = _configuration["LenzguardApi:JSession"] ?? "7725f0b6e9404a5d86bb6ccab539db9e";

            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };

            foreach (var unit in units)
            {
                if (string.IsNullOrWhiteSpace(unit.UnitId)) continue;
                try
                {
                    var url = $"{baseUrl}?jsession={Uri.EscapeDataString(session)}&devIdno={Uri.EscapeDataString(unit.UnitId)}";
                    var response = await http.GetStringAsync(url);
                    using var doc = JsonDocument.Parse(response);
                    if (!doc.RootElement.TryGetProperty("status", out var statusArr) || statusArr.ValueKind != JsonValueKind.Array || statusArr.GetArrayLength() == 0) continue;
                    var st = statusArr[0];

                    var latM = ParseJsonDouble(st, "mlat");
                    var lngM = ParseJsonDouble(st, "mlng");
                    var latRaw = ParseJsonDouble(st, "lat");
                    var lngRaw = ParseJsonDouble(st, "lng");

                    var lat = NormalizeLat(latM) ?? NormalizeLat(latRaw);
                    var lng = NormalizeLng(lngM) ?? NormalizeLng(lngRaw);

                    var api = new LenzguardApiStatusViewModel
                    {
                        RawId = st.TryGetProperty("id", out var idEl) ? idEl.GetString() ?? string.Empty : string.Empty,
                        Lat = lat,
                        Lng = lng,
                        Speed = ParseJsonDouble(st, "sp"),
                        GpsTime = ParseJsonDate(st, "gt")
                    };
                    unit.ApiStatus = api;

                    if (api.Lat is not null && api.Lng is not null)
                    {
                        unit.LatestLat = api.Lat;
                        unit.LatestLng = api.Lng;
                        unit.LatestTime = api.GpsTime ?? unit.LatestTime;
                    }
                }
                catch
                {
                    // Ignore per-unit API failures to keep map responsive.
                }
            }
        }

        private static double? ParseJsonDouble(JsonElement obj, string prop)
        {
            if (!obj.TryGetProperty(prop, out var el)) return null;
            return el.ValueKind switch
            {
                JsonValueKind.Number => el.GetDouble(),
                JsonValueKind.String when double.TryParse(el.GetString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var d) => d,
                _ => null
            };
        }

        private static DateTime? ParseJsonDate(JsonElement obj, string prop)
        {
            if (!obj.TryGetProperty(prop, out var el) || el.ValueKind != JsonValueKind.String) return null;
            var text = el.GetString();
            if (string.IsNullOrWhiteSpace(text)) return null;
            if (DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var dt)) return dt;
            return null;
        }

        private static double? ParseDouble(object value)
        {
            if (value == DBNull.Value || value is null) return null;
            return value switch
            {
                double d => d,
                float f => f,
                decimal m => (double)m,
                int i => i,
                long l => l,
                string s when double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var dv) => dv,
                string s when double.TryParse(s.Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out var dv2) => dv2,
                _ => null
            };
        }

        private static double? NormalizeLat(double? value)
        {
            if (value is null) return null;
            var v = value.Value;
            if (Math.Abs(v) > 90 && Math.Abs(v) <= 90000000) v /= 1000000d;
            if (Math.Abs(v) > 90) return null;
            return v;
        }

        private static double? NormalizeLng(double? value)
        {
            if (value is null) return null;
            var v = value.Value;
            if (Math.Abs(v) > 180 && Math.Abs(v) <= 180000000) v /= 1000000d;
            if (Math.Abs(v) > 180) return null;
            return v;
        }

        private static string BuildWhere(SaveraAnalyticsViewModel vm, NpgsqlCommand cmd)
        {
            var where = new List<string>
            {
                "\"date\"::date >= @startDate",
                "\"date\"::date <= @endDate"
            };

            cmd.Parameters.AddWithValue("@startDate", vm.StartDate.Date);
            cmd.Parameters.AddWithValue("@endDate", vm.EndDate.Date);

            if (!string.IsNullOrWhiteSpace(vm.Shift))
            {
                where.Add("COALESCE(shift,'') = @shift");
                cmd.Parameters.AddWithValue("@shift", vm.Shift.Trim());
            }

            if (!string.IsNullOrWhiteSpace(vm.Depart))
            {
                where.Add("COALESCE(depart,'') = @depart");
                cmd.Parameters.AddWithValue("@depart", vm.Depart.Trim());
            }

            return string.Join(" AND ", where);
        }

        private static async Task LoadFilters(NpgsqlConnection conn, SaveraAnalyticsViewModel vm)
        {
            await using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT DISTINCT COALESCE(shift,'') FROM public.sleep_data_summaries ORDER BY 1";
                await using var rd = await cmd.ExecuteReaderAsync();
                while (await rd.ReadAsync())
                {
                    var v = rd.IsDBNull(0) ? string.Empty : rd.GetString(0);
                    if (!string.IsNullOrWhiteSpace(v)) vm.ShiftOptions.Add(v);
                }
            }

            await using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT DISTINCT COALESCE(depart,'') FROM public.sleep_data_summaries ORDER BY 1";
                await using var rd = await cmd.ExecuteReaderAsync();
                while (await rd.ReadAsync())
                {
                    var v = rd.IsDBNull(0) ? string.Empty : rd.GetString(0);
                    if (!string.IsNullOrWhiteSpace(v)) vm.DepartOptions.Add(v);
                }
            }
        }

        private static async Task LoadKpis(NpgsqlConnection conn, SaveraAnalyticsViewModel vm)
        {
            await using var cmd = conn.CreateCommand();
            var where = BuildWhere(vm, cmd);
            cmd.CommandText = $@"
                SELECT
                    COUNT(*) AS total_rows,
                    COUNT(DISTINCT ""date""::date) AS total_days,
                    COUNT(DISTINCT COALESCE(depart,'')) AS total_depart,
                    COUNT(DISTINCT COALESCE(shift,'')) AS total_shift,
                    SUM(CASE WHEN LOWER(COALESCE(sleep_category,'')) LIKE '%kurang%' THEN 1 ELSE 0 END) AS low_sleep_count,
                    SUM(CASE WHEN LOWER(COALESCE(sleep_category,'')) LIKE '%baik%' OR LOWER(COALESCE(sleep_category,'')) LIKE '%cukup%' THEN 1 ELSE 0 END) AS normal_sleep_count,
                    SUM(CASE WHEN
                        LOWER(COALESCE(sleep_category,'')) LIKE '%tidak boleh bekerja%'
                        OR LOWER(COALESCE(note,'')) LIKE '%tidak boleh bekerja%'
                        OR LOWER(COALESCE(descrip,'')) LIKE '%tidak boleh bekerja%'
                    THEN 1 ELSE 0 END) AS not_allowed_count,
                    SUM(CASE WHEN
                        LOWER(COALESCE(sleep_category,'')) LIKE '%anomali%'
                        OR LOWER(COALESCE(note,'')) LIKE '%anomali%'
                        OR LOWER(COALESCE(descrip,'')) LIKE '%anomali%'
                    THEN 1 ELSE 0 END) AS anomaly_count,
                    SUM(CASE WHEN
                        LOWER(COALESCE(sleep_category,'')) LIKE '%istirahat%'
                        OR LOWER(COALESCE(note,'')) LIKE '%istirahat%'
                        OR LOWER(COALESCE(descrip,'')) LIKE '%istirahat%'
                    THEN 1 ELSE 0 END) AS rest_count,
                    SUM(CASE WHEN
                        LOWER(COALESCE(note_upload,'')) LIKE '%terlambat%'
                        OR LOWER(COALESCE(note_upload,'')) LIKE '%late%'
                    THEN 1 ELSE 0 END) AS late_upload_count,
                    SUM(CASE WHEN COALESCE(BTRIM(descrip),'') = '' THEN 1 ELSE 0 END) AS null_descrip_count
                FROM public.sleep_data_summaries
                WHERE {where}";

            await using var rd = await cmd.ExecuteReaderAsync();
            if (await rd.ReadAsync())
            {
                vm.TotalRows = rd.IsDBNull(0) ? 0 : rd.GetInt32(0);
                vm.TotalDays = rd.IsDBNull(1) ? 0 : rd.GetInt32(1);
                vm.TotalDepart = rd.IsDBNull(2) ? 0 : rd.GetInt32(2);
                vm.TotalShift = rd.IsDBNull(3) ? 0 : rd.GetInt32(3);
                vm.LowSleepCount = rd.IsDBNull(4) ? 0 : Convert.ToInt32(rd.GetValue(4));
                vm.NormalSleepCount = rd.IsDBNull(5) ? 0 : Convert.ToInt32(rd.GetValue(5));
                vm.NotAllowedWorkCount = rd.IsDBNull(6) ? 0 : Convert.ToInt32(rd.GetValue(6));
                vm.AnomalyCount = rd.IsDBNull(7) ? 0 : Convert.ToInt32(rd.GetValue(7));
                vm.RestCount = rd.IsDBNull(8) ? 0 : Convert.ToInt32(rd.GetValue(8));
                vm.LateUploadCount = rd.IsDBNull(9) ? 0 : Convert.ToInt32(rd.GetValue(9));
                vm.NullDescripCount = rd.IsDBNull(10) ? 0 : Convert.ToInt32(rd.GetValue(10));
            }

            vm.AvgPerDay = vm.TotalDays > 0 ? Math.Round(vm.TotalRows / (double)vm.TotalDays, 1) : 0;
            vm.LowSleepRate = vm.TotalRows > 0 ? Math.Round(vm.LowSleepCount * 100d / vm.TotalRows, 1) : 0;
        }

        private static async Task LoadTrend(NpgsqlConnection conn, SaveraAnalyticsViewModel vm)
        {
            await using var cmd = conn.CreateCommand();
            var where = BuildWhere(vm, cmd);
            cmd.CommandText = $@"
                SELECT ""date""::date AS tgl, COUNT(*) AS total
                FROM public.sleep_data_summaries
                WHERE {where}
                GROUP BY 1
                ORDER BY 1";

            await using var rd = await cmd.ExecuteReaderAsync();
            while (await rd.ReadAsync())
            {
                vm.TrendLabels.Add(rd.GetDateTime(0).ToString("dd MMM", CultureInfo.InvariantCulture));
                vm.TrendValues.Add(rd.IsDBNull(1) ? 0 : Convert.ToInt32(rd.GetValue(1)));
            }
        }

        private static async Task LoadShiftDistribution(NpgsqlConnection conn, SaveraAnalyticsViewModel vm)
        {
            await using var cmd = conn.CreateCommand();
            var where = BuildWhere(vm, cmd);
            cmd.CommandText = $@"
                SELECT COALESCE(shift,'(Kosong)') AS shift_label, COUNT(*) AS total
                FROM public.sleep_data_summaries
                WHERE {where}
                GROUP BY 1
                ORDER BY total DESC";

            await using var rd = await cmd.ExecuteReaderAsync();
            while (await rd.ReadAsync())
            {
                vm.ShiftLabels.Add(rd.IsDBNull(0) ? "(Kosong)" : rd.GetString(0));
                vm.ShiftValues.Add(rd.IsDBNull(1) ? 0 : Convert.ToInt32(rd.GetValue(1)));
            }
        }

        private static async Task LoadCategoryDistribution(NpgsqlConnection conn, SaveraAnalyticsViewModel vm)
        {
            await using var cmd = conn.CreateCommand();
            var where = BuildWhere(vm, cmd);
            cmd.CommandText = $@"
                SELECT COALESCE(sleep_category,'(Kosong)') AS cat, COUNT(*) AS total
                FROM public.sleep_data_summaries
                WHERE {where}
                GROUP BY 1
                ORDER BY total DESC";

            await using var rd = await cmd.ExecuteReaderAsync();
            while (await rd.ReadAsync())
            {
                vm.CategoryLabels.Add(rd.IsDBNull(0) ? "(Kosong)" : rd.GetString(0));
                vm.CategoryValues.Add(rd.IsDBNull(1) ? 0 : Convert.ToInt32(rd.GetValue(1)));
            }
        }

        private static async Task LoadDepartTop(NpgsqlConnection conn, SaveraAnalyticsViewModel vm)
        {
            await using var cmd = conn.CreateCommand();
            var where = BuildWhere(vm, cmd);
            cmd.CommandText = $@"
                SELECT COALESCE(depart,'(Kosong)') AS dep, COUNT(*) AS total
                FROM public.sleep_data_summaries
                WHERE {where}
                GROUP BY 1
                ORDER BY total DESC
                LIMIT 10";

            await using var rd = await cmd.ExecuteReaderAsync();
            while (await rd.ReadAsync())
            {
                vm.DepartLabels.Add(rd.IsDBNull(0) ? "(Kosong)" : rd.GetString(0));
                vm.DepartValues.Add(rd.IsDBNull(1) ? 0 : Convert.ToInt32(rd.GetValue(1)));
            }
        }

        private static async Task LoadSleepDurationCategory(NpgsqlConnection conn, SaveraAnalyticsViewModel vm)
        {
            await using var cmd = conn.CreateCommand();
            var where = BuildWhere(vm, cmd);
            cmd.CommandText = $@"
                SELECT COALESCE(kategori_eff_jam_tidur,'(Kosong)') AS dur_cat, COUNT(*) AS total
                FROM public.sleep_data_summaries
                WHERE {where}
                GROUP BY 1
                ORDER BY total DESC
                LIMIT 8";

            await using var rd = await cmd.ExecuteReaderAsync();
            while (await rd.ReadAsync())
            {
                vm.DurationLabels.Add(rd.IsDBNull(0) ? "(Kosong)" : rd.GetString(0));
                vm.DurationValues.Add(rd.IsDBNull(1) ? 0 : Convert.ToInt32(rd.GetValue(1)));
            }
        }

        private static async Task LoadLatestRows(NpgsqlConnection conn, SaveraAnalyticsViewModel vm)
        {
            await using var cmd = conn.CreateCommand();
            var where = BuildWhere(vm, cmd);
            cmd.CommandText = $@"
                SELECT ""date"", shift, depart, kategori_eff_jam_tidur, sleep_category, note, descrip, note_sync, note_upload
                FROM public.sleep_data_summaries
                WHERE {where}
                ORDER BY ""date"" DESC
                LIMIT 100";

            await using var rd = await cmd.ExecuteReaderAsync();
            while (await rd.ReadAsync())
            {
                vm.LatestRows.Add(new SaveraRowViewModel
                {
                    Date = rd.IsDBNull(0) ? null : rd.GetFieldValue<DateTime?>(0),
                    Shift = rd.IsDBNull(1) ? string.Empty : rd.GetString(1),
                    Depart = rd.IsDBNull(2) ? string.Empty : rd.GetString(2),
                    KategoriEffJamTidur = rd.IsDBNull(3) ? string.Empty : rd.GetString(3),
                    SleepCategory = rd.IsDBNull(4) ? string.Empty : rd.GetString(4),
                    Note = rd.IsDBNull(5) ? string.Empty : rd.GetString(5),
                    Descrip = rd.IsDBNull(6) ? string.Empty : rd.GetString(6),
                    NoteSync = rd.IsDBNull(7) ? string.Empty : rd.GetString(7),
                    NoteUpload = rd.IsDBNull(8) ? string.Empty : rd.GetString(8)
                });
            }
        }

        private static async Task LoadNotAllowedByShift(NpgsqlConnection conn, SaveraAnalyticsViewModel vm)
        {
            await using var cmd = conn.CreateCommand();
            var where = BuildWhere(vm, cmd);
            cmd.CommandText = $@"
                SELECT COALESCE(shift,'(Kosong)') AS shift_label,
                       SUM(CASE WHEN
                            LOWER(COALESCE(sleep_category,'')) LIKE '%tidak boleh bekerja%'
                            OR LOWER(COALESCE(note,'')) LIKE '%tidak boleh bekerja%'
                            OR LOWER(COALESCE(descrip,'')) LIKE '%tidak boleh bekerja%'
                       THEN 1 ELSE 0 END) AS not_allowed_total
                FROM public.sleep_data_summaries
                WHERE {where}
                GROUP BY 1
                ORDER BY not_allowed_total DESC, shift_label";

            await using var rd = await cmd.ExecuteReaderAsync();
            while (await rd.ReadAsync())
            {
                vm.NotAllowedShiftLabels.Add(rd.IsDBNull(0) ? "(Kosong)" : rd.GetString(0));
                vm.NotAllowedShiftValues.Add(rd.IsDBNull(1) ? 0 : Convert.ToInt32(rd.GetValue(1)));
            }
        }

        private static async Task LoadDescripBreakdown(NpgsqlConnection conn, SaveraAnalyticsViewModel vm)
        {
            await using var cmd = conn.CreateCommand();
            var where = BuildWhere(vm, cmd);
            cmd.CommandText = $@"
                SELECT CASE WHEN COALESCE(BTRIM(descrip),'') = '' THEN '(NULL/KOSONG)' ELSE descrip END AS descrip_label,
                       COUNT(*) AS total
                FROM public.sleep_data_summaries
                WHERE {where}
                GROUP BY 1
                ORDER BY total DESC
                LIMIT 10";

            await using var rd = await cmd.ExecuteReaderAsync();
            while (await rd.ReadAsync())
            {
                vm.DescripLabels.Add(rd.IsDBNull(0) ? "(NULL/KOSONG)" : rd.GetString(0));
                vm.DescripValues.Add(rd.IsDBNull(1) ? 0 : Convert.ToInt32(rd.GetValue(1)));
            }
        }

        private static async Task LoadShiftStats(NpgsqlConnection conn, SaveraAnalyticsViewModel vm)
        {
            await using var cmd = conn.CreateCommand();
            var where = BuildWhere(vm, cmd);
            cmd.CommandText = $@"
                SELECT COALESCE(shift,'(Kosong)') AS shift_label,
                       COUNT(*) AS total,
                       SUM(CASE WHEN
                            LOWER(COALESCE(sleep_category,'')) LIKE '%tidak boleh bekerja%'
                            OR LOWER(COALESCE(note,'')) LIKE '%tidak boleh bekerja%'
                            OR LOWER(COALESCE(descrip,'')) LIKE '%tidak boleh bekerja%'
                       THEN 1 ELSE 0 END) AS not_allowed_total,
                       SUM(CASE WHEN
                            LOWER(COALESCE(sleep_category,'')) LIKE '%anomali%'
                            OR LOWER(COALESCE(note,'')) LIKE '%anomali%'
                            OR LOWER(COALESCE(descrip,'')) LIKE '%anomali%'
                       THEN 1 ELSE 0 END) AS anomaly_total,
                       SUM(CASE WHEN
                            LOWER(COALESCE(sleep_category,'')) LIKE '%istirahat%'
                            OR LOWER(COALESCE(note,'')) LIKE '%istirahat%'
                            OR LOWER(COALESCE(descrip,'')) LIKE '%istirahat%'
                       THEN 1 ELSE 0 END) AS rest_total,
                       SUM(CASE WHEN
                            LOWER(COALESCE(note_upload,'')) LIKE '%terlambat%'
                            OR LOWER(COALESCE(note_upload,'')) LIKE '%late%'
                       THEN 1 ELSE 0 END) AS late_upload_total
                FROM public.sleep_data_summaries
                WHERE {where}
                GROUP BY 1
                ORDER BY total DESC";

            await using var rd = await cmd.ExecuteReaderAsync();
            while (await rd.ReadAsync())
            {
                vm.ShiftStats.Add(new SaveraShiftStatViewModel
                {
                    Shift = rd.IsDBNull(0) ? "(Kosong)" : rd.GetString(0),
                    Total = rd.IsDBNull(1) ? 0 : Convert.ToInt32(rd.GetValue(1)),
                    NotAllowed = rd.IsDBNull(2) ? 0 : Convert.ToInt32(rd.GetValue(2)),
                    Anomaly = rd.IsDBNull(3) ? 0 : Convert.ToInt32(rd.GetValue(3)),
                    Rest = rd.IsDBNull(4) ? 0 : Convert.ToInt32(rd.GetValue(4)),
                    LateUpload = rd.IsDBNull(5) ? 0 : Convert.ToInt32(rd.GetValue(5))
                });
            }
        }

        private static void LoadSimulation(SaveraAnalyticsViewModel vm)
        {
            vm.TotalRows = 1240;
            vm.TotalDays = 30;
            vm.TotalDepart = 7;
            vm.TotalShift = 3;
            vm.LowSleepCount = 296;
            vm.NormalSleepCount = 944;
            vm.AvgPerDay = 41.3;
            vm.LowSleepRate = 23.9;
            vm.NotAllowedWorkCount = 26;
            vm.AnomalyCount = 54;
            vm.RestCount = 112;
            vm.LateUploadCount = 39;
            vm.NullDescripCount = 71;

            vm.TrendLabels.AddRange(new[] { "01 Apr", "05 Apr", "10 Apr", "15 Apr", "20 Apr", "25 Apr", "30 Apr" });
            vm.TrendValues.AddRange(new[] { 35, 42, 38, 47, 45, 41, 44 });

            vm.ShiftLabels.AddRange(new[] { "Pagi", "Siang", "Malam" });
            vm.ShiftValues.AddRange(new[] { 520, 430, 290 });

            vm.CategoryLabels.AddRange(new[] { "Baik", "Cukup", "Kurang" });
            vm.CategoryValues.AddRange(new[] { 520, 424, 296 });

            vm.DepartLabels.AddRange(new[] { "Mining", "Workshop", "Plant", "HSE", "Logistik" });
            vm.DepartValues.AddRange(new[] { 320, 280, 250, 210, 180 });

            vm.DurationLabels.AddRange(new[] { ">7 Jam", "6-7 Jam", "5-6 Jam", "<5 Jam" });
            vm.DurationValues.AddRange(new[] { 402, 538, 230, 70 });

            vm.NotAllowedShiftLabels.AddRange(new[] { "Malam", "Siang", "Pagi" });
            vm.NotAllowedShiftValues.AddRange(new[] { 14, 8, 4 });

            vm.DescripLabels.AddRange(new[] { "(NULL/KOSONG)", "Mengantuk berat", "Microsleep", "Fit bekerja", "Perlu observasi" });
            vm.DescripValues.AddRange(new[] { 71, 54, 27, 320, 44 });

            vm.ShiftStats.AddRange(new[]
            {
                new SaveraShiftStatViewModel { Shift = "Pagi", Total = 520, NotAllowed = 4, Anomaly = 11, Rest = 33, LateUpload = 8 },
                new SaveraShiftStatViewModel { Shift = "Siang", Total = 430, NotAllowed = 8, Anomaly = 16, Rest = 28, LateUpload = 14 },
                new SaveraShiftStatViewModel { Shift = "Malam", Total = 290, NotAllowed = 14, Anomaly = 27, Rest = 51, LateUpload = 17 }
            });

            vm.LatestRows.Add(new SaveraRowViewModel
            {
                Date = DateTime.Today,
                Shift = "Pagi",
                Depart = "Mining",
                KategoriEffJamTidur = "6-7 Jam",
                SleepCategory = "Cukup",
                Note = "Fit",
                Descrip = "Data simulasi",
                NoteSync = "ok",
                NoteUpload = "ok"
            });
        }
    }
}
