using Compartido;
using Microsoft.AspNetCore.Mvc;
using Servidor.Services;

namespace Servidor.Controllers;

[ApiController]
[Route("api/alimentos")]
public sealed class AlimentosController(CafeteriaStore store) : ControllerBase
{
    [HttpGet]
    public ActionResult<List<Alimento>> ObtenerTodos([FromQuery] string? categoria = null, [FromQuery] bool? soloDisponibles = null, [FromQuery] string? busqueda = null) =>
        Ok(store.ObtenerAlimentos(categoria, soloDisponibles, busqueda));

    [HttpGet("{id:int}")]
    public IActionResult ObtenerPorId(int id) => this.ToActionResult(store.ObtenerAlimentoPorId(id));

    [HttpPost]
    public IActionResult Crear([FromBody] AlimentoRequest req)
    {
        var r = store.CrearAlimento(req);
        return this.ToActionResult(r, nameof(ObtenerPorId), new { id = r.Valor?.Id });
    }

    [HttpPut("{id:int}")]
    public IActionResult Actualizar(int id, [FromBody] AlimentoRequest req) => this.ToActionResult(store.ActualizarAlimento(id, req));

    [HttpPatch("{id:int}/disponibilidad")]
    public IActionResult ActualizarDisponibilidad(int id, [FromBody] DisponibilidadRequest req) => this.ToActionResult(store.ActualizarDisponibilidad(id, req));

    [HttpDelete("{id:int}")]
    public IActionResult Eliminar(int id) => this.ToActionResult(store.EliminarAlimento(id));
}
