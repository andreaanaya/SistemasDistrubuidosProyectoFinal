using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Cliente.Models;

namespace Cliente.Services;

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

    public Task<List<AlimentoDto>> ObtenerAlimentosAsync(CancellationToken ct = default) =>
        EnviarAsync<List<AlimentoDto>>(_http.GetAsync($"{BaseUrl}/api/alimentos", ct), ct);

    public Task<PedidoDto> CrearPedidoAsync(CrearPedidoRequest request, CancellationToken ct = default) =>
        EnviarAsync<PedidoDto>(_http.PostAsJsonAsync($"{BaseUrl}/api/pedidos", request, _json, ct), ct);

    public Task<List<PedidoDto>> ObtenerPedidosAsync(CancellationToken ct = default) =>
        EnviarAsync<List<PedidoDto>>(_http.GetAsync($"{BaseUrl}/api/pedidos", ct), ct);

    public Task<PedidoDto> CancelarPedidoAsync(int pedidoId, CancellationToken ct = default) =>
        EnviarAsync<PedidoDto>(_http.PatchAsJsonAsync($"{BaseUrl}/api/pedidos/{pedidoId}/estado", new ActualizarEstadoPedidoRequest { Estado = "Cancelado" }, _json, ct), ct);

    private async Task<T> EnviarAsync<T>(Task<HttpResponseMessage> requestTask, CancellationToken ct)
    {
        var resp = await requestTask;
        if (resp.IsSuccessStatusCode)
            return await resp.Content.ReadFromJsonAsync<T>(_json, ct) ?? throw new InvalidOperationException("Respuesta vacía del servidor.");

        var msg = $"Error HTTP {(int)resp.StatusCode}";
        try
        {
            var err = await resp.Content.ReadFromJsonAsync<ErrorResponseDto>(_json, ct);
            if (!string.IsNullOrWhiteSpace(err?.Mensaje)) msg = err.Mensaje;
        }
        catch { }
        throw new ApiException(resp.StatusCode, msg);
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
