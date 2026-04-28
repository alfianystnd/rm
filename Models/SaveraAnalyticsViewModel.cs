namespace RM.Models
{
    public class SaveraAnalyticsViewModel
    {
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public string? Shift { get; set; }
        public string? Depart { get; set; }

        public List<string> ShiftOptions { get; set; } = new();
        public List<string> DepartOptions { get; set; } = new();

        public int TotalRows { get; set; }
        public int TotalDays { get; set; }
        public int TotalDepart { get; set; }
        public int TotalShift { get; set; }
        public int LowSleepCount { get; set; }
        public int NormalSleepCount { get; set; }
        public double AvgPerDay { get; set; }
        public double LowSleepRate { get; set; }
        public int NotAllowedWorkCount { get; set; }
        public int AnomalyCount { get; set; }
        public int RestCount { get; set; }
        public int LateUploadCount { get; set; }
        public int NullDescripCount { get; set; }

        public List<string> TrendLabels { get; set; } = new();
        public List<int> TrendValues { get; set; } = new();

        public List<string> ShiftLabels { get; set; } = new();
        public List<int> ShiftValues { get; set; } = new();

        public List<string> CategoryLabels { get; set; } = new();
        public List<int> CategoryValues { get; set; } = new();

        public List<string> DepartLabels { get; set; } = new();
        public List<int> DepartValues { get; set; } = new();

        public List<string> DurationLabels { get; set; } = new();
        public List<int> DurationValues { get; set; } = new();

        public List<string> NotAllowedShiftLabels { get; set; } = new();
        public List<int> NotAllowedShiftValues { get; set; } = new();

        public List<string> DescripLabels { get; set; } = new();
        public List<int> DescripValues { get; set; } = new();

        public List<SaveraShiftStatViewModel> ShiftStats { get; set; } = new();

        public List<SaveraRowViewModel> LatestRows { get; set; } = new();

        public bool IsSimulation { get; set; }
        public string? ErrorMessage { get; set; }
    }

    public class SaveraShiftStatViewModel
    {
        public string Shift { get; set; } = string.Empty;
        public int Total { get; set; }
        public int NotAllowed { get; set; }
        public int Anomaly { get; set; }
        public int Rest { get; set; }
        public int LateUpload { get; set; }
    }

    public class SaveraRowViewModel
    {
        public DateTime? Date { get; set; }
        public string Shift { get; set; } = string.Empty;
        public string Depart { get; set; } = string.Empty;
        public string KategoriEffJamTidur { get; set; } = string.Empty;
        public string SleepCategory { get; set; } = string.Empty;
        public string Note { get; set; } = string.Empty;
        public string Descrip { get; set; } = string.Empty;
        public string NoteSync { get; set; } = string.Empty;
        public string NoteUpload { get; set; } = string.Empty;
    }
}
