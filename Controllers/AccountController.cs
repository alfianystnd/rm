using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using RM.Models;
using System;
using System.DirectoryServices.AccountManagement;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace RM.Controllers
{
    public class AccountController : Controller
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<AccountController> _logger;

        public AccountController(IConfiguration configuration, ILogger<AccountController> logger)
        {
            _configuration = configuration;
            _logger = logger;
        }

        [HttpGet]
        public IActionResult Login(string? returnUrl = null)
        {
            if (string.Equals(HttpContext.Session.GetString("AUTH_OK"), "1", StringComparison.Ordinal))
            {
                return RedirectToAction("Dashboard", "HazardReport");
            }

            var vm = BuildLoginViewModel(returnUrl, null, null);
            return View(vm);
        }

        [HttpPost]
        public IActionResult Login(string username, string password, string? returnUrl = null)
        {
            var vm = BuildLoginViewModel(returnUrl, username, null);
            _logger.LogInformation("Login attempt: user={User}, returnUrl={ReturnUrl}", username, returnUrl);
            Console.WriteLine($"[AUTH][INFO] Login attempt user={username} returnUrl={returnUrl}");

            if (!TryValidateAdCredential(username, password, vm, out var normalizedUser, out var loginError))
            {
                vm.ErrorMessage = loginError ?? "Login gagal.";
                _logger.LogWarning("Login failed: user={User}, reason={Reason}", username, vm.ErrorMessage);
                Console.WriteLine($"[AUTH][FAIL] user={username} reason={vm.ErrorMessage}");
                return View(vm);
            }

            HttpContext.Session.SetString("AUTH_OK", "1");
            HttpContext.Session.SetString("AUTH_USER", normalizedUser ?? username);
            _logger.LogInformation("Login success: user={User}", normalizedUser ?? username);
            Console.WriteLine($"[AUTH][OK] user={normalizedUser ?? username}");

            if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                if (string.Equals(returnUrl, "/", StringComparison.Ordinal)
                    || returnUrl.StartsWith("/Account/Login", StringComparison.OrdinalIgnoreCase))
                {
                    return RedirectToAction("Dashboard", "HazardReport");
                }
                return Redirect(returnUrl);
            }

            return RedirectToAction("Dashboard", "HazardReport");
        }

        [HttpGet]
        public IActionResult Logout()
        {
            HttpContext.Session.Clear();
            return RedirectToAction("Login");
        }

        private LoginViewModel BuildLoginViewModel(string? returnUrl, string? username, string? error)
        {
            var vm = new LoginViewModel
            {
                ReturnUrl = returnUrl,
                Username = username,
                ErrorMessage = error,
                AdEnabled = _configuration.GetValue<bool>("AdAuth:Enabled"),
                Domain = _configuration["AdAuth:Domain"] ?? "MC.com"
            };

            var serverSetting = _configuration["AdAuth:Server"];
            var servers = (serverSetting ?? string.Empty)
                .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (servers.Length == 0) servers = new[] { vm.Domain };

            foreach (var server in servers.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                vm.Servers.Add(CheckAdServerStatus(server));
            }

            if (!vm.AdEnabled)
            {
                vm.OverallStatus = "AD Nonaktif";
                vm.OverallDetail = "Konfigurasi AdAuth:Enabled masih false.";
            }
            else if (vm.Servers.Any(x => x.AdReachable))
            {
                vm.OverallStatus = "AD Tersedia";
                vm.OverallDetail = "Setidaknya satu server Active Directory bisa diakses.";
            }
            else if (vm.Servers.Any(x => x.PingOk || x.Port389Ok))
            {
                vm.OverallStatus = "AD Tidak Responsif";
                vm.OverallDetail = "Jaringan terdeteksi, tetapi autentikasi AD belum bisa diproses.";
            }
            else
            {
                vm.OverallStatus = "Jaringan Bermasalah";
                vm.OverallDetail = "Server AD tidak dapat dijangkau melalui ping/port LDAP.";
            }

            return vm;
        }

        private static AdServerStatusViewModel CheckAdServerStatus(string server)
        {
            var status = new AdServerStatusViewModel { Server = server };

            if (!OperatingSystem.IsWindows())
            {
                status.AdReachable = false;
                status.Detail = "Autentikasi Active Directory hanya didukung di Windows.";
                return status;
            }

            try
            {
                using var ping = new Ping();
                var reply = ping.Send(server, 700);
                status.PingOk = reply?.Status == IPStatus.Success;
            }
            catch
            {
                status.PingOk = false;
            }

            status.Port389Ok = CheckTcpPort(server, 389, 700);

            try
            {
                using var context = new PrincipalContext(ContextType.Domain, server);
                _ = context.ValidateCredentials("__ad_health__", "invalid_password__", ContextOptions.Negotiate);
                status.AdReachable = true;
                status.Detail = "Koneksi AD terdeteksi.";
            }
            catch (Exception ex)
            {
                status.AdReachable = false;
                status.Detail = ex.Message;
            }

            return status;
        }

        private static bool CheckTcpPort(string host, int port, int timeoutMs)
        {
            try
            {
                using var client = new TcpClient();
                var task = client.ConnectAsync(host, port);
                return task.Wait(timeoutMs) && client.Connected;
            }
            catch
            {
                return false;
            }
        }

        private bool TryValidateAdCredential(string username, string password, LoginViewModel vm, out string? normalizedUser, out string? errorMessage)
        {
            normalizedUser = null;
            errorMessage = null;

            if (!OperatingSystem.IsWindows())
            {
                errorMessage = "Autentikasi Active Directory hanya didukung di Windows.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
            {
                errorMessage = "Username dan password wajib diisi.";
                return false;
            }

            if (!vm.AdEnabled)
            {
                errorMessage = "Autentikasi AD belum diaktifkan.";
                Console.WriteLine("[AUTH][ERROR] AD auth disabled by config.");
                return false;
            }

            if (!vm.Servers.Any(s => s.AdReachable))
            {
                errorMessage = "Semua server AD tidak dapat dijangkau. Cek jaringan atau status server AD.";
                Console.WriteLine("[AUTH][ERROR] No AD server reachable.");
                return false;
            }

            var domain = vm.Domain;
            var netbios = _configuration["AdAuth:Netbios"];
            if (string.IsNullOrWhiteSpace(netbios))
            {
                var split = domain.Split('.', StringSplitOptions.RemoveEmptyEntries);
                netbios = split.Length > 0 ? split[0] : domain;
            }

            var loginUpn = username.Contains('@', StringComparison.Ordinal) ? username : $"{username}@{domain}";
            var samName = username.Contains('@', StringComparison.Ordinal) ? username.Split('@')[0] : username;
            var netbiosLogin = username.Contains('\\', StringComparison.Ordinal) ? username : $@"{netbios}\{samName}";
            var lastReachableServer = string.Empty;

            foreach (var server in vm.Servers.Select(x => x.Server))
            {
                try
                {
                    lastReachableServer = server;
                    Console.WriteLine($"[AUTH][TRY] server={server} user={samName}");
                    using var context = new PrincipalContext(ContextType.Domain, server);
                    var valid = context.ValidateCredentials(samName, password, ContextOptions.Negotiate)
                        || context.ValidateCredentials(loginUpn, password, ContextOptions.Negotiate)
                        || context.ValidateCredentials(netbiosLogin, password, ContextOptions.Negotiate);

                    if (valid)
                    {
                        normalizedUser = samName;
                        Console.WriteLine($"[AUTH][OK] server={server} user={samName}");
                        return true;
                    }

                    var userExists = UserPrincipal.FindByIdentity(context, IdentityType.SamAccountName, samName) != null
                        || UserPrincipal.FindByIdentity(context, IdentityType.UserPrincipalName, loginUpn) != null;

                    errorMessage = userExists
                        ? "Password salah untuk akun AD tersebut."
                        : "Username AD tidak ditemukan.";
                    Console.WriteLine($"[AUTH][FAIL] server={server} user={samName} reason={errorMessage}");
                    return false;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "AD login exception on server {Server} for user {User}", server, username);
                    Console.WriteLine($"[AUTH][ERROR] server={server} user={samName} ex={ex.Message}");
                    // Coba server berikutnya.
                }
            }

            if (!string.IsNullOrWhiteSpace(lastReachableServer))
            {
                errorMessage = $"Autentikasi gagal pada server AD {lastReachableServer}.";
                Console.WriteLine($"[AUTH][FAIL] lastReachableServer={lastReachableServer} user={samName}");
            }
            else
            {
                errorMessage = "Tidak dapat terhubung ke server Active Directory.";
                Console.WriteLine($"[AUTH][ERROR] no-server-connected user={samName}");
            }
            return false;
        }
    }
}
