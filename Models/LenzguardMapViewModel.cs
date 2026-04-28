namespace RM.Models
{
    public class LenzguardMapViewModel
    {
        public List<LenzguardUnitOptionViewModel> UnitOptions { get; set; } = new();
        public string ErrorMessage { get; set; } = string.Empty;
    }

    public class LenzguardUnitOptionViewModel
    {
        public string UnitId { get; set; } = string.Empty;
        public string UnitNumber { get; set; } = string.Empty;
        public string UnitType { get; set; } = string.Empty;
    }

    public class LenzguardMapResponseViewModel
    {
        public List<LenzguardUnitTrackViewModel> Units { get; set; } = new();
        public string ErrorMessage { get; set; } = string.Empty;
    }

    public class LenzguardUnitTrackViewModel
    {
        public string UnitId { get; set; } = string.Empty;
        public string UnitNumber { get; set; } = string.Empty;
        public string UnitType { get; set; } = string.Empty;
        public double? LatestLat { get; set; }
        public double? LatestLng { get; set; }
        public DateTime? LatestTime { get; set; }
        public List<LenzguardTrackPointViewModel> History { get; set; } = new();
        public LenzguardApiStatusViewModel? ApiStatus { get; set; }
    }

    public class LenzguardTrackPointViewModel
    {
        public double? Lat { get; set; }
        public double? Lng { get; set; }
        public double? Speed { get; set; }
        public DateTime? Time { get; set; }
    }

    public class LenzguardApiStatusViewModel
    {
        public double? Lat { get; set; }
        public double? Lng { get; set; }
        public double? Speed { get; set; }
        public DateTime? GpsTime { get; set; }
        public string RawId { get; set; } = string.Empty;
    }
}
