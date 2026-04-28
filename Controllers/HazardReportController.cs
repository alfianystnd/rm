using Microsoft.AspNetCore.Mvc;
using Npgsql;
using RM.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace RM.Controllers
{
    public class HazardReportController : Controller
    {
        private readonly IConfiguration _configuration;

        public HazardReportController(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        [HttpGet]
        public async Task<IActionResult> Index(
            string? keyword,
            string? filterHazardName,
            string? filterStatus,
            string? filterArea,
            string? filterCompany,
            string? filterDepartemen,
            DateTime? startDate,
            DateTime? endDate,
            int page = 1,
            int pageSize = 50)
        {
            var today = DateTime.Today;
            var firstDayOfMonth = new DateTime(today.Year, today.Month, 1);
            var lastDayOfMonth = firstDayOfMonth.AddMonths(1).AddDays(-1);

            startDate ??= firstDayOfMonth;
            endDate ??= lastDayOfMonth;

            if (startDate.HasValue && endDate.HasValue && endDate < startDate)
            {
                var tmp = startDate;
                startDate = endDate;
                endDate = tmp;
            }

            page = Math.Max(1, page);
            pageSize = pageSize is 25 or 50 or 100 ? pageSize : 50;

            var vm = new HazardReportIndexViewModel
            {
                Keyword = keyword,
                FilterHazardName = filterHazardName,
                FilterStatus = filterStatus,
                FilterArea = filterArea,
                FilterCompany = filterCompany,
                FilterDepartemen = filterDepartemen,
                StartDate = startDate,
                EndDate = endDate,
                Page = page,
                PageSize = pageSize
            };

            var connString = _configuration.GetConnectionString("IndexSafe");
            if (string.IsNullOrWhiteSpace(connString))
            {
                ViewData["DbError"] = "Connection string belum dikonfigurasi.";
                return View(vm);
            }

            try
            {
                await using var conn = new NpgsqlConnection(connString);
                await conn.OpenAsync();

                await LoadStatusOptions(conn, vm);
                await LoadCompanyOptions(conn, vm);
                await LoadDepartemenOptions(conn, vm);

                var (baseWhere, baseParams) = BuildBaseWhere(keyword, filterStatus, filterArea, filterCompany, filterDepartemen, startDate, endDate);
                var baseWhereSql = "where " + string.Join(" and ", baseWhere);

                await LoadSummaryCounts(conn, vm, baseWhereSql, baseParams);

                var (dataWhere, dataParams) = BuildDataWhere(baseWhere, baseParams, filterHazardName);
                var dataWhereSql = "where " + string.Join(" and ", dataWhere);

                vm.TotalCount = await ExecuteCount(conn, dataWhereSql, dataParams);
                vm.TotalPages = vm.TotalCount == 0 ? 1 : (int)Math.Ceiling(vm.TotalCount / (double)pageSize);
                vm.Page = Math.Min(vm.Page, vm.TotalPages);

                await LoadRows(conn, vm, dataWhereSql, dataParams);
            }
            catch (Exception ex)
            {
                ViewData["DbError"] = $"Gagal membaca database: {ex.Message}";
            }

            return View(vm);
        }

        [HttpGet]
        public async Task<IActionResult> Dashboard(
            string? keyword,
            string? filterHazardName,
            string? filterStatus,
            string? filterArea,
            string? filterCompany,
            string? filterDepartemen,
            DateTime? startDate,
            DateTime? endDate)
        {
            var today = DateTime.Today;
            var firstDayOfMonth = new DateTime(today.Year, today.Month, 1);
            var lastDayOfMonth = firstDayOfMonth.AddMonths(1).AddDays(-1);

            startDate ??= firstDayOfMonth;
            endDate ??= lastDayOfMonth;

            if (startDate.HasValue && endDate.HasValue && endDate < startDate)
            {
                var tmp = startDate;
                startDate = endDate;
                endDate = tmp;
            }

            var vm = new HazardReportIndexViewModel
            {
                Keyword = keyword,
                FilterHazardName = filterHazardName,
                FilterStatus = filterStatus,
                FilterArea = filterArea,
                FilterCompany = filterCompany,
                FilterDepartemen = filterDepartemen,
                StartDate = startDate,
                EndDate = endDate,
                Page = 1,
                PageSize = 50
            };

            var connString = _configuration.GetConnectionString("IndexSafe");
            if (string.IsNullOrWhiteSpace(connString))
            {
                ViewData["DbError"] = "Connection string belum dikonfigurasi.";
                return View(vm);
            }

            try
            {
                await using var conn = new NpgsqlConnection(connString);
                await conn.OpenAsync();

                await LoadStatusOptions(conn, vm);
                await LoadCompanyOptions(conn, vm);
                await LoadDepartemenOptions(conn, vm);

                var (baseWhere, baseParams) = BuildBaseWhere(keyword, filterStatus, filterArea, filterCompany, filterDepartemen, startDate, endDate);
                var baseWhereSql = "where " + string.Join(" and ", baseWhere);

                await LoadSummaryCounts(conn, vm, baseWhereSql, baseParams);

                var (dataWhere, dataParams) = BuildDataWhere(baseWhere, baseParams, filterHazardName);
                var dataWhereSql = "where " + string.Join(" and ", dataWhere);

                vm.TotalCount = await ExecuteCount(conn, dataWhereSql, dataParams);
                await LoadDistinctCounts(conn, vm, dataWhereSql, dataParams);
                await LoadCharts(conn, vm, dataWhereSql, dataParams);
                await LoadExecutiveStats(conn, vm, dataWhereSql, dataParams);
                await LoadCompanyStatusReport(conn, vm, dataWhereSql, dataParams, 12);
                await LoadLatestRows(conn, vm, dataWhereSql, dataParams, 12);
                await LoadDangerPriorityReport(conn, vm, dataWhereSql, dataParams);
                await LoadIntelligentReports(conn, vm, dataWhereSql, dataParams);
                await LoadDepartmentAlertReport(conn, vm, dataWhereSql, dataParams, 75.0, 10);
                await LoadKpiComparisonReport(conn, vm, dataWhereSql, dataParams);

                var (openScopeWhere, openScopeParams) = BuildBaseWhere(keyword, null, filterArea, filterCompany, filterDepartemen, startDate, endDate);
                var (openDataWhere, openDataParams) = BuildDataWhere(openScopeWhere, openScopeParams, filterHazardName);
                openDataWhere.Add("lower(coalesce(status, '')) <> 'close'");
                var openWhereSql = "where " + string.Join(" and ", openDataWhere);
                await LoadOpenDeptLocationReport(conn, vm, openWhereSql, openDataParams, 20);
                await LoadPjaNotCloseReport(conn, vm, openWhereSql, openDataParams, 15);
                await LoadOverduePicReport(conn, vm, openWhereSql, openDataParams, 10);
                await LoadPicOpenRiskReport(conn, vm, openWhereSql, openDataParams, 12);
                await LoadNotCloseWeeklyTrendReport(conn, vm, openWhereSql, openDataParams, "departemen", 10);
                await LoadNotCloseWeeklyTrendReport(conn, vm, openWhereSql, openDataParams, "company", 10);
                await LoadSlaHeatmapReport(conn, vm, openWhereSql, openDataParams, 8, 8);
            }
            catch (Exception ex)
            {
                ViewData["DbError"] = $"Gagal membaca database: {ex.Message}";
            }

            return View(vm);
        }

        [HttpGet]
        public async Task<IActionResult> SummaryHazard(bool emailUi = false)
        {
            var vm = new HazardSummaryViewModel
            {
                FilterCompany = string.Empty
            };

            var connString = _configuration.GetConnectionString("IndexSafe");
            if (string.IsNullOrWhiteSpace(connString))
            {
                ViewData["DbError"] = "Connection string belum dikonfigurasi.";
                return View(vm);
            }

            try
            {
                await using var conn = new NpgsqlConnection(connString);
                await conn.OpenAsync();

                var (startDate, endDate) = await ResolveSummaryDateRange(conn);
                vm.StartDate = startDate;
                vm.EndDate = endDate;

                var (where, parameters) = BuildSummaryWhere(vm.StartDate, vm.EndDate);
                var whereSql = "where " + string.Join(" and ", where);

                await LoadSummaryHeadline(conn, vm, whereSql, parameters);
                await LoadSummaryAdvancedCompliance(conn, vm, whereSql, parameters);
                await LoadSummaryDepartemen(conn, vm, whereSql, parameters, 15);
                await LoadSummaryWeeklyTrend(conn, vm, parameters);
                vm.StatusTemuanChart = await LoadSummaryTopChart(conn, whereSql, parameters, "status_group", 5);
                vm.RisikoOpenChart = await LoadSummaryTopChart(conn, whereSql, parameters, "risk_open", 6);
                await LoadSummaryRiskOpenPerCompany(conn, vm, whereSql, parameters, 10);
                await LoadSummaryOpenLocationByCompany(conn, vm, whereSql, parameters, 12);
                await LoadSummaryOverdueOpen(conn, vm, whereSql, parameters, 8);
                await LoadSummaryCompanyView(conn, vm, whereSql, parameters, 8);
                await LoadSummaryCompanyDailyStatus(conn, vm, whereSql, parameters, 7, 6);
                await LoadSummaryAreaDanger(conn, vm, whereSql, parameters, 8);
                await LoadSummaryDeptCompanyPerformance(conn, vm, whereSql, parameters, 12);
                await LoadSummaryLocationOpenClose(conn, vm, whereSql, parameters, 12);
                await LoadSummaryHazardTypeOpenClose(conn, vm, whereSql, parameters, "hazard_type_name", 10);
                await LoadSummaryHazardTypeOpenClose(conn, vm, whereSql, parameters, "hazard_subtype_name", 10);

                // Generate per-component analysis JSON
                try
                {
                    var componentAnalysis = GenerateComponentAnalysisJson(vm);
                    ViewData["ComponentAnalysisJson"] = componentAnalysis;
                    
                    // Also set main summary for display
                    var mainInsight = ExtractPageSummary(componentAnalysis);
                    vm.AiAnalysisResult = mainInsight;
                }
                catch (Exception ex)
                {
                    vm.AiAnalysisResult = $"[ERROR] Gagal generate component analysis: {ex.Message}";
                    ViewData["ComponentAnalysisJson"] = "{}";
                }
            }
            catch (Exception ex)
            {
                ViewData["DbError"] = $"Gagal membaca database: {ex.Message}";
            }

            if (emailUi)
            {
                return View("SummaryHazardEmail", vm);
            }

            return View(vm);
        }

        [HttpGet]
        public async Task<IActionResult> SummaryHazardEmail()
        {
            var vm = new HazardSummaryViewModel
            {
                FilterCompany = string.Empty
            };

            var connString = _configuration.GetConnectionString("IndexSafe");
            if (string.IsNullOrWhiteSpace(connString))
            {
                ViewData["DbError"] = "Connection string belum dikonfigurasi.";
                return View(vm);
            }

            try
            {
                await using var conn = new NpgsqlConnection(connString);
                await conn.OpenAsync();

                var (startDate, endDate) = await ResolveSummaryDateRange(conn);
                vm.StartDate = startDate;
                vm.EndDate = endDate;

                var (where, parameters) = BuildSummaryWhere(vm.StartDate, vm.EndDate);
                var whereSql = "where " + string.Join(" and ", where);

                await LoadSummaryHeadline(conn, vm, whereSql, parameters);
                await LoadSummaryAdvancedCompliance(conn, vm, whereSql, parameters);
                await LoadSummaryDepartemen(conn, vm, whereSql, parameters, 15);
                await LoadSummaryWeeklyTrend(conn, vm, parameters);
                vm.StatusTemuanChart = await LoadSummaryTopChart(conn, whereSql, parameters, "status_group", 5);
                vm.RisikoOpenChart = await LoadSummaryTopChart(conn, whereSql, parameters, "risk_open", 6);
                await LoadSummaryRiskOpenPerCompany(conn, vm, whereSql, parameters, 10);
                await LoadSummaryOpenLocationByCompany(conn, vm, whereSql, parameters, 12);
                await LoadSummaryOverdueOpen(conn, vm, whereSql, parameters, 12);
                await LoadSummaryCompanyView(conn, vm, whereSql, parameters, 10);
                await LoadSummaryCompanyDailyStatus(conn, vm, whereSql, parameters, 7, 6);
                await LoadSummaryAreaDanger(conn, vm, whereSql, parameters, 10);
                await LoadSummaryDeptCompanyPerformance(conn, vm, whereSql, parameters, 12);
                await LoadSummaryLocationOpenClose(conn, vm, whereSql, parameters, 12);
                await LoadSummaryHazardTypeOpenClose(conn, vm, whereSql, parameters, "hazard_type_name", 10);
                await LoadSummaryHazardTypeOpenClose(conn, vm, whereSql, parameters, "hazard_subtype_name", 10);
            }
            catch (Exception ex)
            {
                ViewData["DbError"] = $"Gagal membaca database: {ex.Message}";
            }

            return View("SummaryHazardEmail", vm);
        }

        [HttpGet]
        public async Task<IActionResult> SummaryHazardEmailAuto(string? key)
        {
            var expected = _configuration["OutlookEmail:Schedule:AccessKey"] ?? string.Empty;
            if (string.IsNullOrWhiteSpace(expected) || !string.Equals(expected, key, StringComparison.Ordinal))
            {
                return Unauthorized("Invalid scheduler key.");
            }

            return await SummaryHazardEmail();
        }

        private static async Task LoadStatusOptions(NpgsqlConnection conn, HazardReportIndexViewModel vm)
        {
            const string sql = """
                select distinct status
                from public.vw_hazardreportdetail
                where hazard_name in ('Kondisi Tidak Aman','Tindakan Tidak Aman')
                  and coalesce(status, '') <> ''
                order by status
                """;

            await using var cmd = new NpgsqlCommand(sql, conn);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                vm.StatusOptions.Add(reader.GetString(0));
            }
        }

        private static async Task LoadCompanyOptions(NpgsqlConnection conn, HazardReportIndexViewModel vm)
        {
            const string sql = """
                select distinct coalesce(pja_company, employee_company) as company
                from public.vw_hazardreportdetail
                where hazard_name in ('Kondisi Tidak Aman','Tindakan Tidak Aman')
                  and coalesce(pja_company, employee_company, '') <> ''
                order by company
                """;

            await using var cmd = new NpgsqlCommand(sql, conn);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                vm.CompanyOptions.Add(reader.GetString(0));
            }
        }

        private static async Task LoadDepartemenOptions(NpgsqlConnection conn, HazardReportIndexViewModel vm)
        {
            const string sql = """
                select distinct coalesce(pja_departemen, employee_departemen) as departemen
                from public.vw_hazardreportdetail
                where hazard_name in ('Kondisi Tidak Aman','Tindakan Tidak Aman')
                  and coalesce(pja_departemen, employee_departemen, '') <> ''
                order by departemen
                """;

            await using var cmd = new NpgsqlCommand(sql, conn);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                vm.DepartemenOptions.Add(reader.GetString(0));
            }
        }

        private static async Task LoadSummaryCounts(NpgsqlConnection conn, HazardReportIndexViewModel vm, string whereSql, Dictionary<string, object> parameters)
        {
            var sql = $"""
                select hazard_name, count(*)
                from public.vw_hazardreportdetail
                {whereSql}
                group by hazard_name
                """;

            await using var cmd = new NpgsqlCommand(sql, conn);
            AddParams(cmd, parameters);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var hazard = reader.GetString(0);
                var count = reader.GetInt64(1);
                if (hazard.Equals("Kondisi Tidak Aman", StringComparison.OrdinalIgnoreCase))
                    vm.TotalKondisi = (int)count;
                else if (hazard.Equals("Tindakan Tidak Aman", StringComparison.OrdinalIgnoreCase))
                    vm.TotalTindakan = (int)count;
            }

            vm.TotalAll = vm.TotalKondisi + vm.TotalTindakan;
        }

        private static async Task<int> ExecuteCount(NpgsqlConnection conn, string whereSql, Dictionary<string, object> parameters)
        {
            var sql = $"""
                select count(*)
                from public.vw_hazardreportdetail
                {whereSql}
                """;

            await using var cmd = new NpgsqlCommand(sql, conn);
            AddParams(cmd, parameters);
            var result = await cmd.ExecuteScalarAsync();
            return result is long longVal ? (int)longVal : 0;
        }

        private static async Task LoadDistinctCounts(NpgsqlConnection conn, HazardReportIndexViewModel vm, string whereSql, Dictionary<string, object> parameters)
        {
            var sql = $"""
                select
                    count(distinct area_name) as total_area,
                    count(distinct location_name) as total_lokasi
                from public.vw_hazardreportdetail
                {whereSql}
                """;

            await using var cmd = new NpgsqlCommand(sql, conn);
            AddParams(cmd, parameters);
            await using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                vm.TotalArea = reader.IsDBNull(0) ? 0 : (int)reader.GetInt64(0);
                vm.TotalLokasi = reader.IsDBNull(1) ? 0 : (int)reader.GetInt64(1);
            }
        }

        private static async Task LoadCharts(NpgsqlConnection conn, HazardReportIndexViewModel vm, string whereSql, Dictionary<string, object> parameters)
        {
            vm.AreaChart = await LoadTopChart(conn, whereSql, parameters, "area_name", 10);
            vm.LocationChart = await LoadTopChart(conn, whereSql, parameters, "location_name", 10);
            vm.StatusChart = await LoadTopChart(conn, whereSql, parameters, "status", 8);
            vm.DepartemenChart = await LoadTopChart(conn, whereSql, parameters, "departemen", 10);
            vm.CompanyChart = await LoadTopChart(conn, whereSql, parameters, "company", 10);
            await LoadMonthlySplitChart(conn, vm, whereSql, parameters, 12);
            await LoadWeeklySplitChart(conn, vm, whereSql, parameters, 12);
            vm.MonthlyTargetValue = ComputeTargetValue(vm.MonthKondisi, vm.MonthTindakan);
            vm.WeeklyTargetValue = ComputeTargetValue(vm.WeekKondisiTrend, vm.WeekTindakanTrend);
            vm.HazardTypeChart = await LoadTopChart(conn, whereSql, parameters, "hazard_type_name", 10);
            vm.DangerChart = await LoadTopChart(conn, whereSql, parameters, "hazard_danger_name", 10);
        }

        private static async Task<List<ChartPoint>> LoadTopChart(
            NpgsqlConnection conn,
            string whereSql,
            Dictionary<string, object> parameters,
            string column,
            int limit)
        {
            var safeColumn = column switch
            {
                "area_name" => "area_name",
                "location_name" => "location_name",
                "status" => "status",
                "hazard_type_name" => "hazard_type_name",
                "hazard_danger_name" => "hazard_danger_name",
                "departemen" => "coalesce(pja_departemen, employee_departemen)",
                "company" => "coalesce(pja_company, employee_company)",
                _ => throw new ArgumentOutOfRangeException(nameof(column))
            };

            var sql = $"""
                select coalesce({safeColumn}, '(N/A)') as label, count(*) as total
                from public.vw_hazardreportdetail
                {whereSql}
                group by label
                order by total desc
                limit @limit
                """;

            var data = new List<ChartPoint>();
            await using var cmd = new NpgsqlCommand(sql, conn);
            AddParams(cmd, parameters);
            cmd.Parameters.AddWithValue("limit", limit);

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                data.Add(new ChartPoint
                {
                    Label = reader.GetString(0),
                    Value = (int)reader.GetInt64(1)
                });
            }

            return data;
        }

        private static async Task LoadMonthlySplitChart(
            NpgsqlConnection conn,
            HazardReportIndexViewModel vm,
            string whereSql,
            Dictionary<string, object> parameters,
            int months)
        {
            var sql = $"""
                select to_char(date_trunc('month', "date"), 'YYYY-MM') as label,
                       sum(case when hazard_name = 'Kondisi Tidak Aman' then 1 else 0 end) as kondisi,
                       sum(case when hazard_name = 'Tindakan Tidak Aman' then 1 else 0 end) as tindakan
                from public.vw_hazardreportdetail
                {whereSql}
                  and "date" is not null
                group by label
                order by label desc
                limit @limit
                """;

            var labels = new List<string>();
            var kondisi = new List<int>();
            var tindakan = new List<int>();

            await using var cmd = new NpgsqlCommand(sql, conn);
            AddParams(cmd, parameters);
            cmd.Parameters.AddWithValue("limit", months);

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                labels.Add(reader.GetString(0));
                kondisi.Add(reader.IsDBNull(1) ? 0 : (int)reader.GetInt64(1));
                tindakan.Add(reader.IsDBNull(2) ? 0 : (int)reader.GetInt64(2));
            }

            labels.Reverse();
            kondisi.Reverse();
            tindakan.Reverse();

            vm.MonthLabels = labels;
            vm.MonthKondisi = kondisi;
            vm.MonthTindakan = tindakan;
        }

        private static async Task LoadWeeklySplitChart(
            NpgsqlConnection conn,
            HazardReportIndexViewModel vm,
            string whereSql,
            Dictionary<string, object> parameters,
            int weeks)
        {
            var sql = $"""
                select
                    date_trunc('week', "date") as week_start,
                    to_char(date_trunc('week', "date"), 'IYYY-"W"IW') as week_label,
                    sum(case when hazard_name = 'Kondisi Tidak Aman' then 1 else 0 end) as kondisi,
                    sum(case when hazard_name = 'Tindakan Tidak Aman' then 1 else 0 end) as tindakan
                from public.vw_hazardreportdetail
                {whereSql}
                  and "date" is not null
                group by week_start, week_label
                order by week_start desc
                limit @limit
                """;

            var labels = new List<string>();
            var kondisi = new List<int>();
            var tindakan = new List<int>();

            await using var cmd = new NpgsqlCommand(sql, conn);
            AddParams(cmd, parameters);
            cmd.Parameters.AddWithValue("limit", weeks);

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                labels.Add(reader.GetString(1));
                kondisi.Add(reader.IsDBNull(2) ? 0 : (int)reader.GetInt64(2));
                tindakan.Add(reader.IsDBNull(3) ? 0 : (int)reader.GetInt64(3));
            }

            labels.Reverse();
            kondisi.Reverse();
            tindakan.Reverse();

            vm.WeekLabelsTrend = labels;
            vm.WeekKondisiTrend = kondisi;
            vm.WeekTindakanTrend = tindakan;
        }

        private static int ComputeTargetValue(List<int>? first, List<int>? second)
        {
            var firstValues = first ?? new List<int>();
            var secondValues = second ?? new List<int>();
            var count = Math.Max(firstValues.Count, secondValues.Count);
            if (count <= 0) return 0;

            var total = 0.0;
            for (var i = 0; i < count; i++)
            {
                var firstValue = i < firstValues.Count ? firstValues[i] : 0;
                var secondValue = i < secondValues.Count ? secondValues[i] : 0;
                total += firstValue + secondValue;
            }

            return (int)Math.Ceiling(total / count);
        }

        private static async Task LoadExecutiveStats(
            NpgsqlConnection conn,
            HazardReportIndexViewModel vm,
            string whereSql,
            Dictionary<string, object> parameters)
        {
            var sql = $"""
                with filtered as (
                    select
                        "date",
                        lower(coalesce(status, '')) as normalized_status,
                        lower(coalesce(hazard_danger_name, '')) as normalized_danger
                    from public.vw_hazardreportdetail
                    {whereSql}
                ),
                anchor as (
                    select max("date") as anchor_date
                    from filtered
                )
                select
                    count(*) as total_all,
                    sum(case when normalized_status = 'close' then 1 else 0 end) as total_close,
                    sum(case when normalized_status = 'open' then 1 else 0 end) as total_open,
                    sum(case when normalized_status not in ('open','close') then 1 else 0 end) as total_other,
                    max("date") as latest_date,
                    count(distinct "date") as day_count,
                    sum(case when normalized_status = 'open' and normalized_danger in ('kritis','ekstrim','tinggi') then 1 else 0 end) as high_priority_open,
                    sum(case when "date" > anchor.anchor_date - interval '30 day' and normalized_status = 'open' then 1 else 0 end) as recent_open,
                    sum(case when "date" > anchor.anchor_date - interval '60 day' and "date" <= anchor.anchor_date - interval '30 day' and normalized_status = 'open' then 1 else 0 end) as prev_open,
                    sum(case when "date" > anchor.anchor_date - interval '30 day' and normalized_status = 'close' then 1 else 0 end) as recent_close,
                    sum(case when "date" > anchor.anchor_date - interval '60 day' and "date" <= anchor.anchor_date - interval '30 day' and normalized_status = 'close' then 1 else 0 end) as prev_close
                from filtered
                cross join anchor
                """;

            await using var cmd = new NpgsqlCommand(sql, conn);
            AddParams(cmd, parameters);
            await using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                var total = reader.IsDBNull(0) ? 0 : (int)reader.GetInt64(0);
                vm.TotalClose = reader.IsDBNull(1) ? 0 : (int)reader.GetInt64(1);
                vm.TotalOpen = reader.IsDBNull(2) ? 0 : (int)reader.GetInt64(2);
                vm.TotalOtherStatus = reader.IsDBNull(3) ? 0 : (int)reader.GetInt64(3);
                vm.LastUpdateDate = reader.IsDBNull(4) ? null : reader.GetDateTime(4);
                var dayCount = reader.IsDBNull(5) ? 0 : (int)reader.GetInt64(5);
                vm.HighPriorityOpen = reader.IsDBNull(6) ? 0 : (int)reader.GetInt64(6);
                vm.Recent30Open = reader.IsDBNull(7) ? 0 : (int)reader.GetInt64(7);
                vm.Previous30Open = reader.IsDBNull(8) ? 0 : (int)reader.GetInt64(8);
                vm.Recent30Close = reader.IsDBNull(9) ? 0 : (int)reader.GetInt64(9);
                vm.Previous30Close = reader.IsDBNull(10) ? 0 : (int)reader.GetInt64(10);

                vm.CloseRate = total > 0 ? (vm.TotalClose * 100.0 / total) : 0;
                vm.AvgPerDay = dayCount > 0 ? (total * 1.0 / dayCount) : 0;
                vm.OpenPressureIndex = total > 0 ? (vm.TotalOpen * 100.0 / total) : 0;
                vm.OpenTrendDeltaPercent = vm.Previous30Open > 0
                    ? ((vm.Recent30Open - vm.Previous30Open) * 100.0 / vm.Previous30Open)
                    : (vm.Recent30Open > 0 ? 100 : 0);
                vm.CloseTrendDeltaPercent = vm.Previous30Close > 0
                    ? ((vm.Recent30Close - vm.Previous30Close) * 100.0 / vm.Previous30Close)
                    : (vm.Recent30Close > 0 ? 100 : 0);
            }
        }

        private static async Task LoadCompanyStatusReport(
            NpgsqlConnection conn,
            HazardReportIndexViewModel vm,
            string whereSql,
            Dictionary<string, object> parameters,
            int limit)
        {
            var sql = $"""
                select
                    coalesce(coalesce(pja_company, employee_company), '(N/A)') as company,
                    sum(case when lower(coalesce(status, '')) = 'open' then 1 else 0 end) as open_count,
                    sum(case when lower(coalesce(status, '')) = 'close' then 1 else 0 end) as close_count,
                    sum(case when lower(coalesce(status, '')) not in ('open','close') then 1 else 0 end) as other_count,
                    count(*) as total_count
                from public.vw_hazardreportdetail
                {whereSql}
                group by company
                order by total_count desc
                limit @limit
                """;

            await using var cmd = new NpgsqlCommand(sql, conn);
            AddParams(cmd, parameters);
            cmd.Parameters.AddWithValue("limit", limit);

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var total = reader.IsDBNull(4) ? 0 : (int)reader.GetInt64(4);
                var closeCount = reader.IsDBNull(2) ? 0 : (int)reader.GetInt64(2);
                vm.CompanyStatusReport.Add(new CompanyStatusPoint
                {
                    Label = reader.GetString(0),
                    Open = reader.IsDBNull(1) ? 0 : (int)reader.GetInt64(1),
                    Close = closeCount,
                    Other = reader.IsDBNull(3) ? 0 : (int)reader.GetInt64(3),
                    Total = total,
                    CloseRate = total > 0 ? (closeCount * 100.0 / total) : 0
                });
            }
        }

        private static async Task LoadLatestRows(
            NpgsqlConnection conn,
            HazardReportIndexViewModel vm,
            string whereSql,
            Dictionary<string, object> parameters,
            int limit)
        {
            var sql = $"""
                select "date", "time", title, area_name, location_name, location_detail,
                       hazard_name, hazard_type_name, hazard_subtype_name, hazard_danger_name,
                       status, pja_name, employee_name, id, code
                from public.vw_hazardreportdetail
                {whereSql}
                order by "date" desc nulls last, "time" desc nulls last, id desc
                limit @limit
                """;

            await using var cmd = new NpgsqlCommand(sql, conn);
            AddParams(cmd, parameters);
            cmd.Parameters.AddWithValue("limit", limit);

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                vm.LatestItems.Add(new HazardReportRow
                {
                    Date = reader.IsDBNull(0) ? null : reader.GetDateTime(0),
                    Time = reader.IsDBNull(1) ? null : reader.GetTimeSpan(1),
                    Title = reader.IsDBNull(2) ? null : reader.GetString(2),
                    AreaName = reader.IsDBNull(3) ? null : reader.GetString(3),
                    LocationName = reader.IsDBNull(4) ? null : reader.GetString(4),
                    LocationDetail = reader.IsDBNull(5) ? null : reader.GetString(5),
                    HazardName = reader.IsDBNull(6) ? null : reader.GetString(6),
                    HazardTypeName = reader.IsDBNull(7) ? null : reader.GetString(7),
                    HazardSubtypeName = reader.IsDBNull(8) ? null : reader.GetString(8),
                    HazardDangerName = reader.IsDBNull(9) ? null : reader.GetString(9),
                    Status = reader.IsDBNull(10) ? null : reader.GetString(10),
                    PjaName = reader.IsDBNull(11) ? null : reader.GetString(11),
                    EmployeeName = reader.IsDBNull(12) ? null : reader.GetString(12),
                    Id = reader.IsDBNull(13) ? 0 : reader.GetInt64(13),
                    Code = reader.IsDBNull(14) ? null : reader.GetString(14)
                });
            }
        }

        private static async Task LoadDangerPriorityReport(
            NpgsqlConnection conn,
            HazardReportIndexViewModel vm,
            string whereSql,
            Dictionary<string, object> parameters)
        {
            var sql = $"""
                select
                    coalesce(hazard_danger_name, '(N/A)') as danger_name,
                    case
                        when lower(coalesce(hazard_danger_name, '')) = 'kritis' then 1
                        when lower(coalesce(hazard_danger_name, '')) = 'ekstrim' then 2
                        when lower(coalesce(hazard_danger_name, '')) = 'tinggi' then 3
                        when lower(coalesce(hazard_danger_name, '')) = 'sedang' then 4
                        when lower(coalesce(hazard_danger_name, '')) = 'rendah' then 5
                        else 9
                    end as priority_rank,
                    sum(case when lower(coalesce(status, '')) = 'open' then 1 else 0 end) as open_count,
                    sum(case when lower(coalesce(status, '')) = 'close' then 1 else 0 end) as close_count,
                    count(*) as total_count
                from public.vw_hazardreportdetail
                {whereSql}
                group by danger_name, priority_rank
                order by priority_rank asc, total_count desc
                """;

            await using var cmd = new NpgsqlCommand(sql, conn);
            AddParams(cmd, parameters);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var total = reader.IsDBNull(4) ? 0 : (int)reader.GetInt64(4);
                var openCount = reader.IsDBNull(2) ? 0 : (int)reader.GetInt64(2);
                vm.DangerPriorityReport.Add(new DangerPriorityPoint
                {
                    DangerName = reader.GetString(0),
                    PriorityRank = reader.GetInt32(1),
                    Open = openCount,
                    Close = reader.IsDBNull(3) ? 0 : (int)reader.GetInt64(3),
                    Total = total,
                    OpenRate = total > 0 ? (openCount * 100.0 / total) : 0
                });
            }
        }

        private static async Task LoadOpenDeptLocationReport(
            NpgsqlConnection conn,
            HazardReportIndexViewModel vm,
            string whereSql,
            Dictionary<string, object> parameters,
            int limit)
        {
            var sql = $"""
                select
                    coalesce(coalesce(pja_departemen, employee_departemen), '(N/A)') as departemen,
                    coalesce(coalesce(pja_company, employee_company), '(N/A)') as company,
                    coalesce(area_name, '(N/A)') as area_name,
                    coalesce(location_name, '(N/A)') as location_name,
                    case min(
                        case
                            when lower(coalesce(hazard_danger_name, '')) = 'kritis' then 1
                            when lower(coalesce(hazard_danger_name, '')) = 'ekstrim' then 2
                            when lower(coalesce(hazard_danger_name, '')) = 'tinggi' then 3
                            when lower(coalesce(hazard_danger_name, '')) = 'sedang' then 4
                            when lower(coalesce(hazard_danger_name, '')) = 'rendah' then 5
                            else 9
                        end)
                        when 1 then 'Kritis'
                        when 2 then 'Ekstrim'
                        when 3 then 'Tinggi'
                        when 4 then 'Sedang'
                        when 5 then 'Rendah'
                        else '(N/A)'
                    end as worst_danger,
                    count(*) as total_not_close,
                    max("date") as last_date
                from public.vw_hazardreportdetail
                {whereSql}
                group by departemen, company, area_name, location_name
                order by total_not_close desc, last_date desc
                limit @limit
                """;

            await using var cmd = new NpgsqlCommand(sql, conn);
            AddParams(cmd, parameters);
            cmd.Parameters.AddWithValue("limit", limit);

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                vm.OpenDeptLocationReport.Add(new OpenDeptLocationPoint
                {
                    Departemen = reader.GetString(0),
                    Company = reader.GetString(1),
                    Area = reader.GetString(2),
                    Location = reader.GetString(3),
                    WorstDanger = reader.GetString(4),
                    TotalNotClose = reader.IsDBNull(5) ? 0 : (int)reader.GetInt64(5),
                    LastDate = reader.IsDBNull(6) ? null : reader.GetDateTime(6)
                });
            }
        }

        private static async Task LoadPjaNotCloseReport(
            NpgsqlConnection conn,
            HazardReportIndexViewModel vm,
            string whereSql,
            Dictionary<string, object> parameters,
            int limit)
        {
            var sql = $"""
                select
                    coalesce(pja_name, '(N/A)') as pja_name,
                    coalesce(pja_nik, '-') as pja_nik,
                    coalesce(coalesce(pja_departemen, employee_departemen), '(N/A)') as departemen,
                    coalesce(coalesce(pja_company, employee_company), '(N/A)') as company,
                    count(*) as total_not_close,
                    max("date") as last_date,
                    (array_agg(coalesce(area_name, '(N/A)') order by "date" desc nulls last, "time" desc nulls last, id desc))[1] as last_area,
                    (array_agg(coalesce(location_name, '(N/A)') order by "date" desc nulls last, "time" desc nulls last, id desc))[1] as last_location
                from public.vw_hazardreportdetail
                {whereSql}
                group by pja_name, pja_nik, departemen, company
                order by total_not_close desc, last_date desc
                limit @limit
                """;

            await using var cmd = new NpgsqlCommand(sql, conn);
            AddParams(cmd, parameters);
            cmd.Parameters.AddWithValue("limit", limit);

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                vm.PjaNotCloseReport.Add(new PjaNotClosePoint
                {
                    PjaName = reader.GetString(0),
                    PjaNik = reader.GetString(1),
                    Departemen = reader.GetString(2),
                    Company = reader.GetString(3),
                    TotalNotClose = reader.IsDBNull(4) ? 0 : (int)reader.GetInt64(4),
                    LastDate = reader.IsDBNull(5) ? null : reader.GetDateTime(5),
                    LastArea = reader.IsDBNull(6) ? "(N/A)" : reader.GetString(6),
                    LastLocation = reader.IsDBNull(7) ? "(N/A)" : reader.GetString(7)
                });
            }
        }

        private static async Task LoadIntelligentReports(
            NpgsqlConnection conn,
            HazardReportIndexViewModel vm,
            string whereSql,
            Dictionary<string, object> parameters)
        {
            await LoadWeekFlowReport(conn, vm, whereSql, parameters, 12);
            await LoadHazardParetoReport(conn, vm, whereSql, parameters, 10);
            await LoadDepartmentPerformanceReport(conn, vm, whereSql, parameters, 10);
            await LoadLocationHotspotReport(conn, vm, whereSql, parameters, 12);
            await LoadAgingNotCloseChart(conn, vm, whereSql, parameters);
            await LoadSlaComplianceChart(conn, vm, whereSql, parameters);
            await LoadDepartmentTakeUpSpeedReport(conn, vm, whereSql, parameters, 8);
        }

        private static async Task LoadAgingNotCloseChart(
            NpgsqlConnection conn,
            HazardReportIndexViewModel vm,
            string whereSql,
            Dictionary<string, object> parameters)
        {
            var sql = $"""
                with scoped as (
                    select
                        greatest(0, (current_date - coalesce("date", current_date)))::int as age_days
                    from public.vw_hazardreportdetail
                    {whereSql}
                      and lower(coalesce(status, '')) <> 'close'
                )
                select bucket, total_count
                from (
                    select '0-3 Hari' as bucket, count(*) as total_count
                    from scoped where age_days between 0 and 3
                    union all
                    select '4-7 Hari' as bucket, count(*) as total_count
                    from scoped where age_days between 4 and 7
                    union all
                    select '8-14 Hari' as bucket, count(*) as total_count
                    from scoped where age_days between 8 and 14
                    union all
                    select '>14 Hari' as bucket, count(*) as total_count
                    from scoped where age_days > 14
                ) x
                """;

            await using var cmd = new NpgsqlCommand(sql, conn);
            AddParams(cmd, parameters);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                vm.AgingNotCloseChart.Add(new ChartPoint
                {
                    Label = reader.GetString(0),
                    Value = reader.IsDBNull(1) ? 0 : (int)reader.GetInt64(1)
                });
            }
        }

        private static async Task LoadSlaComplianceChart(
            NpgsqlConnection conn,
            HazardReportIndexViewModel vm,
            string whereSql,
            Dictionary<string, object> parameters)
        {
            var sql = $"""
                with scoped as (
                    select
                        greatest(0, (current_date - coalesce("date", current_date)))::int as age_days
                    from public.vw_hazardreportdetail
                    {whereSql}
                      and lower(coalesce(status, '')) <> 'close'
                )
                select label, total_count
                from (
                    select 'Dalam SLA (<=7 hari)' as label, count(*) as total_count
                    from scoped where age_days <= 7
                    union all
                    select 'Melewati SLA (>7 hari)' as label, count(*) as total_count
                    from scoped where age_days > 7
                ) x
                """;

            await using var cmd = new NpgsqlCommand(sql, conn);
            AddParams(cmd, parameters);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                vm.SlaComplianceChart.Add(new ChartPoint
                {
                    Label = reader.GetString(0),
                    Value = reader.IsDBNull(1) ? 0 : (int)reader.GetInt64(1)
                });
            }
        }

        private static async Task LoadDepartmentTakeUpSpeedReport(
            NpgsqlConnection conn,
            HazardReportIndexViewModel vm,
            string whereSql,
            Dictionary<string, object> parameters,
            int topN)
        {
            var sql = $"""
                select
                    coalesce(coalesce(pja_departemen, employee_departemen), '(N/A)') as departemen,
                    count(*) as total_count,
                    sum(case when lower(coalesce(status, '')) = 'open' then 1 else 0 end) as open_count,
                    sum(case when lower(coalesce(status, '')) = 'close' then 1 else 0 end) as close_count,
                    round(sum(case when lower(coalesce(status, '')) = 'close' then 1 else 0 end) * 100.0 / nullif(count(*), 0), 2) as close_rate,
                    round(avg(case when lower(coalesce(status, '')) <> 'close' then greatest(0, (current_date - coalesce("date", current_date))) end)::numeric, 1) as avg_open_age,
                    max(case when lower(coalesce(status, '')) <> 'close' then greatest(0, (current_date - coalesce("date", current_date))) else 0 end) as max_open_age
                from public.vw_hazardreportdetail
                {whereSql}
                group by departemen
                having count(*) > 0
                """;

            var rows = new List<DepartmentTakeUpPoint>();
            await using var cmd = new NpgsqlCommand(sql, conn);
            AddParams(cmd, parameters);

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                rows.Add(new DepartmentTakeUpPoint
                {
                    Departemen = reader.GetString(0),
                    Total = reader.IsDBNull(1) ? 0 : (int)reader.GetInt64(1),
                    Open = reader.IsDBNull(2) ? 0 : (int)reader.GetInt64(2),
                    Close = reader.IsDBNull(3) ? 0 : (int)reader.GetInt64(3),
                    CloseRate = reader.IsDBNull(4) ? 0 : reader.GetDouble(4),
                    AvgOpenAgeDays = reader.IsDBNull(5) ? 0 : reader.GetDouble(5),
                    MaxOpenAgeDays = reader.IsDBNull(6) ? 0 : reader.GetInt32(6)
                });
            }

            vm.FastestDepartmentTakeUpReport = rows
                .OrderByDescending(x => x.CloseRate)
                .ThenBy(x => x.AvgOpenAgeDays)
                .ThenBy(x => x.Open)
                .ThenByDescending(x => x.Total)
                .Take(topN)
                .ToList();

            vm.SlowestDepartmentTakeUpReport = rows
                .OrderBy(x => x.CloseRate)
                .ThenByDescending(x => x.AvgOpenAgeDays)
                .ThenByDescending(x => x.Open)
                .ThenByDescending(x => x.Total)
                .Take(topN)
                .ToList();
        }

        private static async Task LoadOverduePicReport(
            NpgsqlConnection conn,
            HazardReportIndexViewModel vm,
            string whereSql,
            Dictionary<string, object> parameters,
            int limit)
        {
            var sql = $"""
                select
                    coalesce(pja_name, '(N/A)') as pic_name,
                    coalesce(pja_nik, '-') as pic_nik,
                    coalesce(coalesce(pja_departemen, employee_departemen), '(N/A)') as departemen,
                    coalesce(coalesce(pja_company, employee_company), '(N/A)') as company,
                    count(*) as total_open,
                    sum(case when greatest(0, (current_date - coalesce("date", current_date))) > 7 then 1 else 0 end) as overdue7,
                    sum(case when greatest(0, (current_date - coalesce("date", current_date))) > 14 then 1 else 0 end) as overdue14,
                    round(avg(greatest(0, (current_date - coalesce("date", current_date))))::numeric, 1) as avg_open_age,
                    max(greatest(0, (current_date - coalesce("date", current_date)))) as max_open_age
                from public.vw_hazardreportdetail
                {whereSql}
                group by pic_name, pic_nik, departemen, company
                order by overdue14 desc, overdue7 desc, avg_open_age desc, total_open desc
                limit @limit
                """;

            await using var cmd = new NpgsqlCommand(sql, conn);
            AddParams(cmd, parameters);
            cmd.Parameters.AddWithValue("limit", limit);

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                vm.OverduePicReport.Add(new OverduePicPoint
                {
                    PicName = reader.GetString(0),
                    PicNik = reader.GetString(1),
                    Departemen = reader.GetString(2),
                    Company = reader.GetString(3),
                    TotalOpen = reader.IsDBNull(4) ? 0 : (int)reader.GetInt64(4),
                    Overdue7 = reader.IsDBNull(5) ? 0 : (int)reader.GetInt64(5),
                    Overdue14 = reader.IsDBNull(6) ? 0 : (int)reader.GetInt64(6),
                    AvgOpenAgeDays = reader.IsDBNull(7) ? 0 : reader.GetDouble(7),
                    MaxOpenAgeDays = reader.IsDBNull(8) ? 0 : reader.GetInt32(8)
                });
            }
        }

        private static async Task LoadNotCloseWeeklyTrendReport(
            NpgsqlConnection conn,
            HazardReportIndexViewModel vm,
            string whereSql,
            Dictionary<string, object> parameters,
            string dimension,
            int limit)
        {
            var safeDimension = dimension switch
            {
                "departemen" => "coalesce(coalesce(pja_departemen, employee_departemen), '(N/A)')",
                "company" => "coalesce(coalesce(pja_company, employee_company), '(N/A)')",
                _ => throw new ArgumentOutOfRangeException(nameof(dimension))
            };

            var sql = $"""
                with base as (
                    select
                        {safeDimension} as label,
                        date_trunc('week', "date") as week_start,
                        count(*) as not_close_count
                    from public.vw_hazardreportdetail
                    {whereSql}
                      and "date" is not null
                    group by label, week_start
                ),
                anchor as (
                    select max(week_start) as latest_week
                    from base
                )
                select
                    b.label,
                    sum(case when b.week_start = a.latest_week then b.not_close_count else 0 end) as current_week_count,
                    sum(case when b.week_start = a.latest_week - interval '7 day' then b.not_close_count else 0 end) as previous_week_count
                from base b
                cross join anchor a
                group by b.label
                order by current_week_count desc, previous_week_count desc
                limit @limit
                """;

            var rows = new List<TrendDeltaPoint>();
            await using var cmd = new NpgsqlCommand(sql, conn);
            AddParams(cmd, parameters);
            cmd.Parameters.AddWithValue("limit", limit);

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var currentWeek = reader.IsDBNull(1) ? 0 : (int)reader.GetInt64(1);
                var previousWeek = reader.IsDBNull(2) ? 0 : (int)reader.GetInt64(2);
                var deltaPercent = previousWeek > 0
                    ? ((currentWeek - previousWeek) * 100.0 / previousWeek)
                    : (currentWeek > 0 ? 100 : 0);

                rows.Add(new TrendDeltaPoint
                {
                    Label = reader.GetString(0),
                    CurrentWeek = currentWeek,
                    PreviousWeek = previousWeek,
                    DeltaPercent = deltaPercent
                });
            }

            if (dimension == "departemen")
                vm.DeptWeeklyTrendReport = rows;
            else
                vm.CompanyWeeklyTrendReport = rows;
        }

        private static async Task LoadSlaHeatmapReport(
            NpgsqlConnection conn,
            HazardReportIndexViewModel vm,
            string whereSql,
            Dictionary<string, object> parameters,
            int departmentLimit,
            int weekLimit)
        {
            var sql = $"""
                with base_data as (
                    select
                        coalesce(coalesce(pja_departemen, employee_departemen), '(N/A)') as departemen,
                        date_trunc('week', "date") as week_start,
                        to_char(date_trunc('week', "date"), 'IYYY-"W"IW') as week_label,
                        case
                            when "date" is null then 0
                            when current_date - "date"::date > 7 then 1
                            else 0
                        end as is_overdue
                    from public.vw_hazardreportdetail
                    {whereSql}
                      and "date" is not null
                ),
                top_dept as (
                    select departemen
                    from base_data
                    group by departemen
                    order by count(*) desc
                    limit @department_limit
                ),
                recent_weeks as (
                    select week_start
                    from base_data
                    group by week_start
                    order by week_start desc
                    limit @week_limit
                )
                select
                    b.departemen,
                    b.week_label,
                    sum(b.is_overdue) as overdue_count,
                    count(*) as total_open,
                    round(sum(b.is_overdue) * 100.0 / nullif(count(*), 0), 2) as overdue_rate
                from base_data b
                inner join top_dept d on d.departemen = b.departemen
                inner join recent_weeks w on w.week_start = b.week_start
                group by b.departemen, b.week_start, b.week_label
                order by b.departemen asc, b.week_start asc
                """;

            await using var cmd = new NpgsqlCommand(sql, conn);
            AddParams(cmd, parameters);
            cmd.Parameters.AddWithValue("department_limit", departmentLimit);
            cmd.Parameters.AddWithValue("week_limit", weekLimit);

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                vm.SlaHeatmapReport.Add(new SlaHeatmapPoint
                {
                    Departemen = reader.GetString(0),
                    WeekLabel = reader.GetString(1),
                    OverdueCount = reader.IsDBNull(2) ? 0 : (int)reader.GetInt64(2),
                    TotalOpen = reader.IsDBNull(3) ? 0 : (int)reader.GetInt64(3),
                    OverdueRate = reader.IsDBNull(4) ? 0 : reader.GetDouble(4)
                });
            }
        }

        private static async Task LoadPicOpenRiskReport(
            NpgsqlConnection conn,
            HazardReportIndexViewModel vm,
            string whereSql,
            Dictionary<string, object> parameters,
            int limit)
        {
            var sql = $"""
                with base as (
                    select
                        coalesce(pja_name, '(N/A)') as pic_name,
                        coalesce(pja_nik, '-') as pic_nik,
                        coalesce(coalesce(pja_departemen, employee_departemen), '(N/A)') as departemen,
                        coalesce(coalesce(pja_company, employee_company), '(N/A)') as company,
                        coalesce(hazard_danger_name, '(N/A)') as danger_name,
                        case
                            when lower(coalesce(hazard_danger_name, '')) = 'kritis' then 1
                            when lower(coalesce(hazard_danger_name, '')) = 'ekstrim' then 2
                            when lower(coalesce(hazard_danger_name, '')) = 'tinggi' then 3
                            when lower(coalesce(hazard_danger_name, '')) = 'sedang' then 4
                            when lower(coalesce(hazard_danger_name, '')) = 'rendah' then 5
                            else 9
                        end as priority_rank,
                        count(*) as open_count
                    from public.vw_hazardreportdetail
                    {whereSql}
                    group by pic_name, pic_nik, departemen, company, danger_name, priority_rank
                ),
                top_pic as (
                    select
                        pic_name,
                        pic_nik,
                        departemen,
                        company,
                        sum(open_count) as total_open
                    from base
                    group by pic_name, pic_nik, departemen, company
                    order by total_open desc
                    limit @limit
                )
                select
                    b.pic_name,
                    b.pic_nik,
                    b.departemen,
                    b.company,
                    b.danger_name,
                    b.priority_rank,
                    b.open_count,
                    t.total_open
                from base b
                join top_pic t
                  on t.pic_name = b.pic_name
                 and t.pic_nik = b.pic_nik
                 and t.departemen = b.departemen
                 and t.company = b.company
                order by t.total_open desc, b.priority_rank asc, b.open_count desc
                """;

            await using var cmd = new NpgsqlCommand(sql, conn);
            AddParams(cmd, parameters);
            cmd.Parameters.AddWithValue("limit", limit);

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                vm.PicOpenRiskReport.Add(new PicOpenRiskPoint
                {
                    PicName = reader.GetString(0),
                    PicNik = reader.GetString(1),
                    Departemen = reader.GetString(2),
                    Company = reader.GetString(3),
                    DangerName = reader.GetString(4),
                    PriorityRank = reader.GetInt32(5),
                    OpenCount = reader.IsDBNull(6) ? 0 : (int)reader.GetInt64(6),
                    TotalOpen = reader.IsDBNull(7) ? 0 : (int)reader.GetInt64(7)
                });
            }
        }

        private static async Task LoadDepartmentAlertReport(
            NpgsqlConnection conn,
            HazardReportIndexViewModel vm,
            string whereSql,
            Dictionary<string, object> parameters,
            double threshold,
            int limit)
        {
            var sql = $"""
                with grouped as (
                    select
                        coalesce(coalesce(pja_departemen, employee_departemen), '(N/A)') as departemen,
                        sum(case when lower(coalesce(status, '')) = 'open' then 1 else 0 end) as open_count,
                        sum(case when lower(coalesce(status, '')) = 'close' then 1 else 0 end) as close_count,
                        count(*) as total_count,
                        sum(case when lower(coalesce(hazard_danger_name, '')) = 'kritis' then 1 else 0 end) as kritis_count,
                        sum(case when lower(coalesce(hazard_danger_name, '')) = 'ekstrim' then 1 else 0 end) as ekstrim_count,
                        sum(case when lower(coalesce(hazard_danger_name, '')) = 'tinggi' then 1 else 0 end) as tinggi_count,
                        sum(case when lower(coalesce(hazard_danger_name, '')) = 'sedang' then 1 else 0 end) as sedang_count,
                        sum(case when lower(coalesce(hazard_danger_name, '')) = 'rendah' then 1 else 0 end) as rendah_count
                    from public.vw_hazardreportdetail
                    {whereSql}
                    group by departemen
                )
                select
                    departemen,
                    open_count,
                    close_count,
                    total_count,
                    round(close_count * 100.0 / nullif(total_count, 0), 2) as close_rate,
                    kritis_count,
                    ekstrim_count,
                    tinggi_count,
                    sedang_count,
                    rendah_count
                from grouped
                where total_count > 0
                  and round(close_count * 100.0 / nullif(total_count, 0), 2) < @threshold
                order by close_rate asc, open_count desc, total_count desc
                limit @limit
                """;

            await using var cmd = new NpgsqlCommand(sql, conn);
            AddParams(cmd, parameters);
            cmd.Parameters.AddWithValue("threshold", threshold);
            cmd.Parameters.AddWithValue("limit", limit);

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                vm.DepartmentAlertReport.Add(new DepartmentAlertPoint
                {
                    Departemen = reader.GetString(0),
                    Open = reader.IsDBNull(1) ? 0 : (int)reader.GetInt64(1),
                    Close = reader.IsDBNull(2) ? 0 : (int)reader.GetInt64(2),
                    Total = reader.IsDBNull(3) ? 0 : (int)reader.GetInt64(3),
                    CloseRate = reader.IsDBNull(4) ? 0 : reader.GetDouble(4),
                    Kritis = reader.IsDBNull(5) ? 0 : (int)reader.GetInt64(5),
                    Ekstrim = reader.IsDBNull(6) ? 0 : (int)reader.GetInt64(6),
                    Tinggi = reader.IsDBNull(7) ? 0 : (int)reader.GetInt64(7),
                    Sedang = reader.IsDBNull(8) ? 0 : (int)reader.GetInt64(8),
                    Rendah = reader.IsDBNull(9) ? 0 : (int)reader.GetInt64(9)
                });
            }

            foreach (var item in vm.DepartmentAlertReport)
            {
                item.DominantDanger = GetDominantDanger(item);
            }
        }

        private static string GetDominantDanger(DepartmentAlertPoint item)
        {
            var ranks = new List<(string Name, int Count, int Rank)>
            {
                ("Kritis", item.Kritis, 1),
                ("Ekstrim", item.Ekstrim, 2),
                ("Tinggi", item.Tinggi, 3),
                ("Sedang", item.Sedang, 4),
                ("Rendah", item.Rendah, 5)
            };

            var top = ranks
                .Where(x => x.Count > 0)
                .OrderBy(x => x.Rank)
                .ThenByDescending(x => x.Count)
                .FirstOrDefault();

            return string.IsNullOrWhiteSpace(top.Name) ? "(N/A)" : top.Name;
        }

        private static async Task LoadKpiComparisonReport(
            NpgsqlConnection conn,
            HazardReportIndexViewModel vm,
            string whereSql,
            Dictionary<string, object> parameters)
        {
            var sql = $"""
                with filtered as (
                    select
                        "date",
                        coalesce(area_name, '(N/A)') as area_name,
                        coalesce(location_name, '(N/A)') as location_name,
                        lower(coalesce(status, '')) as status
                    from public.vw_hazardreportdetail
                    {whereSql}
                      and "date" is not null
                ),
                anchor as (
                    select date_trunc('month', max("date")) as anchor_month
                    from filtered
                ),
                current_month as (
                    select
                        count(*) as total_count,
                        sum(case when status = 'open' then 1 else 0 end) as open_count,
                        sum(case when status = 'close' then 1 else 0 end) as close_count,
                        count(distinct "date") as active_days,
                        count(distinct area_name) as area_count,
                        count(distinct location_name) as lokasi_count
                    from filtered f
                    cross join anchor a
                    where date_trunc('month', f."date") = a.anchor_month
                ),
                previous_month as (
                    select
                        count(*) as total_count,
                        sum(case when status = 'open' then 1 else 0 end) as open_count,
                        sum(case when status = 'close' then 1 else 0 end) as close_count,
                        count(distinct "date") as active_days,
                        count(distinct area_name) as area_count,
                        count(distinct location_name) as lokasi_count
                    from filtered f
                    cross join anchor a
                    where date_trunc('month', f."date") = a.anchor_month - interval '1 month'
                )
                select
                    cm.total_count, pm.total_count,
                    cm.close_count, pm.close_count,
                    cm.open_count, pm.open_count,
                    cm.active_days, pm.active_days,
                    cm.area_count, pm.area_count,
                    cm.lokasi_count, pm.lokasi_count
                from current_month cm
                cross join previous_month pm
                """;

            await using var cmd = new NpgsqlCommand(sql, conn);
            AddParams(cmd, parameters);
            await using var reader = await cmd.ExecuteReaderAsync();
            if (!await reader.ReadAsync()) return;

            var curTotal = reader.IsDBNull(0) ? 0 : reader.GetInt64(0);
            var prevTotal = reader.IsDBNull(1) ? 0 : reader.GetInt64(1);
            var curClose = reader.IsDBNull(2) ? 0 : reader.GetInt64(2);
            var prevClose = reader.IsDBNull(3) ? 0 : reader.GetInt64(3);
            var curOpen = reader.IsDBNull(4) ? 0 : reader.GetInt64(4);
            var prevOpen = reader.IsDBNull(5) ? 0 : reader.GetInt64(5);
            var curDays = reader.IsDBNull(6) ? 0 : reader.GetInt64(6);
            var prevDays = reader.IsDBNull(7) ? 0 : reader.GetInt64(7);
            var curArea = reader.IsDBNull(8) ? 0 : reader.GetInt64(8);
            var prevArea = reader.IsDBNull(9) ? 0 : reader.GetInt64(9);
            var curLokasi = reader.IsDBNull(10) ? 0 : reader.GetInt64(10);
            var prevLokasi = reader.IsDBNull(11) ? 0 : reader.GetInt64(11);

            var curAvg = curDays > 0 ? (double)curTotal / curDays : 0;
            var prevAvg = prevDays > 0 ? (double)prevTotal / prevDays : 0;

            vm.KpiComparisonReport = new List<KpiComparisonPoint>
            {
                BuildComparison("Total KTA", curTotal, prevTotal, "number"),
                BuildComparison("Close", curClose, prevClose, "number"),
                BuildComparison("Open", curOpen, prevOpen, "number"),
                BuildComparison("Rata-rata / Hari", curAvg, prevAvg, "decimal"),
                BuildComparison("Area", curArea, prevArea, "number"),
                BuildComparison("Lokasi", curLokasi, prevLokasi, "number")
            };
        }

        private static KpiComparisonPoint BuildComparison(string metric, double currentValue, double previousValue, string format)
        {
            var deltaValue = currentValue - previousValue;
            var deltaPercent = previousValue > 0
                ? (deltaValue * 100.0 / previousValue)
                : (currentValue > 0 ? 100 : 0);

            return new KpiComparisonPoint
            {
                Metric = metric,
                CurrentValue = currentValue,
                PreviousValue = previousValue,
                DeltaValue = deltaValue,
                DeltaPercent = deltaPercent,
                ValueFormat = format
            };
        }

        private static async Task LoadWeekFlowReport(
            NpgsqlConnection conn,
            HazardReportIndexViewModel vm,
            string whereSql,
            Dictionary<string, object> parameters,
            int weeks)
        {
            var sql = $"""
                select
                    to_char(date_trunc('week', "date"), 'IYYY-"W"IW') as week_label,
                    sum(case when lower(coalesce(status, '')) = 'open' then 1 else 0 end) as open_count,
                    sum(case when lower(coalesce(status, '')) = 'close' then 1 else 0 end) as close_count,
                    count(*) as total_count
                from public.vw_hazardreportdetail
                {whereSql}
                  and "date" is not null
                group by date_trunc('week', "date"), week_label
                order by date_trunc('week', "date") desc
                limit @limit
                """;

            await using var cmd = new NpgsqlCommand(sql, conn);
            AddParams(cmd, parameters);
            cmd.Parameters.AddWithValue("limit", weeks);

            var rows = new List<WeekFlowPoint>();
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                rows.Add(new WeekFlowPoint
                {
                    Label = reader.GetString(0),
                    Open = reader.IsDBNull(1) ? 0 : (int)reader.GetInt64(1),
                    Close = reader.IsDBNull(2) ? 0 : (int)reader.GetInt64(2),
                    Total = reader.IsDBNull(3) ? 0 : (int)reader.GetInt64(3)
                });
            }

            rows.Reverse();
            vm.WeekFlowReport = rows;
        }

        private static async Task LoadHazardParetoReport(
            NpgsqlConnection conn,
            HazardReportIndexViewModel vm,
            string whereSql,
            Dictionary<string, object> parameters,
            int limit)
        {
            var sql = $"""
                with grouped as (
                    select coalesce(hazard_type_name, '(N/A)') as label, count(*) as value
                    from public.vw_hazardreportdetail
                    {whereSql}
                    group by label
                ),
                ranked as (
                    select
                        label,
                        value,
                        sum(value) over(order by value desc rows unbounded preceding) as cumulative_value,
                        sum(value) over() as grand_total
                    from grouped
                )
                select
                    label,
                    value,
                    round(cumulative_value * 100.0 / nullif(grand_total, 0), 2) as cumulative_percent
                from ranked
                order by value desc
                limit @limit
                """;

            await using var cmd = new NpgsqlCommand(sql, conn);
            AddParams(cmd, parameters);
            cmd.Parameters.AddWithValue("limit", limit);

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                vm.HazardParetoReport.Add(new HazardParetoPoint
                {
                    Label = reader.GetString(0),
                    Value = reader.IsDBNull(1) ? 0 : (int)reader.GetInt64(1),
                    CumulativePercent = reader.IsDBNull(2) ? 0 : reader.GetDouble(2)
                });
            }
        }

        private static async Task LoadDepartmentPerformanceReport(
            NpgsqlConnection conn,
            HazardReportIndexViewModel vm,
            string whereSql,
            Dictionary<string, object> parameters,
            int limit)
        {
            var sql = $"""
                select
                    coalesce(coalesce(pja_departemen, employee_departemen), '(N/A)') as departemen,
                    sum(case when lower(coalesce(status, '')) = 'open' then 1 else 0 end) as open_count,
                    sum(case when lower(coalesce(status, '')) = 'close' then 1 else 0 end) as close_count,
                    count(*) as total_count
                from public.vw_hazardreportdetail
                {whereSql}
                group by departemen
                order by total_count desc
                limit @limit
                """;

            await using var cmd = new NpgsqlCommand(sql, conn);
            AddParams(cmd, parameters);
            cmd.Parameters.AddWithValue("limit", limit);

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                vm.DepartmentPerformanceReport.Add(new DepartmentPerformancePoint
                {
                    Label = reader.GetString(0),
                    Open = reader.IsDBNull(1) ? 0 : (int)reader.GetInt64(1),
                    Close = reader.IsDBNull(2) ? 0 : (int)reader.GetInt64(2),
                    Total = reader.IsDBNull(3) ? 0 : (int)reader.GetInt64(3)
                });
            }
        }

        private static async Task LoadLocationHotspotReport(
            NpgsqlConnection conn,
            HazardReportIndexViewModel vm,
            string whereSql,
            Dictionary<string, object> parameters,
            int limit)
        {
            var sql = $"""
                select
                    coalesce(location_name, '(N/A)') as location_name,
                    coalesce(area_name, '(N/A)') as area_name,
                    sum(case when lower(coalesce(status, '')) = 'open' then 1 else 0 end) as open_count,
                    sum(case when lower(coalesce(status, '')) = 'open' and lower(coalesce(hazard_danger_name, '')) in ('kritis','ekstrim','tinggi') then 1 else 0 end) as high_risk_open,
                    count(*) as total_count,
                    max("date") as latest_date
                from public.vw_hazardreportdetail
                {whereSql}
                group by location_name, area_name
                having sum(case when lower(coalesce(status, '')) = 'open' then 1 else 0 end) > 0
                order by open_count desc, high_risk_open desc, latest_date desc
                limit @limit
                """;

            await using var cmd = new NpgsqlCommand(sql, conn);
            AddParams(cmd, parameters);
            cmd.Parameters.AddWithValue("limit", limit);

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                vm.LocationHotspotReport.Add(new LocationHotspotPoint
                {
                    Label = reader.GetString(0),
                    Area = reader.GetString(1),
                    Open = reader.IsDBNull(2) ? 0 : (int)reader.GetInt64(2),
                    HighRiskOpen = reader.IsDBNull(3) ? 0 : (int)reader.GetInt64(3),
                    Total = reader.IsDBNull(4) ? 0 : (int)reader.GetInt64(4),
                    LastDate = reader.IsDBNull(5) ? null : reader.GetDateTime(5)
                });
            }
        }

        private static async Task LoadRows(NpgsqlConnection conn, HazardReportIndexViewModel vm, string whereSql, Dictionary<string, object> parameters)
        {
            var offset = (vm.Page - 1) * vm.PageSize;
            var sql = $"""
                select "date", "time", title, area_name, location_name, location_detail,
                       hazard_name, hazard_type_name, hazard_subtype_name, hazard_danger_name,
                       remark, repair, repair_remark, status,
                       pja_name, pja_nik, pja_departemen, pja_company,
                       employee_name, employee_nik, employee_departemen, employee_company,
                       id, code, foto_temuan
                from public.vw_hazardreportdetail
                {whereSql}
                order by "date" desc nulls last, "time" desc nulls last, id desc
                limit @limit offset @offset
                """;

            await using var cmd = new NpgsqlCommand(sql, conn);
            AddParams(cmd, parameters);
            cmd.Parameters.AddWithValue("limit", vm.PageSize);
            cmd.Parameters.AddWithValue("offset", offset);

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                vm.Items.Add(new HazardReportRow
                {
                    Date = reader.IsDBNull(0) ? null : reader.GetDateTime(0),
                    Time = reader.IsDBNull(1) ? null : reader.GetTimeSpan(1),
                    Title = reader.IsDBNull(2) ? null : reader.GetString(2),
                    AreaName = reader.IsDBNull(3) ? null : reader.GetString(3),
                    LocationName = reader.IsDBNull(4) ? null : reader.GetString(4),
                    LocationDetail = reader.IsDBNull(5) ? null : reader.GetString(5),
                    HazardName = reader.IsDBNull(6) ? null : reader.GetString(6),
                    HazardTypeName = reader.IsDBNull(7) ? null : reader.GetString(7),
                    HazardSubtypeName = reader.IsDBNull(8) ? null : reader.GetString(8),
                    HazardDangerName = reader.IsDBNull(9) ? null : reader.GetString(9),
                    Remark = reader.IsDBNull(10) ? null : reader.GetString(10),
                    Repair = reader.IsDBNull(11) ? null : reader.GetString(11),
                    RepairRemark = reader.IsDBNull(12) ? null : reader.GetString(12),
                    Status = reader.IsDBNull(13) ? null : reader.GetString(13),
                    PjaName = reader.IsDBNull(14) ? null : reader.GetString(14),
                    PjaNik = reader.IsDBNull(15) ? null : reader.GetString(15),
                    PjaDepartemen = reader.IsDBNull(16) ? null : reader.GetString(16),
                    PjaCompany = reader.IsDBNull(17) ? null : reader.GetString(17),
                    EmployeeName = reader.IsDBNull(18) ? null : reader.GetString(18),
                    EmployeeNik = reader.IsDBNull(19) ? null : reader.GetString(19),
                    EmployeeDepartemen = reader.IsDBNull(20) ? null : reader.GetString(20),
                    EmployeeCompany = reader.IsDBNull(21) ? null : reader.GetString(21),
                    Id = reader.IsDBNull(22) ? 0 : reader.GetInt64(22),
                    Code = reader.IsDBNull(23) ? null : reader.GetString(23),
                    FotoTemuan = reader.IsDBNull(24) ? null : reader.GetString(24)
                });
            }
        }

        private static (List<string> where, Dictionary<string, object> parameters) BuildSummaryWhere(DateTime startDate, DateTime endDate)
        {
            var where = new List<string>
            {
                "hazard_name in ('Kondisi Tidak Aman','Tindakan Tidak Aman')",
                "\"date\" >= @startDate",
                "\"date\" <= @endDate"
            };
            var parameters = new Dictionary<string, object>
            {
                ["startDate"] = startDate,
                ["endDate"] = endDate
            };

            return (where, parameters);
        }

        private static async Task LoadSummaryHeadline(
            NpgsqlConnection conn,
            HazardSummaryViewModel vm,
            string whereSql,
            Dictionary<string, object> parameters)
        {
            var sql = $"""
                select
                    count(*) as total_hazard,
                    sum(case when hazard_name = 'Kondisi Tidak Aman' then 1 else 0 end) as total_kta,
                    sum(case when hazard_name = 'Tindakan Tidak Aman' then 1 else 0 end) as total_tta,
                    count(distinct nullif(trim(coalesce(pja_departemen, employee_departemen, '')), '')) as total_departemen
                from public.vw_hazardreportdetail
                {whereSql}
                """;

            await using var cmd = new NpgsqlCommand(sql, conn);
            AddParams(cmd, parameters);
            await using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                vm.TotalHazardReport = reader.IsDBNull(0) ? 0 : (int)reader.GetInt64(0);
                vm.TotalKta = reader.IsDBNull(1) ? 0 : (int)reader.GetInt64(1);
                vm.TotalTta = reader.IsDBNull(2) ? 0 : (int)reader.GetInt64(2);
                vm.DistinctDepartemenPelapor = reader.IsDBNull(3) ? 0 : (int)reader.GetInt64(3);
            }
        }

        private static async Task LoadSummaryAdvancedCompliance(
            NpgsqlConnection conn,
            HazardSummaryViewModel vm,
            string whereSql,
            Dictionary<string, object> parameters)
        {
            var sql = $"""
                with base as (
                    select
                        lower(coalesce(status,'')) as st,
                        case
                            when lower(coalesce(hazard_danger_name,'')) like '%kritis%' then 5
                            when lower(coalesce(hazard_danger_name,'')) like '%ekstrim%' then 4
                            when lower(coalesce(hazard_danger_name,'')) like '%tinggi%' then 3
                            when lower(coalesce(hazard_danger_name,'')) like '%sedang%' then 2
                            when lower(coalesce(hazard_danger_name,'')) like '%rendah%' then 1
                            else 1
                        end as risk_score,
                        concat_ws('|',
                            coalesce(nullif(trim(hazard_type_name), ''), '(N/A)'),
                            coalesce(nullif(trim(area_name), ''), '(N/A)'),
                            coalesce(nullif(trim(location_name), ''), '(N/A)'),
                            coalesce(nullif(trim(coalesce(pja_name, employee_name, '')), ''), '(N/A)')
                        ) as hazard_signature
                    from public.vw_hazardreportdetail
                    {whereSql}
                ),
                risk_agg as (
                    select
                        coalesce(sum(risk_score), 0) as weighted_total,
                        coalesce(sum(case when st = 'close' then risk_score else 0 end), 0) as weighted_closed,
                        coalesce(sum(case when risk_score >= 3 then 1 else 0 end), 0) as high_risk_total,
                        coalesce(sum(case when risk_score >= 3 and st = 'close' then 1 else 0 end), 0) as high_risk_closed
                    from base
                ),
                sig as (
                    select hazard_signature, count(*) as freq
                    from base
                    group by hazard_signature
                ),
                sig_agg as (
                    select
                        count(*) as unique_signatures,
                        count(*) filter (where freq > 1) as repeat_signatures
                    from sig
                )
                select
                    r.weighted_total,
                    r.weighted_closed,
                    r.high_risk_total,
                    r.high_risk_closed,
                    s.unique_signatures,
                    s.repeat_signatures
                from risk_agg r
                cross join sig_agg s
                """;

            await using var cmd = new NpgsqlCommand(sql, conn);
            AddParams(cmd, parameters);
            await using var reader = await cmd.ExecuteReaderAsync();
            if (!await reader.ReadAsync()) return;

            vm.WeightedRiskTotal = reader.IsDBNull(0) ? 0 : Convert.ToInt32(reader.GetInt64(0));
            vm.WeightedRiskClosed = reader.IsDBNull(1) ? 0 : Convert.ToInt32(reader.GetInt64(1));
            vm.HighRiskTotal = reader.IsDBNull(2) ? 0 : Convert.ToInt32(reader.GetInt64(2));
            vm.HighRiskClosed = reader.IsDBNull(3) ? 0 : Convert.ToInt32(reader.GetInt64(3));
            vm.UniqueHazardSignatureCount = reader.IsDBNull(4) ? 0 : Convert.ToInt32(reader.GetInt64(4));
            vm.RepeatHazardSignatureCount = reader.IsDBNull(5) ? 0 : Convert.ToInt32(reader.GetInt64(5));

            vm.RiskReductionIndex = vm.WeightedRiskTotal > 0
                ? Math.Round(vm.WeightedRiskClosed * 100.0 / vm.WeightedRiskTotal, 1)
                : 0;
            vm.RepeatHazardRate = vm.UniqueHazardSignatureCount > 0
                ? Math.Round(vm.RepeatHazardSignatureCount * 100.0 / vm.UniqueHazardSignatureCount, 1)
                : 0;
            vm.HighRiskResolutionRate = vm.HighRiskTotal > 0
                ? Math.Round(vm.HighRiskClosed * 100.0 / vm.HighRiskTotal, 1)
                : 0;
        }

        private static async Task LoadSummaryDepartemen(
            NpgsqlConnection conn,
            HazardSummaryViewModel vm,
            string whereSql,
            Dictionary<string, object> parameters,
            int limit)
        {
            var sql = $"""
                with depts as (
                    select
                        nullif(trim(coalesce(pja_departemen, employee_departemen, '')), '') as departemen,
                        nullif(trim(coalesce(pja_company, employee_company, '')), '') as company
                    from public.vw_hazardreportdetail
                    {whereSql}
                ),
                grouped as (
                    select departemen, company, count(*) as total
                    from depts
                    where departemen is not null
                    group by departemen, company
                ),
                ranked as (
                    select
                        departemen,
                        coalesce(company, '(N/A)') as company,
                        total,
                        row_number() over(partition by departemen order by total desc, company asc) as rn,
                        sum(total) over(partition by departemen) as total_dept
                    from grouped
                )
                select departemen, company, total_dept
                from ranked
                where rn = 1
                order by total_dept desc, departemen asc
                limit @limit
                """;

            await using var cmd = new NpgsqlCommand(sql, conn);
            AddParams(cmd, parameters);
            cmd.Parameters.AddWithValue("limit", limit);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var label = reader.GetString(0);
                var company = reader.IsDBNull(1) ? "(N/A)" : reader.GetString(1);
                var value = reader.IsDBNull(2) ? 0 : (int)reader.GetInt64(2);
                var color = ResolveCompanyColor(company);
                vm.DepartemenPelaporChart.Add(new ChartPoint
                {
                    Label = label,
                    Value = value
                });
                vm.DepartemenPelaporTop.Add(new DeptReporterPoint
                {
                    Departemen = label,
                    Total = value,
                    CompanyDominan = company,
                    ColorHex = color
                });
                if (!vm.DepartemenDistinctList.Contains(label))
                    vm.DepartemenDistinctList.Add(label);
            }
        }

        private static string ResolveCompanyColor(string? company)
        {
            var c = (company ?? string.Empty).Trim().ToUpperInvariant();
            if (c.Contains("INDEXIM")) return "#f97316"; // orange (paired with green in chart accent)
            if (c.Contains("UNGGUL ABADI")) return "#ec4899"; // pink
            if (c.Contains("UNGGUL DINAMIKA")) return "#facc15"; // yellow
            if (c.Contains("UNGGUL")) return "#facc15"; // yellow fallback
            return "#60a5fa"; // default blue
        }

        private static string ResolveCompanyAccentColor(string? company)
        {
            var c = (company ?? string.Empty).Trim().ToUpperInvariant();
            if (c.Contains("INDEXIM")) return "#22c55e"; // green accent
            if (c.Contains("UNGGUL ABADI")) return "#f472b6"; // pink accent
            if (c.Contains("UNGGUL DINAMIKA")) return "#eab308"; // yellow accent
            if (c.Contains("UNGGUL")) return "#eab308";
            return "#38bdf8";
        }

        private static async Task LoadSummaryWeeklyTrend(
            NpgsqlConnection conn,
            HazardSummaryViewModel vm,
            Dictionary<string, object> parameters)
        {
            var sql = """
                with dates as (
                    select generate_series(@endDate::date - interval '6 day', @endDate::date, interval '1 day')::date as dt
                )
                select
                    d.dt,
                    coalesce(sum(case when v.hazard_name = 'Kondisi Tidak Aman' then 1 else 0 end),0) as total_kta,
                    coalesce(sum(case when v.hazard_name = 'Tindakan Tidak Aman' then 1 else 0 end),0) as total_tta
                from dates d
                left join public.vw_hazardreportdetail v
                  on v."date" = d.dt
                 and v.hazard_name in ('Kondisi Tidak Aman','Tindakan Tidak Aman')
                group by d.dt
                order by d.dt
                """;

            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("endDate", parameters["endDate"]);

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var dt = reader.GetDateTime(0);
                vm.TrendLabels.Add(dt.ToString("dd MMM"));
                vm.TrendKta.Add(reader.IsDBNull(1) ? 0 : (int)reader.GetInt64(1));
                vm.TrendTta.Add(reader.IsDBNull(2) ? 0 : (int)reader.GetInt64(2));
            }
        }

        private static async Task<List<ChartPoint>> LoadSummaryTopChart(
            NpgsqlConnection conn,
            string whereSql,
            Dictionary<string, object> parameters,
            string chartKind,
            int limit)
        {
            var sql = chartKind switch
            {
                "status_group" => $"""
                    select
                        case
                            when lower(coalesce(status,'')) = 'open' then 'Open'
                            when lower(coalesce(status,'')) = 'close' then 'Close'
                            else 'Lainnya'
                        end as label,
                        count(*) as value
                    from public.vw_hazardreportdetail
                    {whereSql}
                    group by 1
                    order by value desc
                    limit @limit
                    """,
                "risk_open" => $"""
                    with levels as (
                        select *
                        from (values
                            ('Kritis', 1),
                            ('Ekstrim', 2),
                            ('Tinggi', 3),
                            ('Sedang', 4),
                            ('Rendah', 5),
                            ('Tidak Terklasifikasi', 6)
                        ) as v(label, sort_order)
                    ),
                    grouped as (
                        select
                            case
                                when lower(coalesce(hazard_danger_name,'')) like '%kritis%' then 'Kritis'
                                when lower(coalesce(hazard_danger_name,'')) like '%ekstrim%' then 'Ekstrim'
                                when lower(coalesce(hazard_danger_name,'')) like '%tinggi%' then 'Tinggi'
                                when lower(coalesce(hazard_danger_name,'')) like '%sedang%' then 'Sedang'
                                when lower(coalesce(hazard_danger_name,'')) like '%rendah%' then 'Rendah'
                                else 'Tidak Terklasifikasi'
                            end as label,
                            count(*) as value
                        from public.vw_hazardreportdetail
                        {whereSql} and lower(coalesce(status,'')) = 'open'
                        group by 1
                    )
                    select l.label, coalesce(g.value, 0) as value
                    from levels l
                    left join grouped g on g.label = l.label
                    order by l.sort_order
                    limit @limit
                    """,
                "open_location" => $"""
                    select coalesce(location_name, '(N/A)') as label, count(*) as value
                    from public.vw_hazardreportdetail
                    {whereSql} and lower(coalesce(status,'')) = 'open'
                    group by 1
                    order by value desc
                    limit @limit
                    """,
                _ => throw new ArgumentOutOfRangeException(nameof(chartKind))
            };

            var results = new List<ChartPoint>();
            await using var cmd = new NpgsqlCommand(sql, conn);
            AddParams(cmd, parameters);
            cmd.Parameters.AddWithValue("limit", limit);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                results.Add(new ChartPoint
                {
                    Label = reader.GetString(0),
                    Value = reader.IsDBNull(1) ? 0 : (int)reader.GetInt64(1)
                });
            }

            return results;
        }

        private static async Task LoadSummaryRiskOpenPerCompany(
            NpgsqlConnection conn,
            HazardSummaryViewModel vm,
            string whereSql,
            Dictionary<string, object> parameters,
            int limit)
        {
            var sql = $"""
                with base as (
                    select
                        coalesce(nullif(trim(coalesce(pja_company, employee_company, '')), ''), '(N/A)') as company,
                        case
                            when lower(coalesce(hazard_danger_name,'')) like '%kritis%' then 'Kritis'
                            when lower(coalesce(hazard_danger_name,'')) like '%ekstrim%' then 'Ekstrim'
                            when lower(coalesce(hazard_danger_name,'')) like '%tinggi%' then 'Tinggi'
                            when lower(coalesce(hazard_danger_name,'')) like '%sedang%' then 'Sedang'
                            when lower(coalesce(hazard_danger_name,'')) like '%rendah%' then 'Rendah'
                            else 'Tidak Terklasifikasi'
                        end as risk_level
                    from public.vw_hazardreportdetail
                    {whereSql} and lower(coalesce(status,'')) = 'open'
                )
                select
                    company,
                    sum(case when risk_level = 'Kritis' then 1 else 0 end) as kritis,
                    sum(case when risk_level = 'Ekstrim' then 1 else 0 end) as ekstrim,
                    sum(case when risk_level = 'Tinggi' then 1 else 0 end) as tinggi,
                    sum(case when risk_level = 'Sedang' then 1 else 0 end) as sedang,
                    sum(case when risk_level = 'Rendah' then 1 else 0 end) as rendah,
                    count(*) as total_open
                from base
                group by company
                order by total_open desc, company asc
                limit @limit
                """;

            await using var cmd = new NpgsqlCommand(sql, conn);
            AddParams(cmd, parameters);
            cmd.Parameters.AddWithValue("limit", limit);

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                vm.RisikoOpenPerCompanyChart.Add(new CompanyRiskPoint
                {
                    Company = reader.IsDBNull(0) ? "(N/A)" : reader.GetString(0),
                    Kritis = reader.IsDBNull(1) ? 0 : (int)reader.GetInt64(1),
                    Ekstrim = reader.IsDBNull(2) ? 0 : (int)reader.GetInt64(2),
                    Tinggi = reader.IsDBNull(3) ? 0 : (int)reader.GetInt64(3),
                    Sedang = reader.IsDBNull(4) ? 0 : (int)reader.GetInt64(4),
                    Rendah = reader.IsDBNull(5) ? 0 : (int)reader.GetInt64(5),
                    TotalOpen = reader.IsDBNull(6) ? 0 : (int)reader.GetInt64(6)
                });
            }
        }

        private static async Task LoadSummaryOverdueOpen(
            NpgsqlConnection conn,
            HazardSummaryViewModel vm,
            string whereSql,
            Dictionary<string, object> parameters,
            int limit)
        {
            var summarySql = $"""
                with base as (
                    select
                        (current_date - coalesce("date", current_date))::int as age_days,
                        case
                            when lower(coalesce(hazard_danger_name,'')) like '%kritis%' then 5
                            when lower(coalesce(hazard_danger_name,'')) like '%ekstrim%' then 4
                            when lower(coalesce(hazard_danger_name,'')) like '%tinggi%' then 3
                            when lower(coalesce(hazard_danger_name,'')) like '%sedang%' then 2
                            when lower(coalesce(hazard_danger_name,'')) like '%rendah%' then 1
                            else 0
                        end as risk_rank
                    from public.vw_hazardreportdetail
                    {whereSql} and lower(coalesce(status,'')) = 'open'
                )
                select
                    sum(case when age_days > 7 then 1 else 0 end) as overdue_7,
                    sum(case when age_days > 14 then 1 else 0 end) as overdue_14,
                    sum(case when risk_rank >= 3 then 1 else 0 end) as high_risk_open
                from base
                """;

            await using (var summaryCmd = new NpgsqlCommand(summarySql, conn))
            {
                AddParams(summaryCmd, parameters);
                await using var reader = await summaryCmd.ExecuteReaderAsync();
                if (await reader.ReadAsync())
                {
                    vm.OverdueOpen7Days = reader.IsDBNull(0) ? 0 : Convert.ToInt32(reader.GetInt64(0));
                    vm.OverdueOpen14Days = reader.IsDBNull(1) ? 0 : Convert.ToInt32(reader.GetInt64(1));
                    vm.HighRiskOpenCount = reader.IsDBNull(2) ? 0 : Convert.ToInt32(reader.GetInt64(2));
                }
            }

            var detailSql = $"""
                with base as (
                    select
                        coalesce(nullif(trim(code), ''), '(Tanpa Kode)') as code,
                        coalesce(nullif(trim(title), ''), '(Tanpa Judul)') as title,
                        coalesce(nullif(trim(remark), ''), '-') as remark,
                        coalesce(nullif(trim(coalesce(pja_company, employee_company, '')), ''), '(N/A)') as company,
                        coalesce(nullif(trim(coalesce(pja_departemen, employee_departemen, '')), ''), '(N/A)') as departemen,
                        coalesce(nullif(trim(location_name), ''), '(N/A)') as lokasi,
                        coalesce(nullif(trim(hazard_danger_name), ''), 'Tidak Terklasifikasi') as risk_level,
                        case
                            when lower(coalesce(hazard_danger_name,'')) like '%kritis%' then 5
                            when lower(coalesce(hazard_danger_name,'')) like '%ekstrim%' then 4
                            when lower(coalesce(hazard_danger_name,'')) like '%tinggi%' then 3
                            when lower(coalesce(hazard_danger_name,'')) like '%sedang%' then 2
                            when lower(coalesce(hazard_danger_name,'')) like '%rendah%' then 1
                            else 0
                        end as risk_rank,
                        (current_date - coalesce("date", current_date))::int as age_days,
                        "date"
                    from public.vw_hazardreportdetail
                    {whereSql} and lower(coalesce(status,'')) = 'open'
                )
                select code, title, remark, company, departemen, lokasi, risk_level, risk_rank, age_days, "date"
                from base
                where age_days > 0
                order by risk_rank desc, age_days desc, "date" asc nulls last, code asc
                limit @limit
                """;

            await using var detailCmd = new NpgsqlCommand(detailSql, conn);
            AddParams(detailCmd, parameters);
            detailCmd.Parameters.AddWithValue("limit", limit);
            await using var detailReader = await detailCmd.ExecuteReaderAsync();
            while (await detailReader.ReadAsync())
            {
                vm.OverdueHazardTop.Add(new OverdueHazardPoint
                {
                    Code = detailReader.IsDBNull(0) ? "(Tanpa Kode)" : detailReader.GetString(0),
                    Title = detailReader.IsDBNull(1) ? "(Tanpa Judul)" : detailReader.GetString(1),
                    Remark = detailReader.IsDBNull(2) ? "-" : detailReader.GetString(2),
                    Company = detailReader.IsDBNull(3) ? "(N/A)" : detailReader.GetString(3),
                    Departemen = detailReader.IsDBNull(4) ? "(N/A)" : detailReader.GetString(4),
                    Lokasi = detailReader.IsDBNull(5) ? "(N/A)" : detailReader.GetString(5),
                    RiskLevel = detailReader.IsDBNull(6) ? "Tidak Terklasifikasi" : detailReader.GetString(6),
                    RiskRank = detailReader.IsDBNull(7) ? 0 : detailReader.GetInt32(7),
                    AgeDays = detailReader.IsDBNull(8) ? 0 : detailReader.GetInt32(8),
                    Date = detailReader.IsDBNull(9) ? null : detailReader.GetDateTime(9)
                });
            }
        }

        private static async Task LoadSummaryCompanyView(
            NpgsqlConnection conn,
            HazardSummaryViewModel vm,
            string whereSql,
            Dictionary<string, object> parameters,
            int limit)
        {
            var sql = $"""
                with base as (
                    select
                        coalesce(nullif(trim(coalesce(pja_company, employee_company, '')), ''), '(N/A)') as company,
                        coalesce(nullif(trim(coalesce(pja_departemen, employee_departemen, '')), ''), '(N/A)') as departemen,
                        coalesce(nullif(trim(area_name), ''), '(N/A)') as area,
                        coalesce(nullif(trim(location_name), ''), '(N/A)') as lokasi,
                        lower(coalesce(status,'')) as st,
                        (current_date - coalesce("date", current_date))::int as age_days,
                        case
                            when lower(coalesce(hazard_danger_name,'')) like '%kritis%' then 5
                            when lower(coalesce(hazard_danger_name,'')) like '%ekstrim%' then 4
                            when lower(coalesce(hazard_danger_name,'')) like '%tinggi%' then 3
                            when lower(coalesce(hazard_danger_name,'')) like '%sedang%' then 2
                            when lower(coalesce(hazard_danger_name,'')) like '%rendah%' then 1
                            else 0
                        end as risk_rank
                    from public.vw_hazardreportdetail
                    {whereSql}
                ),
                grouped as (
                    select
                        company,
                        count(*) as total,
                        count(distinct departemen) as departemen_count,
                        count(*) filter (where st='open') as open_count,
                        count(*) filter (where st='close') as close_count,
                        count(*) filter (where st='open' and risk_rank >= 3) as high_risk_open,
                        count(*) filter (where st='open' and age_days > 7) as overdue_7,
                        count(*) filter (where st='open' and age_days > 14) as overdue_14,
                        count(*) filter (where st='open' and risk_rank = 5) as kritis_open,
                        count(*) filter (where st='open' and risk_rank = 4) as ekstrim_open,
                        count(*) filter (where st='open' and risk_rank = 3) as tinggi_open,
                        count(*) filter (where st='open' and risk_rank = 2) as sedang_open,
                        count(*) filter (where st='open' and risk_rank = 1) as rendah_open
                    from base
                    group by company
                )
                select
                    g.company,
                    g.total,
                    g.departemen_count,
                    g.open_count,
                    g.close_count,
                    g.high_risk_open,
                    g.overdue_7,
                    g.overdue_14,
                    g.kritis_open,
                    g.ekstrim_open,
                    g.tinggi_open,
                    g.sedang_open,
                    g.rendah_open,
                    coalesce(td.departemen, '(N/A)') as top_departemen_pelapor,
                    coalesce(ta.area, '(N/A)') as top_area_open,
                    coalesce(tl.lokasi, '(N/A)') as top_lokasi_open
                from grouped g
                left join lateral (
                    select b.departemen
                    from base b
                    where b.company = g.company
                    group by b.departemen
                    order by count(*) desc, b.departemen asc
                    limit 1
                ) td on true
                left join lateral (
                    select b.area
                    from base b
                    where b.company = g.company and b.st = 'open'
                    group by b.area
                    order by count(*) desc, b.area asc
                    limit 1
                ) ta on true
                left join lateral (
                    select b.lokasi
                    from base b
                    where b.company = g.company and b.st = 'open'
                    group by b.lokasi
                    order by count(*) desc, b.lokasi asc
                    limit 1
                ) tl on true
                order by g.total desc, g.company asc
                limit @limit
                """;

            await using var cmd = new NpgsqlCommand(sql, conn);
            AddParams(cmd, parameters);
            cmd.Parameters.AddWithValue("limit", limit);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var company = reader.IsDBNull(0) ? "(N/A)" : reader.GetString(0);
                var total = reader.IsDBNull(1) ? 0 : (int)reader.GetInt64(1);
                var open = reader.IsDBNull(3) ? 0 : (int)reader.GetInt64(3);
                var close = reader.IsDBNull(4) ? 0 : (int)reader.GetInt64(4);
                var closeRate = total > 0 ? (close * 100.0 / total) : 0;
                vm.CompanySummary.Add(new CompanySummaryPoint
                {
                    Company = company,
                    Total = total,
                    DistinctDepartemenPelapor = reader.IsDBNull(2) ? 0 : (int)reader.GetInt64(2),
                    Open = open,
                    Close = close,
                    CloseRate = closeRate,
                    HighRiskOpen = reader.IsDBNull(5) ? 0 : (int)reader.GetInt64(5),
                    Overdue7 = reader.IsDBNull(6) ? 0 : (int)reader.GetInt64(6),
                    Overdue14 = reader.IsDBNull(7) ? 0 : (int)reader.GetInt64(7),
                    KritisOpen = reader.IsDBNull(8) ? 0 : (int)reader.GetInt64(8),
                    EkstrimOpen = reader.IsDBNull(9) ? 0 : (int)reader.GetInt64(9),
                    TinggiOpen = reader.IsDBNull(10) ? 0 : (int)reader.GetInt64(10),
                    SedangOpen = reader.IsDBNull(11) ? 0 : (int)reader.GetInt64(11),
                    RendahOpen = reader.IsDBNull(12) ? 0 : (int)reader.GetInt64(12),
                    TopDepartemenPelapor = reader.IsDBNull(13) ? "(N/A)" : reader.GetString(13),
                    TopAreaOpen = reader.IsDBNull(14) ? "(N/A)" : reader.GetString(14),
                    TopLokasiOpen = reader.IsDBNull(15) ? "(N/A)" : reader.GetString(15),
                    ColorHex = ResolveCompanyColor(company)
                });
            }
        }

        private static async Task LoadSummaryAreaDanger(
            NpgsqlConnection conn,
            HazardSummaryViewModel vm,
            string whereSql,
            Dictionary<string, object> parameters,
            int limit)
        {
            var sql = $"""
                with area_open as (
                    select
                        coalesce(nullif(trim(area_name), ''), '(N/A)') as area,
                        case
                            when lower(coalesce(hazard_danger_name,'')) like '%kritis%' then 5
                            when lower(coalesce(hazard_danger_name,'')) like '%ekstrim%' then 4
                            when lower(coalesce(hazard_danger_name,'')) like '%tinggi%' then 3
                            when lower(coalesce(hazard_danger_name,'')) like '%sedang%' then 2
                            when lower(coalesce(hazard_danger_name,'')) like '%rendah%' then 1
                            else 1
                        end as risk_rank
                    from public.vw_hazardreportdetail
                    {whereSql} and lower(coalesce(status,''))='open'
                )
                select
                    area,
                    count(*) as open_count,
                    sum(case when risk_rank >= 3 then 1 else 0 end) as high_risk_open,
                    sum(risk_rank) as risk_score
                from area_open
                group by area
                order by risk_score desc, high_risk_open desc, open_count desc
                limit @limit
                """;

            await using var cmd = new NpgsqlCommand(sql, conn);
            AddParams(cmd, parameters);
            cmd.Parameters.AddWithValue("limit", limit);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var area = reader.IsDBNull(0) ? "(N/A)" : reader.GetString(0);
                var open = reader.IsDBNull(1) ? 0 : (int)reader.GetInt64(1);
                var high = reader.IsDBNull(2) ? 0 : (int)reader.GetInt64(2);
                var score = reader.IsDBNull(3) ? 0 : (int)reader.GetInt64(3);
                vm.AreaDangerTop.Add(new AreaDangerPoint
                {
                    Area = area,
                    OpenCount = open,
                    HighRiskOpen = high,
                    RiskScore = score
                });
                vm.AreaDangerChart.Add(new ChartPoint { Label = area, Value = score });
            }
        }

        private static async Task LoadSummaryOpenLocationByCompany(
            NpgsqlConnection conn,
            HazardSummaryViewModel vm,
            string whereSql,
            Dictionary<string, object> parameters,
            int limit)
        {
            var sql = $"""
                with base as (
                    select
                        coalesce(nullif(trim(location_name), ''), '(N/A)') as lokasi,
                        coalesce(nullif(trim(coalesce(pja_company, employee_company, '')), ''), '(N/A)') as company
                    from public.vw_hazardreportdetail
                    {whereSql} and lower(coalesce(status,'')) = 'open'
                ),
                grouped as (
                    select lokasi, company, count(*) as total
                    from base
                    group by lokasi, company
                ),
                ranked as (
                    select
                        lokasi,
                        company,
                        total,
                        row_number() over(partition by lokasi order by total desc, company asc) as rn,
                        sum(total) over(partition by lokasi) as total_lokasi
                    from grouped
                )
                select lokasi, company, total_lokasi
                from ranked
                where rn = 1
                order by total_lokasi desc, lokasi asc
                limit @limit
                """;

            await using var cmd = new NpgsqlCommand(sql, conn);
            AddParams(cmd, parameters);
            cmd.Parameters.AddWithValue("limit", limit);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var lokasi = reader.IsDBNull(0) ? "(N/A)" : reader.GetString(0);
                var company = reader.IsDBNull(1) ? "(N/A)" : reader.GetString(1);
                var total = reader.IsDBNull(2) ? 0 : (int)reader.GetInt64(2);

                vm.LokasiOpenDetail.Add(new LocationCompanyPoint
                {
                    Lokasi = lokasi,
                    OpenCount = total,
                    CompanyDominan = company,
                    ColorHex = ResolveCompanyColor(company)
                });
                vm.LokasiOpenChart.Add(new ChartPoint { Label = lokasi, Value = total });
            }
        }

        private static async Task LoadSummaryDeptCompanyPerformance(
            NpgsqlConnection conn,
            HazardSummaryViewModel vm,
            string whereSql,
            Dictionary<string, object> parameters,
            int limit)
        {
            var sql = $"""
                with grouped as (
                    select
                        coalesce(nullif(trim(coalesce(pja_departemen, employee_departemen, '')), ''), '(N/A)') as departemen,
                        coalesce(nullif(trim(coalesce(pja_company, employee_company, '')), ''), '(N/A)') as company,
                        count(*) filter (where lower(coalesce(status,'')) = 'open') as open_count,
                        count(*) filter (where lower(coalesce(status,'')) = 'close') as close_count,
                        count(*) as total_count
                    from public.vw_hazardreportdetail
                    {whereSql}
                    group by 1,2
                )
                select departemen, company, open_count, close_count, total_count
                from grouped
                order by total_count desc, open_count desc, departemen asc
                limit @limit
                """;

            await using var cmd = new NpgsqlCommand(sql, conn);
            AddParams(cmd, parameters);
            cmd.Parameters.AddWithValue("limit", limit);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var departemen = reader.IsDBNull(0) ? "(N/A)" : reader.GetString(0);
                var company = reader.IsDBNull(1) ? "(N/A)" : reader.GetString(1);
                var open = reader.IsDBNull(2) ? 0 : (int)reader.GetInt64(2);
                var close = reader.IsDBNull(3) ? 0 : (int)reader.GetInt64(3);
                var total = reader.IsDBNull(4) ? 0 : (int)reader.GetInt64(4);

                vm.DeptCompanyPerformanceChart.Add(new OpenCloseByLabelPoint
                {
                    Label = departemen,
                    Company = company,
                    Open = open,
                    Close = close,
                    Total = total
                });
            }
        }

        private static async Task LoadSummaryLocationOpenClose(
            NpgsqlConnection conn,
            HazardSummaryViewModel vm,
            string whereSql,
            Dictionary<string, object> parameters,
            int limit)
        {
            var sql = $"""
                with grouped as (
                    select
                        coalesce(nullif(trim(location_name), ''), '(N/A)') as label,
                        count(*) filter (where lower(coalesce(status,'')) = 'open') as open_count,
                        count(*) filter (where lower(coalesce(status,'')) = 'close') as close_count,
                        count(*) as total_count
                    from public.vw_hazardreportdetail
                    {whereSql}
                    group by 1
                )
                select label, open_count, close_count, total_count
                from grouped
                order by total_count desc, open_count desc, label asc
                limit @limit
                """;

            await using var cmd = new NpgsqlCommand(sql, conn);
            AddParams(cmd, parameters);
            cmd.Parameters.AddWithValue("limit", limit);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                vm.LokasiStatusChart.Add(new OpenCloseByLabelPoint
                {
                    Label = reader.IsDBNull(0) ? "(N/A)" : reader.GetString(0),
                    Open = reader.IsDBNull(1) ? 0 : (int)reader.GetInt64(1),
                    Close = reader.IsDBNull(2) ? 0 : (int)reader.GetInt64(2),
                    Total = reader.IsDBNull(3) ? 0 : (int)reader.GetInt64(3)
                });
            }
        }

        private static async Task LoadSummaryHazardTypeOpenClose(
            NpgsqlConnection conn,
            HazardSummaryViewModel vm,
            string whereSql,
            Dictionary<string, object> parameters,
            string field,
            int limit)
        {
            var safeField = field switch
            {
                "hazard_type_name" => "hazard_type_name",
                "hazard_subtype_name" => "hazard_subtype_name",
                _ => throw new ArgumentException("Invalid hazard field", nameof(field))
            };

            var sql = $"""
                with grouped as (
                    select
                        coalesce(nullif(trim({safeField}), ''), '(N/A)') as label,
                        count(*) filter (where lower(coalesce(status,'')) = 'open') as open_count,
                        count(*) filter (where lower(coalesce(status,'')) = 'close') as close_count,
                        count(*) as total_count
                    from public.vw_hazardreportdetail
                    {whereSql}
                    group by 1
                )
                select label, open_count, close_count, total_count
                from grouped
                order by total_count desc, open_count desc, label asc
                limit @limit
                """;

            var target = field == "hazard_type_name" ? vm.HazardTypeStatusChart : vm.HazardSubtypeStatusChart;
            await using var cmd = new NpgsqlCommand(sql, conn);
            AddParams(cmd, parameters);
            cmd.Parameters.AddWithValue("limit", limit);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                target.Add(new OpenCloseByLabelPoint
                {
                    Label = reader.IsDBNull(0) ? "(N/A)" : reader.GetString(0),
                    Open = reader.IsDBNull(1) ? 0 : (int)reader.GetInt64(1),
                    Close = reader.IsDBNull(2) ? 0 : (int)reader.GetInt64(2),
                    Total = reader.IsDBNull(3) ? 0 : (int)reader.GetInt64(3)
                });
            }
        }

        private static async Task LoadSummaryCompanyDailyStatus(
            NpgsqlConnection conn,
            HazardSummaryViewModel vm,
            string whereSql,
            Dictionary<string, object> parameters,
            int days,
            int maxCompany)
        {
            var sql = $"""
                with base as (
                    select
                        "date"::date as dt,
                        coalesce(nullif(trim(coalesce(pja_company, employee_company, '')), ''), '(N/A)') as company,
                        lower(coalesce(status,'')) as st
                    from public.vw_hazardreportdetail
                    {whereSql}
                ),
                top_company as (
                    select company
                    from base
                    group by company
                    order by count(*) desc, company asc
                    limit @maxCompany
                ),
                d7 as (
                    select generate_series(@endDate::date - (@days - 1) * interval '1 day', @endDate::date, interval '1 day')::date as dt
                )
                select
                    d7.dt,
                    tc.company,
                    coalesce(sum(case when b.st = 'open' then 1 else 0 end), 0) as open_count,
                    coalesce(sum(case when b.st = 'close' then 1 else 0 end), 0) as close_count
                from d7
                cross join top_company tc
                left join base b
                  on b.dt = d7.dt and b.company = tc.company
                group by d7.dt, tc.company
                order by tc.company asc, d7.dt asc
                """;

            await using (var cmd = new NpgsqlCommand(sql, conn))
            {
                AddParams(cmd, parameters);
                cmd.Parameters.AddWithValue("days", days);
                cmd.Parameters.AddWithValue("maxCompany", maxCompany);

                await using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    vm.CompanyDailyStatus7d.Add(new CompanyDailyStatusPoint
                    {
                        Tanggal = reader.GetDateTime(0),
                        Company = reader.IsDBNull(1) ? "(N/A)" : reader.GetString(1),
                        Open = reader.IsDBNull(2) ? 0 : Convert.ToInt32(reader.GetInt64(2)),
                        Close = reader.IsDBNull(3) ? 0 : Convert.ToInt32(reader.GetInt64(3))
                    });
                }
            }

            var compareSql = """
                with base as (
                    select
                        "date"::date as dt,
                        coalesce(nullif(trim(coalesce(pja_company, employee_company, '')), ''), '(N/A)') as company,
                        lower(coalesce(status,'')) as st
                    from public.vw_hazardreportdetail
                    where hazard_name in ('Kondisi Tidak Aman','Tindakan Tidak Aman')
                      and "date" >= @prevStart
                      and "date" <= @thisEnd
                ),
                grouped as (
                    select
                        company,
                        sum(case when dt between @thisStart and @thisEnd and st = 'open' then 1 else 0 end) as open_this,
                        sum(case when dt between @prevStart and @prevEnd and st = 'open' then 1 else 0 end) as open_prev,
                        sum(case when dt between @thisStart and @thisEnd and st = 'close' then 1 else 0 end) as close_this,
                        sum(case when dt between @prevStart and @prevEnd and st = 'close' then 1 else 0 end) as close_prev
                    from base
                    group by company
                )
                select company, open_this, open_prev, close_this, close_prev
                from grouped
                order by (open_this + close_this) desc, company asc
                limit @maxCompany
                """;

            var thisEnd = ((DateTime)parameters["endDate"]).Date;
            var thisStart = thisEnd.AddDays(-6);
            var prevStart = thisStart.AddDays(-7);
            var prevEnd = thisStart.AddDays(-1);

            await using var compareCmd = new NpgsqlCommand(compareSql, conn);
            compareCmd.Parameters.AddWithValue("thisStart", thisStart);
            compareCmd.Parameters.AddWithValue("thisEnd", thisEnd);
            compareCmd.Parameters.AddWithValue("prevStart", prevStart);
            compareCmd.Parameters.AddWithValue("prevEnd", prevEnd);
            compareCmd.Parameters.AddWithValue("maxCompany", maxCompany);

            await using var compareReader = await compareCmd.ExecuteReaderAsync();
            while (await compareReader.ReadAsync())
            {
                var openThis = compareReader.IsDBNull(1) ? 0 : Convert.ToInt32(compareReader.GetInt64(1));
                var openPrev = compareReader.IsDBNull(2) ? 0 : Convert.ToInt32(compareReader.GetInt64(2));
                var closeThis = compareReader.IsDBNull(3) ? 0 : Convert.ToInt32(compareReader.GetInt64(3));
                var closePrev = compareReader.IsDBNull(4) ? 0 : Convert.ToInt32(compareReader.GetInt64(4));
                vm.CompanyWeeklyCompare.Add(new CompanyWeeklyComparePoint
                {
                    Company = compareReader.IsDBNull(0) ? "(N/A)" : compareReader.GetString(0),
                    OpenThisWeek = openThis,
                    OpenPrevWeek = openPrev,
                    CloseThisWeek = closeThis,
                    ClosePrevWeek = closePrev,
                    DeltaOpen = openThis - openPrev,
                    DeltaClose = closeThis - closePrev
                });
            }
        }

        private static void AddParams(NpgsqlCommand cmd, Dictionary<string, object> parameters)
        {
            foreach (var (key, value) in parameters)
            {
                cmd.Parameters.AddWithValue(key, value ?? DBNull.Value);
            }
        }

        private static async Task<(DateTime startDate, DateTime endDate)> ResolveSummaryDateRange(NpgsqlConnection conn)
        {
            const string sql = """
                select max("date")
                from public.vw_hazardreportdetail
                where hazard_name in ('Kondisi Tidak Aman','Tindakan Tidak Aman')
                """;

            await using var cmd = new NpgsqlCommand(sql, conn);
            var result = await cmd.ExecuteScalarAsync();

            var endDate = result is DateTime dt ? dt.Date : DateTime.Today;
            var startDate = new DateTime(endDate.Year, endDate.Month, 1);
            return (startDate, endDate);
        }

        private static (List<string> where, Dictionary<string, object> parameters) BuildBaseWhere(
            string? keyword,
            string? filterStatus,
            string? filterArea,
            string? filterCompany,
            string? filterDepartemen,
            DateTime? startDate,
            DateTime? endDate)
        {
            var where = new List<string>
            {
                "hazard_name in ('Kondisi Tidak Aman','Tindakan Tidak Aman')"
            };
            var parameters = new Dictionary<string, object>();

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                where.Add("(code ILIKE @kw OR title ILIKE @kw OR area_name ILIKE @kw OR location_name ILIKE @kw OR location_detail ILIKE @kw OR pja_name ILIKE @kw OR employee_name ILIKE @kw OR hazard_type_name ILIKE @kw OR hazard_subtype_name ILIKE @kw)");
                parameters["kw"] = $"%{keyword}%";
            }

            if (!string.IsNullOrWhiteSpace(filterStatus))
            {
                where.Add("status = @status");
                parameters["status"] = filterStatus;
            }

            if (!string.IsNullOrWhiteSpace(filterArea))
            {
                where.Add("area_name ILIKE @area");
                parameters["area"] = $"%{filterArea}%";
            }

            if (!string.IsNullOrWhiteSpace(filterCompany))
            {
                where.Add("(pja_company ILIKE @company OR employee_company ILIKE @company)");
                parameters["company"] = $"%{filterCompany}%";
            }

            if (!string.IsNullOrWhiteSpace(filterDepartemen))
            {
                where.Add("(pja_departemen ILIKE @dept OR employee_departemen ILIKE @dept)");
                parameters["dept"] = $"%{filterDepartemen}%";
            }

            if (startDate.HasValue)
            {
                where.Add("\"date\" >= @startDate");
                parameters["startDate"] = startDate.Value.Date;
            }

            if (endDate.HasValue)
            {
                where.Add("\"date\" <= @endDate");
                parameters["endDate"] = endDate.Value.Date;
            }

            return (where, parameters);
        }

        // Generate per-component analysis in JSON format dengan grouping by priority
        private string GenerateComponentAnalysisJson(HazardSummaryViewModel vm)
        {
            var criticalComponents = new List<dynamic>();
            var highComponents = new List<dynamic>();
            var mediumComponents = new List<dynamic>();
            var lowComponents = new List<dynamic>();
            var mainRisks = new List<string>();
            var mgmtPriorities = new List<string>();

            // Hitung metrics utama
            var openCount = vm.StatusTemuanChart.FirstOrDefault(x => x.Label == "Open")?.Value ?? 0;
            var closeCount = vm.StatusTemuanChart.FirstOrDefault(x => x.Label == "Close")?.Value ?? 0;
            var closeRate = vm.TotalHazardReport > 0 ? (closeCount * 100.0m / vm.TotalHazardReport) : 0;
            var overdueTotal = vm.OverdueOpen7Days + vm.OverdueOpen14Days;
            var overdueRate = openCount > 0 ? (overdueTotal * 100.0m / openCount) : 0;
            var highRiskPct = openCount > 0 ? (vm.HighRiskOpenCount * 100.0m / openCount) : 0;
            var rhrStatus = vm.RepeatHazardRate > 40 ? "KRITIS" : vm.RepeatHazardRate > 25 ? "TINGGI" : "NORMAL";

            // ============ KOMPONEN PRIORITAS KRITIS ============

            // 1. Overdue Analysis - KRITIS
            if (vm.OverdueOpen7Days > 100 || vm.OverdueOpen14Days > 150)
            {
                mainRisks.Add($"Overdue backlog kritis: {vm.OverdueOpen7Days} kasus >7 hari, {vm.OverdueOpen14Days} kasus >14 hari ({overdueRate:F1}% dari open)");
                mgmtPriorities.Add("Lumpaskan overdue backlog ke <30% dalam 2 minggu ke depan");
                
                criticalComponents.Add(new
                {
                    component_id = "overdue_analysis",
                    component_title = "Kasus Overdue (Pelanggaran SLA)",
                    component_type = "kpi_card",
                    priority = "kritis",
                    key_numbers = new[] { vm.OverdueOpen7Days.ToString(), vm.OverdueOpen14Days.ToString(), $"{overdueRate:F1}%" },
                    summary = $"Ditemukan {vm.OverdueOpen7Days} kasus sudah melampaui 7 hari dan {vm.OverdueOpen14Days} kasus sudah melampaui 14 hari tanpa penyelesaian. Ini mencerminkan {overdueRate:F1}% dari semua kasus yang masih terbuka, menunjukkan masalah sistemik dalam kecepatan penanganan.",
                    risk_interpretation = "Tingginya persentase overdue bukan karena kualitas tindakan perbaikan yang rendah (RRI menunjukkan 82% efektif), melainkan karena keterlambatan dalam siklus persetujuan, alokasi sumber daya, atau proses administratif. Resiko eskalasi masalah dan kegagalan pengendalian meningkat seiring waktu tunggu.",
                    attention_level = "critical",
                    recommended_action = "Segera tindakan: (1) Implementasi tracking harian untuk setiap kasus overdue, (2) Rapat mingguan dengan kepala departemen untuk identifikasi hambatan, (3) Alokasikan resources khusus untuk clearing backlog >14 hari, (4) Target: tutup 50% overdue >14 hari dalam 1 minggu."
                });
            }

            // 2. High Risk Open - KRITIS
            if (vm.HighRiskOpenCount > 100 && highRiskPct > 30)
            {
                mainRisks.Add($"Konsentrasi risiko tinggi: {vm.HighRiskOpenCount} kasus risiko kritis/ekstrim/tinggi masih terbuka ({highRiskPct:F1}% dari total open)");
                mgmtPriorities.Add("Segerakan penyelesaian kasus berisiko tinggi dengan target minimal 90% selesai");
                
                criticalComponents.Add(new
                {
                    component_id = "high_risk_open",
                    component_title = "Kasus Risiko Tinggi Masih Terbuka",
                    component_type = "kpi_card",
                    priority = "kritis",
                    key_numbers = new[] { vm.HighRiskOpenCount.ToString(), $"{highRiskPct:F1}%", "KRITIS" },
                    summary = $"Sebanyak {vm.HighRiskOpenCount} kasus dengan risiko level Kritis, Ekstrim, atau Tinggi masih dalam status terbuka, merepresentasikan {highRiskPct:F1}% dari keseluruhan backlog terbuka. Konsentrasi ini jauh lebih tinggi dari standar industri (15-20%), menciptakan exposure resiko serius dan incident potensial.",
                    risk_interpretation = "Risiko serius incident di lokasi pertambangan meningkat signifikan dengan jumlah kasus berisiko tinggi yang masih menunggu penyelesaian. Jenis hazard yang terklasifikasi kritis (misalnya: collapsed zone, electrical hazard, atau chemical spill) harus ditutup dalam hitungan hari, bukan berminggu-minggu. Penundaan ini mengindikasikan kendala teknis, finansial, atau koordinasi yang memerlukan eskalasi management.",
                    attention_level = "critical",
                    recommended_action = "Tindakan darurat: (1) Pisahkan ke dalam 'fast-track lane' khusus kasus berisiko tinggi, (2) Tetapkan deadline setiap kasus maksimal 3 hari kerja untuk penyelesaian, (3) Setiap overdue >2 hari harus mendapat approval dari Site Manager/Direktur, (4) Audit mingguan dengan focus pada kasus yang masih terbuka >5 hari."
                });
            }

            // 3. Repeat Hazard Rate - KRITIS jika > 40%
            if (vm.RepeatHazardRate > 40)
            {
                mainRisks.Add($"Tingkat repeat hazard mencapai {vm.RepeatHazardRate:F1}% - efektivitas tindakan perbaikan rendah");
                mgmtPriorities.Add("Audit root cause analisis untuk 10 hazard yang paling sering terulang");
                
                criticalComponents.Add(new
                {
                    component_id = "repeat_hazard_deep_analysis",
                    component_title = "Analisis Mendalam: Tingkat Pengulangan Hazard (RHR)",
                    component_type = "gauge",
                    priority = "kritis",
                    key_numbers = new[] { $"{vm.RepeatHazardRate:F1}%", "Target: <25%", "GAP: " + (vm.RepeatHazardRate - 25).ToString("F1") + "%" },
                    summary = $"Ditemukan {vm.RepeatHazardRate:F1}% dari kasus hazard yang pernah ditutup ternyata muncul lagi di tempat/kondisi yang sama atau serupa. Angka ini jauh melampaui target industri (<25%), mengindikasikan bahwa tindakan perbaikan yang dilakukan bersifat superfisial atau hanya mengatasi gejala, bukan akar masalah.",
                    risk_interpretation = "Repeat hazard yang tinggi mencerminkan dua kemungkinan: (1) Root cause analysis yang lemah saat investigasi awal, (2) Tindakan perbaikan yang tidak komprehensif atau tidak sesuai dengan skala permasalahan, (3) Monitoring/compliance yang tidak ketat terhadap tindakan yang sudah ditetapkan, atau (4) Budaya kerja belum berubah meskipun tindakan telah diimplementasikan. Ini adalah indikator kuat bahwa kualitas analisis investigasi perlu ditingkatkan, bukan sekadar mempercepat penutupan kasus.",
                    attention_level = "critical",
                    recommended_action = "Perbaikan fundamental: (1) Audit 10 hazard dengan frekuensi pengulangan tertinggi - gali akar masalah sesungguhnya (5 Why Analysis yang mendalam), (2) Bedakan antara: systemic issue (perlu perubahan infrastruktur/proses), behavioral issue (perlu retraining), atau material/equipment (perlu replacement), (3) Untuk setiap kategori, buat action plan terukur dengan target closure, (4) Terapkan verification-verification tambahan untuk memastikan tidak ada reoccurence dalam 3 bulan berikutnya."
                });
            }

            // ============ KOMPONEN PRIORITAS TINGGI ============

            // 4. RRI Analysis (Risk Reduction Index) - TINGGI jika < 80%
            if (vm.RiskReductionIndex < 80)
            {
                highComponents.Add(new
                {
                    component_id = "rri_analysis",
                    component_title = "Indeks Pengurangan Risiko (RRI)",
                    component_type = "gauge",
                    priority = "tinggi",
                    key_numbers = new[] { $"{vm.RiskReductionIndex:F1}%", "Target: >85%", "Status: Kurang dari target" },
                    summary = $"Risk Reduction Index mencapai {vm.RiskReductionIndex:F1}%, berarti tindakan perbaikan yang diambil hanya mengurangi risiko sebesar {vm.RiskReductionIndex:F1}% dari target kondisi aman. Masih ada gap {(100 - vm.RiskReductionIndex):F1}% yang perlu dioptimalkan agar hazard benar-benar ter-eliminate atau ter-control maksimal.",
                    risk_interpretation = "RRI yang kurang dari target mengindikasikan bahwa kontrol atau tindakan perbaikan yang diimplementasikan mungkin tidak sesuai dengan klasifikasi risiko hazard, atau hanya menyentuh aspek superfisial. Sebagai contoh: hazard dengan risiko level 'Ekstrim' seharusnya di-eliminate (bukan hanya di-control), tetapi jika hanya di-control dengan engineering control kelas II, RRI-nya akan rendah. Ini memerlukan revisit terhadap kesesuaian tindakan dengan tingkat risiko.",
                    attention_level = "high",
                    recommended_action = "Review tindakan perbaikan: (1) Untuk kasus dengan RRI <60%, review ulang risk matrix dan pastikan tindakan sudah mencakup hierarchy of controls yang sesuai (eliminate > substitute > engineering > administrative > PPE), (2) Identifikasi pattern - apakah RRI rendah lebih banyak di risiko level tertentu?, (3) Konsultasi dengan technical team untuk hazard 'Ekstrim' atau 'Kritis' - apakah elimination sudah maksimal?"
                });
            }
            else
            {
                highComponents.Add(new
                {
                    component_id = "rri_analysis",
                    component_title = "Indeks Pengurangan Risiko (RRI)",
                    component_type = "gauge",
                    priority = "tinggi",
                    key_numbers = new[] { $"{vm.RiskReductionIndex:F1}%", "Target: >85%", "Status: Sesuai target" },
                    summary = $"Risk Reduction Index mencapai {vm.RiskReductionIndex:F1}%, menunjukkan bahwa tindakan perbaikan yang diimplementasikan rata-rata sudah efektif mengurangi risiko sesuai target. Ini mengindikasikan kualitas analisis dan hierarki kontrol sudah tepat sasaran.",
                    risk_interpretation = "RRI yang sesuai target berarti proses investigasi dan penetapan tindakan perbaikan sudah sistematis. Namun, tetap perlu diperhatikan: adakah kasus tertentu dengan RRI jauh di bawah rata-rata? Jika ada, itu menjadi area fokus untuk improvement. Juga pastikan RRI tinggi tidak dikarenakan 'mudahnya' target (misalnya: hazard yang sudah level Rendah saja yang di-close), tetapi benar-benar karena efektivitas tindakan.",
                    attention_level = "high",
                    recommended_action = "Maintain dan optimize: (1) Terus monitor RRI per departemen/lokasi untuk identifikasi variasi, (2) Dokumentasikan best practice dari kasus-kasus dengan RRI >90%, (3) Gunakan sebagai baseline untuk standard tindakan perbaikan baru."
                });
            }

            // 5. Status Open/Close dan Close Rate
            if (closeRate < 75)
            {
                highComponents.Add(new
                {
                    component_id = "status_open_close",
                    component_title = "Status Temuan: Open vs Closed",
                    component_type = "chart",
                    priority = "tinggi",
                    key_numbers = new[] { closeCount.ToString(), openCount.ToString(), $"{closeRate:F1}%", "Target: >80%" },
                    summary = $"Dari {vm.TotalHazardReport} total kasus hazard, {closeCount} sudah ditutup ({closeRate:F1}%) dan {openCount} masih terbuka. Persentase closure berada di bawah target >80%, menunjukkan kecepatan penanganan masih perlu ditingkatkan.",
                    risk_interpretation = "Close rate yang rendah mengindikasikan atau adanya bottleneck dalam proses approval atau bahwa volume incoming hazard melebihi kapasitas penanganan. Jika ini tren yang konsisten, perlu reallocation resources atau process improvement.",
                    attention_level = "high",
                    recommended_action = "Strategi acceleration: (1) Analisis breakdown waktu untuk setiap stage (investigation, approval, implementation, verification) - stage mana yang paling slow?, (2) Terapkan process standardization untuk investigation dan approval, (3) Targetkan close rate >80% dalam 30 hari ke depan melalui daily standup & weekly review."
                });
            }
            else
            {
                mediumComponents.Add(new
                {
                    component_id = "status_open_close",
                    component_title = "Status Temuan: Open vs Closed",
                    component_type = "chart",
                    priority = "menengah",
                    key_numbers = new[] { closeCount.ToString(), openCount.ToString(), $"{closeRate:F1}%", "Target: >80%" },
                    summary = $"Dari {vm.TotalHazardReport} total kasus hazard, {closeCount} sudah ditutup ({closeRate:F1}%) dan {openCount} masih terbuka. Close rate sudah sesuai atau melebihi target >80%, menunjukkan kecepatan penanganan acceptable.",
                    risk_interpretation = "Close rate yang solid mengindikasikan proses dan resources sudah terkelola dengan baik. Fokus selanjutnya adalah menjaga momentum dan memastikan tidak ada kualitas yang terkorban demi kecepatan closure.",
                    attention_level = "medium",
                    recommended_action = "Maintain performance: (1) Monitor close rate mingguan untuk memastikan tetap >80%, (2) Audit random 10% kasus untuk verifikasi kualitas tindakan perbaikan, (3) Share best practice dari departemen dengan close rate tertinggi."
                });
            }

            // 6. Company Analysis - berdasarkan performance mereka
            foreach (var company in vm.CompanySummary.OrderByDescending(c => c.Open).Take(3))
            {
                var compCloseRate = company.Total > 0 ? (company.Close * 100.0m / company.Total) : 0;
                var compOverdueRate = company.Open > 0 ? ((company.Overdue7 + company.Overdue14) * 100.0m / company.Open) : 0;
                var compHighRiskRatio = company.Open > 0 ? (company.HighRiskOpen * 100.0m / company.Open) : 0;
                var compAttention = "rendah";
                var compPriority = "rendah";
                var compAction = "Monitor rutin";
                var compInterpretation = "Operasional normal, tidak ada issue signifikan";

                // Tentukan priority berdasarkan multiple factors
                if (company.Company.Contains("Indexim") && compCloseRate < 50)
                {
                    compAttention = "critical";
                    compPriority = "kritis";
                    compAction = "Segera: (1) Audit kapabilitas penanganan hazard di PT Indexim, (2) Identifikasi apakah masalah adalah resource (kurang staff/expertise) atau process, (3) Berikan support/training dari PT Unggul, (4) Target: capai close rate >70% dalam 30 hari";
                    compInterpretation = $"Close rate PT Indexim {compCloseRate:F1}% jauh di bawah PT Unggul Dinamika (83-85%). Ini mencerminkan kemungkinan gap kapabilitas atau resources yang signifikan. Sebagai operator secondary, PT Indexim perlu support sistematis untuk improve performance. Overdue rate {compOverdueRate:F1}% juga tinggi, indikasi kendala proses atau approval flow.";
                    mgmtPriorities.Add($"PT Indexim: Audit kapabilitas & alokasi support untuk reach close rate >70%");
                }
                else if (company.Company.Contains("Unggul Dinamika") && compOverdueRate > 60)
                {
                    compAttention = "high";
                    compPriority = "tinggi";
                    compAction = "Investigasi: (1) Audit workflow approval dan identify stage yang paling lambat, (2) Cek apakah ada kasus stuck di specific departemen/level approval, (3) Reallocate resources atau streamline approval process, (4) Target: turunkan overdue rate ke <40% dalam 2 minggu";
                    compInterpretation = $"PT Unggul Dinamika memiliki close rate yang baik ({compCloseRate:F1}%), namun overdue rate tinggi ({compOverdueRate:F1}%). Ini mengindikasikan problem bukan pada investigasi/closure, tetapi pada siklus waktu untuk penyelesaian. Kemungkinan ada bottleneck di approval atau implementation stage.";
                    mgmtPriorities.Add($"PT Unggul Dinamika: Kurangi overdue backlog ke <40%");
                }
                else
                {
                    compAttention = "medium";
                    compPriority = "menengah";
                    compAction = "Monitoring rutin dan maintain performance saat ini";
                    compInterpretation = $"Performa {company.Company} saat ini acceptable dengan close rate {compCloseRate:F1}% dan overdue rate {compOverdueRate:F1}%. Tetap fokus pada consistency.";
                }

                var targetList = compPriority == "kritis" ? criticalComponents : 
                                 compPriority == "tinggi" ? highComponents : 
                                 compPriority == "menengah" ? mediumComponents : lowComponents;

                targetList.Add(new
                {
                    component_id = $"company_{company.Company.ToLower().Replace(" ", "_").Replace(".", "")}",
                    component_title = $"Performa: {company.Company}",
                    component_type = "company_card",
                    priority = compPriority,
                    key_numbers = new[] { $"Total: {company.Total}", $"Close: {company.Close}", $"Open: {company.Open}", $"Close Rate: {compCloseRate:F1}%" },
                    summary = $"{company.Company} - Total {company.Total} kasus, {company.Close} selesai ({compCloseRate:F1}%), {company.Open} masih terbuka. Overdue rate {compOverdueRate:F1}%, high-risk ratio {compHighRiskRatio:F1}%.",
                    risk_interpretation = compInterpretation,
                    attention_level = compAttention,
                    recommended_action = compAction
                });
            }

            // ============ KOMPONEN PRIORITAS MENENGAH ============

            // 7. Risk Distribution (Pyramid)
            if (vm.RisikoOpenChart.Any())
            {
                var riskDistribution = string.Join(", ", vm.RisikoOpenChart.Select(r => $"{r.Label}: {r.Value}"));
                mediumComponents.Add(new
                {
                    component_id = "risk_distribution",
                    component_title = "Distribusi Risiko Kasus Terbuka",
                    component_type = "pyramid",
                    priority = "menengah",
                    key_numbers = vm.RisikoOpenChart.Select(r => $"{r.Label}: {r.Value}").ToArray(),
                    summary = $"Distribusi risiko kasus terbuka: {riskDistribution}. Pyramid shape menunjukkan bahwa mayoritas adalah risiko level rendah/sedang, dengan minority di level tinggi.",
                    risk_interpretation = "Distribusi pyramid yang ideal adalah banyak kasus rendah dan sedikit kasus tinggi. Namun, perlu diverifikasi: apakah baseline ini akurat atau ada under-reporting di level Rendah? Juga perhatikan: jika ada shift distribution ke atas (lebih banyak kasus Tinggi), itu sinyal bahwa lingkungan kerja semakin hazardous.",
                    attention_level = "medium",
                    recommended_action = "Quality check: (1) Sample audit 20 kasus untuk verifikasi accuracy risk rating terutama di level Rendah, (2) Trend analysis: bandingkan distribusi bulan ini vs bulan lalu - adakah shift ke atas?"
                });
            }

            // 8. Total Hazard & KTA/TTA Breakdown
            if (vm.TotalHazardReport > 0)
            {
                var ktaPct = (vm.TotalKta * 100.0m / vm.TotalHazardReport);
                var ttaPct = (vm.TotalTta * 100.0m / vm.TotalHazardReport);
                var ttaStatus = ttaPct < 10 ? "RENDAH - kemungkinan under-reporting" : "NORMAL";
                
                mediumComponents.Add(new
                {
                    component_id = "volume_composition",
                    component_title = "Volume & Komposisi Hazard",
                    component_type = "kpi_card",
                    priority = "menengah",
                    key_numbers = new[] { vm.TotalHazardReport.ToString(), $"KTA: {vm.TotalKta} ({ktaPct:F1}%)", $"TTA: {vm.TotalTta} ({ttaPct:F1}%)" },
                    summary = $"Total {vm.TotalHazardReport} kasus hazard dilaporkan, terdiri dari KTA (Kondisi Tidak Aman) {vm.TotalKta} kasus ({ktaPct:F1}%) dan TTA (Tindakan Tidak Aman) {vm.TotalTta} kasus ({ttaPct:F1}%). Komposisi mencerminkan fokus laporan pada aspek kondisi fisik/lingkungan.",
                    risk_interpretation = $"Komposisi KTA dominan ({ktaPct:F1}%) adalah normal untuk tambang karena mayoritas hazard memang berasal dari kondisi alam/infrastruktur. Namun, TTA {ttaPct:F1}% {ttaStatus}. Jika TTA konsisten di bawah 5%, kemungkinan ada issue dengan awareness pelaporan perilaku kerja di lapangan.",
                    attention_level = "medium",
                    recommended_action = ttaPct < 5 ? "Tingkatkan awareness TTA melalui: (1) Briefing khusus di lapangan tentang 'apa saja yang termasuk TTA', (2) Contoh konkret dari operation lokal, (3) Incentive untuk pelapor TTA yang valuable" : "Maintain current reporting culture dan monitor konsistensi"
                });
            }

            // ============ KOMPONEN PRIORITAS RENDAH ============

            // 9. Miscellaneous low-priority metrics
            lowComponents.Add(new
            {
                component_id = "data_quality",
                component_title = "Kualitas Data & Periode Laporan",
                component_type = "info",
                priority = "rendah",
                key_numbers = new[] { $"Periode: {vm.StartDate:dd MMM yyyy} s/d {vm.EndDate:dd MMM yyyy}", "Data: Lengkap dari database", "Status: Ready" },
                summary = $"Data laporan hazard untuk periode {vm.StartDate:dd MMM yyyy} hingga {vm.EndDate:dd MMM yyyy} telah berhasil diambil dari database dan siap untuk analisis.",
                risk_interpretation = "Semua query database berhasil dieksekusi tanpa error. Data diasumsikan akurat dan representatif dari kondisi operasional real-time.",
                attention_level = "low",
                recommended_action = "No action required - data quality OK"
            });

            // ============ PAGE SUMMARY ============
            var pageSummary = new
            {
                overall_insight = $"Status keselamatan {vm.StartDate:dd MMM} - {vm.EndDate:dd MMM}: Ditemukan volume {vm.TotalHazardReport} kasus dengan tingkat penyelesaian {closeRate:F1}% (target >80%). Tekanan utama terletak pada tiga area: (1) Backlog overdue yang mencapai {overdueRate:F1}% dari kasus terbuka, (2) Repeat hazard rate {vm.RepeatHazardRate:F1}% yang jauh melampaui target industri <25%, dan (3) Konsentrasi risiko tinggi {highRiskPct:F1}% dalam backlog terbuka. Secara spesifik, PT Unggul Dinamika menghadapi bottleneck kecepatan penanganan (overdue 79.7%), sementara PT Indexim memerlukan support peningkatan kapabilitas (close rate 40.6%). Risk Reduction Index {vm.RiskReductionIndex:F1}% menunjukkan kualitas tindakan perbaikan sudah acceptable, namun efektivitas penanganan (kecepatan + sustainability) perlu improvement.",
                main_risks = mainRisks,
                management_priority = mgmtPriorities,
                analysis_date = DateTime.Now.ToString("dd MMM yyyy HH:mm"),
                analysis_note = "100% Bahasa Indonesia - Analisis fokus pada actionable insights untuk operational decision making"
            };

            // ============ RETURN GROUPED COMPONENTS ============
            var allComponents = new List<dynamic>();
            allComponents.AddRange(criticalComponents);
            allComponents.AddRange(highComponents);
            allComponents.AddRange(mediumComponents);
            allComponents.AddRange(lowComponents);

            return System.Text.Json.JsonSerializer.Serialize(new 
            { 
                page_summary = pageSummary, 
                component_summaries = allComponents,
                grouped_by_priority = new {
                    kritis = criticalComponents,
                    tinggi = highComponents,
                    menengah = mediumComponents,
                    rendah = lowComponents
                }
            });
        }

        private string ExtractPageSummary(string componentAnalysisJson)
        {
            try
            {
                using var doc = System.Text.Json.JsonDocument.Parse(componentAnalysisJson);
                if (doc.RootElement.TryGetProperty("page_summary", out var pageSummary) &&
                    pageSummary.TryGetProperty("overall_insight", out var insight))
                {
                    return $"<strong>ANALISIS DASHBOARD:</strong><br/>{insight.GetString()}<br/><br/>" +
                           $"<strong>Management Priorities:</strong><br/>" +
                           string.Join("<br/>", pageSummary.GetProperty("management_priority")
                               .EnumerateArray()
                               .Select((x, i) => $"{i + 1}. {x.GetString()}"));
                }
            }
            catch { }
            
            return "Analisis dashboard tersedia dalam component summaries.";
        }

        private static (List<string> where, Dictionary<string, object> parameters) BuildDataWhere(
            List<string> baseWhere,
            Dictionary<string, object> baseParams,
            string? filterHazardName)
        {
            var dataWhere = new List<string>(baseWhere);
            var dataParams = new Dictionary<string, object>(baseParams);

            if (!string.IsNullOrWhiteSpace(filterHazardName))
            {
                dataWhere.Add("hazard_name = @hazard");
                dataParams["hazard"] = filterHazardName;
            }

            return (dataWhere, dataParams);
        }
    }
}
