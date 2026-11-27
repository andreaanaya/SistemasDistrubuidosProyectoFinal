using Microsoft.AspNetCore.Mvc;
using Servidor.Models;
using Servidor.Services;

namespace Servidor.Controllers;

[ApiController]
[Route("api/pedidos")]
public sealed class PedidosController(CafeteriaStore store) : ControllerBase
{
    [HttpGet]
    public IActionResult ObtenerTodos(
        [FromQuery] string? estado = null,
        [FromQuery] string? tipoCliente = null,
        [FromQuery] string? nombreCliente = null)
    {
        var resultado = store.ObtenerPedidos(estado, tipoCliente, nombreCliente);
        return this.ToActionResult(resultado);
    }

    [HttpGet("{id:int}")]
    public IActionResult ObtenerPorId(int id)
    {
        var resultado = store.ObtenerPedidoPorId(id);
        return this.ToActionResult(resultado);
    }

    [HttpPost]
    public IActionResult Crear([FromBody] CrearPedidoRequest request)
    {
        var resultado = store.CrearPedido(request);
        return this.ToActionResult(resultado, nameof(ObtenerPorId), new { id = resultado.Valor?.Id });
    }

    [HttpPatch("{id:int}/estado")]
    public IActionResult ActualizarEstado(int id, [FromBody] ActualizarEstadoPedidoRequest request)
    {
        var resultado = store.ActualizarEstadoPedido(id, request);
        return this.ToActionResult(resultado);
    }

    [HttpDelete("{id:int}")]
    public IActionResult Eliminar(int id)
    {
        var resultado = store.EliminarPedido(id);
        return this.ToActionResult(resultado);
    }
}
