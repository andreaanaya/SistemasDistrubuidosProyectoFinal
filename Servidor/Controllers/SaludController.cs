using Microsoft.AspNetCore.Mvc;
using Servidor.Models;
using Servidor.Services;

namespace Servidor.Controllers;

internal static class ControllerResultExtensions
{
    public static IActionResult ToActionResult<T>(this ControllerBase controller, OperationResult<T> resultado, string? createdAction = null, object? routeValues = null)
    {
        if (!resultado.Exito)
        {
            return controller.StatusCode(resultado.StatusCode, resultado.Error);
        }

        if (resultado.StatusCode == StatusCodes.Status204NoContent)
        {
            return controller.NoContent();
        }

        if (resultado.StatusCode == StatusCodes.Status201Created && createdAction is not null)
        {
            return controller.CreatedAtAction(createdAction, routeValues, resultado.Valor);
        }

        return controller.StatusCode(resultado.StatusCode, resultado.Valor);
    }
}

[ApiController]
[Route("api/salud")]
public sealed class SaludController(CafeteriaStore store) : ControllerBase
{
    [HttpGet]
    public ActionResult<SaludResponse> ObtenerSalud() => Ok(store.ObtenerSalud());
}
