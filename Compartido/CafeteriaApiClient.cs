using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Compartido;

public sealed class ApiException(HttpStatusCode statusCode, string message) : Exception(message)
{
    public HttpStatusCode StatusCode { get; } = statusCode;
}

public sealed class CafeteriaApiClient(string? baseUrl = null) : IDisposable
{
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(8) };
    private readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };

    public string BaseUrl { get; private set; } = NormalizarUrl(baseUrl);
    public void EstablecerBaseUrl(string? url) => BaseUrl = NormalizarUrl(url);

    public Task<SaludResponse> ObtenerSaludAsync(CancellationToken ct = default) =>
        EnviarAsync<SaludResponse>(_http.GetAsync($"{BaseUrl}/api/salud", ct), ct);

    public Task<List<Alimento>> ObtenerAlimentosAsync(CancellationToken ct = default) =>
        EnviarAsync<List<Alimento>>(_http.GetAsync($"{BaseUrl}/api/alimentos", ct), ct);

    public Task<Pedido> CrearPedidoAsync(CrearPedidoRequest request, CancellationToken ct = default) =>
        EnviarAsync<Pedido>(_http.PostAsJsonAsync($"{BaseUrl}/api/pedidos", request, _json, ct), ct);

    public Task<List<Pedido>> ObtenerPedidosAsync(string? estado = null, string? tipoCliente = null, CancellationToken ct = default)
    {
        var q = new List<string>();
        if (!string.IsNullOrWhiteSpace(estado) && estado != "Todos") q.Add($"estado={Uri.EscapeDataString(estado)}");
        if (!string.IsNullOrWhiteSpace(tipoCliente) && tipoCliente != "Todos") q.Add($"tipoCliente={Uri.EscapeDataString(tipoCliente)}");
        var suffix = q.Count > 0 ? "?" + string.Join("&", q) : "";
        return EnviarAsync<List<Pedido>>(_http.GetAsync($"{BaseUrl}/api/pedidos{suffix}", ct), ct);
    }

    public Task<Pedido> ActualizarEstadoPedidoAsync(int id, string estado, CancellationToken ct = default) =>
        EnviarAsync<Pedido>(_http.PatchAsJsonAsync($"{BaseUrl}/api/pedidos/{id}/estado", new ActualizarEstadoRequest(estado), _json, ct), ct);

    public Task<Pedido> CancelarPedidoAsync(int id, CancellationToken ct = default) =>
        ActualizarEstadoPedidoAsync(id, EstadoPedido.Cancelado, ct);

    public async Task EliminarPedidoAsync(int id, CancellationToken ct = default)
    {
        using var resp = await _http.DeleteAsync($"{BaseUrl}/api/pedidos/{id}", ct);
        if (!resp.IsSuccessStatusCode) throw await ErrorAsync(resp, ct);
    }

    private async Task<T> EnviarAsync<T>(Task<HttpResponseMessage> req, CancellationToken ct)
    {
        using var resp = await req;
        if (resp.IsSuccessStatusCode)
            return await resp.Content.ReadFromJsonAsync<T>(_json, ct) ?? throw new InvalidOperationException("Respuesta vacía.");
        throw await ErrorAsync(resp, ct);
    }

    private async Task<ApiException> ErrorAsync(HttpResponseMessage resp, CancellationToken ct)
    {
        var msg = $"Error HTTP {(int)resp.StatusCode}";
        try { if ((await resp.Content.ReadFromJsonAsync<ErrorResponse>(_json, ct))?.Mensaje is { Length: > 0 } m) msg = m; } catch { }
        return new ApiException(resp.StatusCode, msg);
    }

    private static string NormalizarUrl(string? url)
    {
        var s = string.IsNullOrWhiteSpace(url) ? "http://localhost:5050" : url.Trim();
        return (s.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || s.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ? s : "http://" + s).TrimEnd('/');
    }

    public void Dispose() => _http.Dispose();
}
