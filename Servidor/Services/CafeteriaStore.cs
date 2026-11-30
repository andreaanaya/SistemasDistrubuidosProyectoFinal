using System.Text.Json;
using Compartido;

namespace Servidor.Services;

public sealed record ApiResult<T>(bool Ok, int StatusCode, T? Valor, ErrorResponse? Error)
{
    public static ApiResult<T> Success(T valor, int code = 200) => new(true, code, valor, null);
    public static ApiResult<T> NoContent() => new(true, 204, default, null);
    public static ApiResult<T> Fail(int code, string codigo, string msg) => new(false, code, default, new ErrorResponse(codigo, msg));
}

public sealed class CafeteriaStore
{
    private readonly object _sync = new();
    private readonly string _archivoDatos;
    private readonly ILogger<CafeteriaStore> _logger;
    private readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    private int _nextAlimentoId = 1, _nextPedidoId = 1;
    private readonly List<Alimento> _alimentos = [];
    private readonly List<Pedido> _pedidos = [];

    public CafeteriaStore(IWebHostEnvironment env, ILogger<CafeteriaStore> logger)
    {
        _logger = logger;
        _archivoDatos = Path.Combine(env.ContentRootPath, "Data", "cafeteria_data.json");
        CargarOInicializar();
    }

    public SaludResponse ObtenerSalud() { lock (_sync) return new("100CIA café · UNEATLÁNTICO", "Operativo", DateTime.UtcNow, _alimentos.Count, _alimentos.Count(a => a.SePuedePedir), _pedidos.Count, _pedidos.Count(p => p.Estado == EstadoPedido.Pendiente), _pedidos.Count(p => p.Estado == EstadoPedido.EnPreparacion), _pedidos.Count(p => p.Estado == EstadoPedido.Listo)); }

    public List<Alimento> ObtenerAlimentos(string? categoria = null, bool? soloDisponibles = null, string? busqueda = null)
    {
        lock (_sync)
        {
            IEnumerable<Alimento> q = _alimentos;
            if (!string.IsNullOrWhiteSpace(categoria) && !categoria.Equals("Todas", StringComparison.OrdinalIgnoreCase)) q = q.Where(a => a.Categoria.Equals(categoria.Trim(), StringComparison.OrdinalIgnoreCase));
            if (soloDisponibles.HasValue) q = q.Where(a => a.SePuedePedir == soloDisponibles.Value);
            if (!string.IsNullOrWhiteSpace(busqueda)) q = q.Where(a => a.Nombre.Contains(busqueda.Trim(), StringComparison.OrdinalIgnoreCase) || a.Descripcion.Contains(busqueda.Trim(), StringComparison.OrdinalIgnoreCase));
            return q.Select(a => a.Clonar()).ToList();
        }
    }

    public ApiResult<Alimento> ObtenerAlimentoPorId(int id) { lock (_sync) return _alimentos.FirstOrDefault(a => a.Id == id) is { } a ? ApiResult<Alimento>.Success(a.Clonar()) : ApiResult<Alimento>.Fail(404, "ALIMENTO_NO_ENCONTRADO", $"No existe alimento Id {id}."); }

    public ApiResult<Alimento> CrearAlimento(AlimentoRequest req)
    {
        if (ValidarAlimento(req) is { } err) return err;
        lock (_sync)
        {
            var nombre = req.Nombre.Trim();
            if (_alimentos.Any(a => a.Nombre.Equals(nombre, StringComparison.OrdinalIgnoreCase))) return ApiResult<Alimento>.Fail(409, "ALIMENTO_DUPLICADO", $"Ya existe '{nombre}'.");
            var nuevo = new Alimento { Id = _nextAlimentoId++, Nombre = nombre, Categoria = req.Categoria.Trim(), Descripcion = req.Descripcion?.Trim() ?? "", Precio = Redondear(req.Precio), Stock = req.Stock, Disponible = req.Disponible, FechaActualizacionUtc = DateTime.UtcNow };
            _alimentos.Add(nuevo); Guardar();
            return ApiResult<Alimento>.Success(nuevo.Clonar(), 201);
        }
    }

    public ApiResult<Alimento> ActualizarAlimento(int id, AlimentoRequest req)
    {
        if (ValidarAlimento(req) is { } err) return err;
        lock (_sync)
        {
            var a = _alimentos.FirstOrDefault(x => x.Id == id);
            if (a is null) return ApiResult<Alimento>.Fail(404, "ALIMENTO_NO_ENCONTRADO", $"No existe alimento Id {id}.");
            var nombre = req.Nombre.Trim();
            if (_alimentos.Any(x => x.Id != id && x.Nombre.Equals(nombre, StringComparison.OrdinalIgnoreCase))) return ApiResult<Alimento>.Fail(409, "ALIMENTO_DUPLICADO", $"Ya existe '{nombre}'.");
            a.Nombre = nombre; a.Categoria = req.Categoria.Trim(); a.Descripcion = req.Descripcion?.Trim() ?? ""; a.Precio = Redondear(req.Precio); a.Stock = req.Stock; a.Disponible = req.Disponible; a.FechaActualizacionUtc = DateTime.UtcNow;
            Guardar();
            return ApiResult<Alimento>.Success(a.Clonar());
        }
    }

    public ApiResult<Alimento> ActualizarDisponibilidad(int id, DisponibilidadRequest req)
    {
        if (req.Stock < 0) return ApiResult<Alimento>.Fail(400, "STOCK_INVALIDO", "El stock no puede ser negativo.");
        lock (_sync)
        {
            var a = _alimentos.FirstOrDefault(x => x.Id == id);
            if (a is null) return ApiResult<Alimento>.Fail(404, "ALIMENTO_NO_ENCONTRADO", $"No existe alimento Id {id}.");
            a.Disponible = req.Disponible; if (req.Stock.HasValue) a.Stock = req.Stock.Value; a.FechaActualizacionUtc = DateTime.UtcNow;
            Guardar();
            return ApiResult<Alimento>.Success(a.Clonar());
        }
    }

    public ApiResult<bool> EliminarAlimento(int id)
    {
        lock (_sync)
        {
            var idx = _alimentos.FindIndex(a => a.Id == id);
            if (idx < 0) return ApiResult<bool>.Fail(404, "ALIMENTO_NO_ENCONTRADO", $"No existe alimento Id {id}.");
            _alimentos.RemoveAt(idx); Guardar();
            return ApiResult<bool>.NoContent();
        }
    }

    public ApiResult<List<Pedido>> ObtenerPedidos(string? estado = null, string? tipoCliente = null)
    {
        lock (_sync)
        {
            IEnumerable<Pedido> q = _pedidos;
            if (!string.IsNullOrWhiteSpace(estado) && !estado.Equals("Todos", StringComparison.OrdinalIgnoreCase))
            {
                if (estado.Equals("Activos", StringComparison.OrdinalIgnoreCase)) q = q.Where(p => EstadoPedido.EsActivo(p.Estado));
                else if (EstadoPedido.Normalizar(estado) is { } est) q = q.Where(p => p.Estado == est);
                else return ApiResult<List<Pedido>>.Fail(400, "ESTADO_INVALIDO", $"Estado '{estado}' no válido.");
            }
            if (!string.IsNullOrWhiteSpace(tipoCliente) && !tipoCliente.Equals("Todos", StringComparison.OrdinalIgnoreCase))
            {
                if (TipoCliente.Normalizar(tipoCliente) is { } t) q = q.Where(p => p.TipoCliente == t);
                else return ApiResult<List<Pedido>>.Fail(400, "TIPO_INVALIDO", $"Tipo '{tipoCliente}' no válido.");
            }
            return ApiResult<List<Pedido>>.Success(q.OrderByDescending(p => p.Id).Select(p => p.Clonar()).ToList());
        }
    }

    public ApiResult<Pedido> ObtenerPedidoPorId(int id) { lock (_sync) return _pedidos.FirstOrDefault(p => p.Id == id) is { } p ? ApiResult<Pedido>.Success(p.Clonar()) : ApiResult<Pedido>.Fail(404, "PEDIDO_NO_ENCONTRADO", $"No existe pedido Id {id}."); }

    public ApiResult<Pedido> CrearPedido(CrearPedidoRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.NombreCliente)) return ApiResult<Pedido>.Fail(400, "NOMBRE_REQUERIDO", "Nombre obligatorio.");
        if (TipoCliente.Normalizar(req.TipoCliente) is not { } tipo) return ApiResult<Pedido>.Fail(400, "TIPO_INVALIDO", "El tipo debe ser 'Alumno' o 'Profesor'.");
        if (req.Items is not { Count: > 0 } || req.Items.Any(i => i.AlimentoId <= 0 || i.Cantidad <= 0)) return ApiResult<Pedido>.Fail(400, "ITEMS_INVALIDOS", "Incluye al menos un alimento con cantidad positiva.");

        var agrupados = req.Items.GroupBy(i => i.AlimentoId).Select(g => (Id: g.Key, Cant: g.Sum(x => x.Cantidad))).ToList();
        lock (_sync)
        {
            var reservas = new List<(Alimento Alim, int Cant)>();
            foreach (var item in agrupados)
            {
                var a = _alimentos.FirstOrDefault(x => x.Id == item.Id);
                if (a is null) return ApiResult<Pedido>.Fail(404, "ALIMENTO_NO_ENCONTRADO", $"Alimento Id {item.Id} no existe.");
                if (!a.Disponible) return ApiResult<Pedido>.Fail(409, "NO_DISPONIBLE", $"'{a.Nombre}' no está disponible.");
                if (a.Stock < item.Cant) return ApiResult<Pedido>.Fail(409, "SIN_STOCK", $"Stock insuficiente para '{a.Nombre}' (disp: {a.Stock}).");
                reservas.Add((a, item.Cant));
            }
            var ahora = DateTime.UtcNow;
            var lineas = reservas.Select(r => { r.Alim.Stock -= r.Cant; r.Alim.FechaActualizacionUtc = ahora; return new LineaPedido { AlimentoId = r.Alim.Id, NombreAlimento = r.Alim.Nombre, Cantidad = r.Cant, PrecioUnitario = r.Alim.Precio, Subtotal = Redondear(r.Alim.Precio * r.Cant) }; }).ToList();
            var id = _nextPedidoId++;
            var pedido = new Pedido { Id = id, NumeroTicket = $"PED-{id:D4}", NombreCliente = req.NombreCliente.Trim(), TipoCliente = tipo, Identificador = string.IsNullOrWhiteSpace(req.Identificador) ? null : req.Identificador.Trim(), Notas = string.IsNullOrWhiteSpace(req.Notas) ? null : req.Notas.Trim(), Estado = EstadoPedido.Pendiente, FechaCreacionUtc = ahora, FechaActualizacionUtc = ahora, Items = lineas, Total = Redondear(lineas.Sum(l => l.Subtotal)) };
            _pedidos.Add(pedido); Guardar();
            return ApiResult<Pedido>.Success(pedido.Clonar(), 201);
        }
    }

    public ApiResult<Pedido> ActualizarEstadoPedido(int id, ActualizarEstadoRequest req)
    {
        if (EstadoPedido.Normalizar(req.Estado) is not { } estado) return ApiResult<Pedido>.Fail(400, "ESTADO_INVALIDO", "Estado no válido.");
        lock (_sync)
        {
            var p = _pedidos.FirstOrDefault(x => x.Id == id);
            if (p is null) return ApiResult<Pedido>.Fail(404, "PEDIDO_NO_ENCONTRADO", $"No existe pedido Id {id}.");
            if (p.Estado == estado) return ApiResult<Pedido>.Success(p.Clonar());
            if (EstadoPedido.EsTerminal(p.Estado)) return ApiResult<Pedido>.Fail(409, "ESTADO_FINAL", $"El pedido {p.NumeroTicket} ya está '{p.Estado}'.");
            var ahora = DateTime.UtcNow;
            if (estado == EstadoPedido.Cancelado) RestaurarStock(p, ahora);
            p.Estado = estado; p.FechaActualizacionUtc = ahora; Guardar();
            return ApiResult<Pedido>.Success(p.Clonar());
        }
    }

    public ApiResult<bool> EliminarPedido(int id)
    {
        lock (_sync)
        {
            var idx = _pedidos.FindIndex(p => p.Id == id);
            if (idx < 0) return ApiResult<bool>.Fail(404, "PEDIDO_NO_ENCONTRADO", $"No existe pedido Id {id}.");
            if (EstadoPedido.EsActivo(_pedidos[idx].Estado)) RestaurarStock(_pedidos[idx], DateTime.UtcNow);
            _pedidos.RemoveAt(idx); Guardar();
            return ApiResult<bool>.NoContent();
        }
    }

    private void RestaurarStock(Pedido ped, DateTime ahora) { foreach (var item in ped.Items) if (_alimentos.FirstOrDefault(a => a.Id == item.AlimentoId) is { } a) { a.Stock += item.Cantidad; a.FechaActualizacionUtc = ahora; } }

    private static ApiResult<Alimento>? ValidarAlimento(AlimentoRequest r) =>
        string.IsNullOrWhiteSpace(r.Nombre) || string.IsNullOrWhiteSpace(r.Categoria) || r.Precio < 0 || r.Stock < 0
            ? ApiResult<Alimento>.Fail(400, "DATOS_INVALIDOS", "Nombre y categoría obligatorios; precio y stock >= 0.") : null;

    private void CargarOInicializar()
    {
        lock (_sync)
        {
            if (File.Exists(_archivoDatos))
            {
                try
                {
                    var estado = JsonSerializer.Deserialize<PersistedState>(File.ReadAllText(_archivoDatos), _json);
                    if (estado is { Alimentos.Count: > 0 }) { _alimentos.AddRange(estado.Alimentos); _pedidos.AddRange(estado.Pedidos); _nextAlimentoId = Math.Max(estado.NextAlimentoId, _alimentos.Max(a => a.Id) + 1); _nextPedidoId = Math.Max(estado.NextPedidoId, _pedidos.DefaultIfEmpty().Max(p => p?.Id ?? 0) + 1); return; }
                }
                catch (Exception ex) { _logger.LogWarning(ex, "Error leyendo {Archivo}; se sembrará carta inicial.", _archivoDatos); }
            }
            SembrarCartaOficial(); Guardar();
        }
    }

    private void SembrarCartaOficial()
    {
        var ahora = DateTime.UtcNow;
        (string N, string C, string D, decimal P, int S)[] carta =
        [
            ("ENSALADA 100CIA", "Ensaladas", "Lechuga con tomate, cebolla, bonito, huevo cocido.", 7.00m, 20),
            ("ENSALADA DE POLLO", "Ensaladas", "Lechuga, tomate, cebolla crujiente y dados de pollo a la plancha, aliñada con salsa César.", 7.60m, 20),
            ("ENSALADA DE PASTA", "Ensaladas", "Pasta, atún, huevo cocido, aceitunas, tomate y mahonesa.", 7.50m, 20),
            ("COMPLETA", "Hamburguesas", "Lechuga, tomate, cebolla caramelizada y queso de nata (con patatas fritas).", 7.60m, 20),
            ("BEICON-CHEDDAR", "Hamburguesas", "Beicon, queso cheddar y cebolla crujiente (con patatas fritas).", 7.90m, 20),
            ("PULLED PORK", "Hamburguesas", "Pulled pork con doble queso y cebolla roja encurtida (con patatas fritas).", 8.30m, 18),
            ("TEX-MEX", "Hamburguesas", "Compota de jalapeños, salsa BBQ y queso blanco (con patatas fritas).", 7.80m, 18),
            ("POLLO CRUJIENTE", "Hamburguesas", "Dos filetes de pollo crujiente, lechuga, tomate y salsa César (con patatas fritas).", 8.30m, 18),
            ("SUPLEMENTO DOBLE DE CARNE", "Hamburguesas", "Haz tu hamburguesa doble de carne.", 3.95m, 30),
            ("BEICON QUESO", "Bocadillos", "", 6.00m, 25), ("LOMO PLANCHA Y QUESO", "Bocadillos", "", 7.00m, 25),
            ("TORTILLA DE PATATA", "Bocadillos", "", 5.80m, 25), ("POLLO Y BEICON", "Bocadillos", "", 7.80m, 22),
            ("TORTILLA FRANCESA, JAMÓN YORK Y QUESO", "Bocadillos", "", 6.50m, 22),
            ("CUBANO", "Bocadillos", "Carne de cerdo asada, pepinillo, mostaza, queso, jamón york y adobo cubano.", 7.10m, 18),
            ("SÁNDWICH 100CIA", "Sándwiches", "Queso, beicon, jamón york, huevo, lechuga y tomate (con patatas fritas).", 6.95m, 22),
            ("CALIFORNIA", "Sándwiches", "Lechuga, tomate, mahonesa, jamón york, queso y tortilla francesa (con patatas fritas).", 6.95m, 22),
            ("HABANERO", "Sándwiches", "Jamón york, queso, huevo, beicon a la plancha y mostaza (con patatas fritas).", 6.30m, 22),
            ("SANDWICH DE POLLO", "Sándwiches", "Pollo a la plancha, jamón cocido, queso, tomate, lechuga y salsa de mostaza y miel (con patatas fritas).", 7.30m, 22),
            ("COMBINADO DE FRANCESA", "Platos combinados", "Tortilla francesa rellena de bonito acompañada de patatas fritas y ensalada.", 8.00m, 16),
            ("COMBINADO DE LOMO", "Platos combinados", "Lomo adobado, huevos fritos, patatas y pimientos de Piquillo.", 8.50m, 16),
            ("COMBINADO DE JAMÓN", "Platos combinados", "Huevos fritos con patatas y jamón serrano.", 8.10m, 16),
            ("COMBINADO DE HUEVOS, GULAS Y JAMÓN", "Platos combinados", "Huevos fritos con gulas y virutas de jamón serrano.", 8.40m, 15),
            ("PLATO DE PASTA CON TOMATE", "Platos combinados", "Pasta con tomate frito casero y queso.", 6.50m, 20),
            ("WOK DE VERDURAS Y PASTA", "Platos combinados", "Verduras salteadas al wok con pasta y soja.", 7.00m, 18),
            ("RACIÓN DE PATATAS FRITAS", "Raciones de patatas", "", 4.00m, 30),
            ("RACIÓN DE PATATAS, CHEDDAR Y BEICON", "Raciones de patatas", "", 4.90m, 25),
            ("RACIÓN DE PATATAS CON PULLED PORK Y SALSA RANCHERA", "Raciones de patatas", "", 5.90m, 20),
            ("SÁNDWICH ATLÁNTICO", "Combos del Atlántico", "Tortilla francesa, jamón york y queso de nata. Incluye patatas fritas, refresco pequeño o agua.", 7.00m, 25),
            ("BOCADILLO ATLÁNTICO", "Combos del Atlántico", "De jamón serrano con tomate y aceite de oliva. Incluye patatas fritas, refresco pequeño o agua.", 7.00m, 25),
            ("HAMBURGUESA ATLÁNTICO", "Combos del Atlántico", "Hamburguesa con queso, lechuga y tomate en rodajas. Incluye patatas fritas, refresco pequeño o agua.", 7.00m, 25)
        ];
        _alimentos.Clear(); _pedidos.Clear(); _nextAlimentoId = 1; _nextPedidoId = 1;
        foreach (var (n, c, d, p, s) in carta) _alimentos.Add(new Alimento { Id = _nextAlimentoId++, Nombre = n, Categoria = c, Descripcion = d, Precio = p, Stock = s, Disponible = true, FechaActualizacionUtc = ahora });
    }

    private void Guardar()
    {
        try { Directory.CreateDirectory(Path.GetDirectoryName(_archivoDatos)!); var tmp = _archivoDatos + ".tmp"; File.WriteAllText(tmp, JsonSerializer.Serialize(new PersistedState(_nextAlimentoId, _nextPedidoId, _alimentos, _pedidos), _json)); File.Move(tmp, _archivoDatos, overwrite: true); }
        catch (Exception ex) { _logger.LogWarning(ex, "Error guardando {Archivo}.", _archivoDatos); }
    }

    private static decimal Redondear(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);
    private sealed record PersistedState(int NextAlimentoId, int NextPedidoId, List<Alimento> Alimentos, List<Pedido> Pedidos);
}
