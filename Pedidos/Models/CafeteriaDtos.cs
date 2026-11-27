using System.Globalization;

namespace Pedidos.Models;

public static class CafeteriaFormato
{
    private static readonly CultureInfo CulturaEs = CultureInfo.GetCultureInfo("es-ES");
    public static string Euros(decimal importe) => $"{importe.ToString("N2", CulturaEs)} €";
    public static string EstadoLegible(string estado) => estado switch
    {
        "Pendiente" => "Pendiente",
        "EnPreparacion" => "En preparación",
        "Listo" => "Listo para recoger",
        "Entregado" => "Entregado",
        "Cancelado" => "Cancelado",
        _ => estado
    };
}

public sealed class AlimentoDto
{
    public int Id { get; set; }
    public string Nombre { get; set; } = "";
    public string Categoria { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public decimal Precio { get; set; }
    public int Stock { get; set; }
    public bool Disponible { get; set; }
}

public sealed class LineaPedidoDto
{
    public int AlimentoId { get; set; }
    public string NombreAlimento { get; set; } = "";
    public int Cantidad { get; set; }
    public decimal PrecioUnitario { get; set; }
    public decimal Subtotal { get; set; }
}

public sealed class PedidoDto
{
    public int Id { get; set; }
    public string NumeroTicket { get; set; } = "";
    public string NombreCliente { get; set; } = "";
    public string TipoCliente { get; set; } = "";
    public string? Identificador { get; set; }
    public string? Notas { get; set; }
    public string Estado { get; set; } = "";
    public DateTime FechaCreacionUtc { get; set; }
    public List<LineaPedidoDto> Items { get; set; } = [];
    public decimal Total { get; set; }
}

public sealed class CrearActualizarAlimentoRequest
{
    public string Nombre { get; set; } = "";
    public string Categoria { get; set; } = "";
    public string? Descripcion { get; set; }
    public decimal Precio { get; set; }
    public int Stock { get; set; }
    public bool Disponible { get; set; } = true;
}

public sealed class ActualizarDisponibilidadRequest
{
    public bool Disponible { get; set; }
    public int? Stock { get; set; }
}

public sealed class ActualizarEstadoPedidoRequest
{
    public string Estado { get; set; } = "";
}

public sealed class SaludResponseDto
{
    public int TotalAlimentos { get; set; }
    public int AlimentosDisponibles { get; set; }
    public int TotalPedidos { get; set; }
    public int PedidosPendientes { get; set; }
    public int PedidosEnPreparacion { get; set; }
    public int PedidosListos { get; set; }
}

public sealed class ErrorResponseDto
{
    public string Mensaje { get; set; } = "";
}
