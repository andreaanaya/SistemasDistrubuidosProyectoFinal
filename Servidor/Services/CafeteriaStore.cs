using System.Text.Json;
using Servidor.Models;

namespace Servidor.Services;

public sealed record OperationResult<T>(bool Exito, int StatusCode, T? Valor, ErrorResponse? Error)
{
    public static OperationResult<T> Ok(T valor) => new(true, StatusCodes.Status200OK, valor, null);
    public static OperationResult<T> Created(T valor) => new(true, StatusCodes.Status201Created, valor, null);
    public static OperationResult<T> NoContent() => new(true, StatusCodes.Status204NoContent, default, null);
    public static OperationResult<T> Fail(int code, string codigo, string msg) =>
        new(false, code, default, new ErrorResponse { Codigo = codigo, Mensaje = msg });
}

public sealed class CafeteriaStore
{
    private readonly object _sync = new();
    private readonly string _archivoDatos;
    private readonly ILogger<CafeteriaStore> _logger;
    private readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private int _nextAlimentoId = 1;
    private int _nextPedidoId = 1;
    private readonly List<Alimento> _alimentos = [];
    private readonly List<Pedido> _pedidos = [];

    public CafeteriaStore(IWebHostEnvironment env, ILogger<CafeteriaStore> logger)
    {
        _logger = logger;
        _archivoDatos = Path.Combine(env.ContentRootPath, "Data", "cafeteria_data.json");
        CargarOInicializar();
    }

    public SaludResponse ObtenerSalud()
    {
        lock (_sync)
        {
            return new SaludResponse
            {
                FechaUtc = DateTime.UtcNow,
                TotalAlimentos = _alimentos.Count,
                AlimentosDisponibles = _alimentos.Count(a => a.Disponible && a.Stock > 0),
                TotalPedidos = _pedidos.Count,
                PedidosPendientes = _pedidos.Count(p => p.Estado == EstadoPedido.Pendiente),
                PedidosEnPreparacion = _pedidos.Count(p => p.Estado == EstadoPedido.EnPreparacion),
                PedidosListos = _pedidos.Count(p => p.Estado == EstadoPedido.Listo)
            };
        }
    }

    public List<Alimento> ObtenerAlimentos(string? categoria = null, bool? soloDisponibles = null, string? busqueda = null)
    {
        lock (_sync)
        {
            IEnumerable<Alimento> q = _alimentos;
            if (!string.IsNullOrWhiteSpace(categoria) && !categoria.Equals("Todas", StringComparison.OrdinalIgnoreCase))
                q = q.Where(a => a.Categoria.Equals(categoria.Trim(), StringComparison.OrdinalIgnoreCase));

            if (soloDisponibles == true) q = q.Where(a => a.Disponible && a.Stock > 0);
            else if (soloDisponibles == false) q = q.Where(a => !a.Disponible || a.Stock <= 0);

            if (!string.IsNullOrWhiteSpace(busqueda))
            {
                var t = busqueda.Trim();
                q = q.Where(a =>
                    a.Nombre.Contains(t, StringComparison.OrdinalIgnoreCase) ||
                    a.Descripcion.Contains(t, StringComparison.OrdinalIgnoreCase) ||
                    a.Categoria.Contains(t, StringComparison.OrdinalIgnoreCase));
            }

            return q.OrderBy(a => a.Categoria, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(a => a.Nombre, StringComparer.OrdinalIgnoreCase)
                    .Select(a => a.Clonar())
                    .ToList();
        }
    }

    public OperationResult<Alimento> ObtenerAlimentoPorId(int id)
    {
        lock (_sync)
        {
            var alimento = _alimentos.FirstOrDefault(a => a.Id == id);
            return alimento is null
                ? Fail404<Alimento>($"No existe ningún alimento con Id {id}.", "ALIMENTO_NO_ENCONTRADO")
                : OperationResult<Alimento>.Ok(alimento.Clonar());
        }
    }

    public OperationResult<Alimento> CrearAlimento(CrearActualizarAlimentoRequest req)
    {
        if (ValidarAlimento(req) is { } err) return err;

        lock (_sync)
        {
            var nombre = req.Nombre.Trim();
            if (_alimentos.Any(a => a.Nombre.Equals(nombre, StringComparison.OrdinalIgnoreCase)))
                return Fail409<Alimento>("ALIMENTO_DUPLICADO", $"Ya existe un alimento llamado '{nombre}'.");

            var nuevo = new Alimento
            {
                Id = _nextAlimentoId++,
                Nombre = nombre,
                Categoria = req.Categoria.Trim(),
                Descripcion = req.Descripcion?.Trim() ?? string.Empty,
                Precio = Redondear(req.Precio),
                Stock = req.Stock,
                Disponible = req.Disponible,
                FechaActualizacionUtc = DateTime.UtcNow
            };
            _alimentos.Add(nuevo);
            GuardarDatos();
            return OperationResult<Alimento>.Created(nuevo.Clonar());
        }
    }

    public OperationResult<Alimento> ActualizarAlimento(int id, CrearActualizarAlimentoRequest req)
    {
        if (ValidarAlimento(req) is { } err) return err;

        lock (_sync)
        {
            var alimento = _alimentos.FirstOrDefault(a => a.Id == id);
            if (alimento is null) return Fail404<Alimento>($"No existe ningún alimento con Id {id}.", "ALIMENTO_NO_ENCONTRADO");

            var nombre = req.Nombre.Trim();
            if (_alimentos.Any(a => a.Id != id && a.Nombre.Equals(nombre, StringComparison.OrdinalIgnoreCase)))
                return Fail409<Alimento>("ALIMENTO_DUPLICADO", $"Ya existe otro alimento llamado '{nombre}'.");

            alimento.Nombre = nombre;
            alimento.Categoria = req.Categoria.Trim();
            alimento.Descripcion = req.Descripcion?.Trim() ?? string.Empty;
            alimento.Precio = Redondear(req.Precio);
            alimento.Stock = req.Stock;
            alimento.Disponible = req.Disponible;
            alimento.FechaActualizacionUtc = DateTime.UtcNow;

            GuardarDatos();
            return OperationResult<Alimento>.Ok(alimento.Clonar());
        }
    }

    public OperationResult<Alimento> ActualizarDisponibilidad(int id, ActualizarDisponibilidadRequest req)
    {
        if (req.Stock < 0) return Fail400<Alimento>("STOCK_INVALIDO", "El stock no puede ser negativo.");

        lock (_sync)
        {
            var alimento = _alimentos.FirstOrDefault(a => a.Id == id);
            if (alimento is null) return Fail404<Alimento>($"No existe ningún alimento con Id {id}.", "ALIMENTO_NO_ENCONTRADO");

            alimento.Disponible = req.Disponible;
            if (req.Stock.HasValue) alimento.Stock = req.Stock.Value;
            alimento.FechaActualizacionUtc = DateTime.UtcNow;

            GuardarDatos();
            return OperationResult<Alimento>.Ok(alimento.Clonar());
        }
    }

    public OperationResult<bool> EliminarAlimento(int id)
    {
        lock (_sync)
        {
            var idx = _alimentos.FindIndex(a => a.Id == id);
            if (idx < 0) return Fail404<bool>($"No existe ningún alimento con Id {id}.", "ALIMENTO_NO_ENCONTRADO");
            _alimentos.RemoveAt(idx);
            GuardarDatos();
            return OperationResult<bool>.NoContent();
        }
    }

    public OperationResult<List<Pedido>> ObtenerPedidos(string? estado = null, string? tipoCliente = null, string? nombreCliente = null)
    {
        lock (_sync)
        {
            IEnumerable<Pedido> q = _pedidos;
            if (!string.IsNullOrWhiteSpace(estado) && !estado.Equals("Todos", StringComparison.OrdinalIgnoreCase))
            {
                if (estado.Equals("Activos", StringComparison.OrdinalIgnoreCase))
                {
                    q = q.Where(p => EstadoPedido.EsActivo(p.Estado));
                }
                else
                {
                    var est = EstadoPedido.Normalizar(estado);
                    if (est is null)
                        return Fail400<List<Pedido>>("ESTADO_INVALIDO", $"Estado '{estado}' no reconocido. Valores válidos: Pendiente, EnPreparacion, Listo, Entregado, Cancelado, Activos.");
                    q = q.Where(p => p.Estado == est);
                }
            }

            if (!string.IsNullOrWhiteSpace(tipoCliente) && !tipoCliente.Equals("Todos", StringComparison.OrdinalIgnoreCase))
            {
                var tipo = TipoCliente.Normalizar(tipoCliente);
                if (tipo is null)
                    return Fail400<List<Pedido>>("TIPO_CLIENTE_INVALIDO", $"Tipo de cliente '{tipoCliente}' no válido. Valores válidos: Alumno, Profesor.");
                q = q.Where(p => p.TipoCliente == tipo);
            }

            if (!string.IsNullOrWhiteSpace(nombreCliente))
            {
                var filtro = nombreCliente.Trim();
                q = q.Where(p =>
                    p.NombreCliente.Contains(filtro, StringComparison.OrdinalIgnoreCase) ||
                    p.NumeroTicket.Contains(filtro, StringComparison.OrdinalIgnoreCase));
            }

            return OperationResult<List<Pedido>>.Ok(
                q.OrderByDescending(p => p.FechaCreacionUtc).ThenByDescending(p => p.Id).Select(p => p.Clonar()).ToList());
        }
    }

    public OperationResult<Pedido> ObtenerPedidoPorId(int id)
    {
        lock (_sync)
        {
            var pedido = _pedidos.FirstOrDefault(p => p.Id == id);
            return pedido is null
                ? Fail404<Pedido>($"No existe ningún pedido con Id {id}.", "PEDIDO_NO_ENCONTRADO")
                : OperationResult<Pedido>.Ok(pedido.Clonar());
        }
    }

    public OperationResult<Pedido> CrearPedido(CrearPedidoRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.NombreCliente))
            return Fail400<Pedido>("NOMBRE_REQUERIDO", "El nombre del alumno o profesor es obligatorio.");

        var tipo = TipoCliente.Normalizar(req.TipoCliente);
        if (tipo is null)
            return Fail400<Pedido>("TIPO_CLIENTE_INVALIDO", "El tipo de cliente debe ser 'Alumno' o 'Profesor'.");

        if (req.Items is null || req.Items.Count == 0)
            return Fail400<Pedido>("PEDIDO_VACIO", "El pedido debe incluir al menos un alimento.");

        if (req.Items.Any(i => i.AlimentoId <= 0 || i.Cantidad <= 0))
            return Fail400<Pedido>("CANTIDAD_INVALIDA", "Todos los artículos deben tener un AlimentoId válido y una cantidad mayor que cero.");

        var agrupados = req.Items.GroupBy(i => i.AlimentoId).Select(g => (AlimentoId: g.Key, Cantidad: g.Sum(x => x.Cantidad))).ToList();

        lock (_sync)
        {
            var reservas = new List<(Alimento Alimento, int Cantidad)>();
            foreach (var item in agrupados)
            {
                var alim = _alimentos.FirstOrDefault(a => a.Id == item.AlimentoId);
                if (alim is null) return Fail404<Pedido>($"El alimento con Id {item.AlimentoId} no existe en la carta.", "ALIMENTO_NO_ENCONTRADO");
                if (!alim.Disponible) return Fail409<Pedido>("ALIMENTO_NO_DISPONIBLE", $"El alimento '{alim.Nombre}' no está disponible en este momento.");
                if (alim.Stock < item.Cantidad)
                    return Fail409<Pedido>("STOCK_INSUFICIENTE", $"Stock insuficiente para '{alim.Nombre}'. Disponible: {alim.Stock}, solicitado: {item.Cantidad}.");
                reservas.Add((alim, item.Cantidad));
            }

            var ahora = DateTime.UtcNow;
            var lineas = reservas.Select(r =>
            {
                r.Alimento.Stock -= r.Cantidad;
                r.Alimento.FechaActualizacionUtc = ahora;
                return new LineaPedido
                {
                    AlimentoId = r.Alimento.Id,
                    NombreAlimento = r.Alimento.Nombre,
                    Cantidad = r.Cantidad,
                    PrecioUnitario = r.Alimento.Precio,
                    Subtotal = Redondear(r.Alimento.Precio * r.Cantidad)
                };
            }).ToList();

            var id = _nextPedidoId++;
            var pedido = new Pedido
            {
                Id = id,
                NumeroTicket = $"PED-{id:D4}",
                NombreCliente = req.NombreCliente.Trim(),
                TipoCliente = tipo,
                Identificador = string.IsNullOrWhiteSpace(req.Identificador) ? null : req.Identificador.Trim(),
                Notas = string.IsNullOrWhiteSpace(req.Notas) ? null : req.Notas.Trim(),
                Estado = EstadoPedido.Pendiente,
                FechaCreacionUtc = ahora,
                FechaActualizacionUtc = ahora,
                Items = lineas,
                Total = Redondear(lineas.Sum(l => l.Subtotal))
            };

            _pedidos.Add(pedido);
            GuardarDatos();
            return OperationResult<Pedido>.Created(pedido.Clonar());
        }
    }

    public OperationResult<Pedido> ActualizarEstadoPedido(int id, ActualizarEstadoPedidoRequest req)
    {
        var nuevoEstado = EstadoPedido.Normalizar(req.Estado);
        if (nuevoEstado is null)
            return Fail400<Pedido>("ESTADO_INVALIDO", "Estado no válido. Valores permitidos: Pendiente, EnPreparacion, Listo, Entregado, Cancelado.");

        lock (_sync)
        {
            var pedido = _pedidos.FirstOrDefault(p => p.Id == id);
            if (pedido is null) return Fail404<Pedido>($"No existe ningún pedido con Id {id}.", "PEDIDO_NO_ENCONTRADO");
            if (pedido.Estado == nuevoEstado) return OperationResult<Pedido>.Ok(pedido.Clonar());
            if (EstadoPedido.EsTerminal(pedido.Estado))
                return Fail409<Pedido>("TRANSICION_NO_PERMITIDA", $"El pedido {pedido.NumeroTicket} ya está en estado '{pedido.Estado}' y no puede modificarse.");

            var ahora = DateTime.UtcNow;
            if (nuevoEstado == EstadoPedido.Cancelado) RestaurarStock(pedido, ahora);
            pedido.Estado = nuevoEstado;
            pedido.FechaActualizacionUtc = ahora;
            GuardarDatos();
            return OperationResult<Pedido>.Ok(pedido.Clonar());
        }
    }

    public OperationResult<bool> EliminarPedido(int id)
    {
        lock (_sync)
        {
            var idx = _pedidos.FindIndex(p => p.Id == id);
            if (idx < 0) return Fail404<bool>($"No existe ningún pedido con Id {id}.", "PEDIDO_NO_ENCONTRADO");
            if (EstadoPedido.EsActivo(_pedidos[idx].Estado)) RestaurarStock(_pedidos[idx], DateTime.UtcNow);
            _pedidos.RemoveAt(idx);
            GuardarDatos();
            return OperationResult<bool>.NoContent();
        }
    }

    private static OperationResult<Alimento>? ValidarAlimento(CrearActualizarAlimentoRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Nombre)) return Fail400<Alimento>("NOMBRE_REQUERIDO", "El nombre del alimento es obligatorio.");
        if (string.IsNullOrWhiteSpace(req.Categoria)) return Fail400<Alimento>("CATEGORIA_REQUERIDA", "La categoría del alimento es obligatoria.");
        if (req.Precio < 0) return Fail400<Alimento>("PRECIO_INVALIDO", "El precio no puede ser negativo.");
        if (req.Stock < 0) return Fail400<Alimento>("STOCK_INVALIDO", "El stock no puede ser negativo.");
        return null;
    }

    private void RestaurarStock(Pedido pedido, DateTime ahora)
    {
        foreach (var item in pedido.Items)
        {
            if (_alimentos.FirstOrDefault(a => a.Id == item.AlimentoId) is { } alimento)
            {
                alimento.Stock += item.Cantidad;
                alimento.FechaActualizacionUtc = ahora;
            }
        }
    }

    private void CargarOInicializar()
    {
        lock (_sync)
        {
            if (File.Exists(_archivoDatos))
            {
                try
                {
                    var estado = JsonSerializer.Deserialize<PersistedState>(File.ReadAllText(_archivoDatos), _jsonOptions);
                    if (estado is { Alimentos.Count: > 0 })
                    {
                        _alimentos.AddRange(estado.Alimentos);
                        _pedidos.AddRange(estado.Pedidos);
                        _nextAlimentoId = Math.Max(estado.NextAlimentoId, _alimentos.Max(a => a.Id) + 1);
                        _nextPedidoId = Math.Max(estado.NextPedidoId, _pedidos.DefaultIfEmpty().Max(p => p?.Id ?? 0) + 1);
                        return;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Error leyendo {Archivo}; se sembrarán datos iniciales.", _archivoDatos);
                }
            }

            SembrarAlimentosIniciales();
            GuardarDatos();
        }
    }

    private void SembrarAlimentosIniciales()
    {
        var ahora = DateTime.UtcNow;
        var iniciales = new (string Nombre, string Cat, string Desc, decimal Precio, int Stock)[]
        {
            ("Café con Leche", "Desayunos", "Café espresso recién molido con leche vaporizada", 1.60m, 40),
            ("Tostada con Tomate y Aceite", "Desayunos", "Pan rústico tostado con tomate natural y AOVE", 2.10m, 25),
            ("Croissant a la Plancha", "Desayunos", "Croissant de mantequilla recién hecho con mermelada", 1.90m, 20),
            ("Bocadillo de Tortilla", "Bocadillos", "Bocadillo en barra artesanal de tortilla de patata", 3.50m, 18),
            ("Bocadillo de Lomo y Queso", "Bocadillos", "Lomo a la plancha con queso fundido en pan crujiente", 4.20m, 15),
            ("Sándwich Mixto", "Bocadillos", "Jamón cocido y queso fundido en pan de molde tostado", 2.80m, 22),
            ("Menú del Día", "Platos", "Primer plato, segundo plato, pan y bebida o postre", 7.50m, 12),
            ("Ensalada César", "Platos", "Lechuga romana, pollo a la plancha, picatostes y salsa César", 5.40m, 14),
            ("Zumo de Naranja Natural", "Bebidas", "Zumo recién exprimido (250 ml)", 2.20m, 30),
            ("Botella de Agua Mineral", "Bebidas", "Agua mineral natural fría (500 ml)", 1.10m, 50),
            ("Refresco de Cola", "Bebidas", "Lata fría de 330 ml", 1.80m, 35),
            ("Tarta de Queso Casera", "Postres", "Porción individual de tarta de queso al horno", 3.20m, 10)
        };

        _alimentos.Clear();
        _pedidos.Clear();
        _nextAlimentoId = 1;
        _nextPedidoId = 1;
        foreach (var (n, c, d, p, s) in iniciales)
        {
            _alimentos.Add(new Alimento { Id = _nextAlimentoId++, Nombre = n, Categoria = c, Descripcion = d, Precio = p, Stock = s, Disponible = true, FechaActualizacionUtc = ahora });
        }
    }

    private void GuardarDatos()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_archivoDatos)!);
            var json = JsonSerializer.Serialize(new PersistedState(_nextAlimentoId, _nextPedidoId, _alimentos, _pedidos), _jsonOptions);
            var tmp = _archivoDatos + ".tmp";
            File.WriteAllText(tmp, json);
            File.Move(tmp, _archivoDatos, overwrite: true);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error guardando {Archivo}.", _archivoDatos);
        }
    }

    private static decimal Redondear(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);
    private static OperationResult<T> Fail400<T>(string c, string m) => OperationResult<T>.Fail(StatusCodes.Status400BadRequest, c, m);
    private static OperationResult<T> Fail404<T>(string m, string c) => OperationResult<T>.Fail(StatusCodes.Status404NotFound, c, m);
    private static OperationResult<T> Fail409<T>(string c, string m) => OperationResult<T>.Fail(StatusCodes.Status409Conflict, c, m);

    private sealed record PersistedState(int NextAlimentoId, int NextPedidoId, List<Alimento> Alimentos, List<Pedido> Pedidos);
}
