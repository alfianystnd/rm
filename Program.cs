using RM.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddSession(options =>
{
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.IdleTimeout = TimeSpan.FromDays(7);
    options.Cookie.MaxAge = TimeSpan.FromDays(7);
});
builder.Services.AddHostedService<DailySummaryEmailHostedService>();

var app = builder.Build();

var configuredUrls = builder.Configuration["ASPNETCORE_URLS"] ?? string.Empty;
var hasHttpsEndpoint = configuredUrls.Contains("https://", StringComparison.OrdinalIgnoreCase)
    || !string.IsNullOrWhiteSpace(builder.Configuration["Kestrel:Endpoints:Https:Url"]);
var hasHttpEndpoint =
    configuredUrls.Contains("http://", StringComparison.OrdinalIgnoreCase)
    || !string.IsNullOrWhiteSpace(builder.Configuration["Kestrel:Endpoints:Http:Url"]);

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
    app.UseHttpsRedirection();
}
else if (hasHttpsEndpoint)
{
    app.UseHttpsRedirection();
}
else
{
    app.Logger.LogWarning("HTTPS redirection dinonaktifkan karena endpoint HTTPS tidak terkonfigurasi pada profile ini.");
}
app.UseStaticFiles();
app.UseRouting();
app.UseSession();

app.Use(async (context, next) =>
{
    await next();
    var p = context.Request.Path.Value ?? string.Empty;
    if (p.StartsWith("/Account", StringComparison.OrdinalIgnoreCase))
    {
        Console.WriteLine($"[HTTP] {context.Request.Method} {p}{context.Request.QueryString} => {context.Response.StatusCode}");
    }
});

app.Use(async (context, next) =>
{
    await next();

    if (context.Request.Path.StartsWithSegments("/Account/Login", StringComparison.OrdinalIgnoreCase)
        && HttpMethods.IsPost(context.Request.Method))
    {
        string user;
        try
        {
            user = context.Request.HasFormContentType ? context.Request.Form["username"].ToString() : "(no-form)";
        }
        catch
        {
            user = "(form-unreadable)";
        }
        Console.WriteLine($"[AUTH][HTTP] POST /Account/Login user={user} status={context.Response.StatusCode}");
    }
});

app.Use(async (context, next) =>
{
    var path = context.Request.Path.Value ?? string.Empty;
    var isLoginPath = path.StartsWith("/Account/Login", StringComparison.OrdinalIgnoreCase);
    var isLogoutPath = path.StartsWith("/Account/Logout", StringComparison.OrdinalIgnoreCase);
    var isFrameworkPath = path.StartsWith("/lib/", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("/css/", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("/js/", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("/img/", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("/favicon.ico", StringComparison.OrdinalIgnoreCase);
    var isSummaryEmailAutoPath = path.StartsWith("/HazardReport/SummaryHazardEmailAuto", StringComparison.OrdinalIgnoreCase);
    var summaryEmailKeyExpected = builder.Configuration["OutlookEmail:Schedule:AccessKey"] ?? string.Empty;
    var summaryEmailKeyProvided = context.Request.Query["key"].ToString();
    var isSummaryEmailAutoAllowed = isSummaryEmailAutoPath
        && !string.IsNullOrWhiteSpace(summaryEmailKeyExpected)
        && string.Equals(summaryEmailKeyExpected, summaryEmailKeyProvided, StringComparison.Ordinal);

    if (isLoginPath || isLogoutPath || isFrameworkPath || isSummaryEmailAutoAllowed)
    {
        await next();
        return;
    }

    var isAuthenticated = string.Equals(context.Session.GetString("AUTH_OK"), "1", StringComparison.Ordinal);
    if (!isAuthenticated)
    {
        var returnUrl = context.Request.Path + context.Request.QueryString;
        context.Response.Redirect($"/Account/Login?returnUrl={Uri.EscapeDataString(returnUrl)}");
        return;
    }

    await next();
});

app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Account}/{action=Login}/{id?}")
    .WithStaticAssets();

if (!hasHttpEndpoint && app.Urls.Count == 0)
{
    app.Urls.Add("http://0.0.0.0:5074");
    app.Logger.LogInformation("HTTP fallback binding aktif: http://0.0.0.0:5074");
}

app.Run();
