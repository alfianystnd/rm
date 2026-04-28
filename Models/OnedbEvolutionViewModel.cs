namespace RM.Models
{
    public class OnedbEvolutionViewModel
    {
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }

        public int TotalKaryawanAktif { get; set; }
        public int TotalKaryawanNonaktif { get; set; }
        public int TotalPerusahaanAktif { get; set; }
        public int TotalPerusahaanNonaktif { get; set; }
        public int ReaktivasiApproved30d { get; set; }
        public int ReaktivasiPending30d { get; set; }

        public int SumKaryawanMasuk { get; set; }
        public int SumKaryawanKeluar { get; set; }
        public int SumNetto { get; set; }
        public int SumPerusahaanBaru { get; set; }
        public int SumReaktivasiApproved { get; set; }
        public int ActiveDays { get; set; }

        public int HeadcountLatest { get; set; }
        public int HeadcountHighest { get; set; }
        public int HeadcountLowest { get; set; }
        public DateTime? HeadcountLatestDate { get; set; }
        public int ActiveVsHeadcountGap { get; set; }
        public int NettoPositiveDays { get; set; }
        public int NettoNegativeDays { get; set; }
        public double AvgNettoPerDay { get; set; }
        public double TurnoverPressureRate { get; set; }

        public List<string> TrendLabels { get; set; } = new();
        public List<int> TrendMasuk { get; set; } = new();
        public List<int> TrendKeluar { get; set; } = new();
        public List<int> TrendNetto { get; set; } = new();
        public List<int> TrendHeadcount { get; set; } = new();
        public List<string> CompanyMovementLabels { get; set; } = new();
        public List<int> CompanyMovementMasuk { get; set; } = new();
        public List<int> CompanyMovementKeluar { get; set; } = new();
        public List<int> CompanyMovementNetto { get; set; } = new();
        public List<CompanyMovementRowViewModel> CompanyMovementRows { get; set; } = new();

        public List<OnedbDailyRowViewModel> DailyRows { get; set; } = new();

        public string? ErrorMessage { get; set; }
        public bool IsSimulation { get; set; }
    }

    public class OnedbDailyRowViewModel
    {
        public DateTime Tanggal { get; set; }
        public int KaryawanMasuk { get; set; }
        public int KaryawanKeluar { get; set; }
        public int Netto { get; set; }
        public int PerusahaanBaru { get; set; }
        public int ReaktivasiApproved { get; set; }
        public int? TotalAktif { get; set; }
    }

    public class CompanyMovementRowViewModel
    {
        public int PerusahaanId { get; set; }
        public string NamaPerusahaan { get; set; } = string.Empty;
        public int KaryawanMasuk { get; set; }
        public int KaryawanKeluar { get; set; }
        public int PergerakanBersih { get; set; }
    }
}
