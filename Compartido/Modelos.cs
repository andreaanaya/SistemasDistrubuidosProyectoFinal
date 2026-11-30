using System.Globalization;
using System.Text.Json.Serialization;

namespace Compartido;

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

    public static bool EsActivo(string e) => e is Pendiente or EnPreparacion or Listo;
    public static bool EsTerminal(string e) => e is Entregado or Cancelado;
    public static string Legible(string e) => e switch { EnPreparacion => "En preparación", Listo => "Listo para recoger", _ => e };
}

public static class CafeteriaFormato
{
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-ES");
    public static readonly string[] OrdenCategorias = ["Ensaladas", "Hamburguesas", "Bocadillos", "Sándwiches", "Platos combinados", "Raciones de patatas", "Combos del Atlántico"];

    public static string Euros(decimal importe) => $"{importe.ToString("N2", Es)} €";
    public static string? NotaCategoria(string categoria) => categoria switch
    {
        "Hamburguesas" => "Elaboradas con carne de ternera picada y aliñada por nuestro equipo. Acompañadas de patatas fritas. Hazlas doble de carne por 3,95 €.",
        "Sándwiches" => "Todos nuestros sándwiches van acompañados de patatas fritas.",
        "Combos del Atlántico" => "Exclusivo personal y estudiantes de la Universidad. Incluyen patatas fritas, refresco pequeño o agua.",
        _ => null
    };
}

public sealed class Alimento
{
    public int Id { get; set; }
    public string Nombre { get; set; } = "";
    public string Categoria { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public decimal Precio { get; set; }
    public int Stock { get; set; }
    public bool Disponible { get; set; } = true;
    public DateTime FechaActualizacionUtc { get; set; } = DateTime.UtcNow;
    [JsonIgnore] public bool SePuedePedir => Disponible && Stock > 0;
    public Alimento Clonar() => (Alimento)MemberwiseClone();
}

public sealed class LineaPedido
{
    public int AlimentoId { get; set; }
    public string NombreAlimento { get; set; } = "";
    public int Cantidad { get; set; }
    public decimal PrecioUnitario { get; set; }
    public decimal Subtotal { get; set; }
    public LineaPedido Clonar() => (LineaPedido)MemberwiseClone();
}

public sealed class Pedido
{
    public int Id { get; set; }
    public string NumeroTicket { get; set; } = "";
    public string NombreCliente { get; set; } = "";
    public string TipoCliente { get; set; } = Compartido.TipoCliente.Alumno;
    public string? Identificador { get; set; }
    public string? Notas { get; set; }
    public string Estado { get; set; } = EstadoPedido.Pendiente;
    public DateTime FechaCreacionUtc { get; set; } = DateTime.UtcNow;
    public DateTime FechaActualizacionUtc { get; set; } = DateTime.UtcNow;
    public List<LineaPedido> Items { get; set; } = [];
    public decimal Total { get; set; }
    public Pedido Clonar() { var c = (Pedido)MemberwiseClone(); c.Items = Items.Select(i => i.Clonar()).ToList(); return c; }
}

public sealed record AlimentoRequest(string Nombre = "", string Categoria = "", string? Descripcion = null, decimal Precio = 0, int Stock = 0, bool Disponible = true);
public sealed record DisponibilidadRequest(bool Disponible, int? Stock = null);
public sealed record CrearPedidoItemRequest(int AlimentoId = 0, int Cantidad = 0);
public sealed record CrearPedidoRequest(string NombreCliente = "", string TipoCliente = "Alumno", string? Identificador = null, string? Notas = null, List<CrearPedidoItemRequest>? Items = null);
public sealed record ActualizarEstadoRequest(string Estado = "");
public sealed record ErrorResponse(string Codigo, string Mensaje);
public sealed record SaludResponse(string Servicio, string Estado, DateTime FechaUtc, int TotalAlimentos, int AlimentosDisponibles, int TotalPedidos, int PedidosPendientes, int PedidosEnPreparacion, int PedidosListos);
