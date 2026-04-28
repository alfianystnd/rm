using System.Net;
using System.Net.Mail;
using System.Text;

namespace RM.Services
{
    public sealed class DailySummaryEmailHostedService : BackgroundService
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<DailySummaryEmailHostedService> _logger;

        public DailySummaryEmailHostedService(
            IConfiguration configuration,
            ILogger<DailySummaryEmailHostedService> logger)
        {
            _configuration = configuration;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var enabled = _configuration.GetValue<bool>("OutlookEmail:Enabled")
                          && _configuration.GetValue<bool>("OutlookEmail:Schedule:Enabled");
            if (!enabled)
            {
                _logger.LogInformation("Scheduler email harian nonaktif (OutlookEmail:Enabled atau Schedule:Enabled = false).");
                return;
            }

            var timezoneId = _configuration["OutlookEmail:Schedule:TimeZone"] ?? "Asia/Makassar";
            var runAtText = _configuration["OutlookEmail:Schedule:DailyAt"] ?? "07:00";
            var weekDaysText = _configuration["OutlookEmail:Schedule:WeekDays"] ?? "Monday,Thursday";
            var runAt = ParseTime(runAtText, new TimeSpan(7, 0, 0));
            var weekDays = ParseWeekDays(weekDaysText);
            var tz = ResolveTimeZone(timezoneId);

            _logger.LogInformation("Scheduler email aktif. Jadwal {WeekDays} jam {RunAt} ({TimeZone}).", string.Join(", ", weekDays), runAt, tz.Id);

            while (!stoppingToken.IsCancellationRequested)
            {
                var nowLocal = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, tz);
                var nextRunLocal = GetNextRun(nowLocal, runAt, weekDays);

                var delay = nextRunLocal - nowLocal;
                _logger.LogInformation("Email berikutnya dijadwalkan {NextRunLocal:yyyy-MM-dd HH:mm:ss} ({DelayHours:n1} jam lagi).", nextRunLocal, delay.TotalHours);

                await Task.Delay(delay, stoppingToken);
                if (stoppingToken.IsCancellationRequested)
                {
                    break;
                }

                try
                {
                    await SendSummaryEmailAsync(stoppingToken);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Gagal kirim email Summary Hazard terjadwal.");
                }

                await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
            }
        }

        private async Task SendSummaryEmailAsync(CancellationToken stoppingToken)
        {
            var htmlUrl = BuildSummaryUrl();
            using var http = new HttpClient(new HttpClientHandler
            {
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
            });
            http.Timeout = TimeSpan.FromSeconds(_configuration.GetValue("OutlookEmail:TimeoutSeconds", 30));
            var html = await http.GetStringAsync(htmlUrl, stoppingToken);

            var smtpHost = _configuration["OutlookEmail:SmtpHost"] ?? "smtp.office365.com";
            var smtpPort = _configuration.GetValue("OutlookEmail:SmtpPort", 587);
            var useSsl = _configuration.GetValue("OutlookEmail:UseSsl", false);
            var useStartTls = _configuration.GetValue("OutlookEmail:UseStartTls", true);
            var username = _configuration["OutlookEmail:Username"] ?? string.Empty;
            var password = _configuration["OutlookEmail:Password"] ?? string.Empty;
            var fromEmail = _configuration["OutlookEmail:FromEmail"] ?? username;
            var fromName = _configuration["OutlookEmail:FromName"] ?? "Indexim Data Core";

            var toList = SplitEmails(_configuration["OutlookEmail:To"]);
            var ccList = SplitEmails(_configuration["OutlookEmail:Cc"]);
            var bccList = SplitEmails(_configuration["OutlookEmail:Bcc"]);
            if (toList.Count == 0)
            {
                _logger.LogWarning("Email harian dibatalkan: penerima To kosong.");
                return;
            }

            var subjectTemplate = _configuration["OutlookEmail:Subject"] ?? "[Hazard] Ringkasan Summary Hazard - {date}";
            var subject = subjectTemplate.Replace("{date}", DateTime.Now.ToString("dd MMM yyyy HH:mm"));

            using var mail = new MailMessage
            {
                From = new MailAddress(fromEmail, fromName),
                Subject = subject,
                BodyEncoding = Encoding.UTF8,
                SubjectEncoding = Encoding.UTF8,
                Body = html,
                IsBodyHtml = true
            };

            foreach (var to in toList) mail.To.Add(to);
            foreach (var cc in ccList) mail.CC.Add(cc);
            foreach (var bcc in bccList) mail.Bcc.Add(bcc);

            using var smtp = new SmtpClient(smtpHost, smtpPort)
            {
                EnableSsl = useSsl || useStartTls,
                Credentials = string.IsNullOrWhiteSpace(username) ? CredentialCache.DefaultNetworkCredentials : new NetworkCredential(username, password),
                DeliveryMethod = SmtpDeliveryMethod.Network,
                Timeout = _configuration.GetValue("OutlookEmail:TimeoutSeconds", 30) * 1000
            };

            await smtp.SendMailAsync(mail, stoppingToken);
            _logger.LogInformation("Email Summary Hazard terkirim otomatis ke {ToCount} To, {CcCount} Cc.", toList.Count, ccList.Count);
        }

        private string BuildSummaryUrl()
        {
            var customUrl = _configuration["OutlookEmail:Schedule:SummaryUrl"];
            var key = _configuration["OutlookEmail:Schedule:AccessKey"] ?? string.Empty;
            var baseUrl = string.IsNullOrWhiteSpace(customUrl)
                ? "http://127.0.0.1:5074/HazardReport/SummaryHazardEmailAuto"
                : customUrl!;

            if (string.IsNullOrWhiteSpace(key))
            {
                return baseUrl;
            }

            var separator = baseUrl.Contains('?') ? "&" : "?";
            return $"{baseUrl}{separator}key={Uri.EscapeDataString(key)}";
        }

        private static List<string> SplitEmails(string? raw)
        {
            return (raw ?? string.Empty)
                .Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static TimeSpan ParseTime(string input, TimeSpan fallback)
        {
            return TimeSpan.TryParse(input, out var result) ? result : fallback;
        }

        private static HashSet<DayOfWeek> ParseWeekDays(string raw)
        {
            var map = new Dictionary<string, DayOfWeek>(StringComparer.OrdinalIgnoreCase)
            {
                ["monday"] = DayOfWeek.Monday, ["senin"] = DayOfWeek.Monday,
                ["tuesday"] = DayOfWeek.Tuesday, ["selasa"] = DayOfWeek.Tuesday,
                ["wednesday"] = DayOfWeek.Wednesday, ["rabu"] = DayOfWeek.Wednesday,
                ["thursday"] = DayOfWeek.Thursday, ["kamis"] = DayOfWeek.Thursday,
                ["friday"] = DayOfWeek.Friday, ["jumat"] = DayOfWeek.Friday, ["jum'at"] = DayOfWeek.Friday,
                ["saturday"] = DayOfWeek.Saturday, ["sabtu"] = DayOfWeek.Saturday,
                ["sunday"] = DayOfWeek.Sunday, ["minggu"] = DayOfWeek.Sunday
            };

            var set = new HashSet<DayOfWeek>();
            foreach (var token in (raw ?? string.Empty).Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (map.TryGetValue(token, out var day))
                {
                    set.Add(day);
                }
            }

            if (set.Count == 0)
            {
                set.Add(DayOfWeek.Monday);
                set.Add(DayOfWeek.Thursday);
            }
            return set;
        }

        private static DateTimeOffset GetNextRun(DateTimeOffset nowLocal, TimeSpan runAt, HashSet<DayOfWeek> weekDays)
        {
            for (var i = 0; i < 14; i++)
            {
                var date = nowLocal.Date.AddDays(i);
                if (!weekDays.Contains(date.DayOfWeek))
                {
                    continue;
                }

                var run = date.Add(runAt);
                if (run > nowLocal)
                {
                    return run;
                }
            }

            return nowLocal.Date.AddDays(1).Add(runAt);
        }

        private static TimeZoneInfo ResolveTimeZone(string timezoneId)
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(timezoneId);
            }
            catch
            {
                return TimeZoneInfo.Local;
            }
        }
    }
}
