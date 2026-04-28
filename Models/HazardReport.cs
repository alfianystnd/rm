using System;
using System.Collections.Generic;

namespace RM.Models
{
    public class HazardReportRow
    {
        public DateTime? Date { get; set; }
        public TimeSpan? Time { get; set; }
        public string? Title { get; set; }
        public string? AreaName { get; set; }
        public string? LocationName { get; set; }
        public string? LocationDetail { get; set; }
        public string? HazardName { get; set; }
        public string? HazardTypeName { get; set; }
        public string? HazardSubtypeName { get; set; }
        public string? HazardDangerName { get; set; }
        public string? Remark { get; set; }
        public string? Repair { get; set; }
        public string? RepairRemark { get; set; }
        public string? Status { get; set; }
        public string? PjaName { get; set; }
        public string? PjaNik { get; set; }
        public string? PjaDepartemen { get; set; }
        public string? PjaCompany { get; set; }
        public string? EmployeeName { get; set; }
        public string? EmployeeNik { get; set; }
        public string? EmployeeDepartemen { get; set; }
        public string? EmployeeCompany { get; set; }
        public long Id { get; set; }
        public string? Code { get; set; }
        public string? FotoTemuan { get; set; }
    }

    public class HazardReportIndexViewModel
    {
        public List<HazardReportRow> Items { get; set; } = new();
        public List<HazardReportRow> LatestItems { get; set; } = new();
        public List<ChartPoint> AreaChart { get; set; } = new();
        public List<ChartPoint> LocationChart { get; set; } = new();
        public List<ChartPoint> StatusChart { get; set; } = new();
        public List<ChartPoint> DepartemenChart { get; set; } = new();
        public List<ChartPoint> CompanyChart { get; set; } = new();
        public List<ChartPoint> DangerChart { get; set; } = new();
        public List<CompanyStatusPoint> CompanyStatusReport { get; set; } = new();
        public List<DangerPriorityPoint> DangerPriorityReport { get; set; } = new();
        public List<OpenDeptLocationPoint> OpenDeptLocationReport { get; set; } = new();
        public List<PjaNotClosePoint> PjaNotCloseReport { get; set; } = new();
        public List<WeekFlowPoint> WeekFlowReport { get; set; } = new();
        public List<HazardParetoPoint> HazardParetoReport { get; set; } = new();
        public List<DepartmentPerformancePoint> DepartmentPerformanceReport { get; set; } = new();
        public List<LocationHotspotPoint> LocationHotspotReport { get; set; } = new();
        public List<ChartPoint> AgingNotCloseChart { get; set; } = new();
        public List<ChartPoint> SlaComplianceChart { get; set; } = new();
        public List<DepartmentTakeUpPoint> FastestDepartmentTakeUpReport { get; set; } = new();
        public List<DepartmentTakeUpPoint> SlowestDepartmentTakeUpReport { get; set; } = new();
        public List<TrendDeltaPoint> DeptWeeklyTrendReport { get; set; } = new();
        public List<TrendDeltaPoint> CompanyWeeklyTrendReport { get; set; } = new();
        public List<OverduePicPoint> OverduePicReport { get; set; } = new();
        public List<PicOpenRiskPoint> PicOpenRiskReport { get; set; } = new();
        public List<DepartmentAlertPoint> DepartmentAlertReport { get; set; } = new();
        public List<KpiComparisonPoint> KpiComparisonReport { get; set; } = new();
        public List<SlaHeatmapPoint> SlaHeatmapReport { get; set; } = new();
        public List<string> MonthLabels { get; set; } = new();
        public List<int> MonthKondisi { get; set; } = new();
        public List<int> MonthTindakan { get; set; } = new();
        public List<string> WeekLabelsTrend { get; set; } = new();
        public List<int> WeekKondisiTrend { get; set; } = new();
        public List<int> WeekTindakanTrend { get; set; } = new();
        public int MonthlyTargetValue { get; set; }
        public int WeeklyTargetValue { get; set; }
        public List<ChartPoint> HazardTypeChart { get; set; } = new();
        public List<string> StatusOptions { get; set; } = new();
        public List<string> CompanyOptions { get; set; } = new();
        public List<string> DepartemenOptions { get; set; } = new();
        public string? Keyword { get; set; }
        public string? FilterHazardName { get; set; }
        public string? FilterStatus { get; set; }
        public string? FilterArea { get; set; }
        public string? FilterCompany { get; set; }
        public string? FilterDepartemen { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
        public int TotalCount { get; set; }
        public int TotalPages { get; set; }
        public int TotalAll { get; set; }
        public int TotalKondisi { get; set; }
        public int TotalTindakan { get; set; }
        public int TotalArea { get; set; }
        public int TotalLokasi { get; set; }
        public int TotalOpen { get; set; }
        public int TotalClose { get; set; }
        public int TotalOtherStatus { get; set; }
        public double CloseRate { get; set; }
        public double AvgPerDay { get; set; }
        public DateTime? LastUpdateDate { get; set; }
        public int HighPriorityOpen { get; set; }
        public double OpenPressureIndex { get; set; }
        public int Recent30Open { get; set; }
        public int Previous30Open { get; set; }
        public int Recent30Close { get; set; }
        public int Previous30Close { get; set; }
        public double OpenTrendDeltaPercent { get; set; }
        public double CloseTrendDeltaPercent { get; set; }
    }

    public class ChartPoint
    {
        public string Label { get; set; } = string.Empty;
        public int Value { get; set; }
    }

    public class CompanyStatusPoint
    {
        public string Label { get; set; } = string.Empty;
        public int Open { get; set; }
        public int Close { get; set; }
        public int Other { get; set; }
        public int Total { get; set; }
        public double CloseRate { get; set; }
    }

    public class DangerPriorityPoint
    {
        public string DangerName { get; set; } = string.Empty;
        public int PriorityRank { get; set; }
        public int Open { get; set; }
        public int Close { get; set; }
        public int Total { get; set; }
        public double OpenRate { get; set; }
    }

    public class OpenDeptLocationPoint
    {
        public string Departemen { get; set; } = string.Empty;
        public string Company { get; set; } = string.Empty;
        public string Area { get; set; } = string.Empty;
        public string Location { get; set; } = string.Empty;
        public string WorstDanger { get; set; } = string.Empty;
        public int TotalNotClose { get; set; }
        public DateTime? LastDate { get; set; }
    }

    public class PjaNotClosePoint
    {
        public string PjaName { get; set; } = string.Empty;
        public string PjaNik { get; set; } = string.Empty;
        public string Departemen { get; set; } = string.Empty;
        public string Company { get; set; } = string.Empty;
        public int TotalNotClose { get; set; }
        public DateTime? LastDate { get; set; }
        public string LastArea { get; set; } = string.Empty;
        public string LastLocation { get; set; } = string.Empty;
    }

    public class WeekFlowPoint
    {
        public string Label { get; set; } = string.Empty;
        public int Open { get; set; }
        public int Close { get; set; }
        public int Total { get; set; }
    }

    public class HazardParetoPoint
    {
        public string Label { get; set; } = string.Empty;
        public int Value { get; set; }
        public double CumulativePercent { get; set; }
    }

    public class DepartmentPerformancePoint
    {
        public string Label { get; set; } = string.Empty;
        public int Open { get; set; }
        public int Close { get; set; }
        public int Total { get; set; }
    }

    public class LocationHotspotPoint
    {
        public string Label { get; set; } = string.Empty;
        public string Area { get; set; } = string.Empty;
        public int Open { get; set; }
        public int HighRiskOpen { get; set; }
        public int Total { get; set; }
        public DateTime? LastDate { get; set; }
    }

    public class DepartmentTakeUpPoint
    {
        public string Departemen { get; set; } = string.Empty;
        public int Total { get; set; }
        public int Open { get; set; }
        public int Close { get; set; }
        public double CloseRate { get; set; }
        public double AvgOpenAgeDays { get; set; }
        public int MaxOpenAgeDays { get; set; }
    }

    public class TrendDeltaPoint
    {
        public string Label { get; set; } = string.Empty;
        public int CurrentWeek { get; set; }
        public int PreviousWeek { get; set; }
        public int Delta => CurrentWeek - PreviousWeek;
        public double DeltaPercent { get; set; }
    }

    public class OverduePicPoint
    {
        public string PicName { get; set; } = string.Empty;
        public string PicNik { get; set; } = string.Empty;
        public string Departemen { get; set; } = string.Empty;
        public string Company { get; set; } = string.Empty;
        public int TotalOpen { get; set; }
        public int Overdue7 { get; set; }
        public int Overdue14 { get; set; }
        public double AvgOpenAgeDays { get; set; }
        public int MaxOpenAgeDays { get; set; }
    }

    public class SlaHeatmapPoint
    {
        public string Departemen { get; set; } = string.Empty;
        public string WeekLabel { get; set; } = string.Empty;
        public int OverdueCount { get; set; }
        public int TotalOpen { get; set; }
        public double OverdueRate { get; set; }
    }

    public class PicOpenRiskPoint
    {
        public string PicName { get; set; } = string.Empty;
        public string PicNik { get; set; } = string.Empty;
        public string Departemen { get; set; } = string.Empty;
        public string Company { get; set; } = string.Empty;
        public string DangerName { get; set; } = string.Empty;
        public int PriorityRank { get; set; }
        public int OpenCount { get; set; }
        public int TotalOpen { get; set; }
    }

    public class DepartmentAlertPoint
    {
        public string Departemen { get; set; } = string.Empty;
        public int Open { get; set; }
        public int Close { get; set; }
        public int Total { get; set; }
        public double CloseRate { get; set; }
        public int Kritis { get; set; }
        public int Ekstrim { get; set; }
        public int Tinggi { get; set; }
        public int Sedang { get; set; }
        public int Rendah { get; set; }
        public string DominantDanger { get; set; } = string.Empty;
    }

    public class KpiComparisonPoint
    {
        public string Metric { get; set; } = string.Empty;
        public double CurrentValue { get; set; }
        public double PreviousValue { get; set; }
        public double DeltaValue { get; set; }
        public double DeltaPercent { get; set; }
        public string ValueFormat { get; set; } = "number";
    }
}
