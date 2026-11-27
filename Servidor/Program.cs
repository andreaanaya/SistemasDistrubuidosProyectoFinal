using System.Diagnostics;
using Servidor.Services;

var builder = WebApplication.CreateBuilder(args);

if (string.IsNullOrWhiteSpace(builder.Configuration["Urls"]) &&
    string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ASPNETCORE_URLS")) &&
    !args.Any(a => a.StartsWith("--urls", StringComparison.OrdinalIgnoreCase)))
{
    builder.WebHost.UseUrls("http://*:5050");
}

builder.Services.AddSingleton<CafeteriaStore>();
builder.Services.AddControllers();
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();
app.UseCors();

app.Use(async (ctx, next) =>
{
    var sw = Stopwatch.StartNew();
    await next();
    if (!ctx.Request.Path.Equals("/favicon.ico", StringComparison.OrdinalIgnoreCase))
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] {ctx.Request.Method,-6} {ctx.Request.Path}{ctx.Request.QueryString} -> {ctx.Response.StatusCode} ({sw.ElapsedMilliseconds} ms)");
});

app.MapControllers();
app.MapGet("/", (CafeteriaStore store) => Results.Ok(new
{
    Mensaje = "API REST del Servicio de Gestión de Alimentos de Cafetería",
    Salud = store.ObtenerSalud(),
    Endpoints = new[]
    {
        "GET /api/salud",
        "GET/POST /api/alimentos",
        "GET/PUT/DELETE /api/alimentos/{id}",
        "PATCH /api/alimentos/{id}/disponibilidad",
        "GET/POST /api/pedidos",
        "GET/DELETE /api/pedidos/{id}",
        "PATCH /api/pedidos/{id}/estado"
    }
}));

Console.WriteLine("SERVIDOR REST CAFETERÍA - http://localhost:5050");
app.Run();
