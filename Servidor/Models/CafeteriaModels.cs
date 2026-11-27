namespace Servidor.Models;

public static class TipoCliente
{
    public const string Alumno = "Alumno";
    public const string Profesor = "Profesor";

    public static string? Normalizar(string? valor) => valor?.Trim().ToLowerInvariant() switch
    {
        "alumno" or "alumnos" or "estudiante" => Alumno,
        "profesor" or "profesores" or "docente" => Profesor,
        _ => null
    };
}

public static class EstadoPedido
{
    public const string Pendiente = "Pendiente";
    public const string EnPreparacion = "EnPreparacion";
    public const string Listo = "Listo";
    public const string Entregado = "Entregado";
    public const string Cancelado = "Cancelado";

    public static string? Normalizar(string? valor) => valor?.Trim().Replace(" ", "").ToLowerInvariant() switch
    {
        "pendiente" => Pendiente,
        "enpreparacion" or "enpreparación" or "preparando" => EnPreparacion,
        "listo" or "listopararecoger" => Listo,
        "entregado" => Entregado,
        "cancelado" => Cancelado,
        _ => null
    };

    public static bool EsTerminal(string estado) => estado is Entregado or Cancelado;
    public static bool EsActivo(string estado) => estado is Pendiente or EnPreparacion or Listo;
}

public sealed class Alimento
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Categoria { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public decimal Precio { get; set; }
    public int Stock { get; set; }
    public bool Disponible { get; set; } = true;
    public DateTime FechaActualizacionUtc { get; set; } = DateTime.UtcNow;

    public Alimento Clonar() => (Alimento)MemberwiseClone();
}

public sealed class LineaPedido
{
    public int AlimentoId { get; set; }
    public string NombreAlimento { get; set; } = string.Empty;
    public int Cantidad { get; set; }
    public decimal PrecioUnitario { get; set; }
    public decimal Subtotal { get; set; }

    public LineaPedido Clonar() => (LineaPedido)MemberwiseClone();
}

public sealed class Pedido
{
    public int Id { get; set; }
    public string NumeroTicket { get; set; } = string.Empty;
    public string NombreCliente { get; set; } = string.Empty;
    public string TipoCliente { get; set; } = Models.TipoCliente.Alumno;
    public string? Identificador { get; set; }
    public string? Notas { get; set; }
    public string Estado { get; set; } = EstadoPedido.Pendiente;
    public DateTime FechaCreacionUtc { get; set; } = DateTime.UtcNow;
    public DateTime FechaActualizacionUtc { get; set; } = DateTime.UtcNow;
    public List<LineaPedido> Items { get; set; } = [];
    public decimal Total { get; set; }

    public Pedido Clonar()
    {
        var copia = (Pedido)MemberwiseClone();
        copia.Items = Items.Select(i => i.Clonar()).ToList();
        return copia;
    }
}

public sealed class CrearActualizarAlimentoRequest
{
    public string Nombre { get; set; } = string.Empty;
    public string Categoria { get; set; } = string.Empty;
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

public sealed class CrearPedidoRequest
{
    public string NombreCliente { get; set; } = string.Empty;
    public string TipoCliente { get; set; } = Models.TipoCliente.Alumno;
    public string? Identificador { get; set; }
    public string? Notas { get; set; }
    public List<CrearPedidoItemRequest> Items { get; set; } = [];
}

public sealed class CrearPedidoItemRequest
{
    public int AlimentoId { get; set; }
    public int Cantidad { get; set; }
}

public sealed class ActualizarEstadoPedidoRequest
{
    public string Estado { get; set; } = string.Empty;
}

public sealed class ErrorResponse
{
    public string Codigo { get; set; } = string.Empty;
    public string Mensaje { get; set; } = string.Empty;
    public DateTime FechaUtc { get; set; } = DateTime.UtcNow;
}

public sealed class SaludResponse
{
    public string Servicio { get; set; } = "Servidor REST de Cafetería";
    public string Estado { get; set; } = "Operativo";
    public DateTime FechaUtc { get; set; } = DateTime.UtcNow;
    public int TotalAlimentos { get; set; }
    public int AlimentosDisponibles { get; set; }
    public int TotalPedidos { get; set; }
    public int PedidosPendientes { get; set; }
    public int PedidosEnPreparacion { get; set; }
    public int PedidosListos { get; set; }
}
