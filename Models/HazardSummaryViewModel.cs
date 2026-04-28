using System;
using System.Collections.Generic;

namespace RM.Models
{
    public class HazardSummaryViewModel
    {
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public string FilterCompany { get; set; } = string.Empty;

        public int TotalHazardReport { get; set; }
        public int TotalKta { get; set; }
        public int TotalTta { get; set; }
        public int DistinctDepartemenPelapor { get; set; }
        public int OverdueOpen7Days { get; set; }
        public int OverdueOpen14Days { get; set; }
        public int HighRiskOpenCount { get; set; }
        public double RiskReductionIndex { get; set; }
        public double RepeatHazardRate { get; set; }
        public double HighRiskResolutionRate { get; set; }
        public int RepeatHazardSignatureCount { get; set; }
        public int UniqueHazardSignatureCount { get; set; }
        public int WeightedRiskTotal { get; set; }
        public int WeightedRiskClosed { get; set; }
        public int HighRiskTotal { get; set; }
        public int HighRiskClosed { get; set; }

        public List<string> CompanyOptions { get; set; } = new();
        public List<ChartPoint> DepartemenPelaporChart { get; set; } = new();
        public List<DeptReporterPoint> DepartemenPelaporTop { get; set; } = new();
        public List<string> DepartemenDistinctList { get; set; } = new();
        public List<string> TrendLabels { get; set; } = new();
        public List<int> TrendKta { get; set; } = new();
        public List<int> TrendTta { get; set; } = new();
        public List<ChartPoint> StatusTemuanChart { get; set; } = new();
        public List<ChartPoint> RisikoOpenChart { get; set; } = new();
        public List<CompanyRiskPoint> RisikoOpenPerCompanyChart { get; set; } = new();
        public List<ChartPoint> LokasiOpenChart { get; set; } = new();
        public List<LocationCompanyPoint> LokasiOpenDetail { get; set; } = new();
        public List<OverdueHazardPoint> OverdueHazardTop { get; set; } = new();
        public List<CompanySummaryPoint> CompanySummary { get; set; } = new();
        public List<AreaDangerPoint> AreaDangerTop { get; set; } = new();
        public List<ChartPoint> AreaDangerChart { get; set; } = new();
        public List<CompanyDailyStatusPoint> CompanyDailyStatus7d { get; set; } = new();
        public List<CompanyWeeklyComparePoint> CompanyWeeklyCompare { get; set; } = new();
        public List<OpenCloseByLabelPoint> DeptCompanyPerformanceChart { get; set; } = new();
        public List<OpenCloseByLabelPoint> LokasiStatusChart { get; set; } = new();
        public List<OpenCloseByLabelPoint> HazardTypeStatusChart { get; set; } = new();
        public List<OpenCloseByLabelPoint> HazardSubtypeStatusChart { get; set; } = new();

        // Hasil analisa AI online - comprehensive
        public string? AiAnalysisResult { get; set; }
        public string? AiCompanyInsights { get; set; }
        public string? AiAreaInsights { get; set; }
        public string? AiRiskInsights { get; set; }
        public string? AiDeptInsights { get; set; }
        public string? AiRecommendations { get; set; }
    }

    public class DeptReporterPoint
    {
        public string Departemen { get; set; } = string.Empty;
        public int Total { get; set; }
        public string CompanyDominan { get; set; } = string.Empty;
        public string ColorHex { get; set; } = "#3b82f6";
    }

    public class CompanyRiskPoint
    {
        public string Company { get; set; } = string.Empty;
        public int Kritis { get; set; }
        public int Ekstrim { get; set; }
        public int Tinggi { get; set; }
        public int Sedang { get; set; }
        public int Rendah { get; set; }
        public int TotalOpen { get; set; }
    }

    public class OverdueHazardPoint
    {
        public string Code { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Remark { get; set; } = string.Empty;
        public string Company { get; set; } = string.Empty;
        public string Departemen { get; set; } = string.Empty;
        public string Lokasi { get; set; } = string.Empty;
        public string RiskLevel { get; set; } = string.Empty;
        public int RiskRank { get; set; }
        public int AgeDays { get; set; }
        public DateTime? Date { get; set; }
    }

    public class CompanySummaryPoint
    {
        public string Company { get; set; } = string.Empty;
        public int Total { get; set; }
        public int DistinctDepartemenPelapor { get; set; }
        public int Open { get; set; }
        public int Close { get; set; }
        public double CloseRate { get; set; }
        public int HighRiskOpen { get; set; }
        public int Overdue7 { get; set; }
        public int Overdue14 { get; set; }
        public int KritisOpen { get; set; }
        public int EkstrimOpen { get; set; }
        public int TinggiOpen { get; set; }
        public int SedangOpen { get; set; }
        public int RendahOpen { get; set; }
        public string TopDepartemenPelapor { get; set; } = string.Empty;
        public string TopAreaOpen { get; set; } = string.Empty;
        public string TopLokasiOpen { get; set; } = string.Empty;
        public string ColorHex { get; set; } = "#2563eb";
    }

    public class AreaDangerPoint
    {
        public string Area { get; set; } = string.Empty;
        public int OpenCount { get; set; }
        public int HighRiskOpen { get; set; }
        public int RiskScore { get; set; }
    }

    public class LocationCompanyPoint
    {
        public string Lokasi { get; set; } = string.Empty;
        public int OpenCount { get; set; }
        public string CompanyDominan { get; set; } = string.Empty;
        public string ColorHex { get; set; } = "#2563eb";
    }

    public class CompanyDailyStatusPoint
    {
        public DateTime Tanggal { get; set; }
        public string Company { get; set; } = string.Empty;
        public int Open { get; set; }
        public int Close { get; set; }
    }

    public class CompanyWeeklyComparePoint
    {
        public string Company { get; set; } = string.Empty;
        public int OpenThisWeek { get; set; }
        public int OpenPrevWeek { get; set; }
        public int CloseThisWeek { get; set; }
        public int ClosePrevWeek { get; set; }
        public int DeltaOpen { get; set; }
        public int DeltaClose { get; set; }
    }

    public class OpenCloseByLabelPoint
    {
        public string Label { get; set; } = string.Empty;
        public string Company { get; set; } = string.Empty;
        public int Open { get; set; }
        public int Close { get; set; }
        public int Total { get; set; }
    }
}
