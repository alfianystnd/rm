namespace RM.Models
{
    public class FatiguePredictionViewModel
    {
        public DateTime Date { get; set; } = DateTime.Today;
        public string SelectedShift { get; set; } = string.Empty;
        public string SelectedDepart { get; set; } = string.Empty;
        public List<string> ShiftOptions { get; set; } = new();
        public List<string> DepartOptions { get; set; } = new();
        public List<FatigueOperatorRowViewModel> Rows { get; set; } = new();
        public List<FatigueOperatorRowViewModel> NextWatchlist { get; set; } = new();
        public bool IsSimulation { get; set; }
        public string ErrorMessage { get; set; } = string.Empty;
        public DateTime WindowStart { get; set; }
        public DateTime WindowEnd { get; set; }
        public string WindowLabel { get; set; } = string.Empty;
        public string AccuracyText { get; set; } = "Belum terukur (label ground truth belum tersedia).";
        public string FormulaText { get; set; } = string.Empty;

        public int TotalOperator { get; set; }
        public int HighRiskCount { get; set; }
        public int MediumRiskCount { get; set; }
        public int LowRiskCount { get; set; }
        public int DrowsyNext2Hours { get; set; }
        public int DrowsyNext4Hours { get; set; }
        public int DrowsyNext1Hour { get; set; }
        public double AvgSleepToday { get; set; }
        public double AvgSleepYesterday { get; set; }
        public double AvgSleepDebt { get; set; }
        public double AvgHoursToDrowsy { get; set; }
        public string NearestDrowsyLabel { get; set; } = "-";
        public string NearestDrowsyOperator { get; set; } = "-";
    }

    public class FatigueOperatorRowViewModel
    {
        public DateTime Date { get; set; }
        public string Shift { get; set; } = string.Empty;
        public string Roster { get; set; } = string.Empty;
        public string IdUser { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string NoNik { get; set; } = string.Empty;
        public string Depart { get; set; } = string.Empty;
        public string Posisi { get; set; } = string.Empty;
        public double SleepTodayHours { get; set; }
        public double SleepYesterdayHours { get; set; }
        public double SleepDebtHours { get; set; }
        public string NoteUpload { get; set; } = string.Empty;
        public string Descrip { get; set; } = string.Empty;
        public string KategoriEffJamTidur { get; set; } = string.Empty;
        public DateTime? FingerStart { get; set; }
        public DateTime? WakeUpTime { get; set; }
        public double WakeHours { get; set; }
        public string WakeSource { get; set; } = string.Empty;
        public bool IsManualWake { get; set; }

        public DateTime PredictedDrowsyTime { get; set; }
        public double HoursToDrowsy { get; set; }
        public int FatigueScore { get; set; }
        public int RiskScore { get; set; }
        public string RiskLevel { get; set; } = "Rendah";
    }
}
