using Microsoft.AspNetCore.Mvc;
using Servidor.Models;
using Servidor.Services;

namespace Servidor.Controllers;

[ApiController]
[Route("api/alimentos")]
public sealed class AlimentosController(CafeteriaStore store) : ControllerBase
{
    [HttpGet]
    public ActionResult<List<Alimento>> ObtenerTodos(
        [FromQuery] string? categoria = null,
        [FromQuery] bool? soloDisponibles = null,
        [FromQuery] string? busqueda = null)
    {
        return Ok(store.ObtenerAlimentos(categoria, soloDisponibles, busqueda));
    }

    [HttpGet("{id:int}")]
    public IActionResult ObtenerPorId(int id)
    {
        var resultado = store.ObtenerAlimentoPorId(id);
        return this.ToActionResult(resultado);
    }

    [HttpPost]
    public IActionResult Crear([FromBody] CrearActualizarAlimentoRequest request)
    {
        var resultado = store.CrearAlimento(request);
        return this.ToActionResult(resultado, nameof(ObtenerPorId), new { id = resultado.Valor?.Id });
    }

    [HttpPut("{id:int}")]
    public IActionResult Actualizar(int id, [FromBody] CrearActualizarAlimentoRequest request)
    {
        var resultado = store.ActualizarAlimento(id, request);
        return this.ToActionResult(resultado);
    }

    [HttpPatch("{id:int}/disponibilidad")]
    public IActionResult ActualizarDisponibilidad(int id, [FromBody] ActualizarDisponibilidadRequest request)
    {
        var resultado = store.ActualizarDisponibilidad(id, request);
        return this.ToActionResult(resultado);
    }

    [HttpDelete("{id:int}")]
    public IActionResult Eliminar(int id)
    {
        var resultado = store.EliminarAlimento(id);
        return this.ToActionResult(resultado);
    }
}
