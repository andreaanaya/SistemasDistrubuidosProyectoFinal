using System.Diagnostics;
using Compartido;
using Microsoft.AspNetCore.Mvc;
using Servidor.Services;

var builder = WebApplication.CreateBuilder(args);
if (string.IsNullOrWhiteSpace(builder.Configuration["Urls"]) && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ASPNETCORE_URLS")) && !args.Any(a => a.StartsWith("--urls", StringComparison.OrdinalIgnoreCase)))
    builder.WebHost.UseUrls("http://*:5050");

builder.Services.AddSingleton<CafeteriaStore>();
builder.Services.AddControllers();
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();
app.UseCors();
app.Use(async (ctx, next) =>
{
    var sw = Stopwatch.StartNew();
    await next();
    if (ctx.Request.Path != "/favicon.ico")
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] {ctx.Request.Method,-6} {ctx.Request.Path}{ctx.Request.QueryString} -> {ctx.Response.StatusCode} ({sw.ElapsedMilliseconds} ms)");
});

app.MapControllers();
app.MapGet("/api/salud", (CafeteriaStore store) => Results.Ok(store.ObtenerSalud()));
app.MapGet("/", (CafeteriaStore store) => Results.Ok(new
{
    Servicio = "API REST 100CIA café · UNEATLÁNTICO",
    Salud = store.ObtenerSalud(),
    Endpoints = new[] { "GET /api/salud", "GET/POST /api/alimentos", "GET/PUT/DELETE /api/alimentos/{id}", "PATCH /api/alimentos/{id}/disponibilidad", "GET/POST /api/pedidos", "GET/DELETE /api/pedidos/{id}", "PATCH /api/pedidos/{id}/estado" }
}));

Console.WriteLine("SERVIDOR REST 100CIA café - http://localhost:5050");
app.Run();

namespace Servidor.Controllers
{
    internal static class ControllerExtensions
    {
        public static IActionResult ToActionResult<T>(this ControllerBase ctrl, ApiResult<T> res, string? createdAction = null, object? routeValues = null) =>
            !res.Ok ? ctrl.StatusCode(res.StatusCode, res.Error) :
            res.StatusCode == StatusCodes.Status204NoContent ? ctrl.NoContent() :
            res.StatusCode == StatusCodes.Status201Created && createdAction is not null ? ctrl.CreatedAtAction(createdAction, routeValues, res.Valor) :
            ctrl.StatusCode(res.StatusCode, res.Valor);
    }
}
