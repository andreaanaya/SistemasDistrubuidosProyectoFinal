using Compartido;
using Microsoft.AspNetCore.Mvc;
using Servidor.Services;

namespace Servidor.Controllers;

[ApiController]
[Route("api/pedidos")]
public sealed class PedidosController(CafeteriaStore store) : ControllerBase
{
    [HttpGet]
    public IActionResult ObtenerTodos([FromQuery] string? estado = null, [FromQuery] string? tipoCliente = null) =>
        this.ToActionResult(store.ObtenerPedidos(estado, tipoCliente));

    [HttpGet("{id:int}")]
    public IActionResult ObtenerPorId(int id) => this.ToActionResult(store.ObtenerPedidoPorId(id));

    [HttpPost]
    public IActionResult Crear([FromBody] CrearPedidoRequest req)
    {
        var r = store.CrearPedido(req);
        return this.ToActionResult(r, nameof(ObtenerPorId), new { id = r.Valor?.Id });
    }

    [HttpPatch("{id:int}/estado")]
    public IActionResult ActualizarEstado(int id, [FromBody] ActualizarEstadoRequest req) =>
        this.ToActionResult(store.ActualizarEstadoPedido(id, req));

    [HttpDelete("{id:int}")]
    public IActionResult Eliminar(int id) => this.ToActionResult(store.EliminarPedido(id));
}
