using System.Collections.Generic;

namespace RM.Models
{
    public class LoginViewModel
    {
        public string? ReturnUrl { get; set; }
        public string? Username { get; set; }
        public string? ErrorMessage { get; set; }
        public bool AdEnabled { get; set; }
        public string Domain { get; set; } = "MC.com";
        public string OverallStatus { get; set; } = "Unknown";
        public string OverallDetail { get; set; } = string.Empty;
        public List<AdServerStatusViewModel> Servers { get; set; } = new();
    }

    public class AdServerStatusViewModel
    {
        public string Server { get; set; } = string.Empty;
        public bool PingOk { get; set; }
        public bool Port389Ok { get; set; }
        public bool AdReachable { get; set; }
        public string Detail { get; set; } = string.Empty;
    }
}
