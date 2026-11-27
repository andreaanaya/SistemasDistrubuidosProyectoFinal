using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Pedidos.Models;

namespace Pedidos.Services;

public sealed class ApiException(HttpStatusCode statusCode, string message) : Exception(message)
{
    public HttpStatusCode StatusCode { get; } = statusCode;
}

public sealed class CafeteriaApiClient(string? baseUrl = null) : IDisposable
{
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(8) };
    private readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };

    public string BaseUrl { get; private set; } = NormalizarUrl(baseUrl);

    public void EstablecerBaseUrl(string url) => BaseUrl = NormalizarUrl(url);

    public Task<SaludResponseDto> ObtenerSaludAsync(CancellationToken ct = default) =>
        EnviarAsync<SaludResponseDto>(_http.GetAsync($"{BaseUrl}/api/salud", ct), ct);

    public Task<List<PedidoDto>> ObtenerPedidosAsync(string? estado = null, string? tipoCliente = null, string? nombreCliente = null, CancellationToken ct = default)
    {
        var q = new List<string>();
        if (!string.IsNullOrWhiteSpace(estado) && !estado.Equals("Todos", StringComparison.OrdinalIgnoreCase)) q.Add($"estado={Uri.EscapeDataString(estado)}");
        if (!string.IsNullOrWhiteSpace(tipoCliente) && !tipoCliente.Equals("Todos", StringComparison.OrdinalIgnoreCase)) q.Add($"tipoCliente={Uri.EscapeDataString(tipoCliente)}");
        if (!string.IsNullOrWhiteSpace(nombreCliente)) q.Add($"nombreCliente={Uri.EscapeDataString(nombreCliente.Trim())}");
        var sufijo = q.Count > 0 ? "?" + string.Join("&", q) : "";
        return EnviarAsync<List<PedidoDto>>(_http.GetAsync($"{BaseUrl}/api/pedidos{sufijo}", ct), ct);
    }

    public Task<PedidoDto> ActualizarEstadoPedidoAsync(int id, string nuevoEstado, CancellationToken ct = default) =>
        EnviarAsync<PedidoDto>(_http.PatchAsJsonAsync($"{BaseUrl}/api/pedidos/{id}/estado", new ActualizarEstadoPedidoRequest { Estado = nuevoEstado }, _json, ct), ct);

    public Task EliminarPedidoAsync(int id, CancellationToken ct = default) =>
        EnviarSinContenidoAsync(_http.DeleteAsync($"{BaseUrl}/api/pedidos/{id}", ct), ct);

    public Task<List<AlimentoDto>> ObtenerAlimentosAsync(CancellationToken ct = default) =>
        EnviarAsync<List<AlimentoDto>>(_http.GetAsync($"{BaseUrl}/api/alimentos", ct), ct);

    public Task<AlimentoDto> CrearAlimentoAsync(CrearActualizarAlimentoRequest req, CancellationToken ct = default) =>
        EnviarAsync<AlimentoDto>(_http.PostAsJsonAsync($"{BaseUrl}/api/alimentos", req, _json, ct), ct);

    public Task<AlimentoDto> ActualizarAlimentoAsync(int id, CrearActualizarAlimentoRequest req, CancellationToken ct = default) =>
        EnviarAsync<AlimentoDto>(_http.PutAsJsonAsync($"{BaseUrl}/api/alimentos/{id}", req, _json, ct), ct);

    public Task<AlimentoDto> ActualizarDisponibilidadAlimentoAsync(int id, bool disponible, int? stock = null, CancellationToken ct = default) =>
        EnviarAsync<AlimentoDto>(_http.PatchAsJsonAsync($"{BaseUrl}/api/alimentos/{id}/disponibilidad", new ActualizarDisponibilidadRequest { Disponible = disponible, Stock = stock }, _json, ct), ct);

    public Task EliminarAlimentoAsync(int id, CancellationToken ct = default) =>
        EnviarSinContenidoAsync(_http.DeleteAsync($"{BaseUrl}/api/alimentos/{id}", ct), ct);

    private async Task<T> EnviarAsync<T>(Task<HttpResponseMessage> requestTask, CancellationToken ct)
    {
        var resp = await requestTask;
        if (resp.IsSuccessStatusCode)
            return await resp.Content.ReadFromJsonAsync<T>(_json, ct) ?? throw new InvalidOperationException("Respuesta vacía del servidor.");
        throw await CrearExcepcionAsync(resp, ct);
    }

    private async Task EnviarSinContenidoAsync(Task<HttpResponseMessage> requestTask, CancellationToken ct)
    {
        var resp = await requestTask;
        if (!resp.IsSuccessStatusCode) throw await CrearExcepcionAsync(resp, ct);
    }

    private async Task<ApiException> CrearExcepcionAsync(HttpResponseMessage resp, CancellationToken ct)
    {
        var msg = $"Error HTTP {(int)resp.StatusCode}";
        try
        {
            var err = await resp.Content.ReadFromJsonAsync<ErrorResponseDto>(_json, ct);
            if (!string.IsNullOrWhiteSpace(err?.Mensaje)) msg = err.Mensaje;
        }
        catch { }
        return new ApiException(resp.StatusCode, msg);
    }

    private static string NormalizarUrl(string? url)
    {
        var s = string.IsNullOrWhiteSpace(url) ? "http://localhost:5050" : url.Trim();
        if (!s.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !s.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            s = "http://" + s;
        return s.TrimEnd('/');
    }

    public void Dispose() => _http.Dispose();
}
