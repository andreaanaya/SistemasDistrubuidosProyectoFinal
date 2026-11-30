using Compartido;

namespace Cliente;

public sealed class ClienteFrm : Form
{
    private sealed class LineaCarrito(Alimento alimento)
    {
        public Alimento Alimento { get; set; } = alimento;
        public int Cantidad { get; set; } = 1;
        public decimal Subtotal => Math.Round(Alimento.Precio * Cantidad, 2, MidpointRounding.AwayFromZero);
    }

    private readonly CafeteriaApiClient _api;
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 3000 };
    private readonly List<Alimento> _catalogo = [];
    private readonly List<LineaCarrito> _carrito = [];
    private readonly HashSet<int> _misPedidosIds = [];
    private List<Pedido> _pedidos = [];
    private string _firmaCatalogo = "";

    private readonly TextBox _txtUrl = new(), _txtNombre = new() { PlaceholderText = "Ej. María García" }, _txtIdentificador = new() { PlaceholderText = "Ej. 2ºB / Aula 14" }, _txtNotas = new() { PlaceholderText = "Opcional: sin cebolla..." };
    private readonly Label _lblConexion = new() { Text = "Sin conectar", BackColor = Color.FromArgb(60, 95, 138) }, _lblEstado = new() { Dock = DockStyle.Fill, Text = "Conectando con 100CIA café..." };
    private readonly Label _lblIdentificador = TemaAtlantico.Lbl("Aula / Grupo:", TemaAtlantico.FuenteDescripcion, margin: new(0)), _lblTotal = new() { Text = "Total: 0,00 €", Font = new("Arial", 13f, FontStyle.Bold), ForeColor = TemaAtlantico.AzulMarino };
    private readonly Button _btnConectar = TemaAtlantico.CrearBoton("Conectar", TemaAtlantico.AzulLogo, 88, 28);
    private readonly Button _btnEnviar = TemaAtlantico.CrearBoton("Enviar Pedido", TemaAtlantico.AzulAtlantico, 150, 38);
    private readonly Button _btnCancelar = TemaAtlantico.CrearBoton("Cancelar Pedido", Color.FromArgb(185, 56, 56), 135, 28);
    private readonly ComboBox _cmbCategoria = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 180 };
    private readonly RadioButton _rbAlumno = new() { Text = "Alumno", Checked = true, AutoSize = true, Font = TemaAtlantico.FuenteDescripcion };
    private readonly RadioButton _rbProfesor = new() { Text = "Profesor", AutoSize = true, Font = TemaAtlantico.FuenteDescripcion };
    private readonly CheckBox _chkSoloMios = new() { Text = "Solo pedidos de esta ventana", AutoSize = true };
    private readonly TabControl _tabs = new() { Dock = DockStyle.Fill, Padding = new(14, 6) };
    private readonly FlowLayoutPanel _panelCarta = new() { Dock = DockStyle.Fill, AutoScroll = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Color.Transparent, Padding = new(8) };
    private readonly DataGridView _dgvCarrito = TemaAtlantico.CrearGrid(), _dgvPedidos = TemaAtlantico.CrearGrid();

    public ClienteFrm()
    {
        AutoScaleMode = AutoScaleMode.Font;
        var urlInicial = Environment.GetEnvironmentVariable("CAFETERIA_API_URL") ?? "http://localhost:5050";
        _api = new CafeteriaApiClient(urlInicial);
        _txtUrl.Text = urlInicial;
        Text = "100CIA café · ATLÁNTICO — Pedidos"; MinimumSize = new(980, 650); Size = new(1200, 740);
        StartPosition = FormStartPosition.CenterScreen; Font = TemaAtlantico.FuenteUi; BackColor = TemaAtlantico.FondoTop;
        ConstruirUi();
        ConfigurarEventos();
    }

    private void ConstruirUi()
    {
        var header = TemaAtlantico.CrearHeader("Cafetería Universitaria · Carta Oficial y Pedidos REST", _txtUrl, _btnConectar, _lblConexion);
        var footer = new Panel { Dock = DockStyle.Bottom, Height = 28, BackColor = TemaAtlantico.FondoBottom, Padding = new(12, 4, 12, 4) };
        _lblEstado.ForeColor = TemaAtlantico.AzulMarino; footer.Controls.Add(_lblEstado);

        var tabCarta = new TabPage("Carta y Pedido") { Padding = new(10), BackColor = TemaAtlantico.FondoTop };
        var tabPedidos = new TabPage("Mis Pedidos") { Padding = new(10), BackColor = TemaAtlantico.FondoTop };
        TemaAtlantico.AplicarFondoCarta(tabCarta); TemaAtlantico.AplicarFondoCarta(tabPedidos); TemaAtlantico.AplicarFondoCarta(_panelCarta);

        var panelIzq = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent, Padding = new(0, 0, 10, 0) };
        var filtro = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 38, BackColor = Color.Transparent, WrapContents = false };
        _cmbCategoria.Items.Add("Todas"); _cmbCategoria.Items.AddRange(CafeteriaFormato.OrdenCategorias); _cmbCategoria.SelectedIndex = 0;
        filtro.Controls.AddRange([TemaAtlantico.Lbl("Categoría:", TemaAtlantico.FuenteUiBold, TemaAtlantico.AzulMarino), _cmbCategoria, TemaAtlantico.CrearBoton("Actualizar", TemaAtlantico.AzulLogo, 104, 28, async (_, _) => await CargarCatalogoAsync(true))]);
        panelIzq.Controls.AddRange([_panelCarta, filtro]);

        var panelDer = new Panel { Dock = DockStyle.Right, Width = 385, BackColor = TemaAtlantico.TarjetaFondo, Padding = new(12), BorderStyle = BorderStyle.FixedSingle };
        var datos = new TableLayoutPanel { Dock = DockStyle.Top, Height = 132, ColumnCount = 2, RowCount = 4 };
        datos.ColumnStyles.Add(new(SizeType.Absolute, 112)); datos.ColumnStyles.Add(new(SizeType.Percent, 100));
        for (var r = 0; r < 4; r++) datos.RowStyles.Add(new(SizeType.Absolute, 32));
        var radios = new FlowLayoutPanel { Dock = DockStyle.Fill, Margin = new(0), Padding = new(0, 3, 0, 0) }; radios.Controls.AddRange([_rbAlumno, _rbProfesor]);
        datos.Controls.Add(TemaAtlantico.Lbl("Solicitante:", TemaAtlantico.FuenteDescripcion, margin: new(0, 6, 0, 0)), 0, 0); datos.Controls.Add(radios, 1, 0);
        datos.Controls.Add(TemaAtlantico.Lbl("Nombre:*", TemaAtlantico.FuenteDescripcion, margin: new(0, 6, 0, 0)), 0, 1); _txtNombre.Dock = DockStyle.Fill; datos.Controls.Add(_txtNombre, 1, 1);
        datos.Controls.Add(_lblIdentificador, 0, 2); _txtIdentificador.Dock = DockStyle.Fill; datos.Controls.Add(_txtIdentificador, 1, 2);
        datos.Controls.Add(TemaAtlantico.Lbl("Notas:", TemaAtlantico.FuenteDescripcion, margin: new(0, 6, 0, 0)), 0, 3); _txtNotas.Dock = DockStyle.Fill; datos.Controls.Add(_txtNotas, 1, 3);

        TemaAtlantico.AgregarColumna(_dgvCarrito, "Nombre", "Plato", 52); TemaAtlantico.AgregarColumna(_dgvCarrito, "Cantidad", "Ud.", 18, DataGridViewContentAlignment.MiddleCenter); TemaAtlantico.AgregarColumna(_dgvCarrito, "Subtotal", "Subtotal", 30, DataGridViewContentAlignment.MiddleRight);
        var pie = new Panel { Dock = DockStyle.Bottom, Height = 90, Padding = new(0, 6, 0, 0) };
        var acc = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 36 };
        acc.Controls.AddRange([
            TemaAtlantico.CrearBoton("+1", TemaAtlantico.AzulLogo, 48, 28, (_, _) => ModificarCantidad(+1)),
            TemaAtlantico.CrearBoton("-1", TemaAtlantico.AzulLogo, 48, 28, (_, _) => ModificarCantidad(-1)),
            TemaAtlantico.CrearBoton("Quitar", Color.FromArgb(185, 56, 56), 72, 28, (_, _) => { if (_dgvCarrito.CurrentRow?.Tag is LineaCarrito l) { _carrito.Remove(l); RenderizarCarrito(); } }),
            TemaAtlantico.CrearBoton("Vaciar", Color.FromArgb(100, 116, 139), 72, 28, (_, _) => { _carrito.Clear(); RenderizarCarrito(); })
        ]);
        var env = new Panel { Dock = DockStyle.Bottom, Height = 42 };
        _lblTotal.Dock = DockStyle.Left; _lblTotal.Width = 185; _lblTotal.TextAlign = ContentAlignment.MiddleLeft; _btnEnviar.Dock = DockStyle.Right;
        env.Controls.AddRange([_lblTotal, _btnEnviar]); pie.Controls.AddRange([env, acc]);
        panelDer.Controls.AddRange([_dgvCarrito, pie, datos, new Label { Text = "Tu Pedido", Font = TemaAtlantico.FuenteCategoria, ForeColor = TemaAtlantico.AzulAtlantico, Dock = DockStyle.Top, Height = 36 }]);
        tabCarta.Controls.AddRange([panelIzq, panelDer]);

        _btnCancelar.Enabled = false;
        var barPed = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 40 };
        _chkSoloMios.Margin = new(0, 6, 12, 0);
        barPed.Controls.AddRange([_chkSoloMios, TemaAtlantico.CrearBoton("Actualizar", TemaAtlantico.AzulLogo, 100, 28, async (_, _) => await CargarPedidosAsync(true)), _btnCancelar]);
        TemaAtlantico.AgregarColumna(_dgvPedidos, "Ticket", "Ticket", 12); TemaAtlantico.AgregarColumna(_dgvPedidos, "Hora", "Hora", 14);
        TemaAtlantico.AgregarColumna(_dgvPedidos, "Cliente", "Solicitante", 18); TemaAtlantico.AgregarColumna(_dgvPedidos, "Resumen", "Artículos", 30);
        TemaAtlantico.AgregarColumna(_dgvPedidos, "Total", "Total", 11, DataGridViewContentAlignment.MiddleRight); TemaAtlantico.AgregarColumna(_dgvPedidos, "Estado", "Estado", 15, DataGridViewContentAlignment.MiddleCenter);
        tabPedidos.Controls.AddRange([_dgvPedidos, barPed]);

        _tabs.TabPages.AddRange([tabCarta, tabPedidos]);
        Controls.AddRange([_tabs, footer, header]);
    }

    private void ConfigurarEventos()
    {
        Load += async (_, _) => { await ConectarAsync(false); _timer.Start(); };
        FormClosed += (_, _) => { _timer.Dispose(); _api.Dispose(); };
        _timer.Tick += async (_, _) => await (_tabs.SelectedIndex == 0 ? CargarCatalogoAsync(false) : CargarPedidosAsync(false));
        _btnConectar.Click += async (_, _) => await ConectarAsync(true);
        _txtUrl.KeyDown += async (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await ConectarAsync(true); } };
        _cmbCategoria.SelectedIndexChanged += (_, _) => RenderizarCarta();
        _panelCarta.SizeChanged += (_, _) => { var w = Math.Max(360, _panelCarta.ClientSize.Width - 36); foreach (Control c in _panelCarta.Controls) if (c is Panel) c.Width = w; };
        _rbAlumno.CheckedChanged += (_, _) => { _lblIdentificador.Text = _rbProfesor.Checked ? "Despacho:" : "Aula / Grupo:"; _txtIdentificador.PlaceholderText = _rbProfesor.Checked ? "Ej. Despacho 204" : "Ej. 2ºB / Aula 14"; };
        _btnEnviar.Click += async (_, _) => await EnviarPedidoAsync();
        _chkSoloMios.CheckedChanged += (_, _) => RenderizarPedidos();
        _dgvPedidos.SelectionChanged += (_, _) => _btnCancelar.Enabled = (_dgvPedidos.CurrentRow?.Tag as Pedido)?.Estado == EstadoPedido.Pendiente;
        _btnCancelar.Click += async (_, _) => await CancelarPedidoAsync();
    }

    private async Task ConectarAsync(bool modal)
    {
        _api.EstablecerBaseUrl(_txtUrl.Text); _txtUrl.Text = _api.BaseUrl;
        try
        {
            var salud = await _api.ObtenerSaludAsync();
            if (IsDisposed) return;
            SetConexion(true, $"Conectado ({salud.AlimentosDisponibles})");
            await Task.WhenAll(CargarCatalogoAsync(false), CargarPedidosAsync(false));
            _lblEstado.Text = $"Conectado a {_api.BaseUrl} · Carta oficial cargada ({DateTime.Now:HH:mm:ss}).";
        }
        catch (Exception ex) { if (!IsDisposed) { SetConexion(false, "Sin conexión"); _lblEstado.Text = ex.Message; if (modal) MessageBox.Show(ex.Message, "Error de conexión", MessageBoxButtons.OK, MessageBoxIcon.Warning); } }
    }

    private async Task CargarCatalogoAsync(bool modal)
    {
        try
        {
            var lista = await _api.ObtenerAlimentosAsync();
            if (IsDisposed) return;
            var firma = string.Join("|", lista.Select(a => $"{a.Id}:{a.Nombre}:{a.Precio}:{a.Stock}:{a.Disponible}"));
            _catalogo.Clear(); _catalogo.AddRange(lista);
            foreach (var l in _carrito) if (_catalogo.FirstOrDefault(x => x.Id == l.Alimento.Id) is { } act) l.Alimento = act;
            SetConexion(true, $"Conectado ({lista.Count(a => a.SePuedePedir)})");
            if (firma != _firmaCatalogo) { _firmaCatalogo = firma; RenderizarCarta(); }
        }
        catch (Exception ex) { if (!IsDisposed) { SetConexion(false, "Sin conexión"); _lblEstado.Text = ex.Message; if (modal) MessageBox.Show(ex.Message, "Error REST", MessageBoxButtons.OK, MessageBoxIcon.Error); } }
    }

    private void RenderizarCarta()
    {
        var filtro = _cmbCategoria.SelectedItem?.ToString() ?? "Todas";
        var ancho = Math.Max(360, _panelCarta.ClientSize.Width - 36);
        var cats = _catalogo.Select(a => a.Categoria).Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(c => Array.IndexOf(CafeteriaFormato.OrdenCategorias, c) is var i && i >= 0 ? i : 99)
            .Where(c => filtro == "Todas" || c.Equals(filtro, StringComparison.OrdinalIgnoreCase));

        _panelCarta.SuspendLayout(); _panelCarta.Controls.Clear();
        foreach (var cat in cats)
        {
            _panelCarta.Controls.Add(new Label { Text = cat, Font = TemaAtlantico.FuenteCategoria, ForeColor = TemaAtlantico.AzulAtlantico, AutoSize = true, Margin = new(4, 10, 4, 2) });
            if (CafeteriaFormato.NotaCategoria(cat) is { } nota)
                _panelCarta.Controls.Add(new Label { Text = nota, Font = TemaAtlantico.FuenteNota, ForeColor = TemaAtlantico.TextoSecundario, MaximumSize = new(ancho, 0), AutoSize = true, Margin = new(6, 0, 4, 6) });
            foreach (var a in _catalogo.Where(x => x.Categoria.Equals(cat, StringComparison.OrdinalIgnoreCase)))
                _panelCarta.Controls.Add(CrearFilaPlato(a, ancho));
        }
        _panelCarta.ResumeLayout();
    }

    private Panel CrearFilaPlato(Alimento a, int ancho)
    {
        var fila = new Panel { Width = ancho, BackColor = TemaAtlantico.TarjetaFondo, Padding = new(10, 6, 10, 6), Margin = new(4, 3, 4, 3), BorderStyle = BorderStyle.FixedSingle };
        var top = new Panel { Dock = DockStyle.Top, Height = 28 };
        var btn = TemaAtlantico.CrearBoton(a.SePuedePedir ? "Añadir +" : "Agotado", a.SePuedePedir ? TemaAtlantico.AzulLogo : Color.Gray, 92, 26, (_, _) => AgregarAlCarrito(a));
        btn.Enabled = a.SePuedePedir; btn.Dock = DockStyle.Right; btn.Padding = new(0);
        top.Controls.AddRange([
            new Label { Text = $"- {a.Nombre}", Font = TemaAtlantico.FuentePlato, ForeColor = a.SePuedePedir ? TemaAtlantico.TextoOscuro : Color.Gray, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft },
            new Label { Text = CafeteriaFormato.Euros(a.Precio), Font = TemaAtlantico.FuentePlato, ForeColor = TemaAtlantico.AzulMarino, Dock = DockStyle.Right, Width = 72, TextAlign = ContentAlignment.MiddleRight, Padding = new(0, 0, 8, 0) },
            btn
        ]);
        fila.Controls.Add(top);
        var alto = 42;
        if (!string.IsNullOrWhiteSpace(a.Descripcion))
        {
            var desc = new Label { Text = a.Descripcion, Font = TemaAtlantico.FuenteDescripcion, ForeColor = TemaAtlantico.TextoSecundario, Dock = DockStyle.Top, AutoSize = true, MaximumSize = new(ancho - 24, 0), Padding = new(10, 2, 0, 2) };
            fila.Controls.Add(desc); desc.BringToFront();
            alto += TextRenderer.MeasureText(a.Descripcion, TemaAtlantico.FuenteDescripcion, new(ancho - 36, 0), TextFormatFlags.WordBreak).Height + 6;
        }
        fila.Height = alto;
        return fila;
    }

    private void AgregarAlCarrito(Alimento a)
    {
        var linea = _carrito.FirstOrDefault(x => x.Alimento.Id == a.Id);
        if ((linea?.Cantidad ?? 0) + 1 > a.Stock) { MessageBox.Show($"Solo quedan {a.Stock} uds. de {a.Nombre}.", "Stock", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
        if (linea is null) _carrito.Add(new LineaCarrito(a)); else linea.Cantidad++;
        RenderizarCarrito(); _lblEstado.Text = $"Añadido: {a.Nombre}";
    }

    private void RenderizarCarrito()
    {
        _dgvCarrito.Rows.Clear();
        foreach (var l in _carrito) _dgvCarrito.Rows[_dgvCarrito.Rows.Add(l.Alimento.Nombre, l.Cantidad, CafeteriaFormato.Euros(l.Subtotal))].Tag = l;
        _lblTotal.Text = $"Total: {CafeteriaFormato.Euros(_carrito.Sum(x => x.Subtotal))}";
    }

    private void ModificarCantidad(int delta)
    {
        if (_dgvCarrito.CurrentRow?.Tag is not LineaCarrito l) return;
        var nueva = l.Cantidad + delta;
        if (nueva <= 0) _carrito.Remove(l);
        else if (nueva > l.Alimento.Stock) { MessageBox.Show($"Stock máximo: {l.Alimento.Stock}.", "Stock", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
        else l.Cantidad = nueva;
        RenderizarCarrito();
    }

    private async Task EnviarPedidoAsync()
    {
        if (_carrito.Count == 0) { MessageBox.Show("Añade algún plato al carrito.", "Carrito vacío", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
        if (string.IsNullOrWhiteSpace(_txtNombre.Text)) { MessageBox.Show("Introduce tu nombre.", "Dato requerido", MessageBoxButtons.OK, MessageBoxIcon.Warning); _txtNombre.Focus(); return; }
        _btnEnviar.Enabled = false;
        try
        {
            var req = new CrearPedidoRequest(_txtNombre.Text.Trim(), _rbProfesor.Checked ? TipoCliente.Profesor : TipoCliente.Alumno,
                string.IsNullOrWhiteSpace(_txtIdentificador.Text) ? null : _txtIdentificador.Text.Trim(),
                string.IsNullOrWhiteSpace(_txtNotas.Text) ? null : _txtNotas.Text.Trim(),
                _carrito.Select(l => new CrearPedidoItemRequest(l.Alimento.Id, l.Cantidad)).ToList());
            var creado = await _api.CrearPedidoAsync(req);
            if (IsDisposed) return;
            _misPedidosIds.Add(creado.Id); _carrito.Clear(); _txtNotas.Clear(); RenderizarCarrito();
            await Task.WhenAll(CargarCatalogoAsync(false), CargarPedidosAsync(false));
            _lblEstado.Text = $"Pedido {creado.NumeroTicket} enviado ({CafeteriaFormato.Euros(creado.Total)}).";
            MessageBox.Show($"Ticket: {creado.NumeroTicket}\nTotal: {CafeteriaFormato.Euros(creado.Total)}", "Pedido Confirmado", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) { if (!IsDisposed) MessageBox.Show(ex.Message, "Error al enviar", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        finally { if (!IsDisposed) _btnEnviar.Enabled = true; }
    }

    private async Task CargarPedidosAsync(bool modal)
    {
        try { _pedidos = await _api.ObtenerPedidosAsync(); if (!IsDisposed) RenderizarPedidos(); }
        catch (Exception ex) { if (modal && !IsDisposed) MessageBox.Show(ex.Message, "Error REST", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private void RenderizarPedidos()
    {
        var selId = (_dgvPedidos.CurrentRow?.Tag as Pedido)?.Id;
        _dgvPedidos.Rows.Clear();
        foreach (var p in _pedidos.Where(p => !_chkSoloMios.Checked || _misPedidosIds.Contains(p.Id)))
        {
            var row = _dgvPedidos.Rows[_dgvPedidos.Rows.Add(p.NumeroTicket, p.FechaCreacionUtc.ToLocalTime().ToString("HH:mm:ss"), $"{p.NombreCliente} ({p.TipoCliente})", string.Join(", ", p.Items.Select(x => $"{x.Cantidad}x {x.NombreAlimento}")), CafeteriaFormato.Euros(p.Total), EstadoPedido.Legible(p.Estado))];
            row.Tag = p;
            (row.Cells["Estado"].Style.BackColor, row.Cells["Estado"].Style.ForeColor) = TemaAtlantico.ColoresEstado(p.Estado);
            row.Cells["Estado"].Style.Font = TemaAtlantico.FuenteUiBold;
            if (selId == p.Id) _dgvPedidos.CurrentCell = row.Cells[0];
        }
        _btnCancelar.Enabled = (_dgvPedidos.CurrentRow?.Tag as Pedido)?.Estado == EstadoPedido.Pendiente;
    }

    private async Task CancelarPedidoAsync()
    {
        if (_dgvPedidos.CurrentRow?.Tag is not Pedido p || MessageBox.Show($"¿Cancelar {p.NumeroTicket}?", "Confirmar", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        try { await _api.CancelarPedidoAsync(p.Id); await Task.WhenAll(CargarPedidosAsync(false), CargarCatalogoAsync(false)); }
        catch (Exception ex) { if (!IsDisposed) MessageBox.Show(ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private void SetConexion(bool ok, string texto) { _lblConexion.Text = texto; _lblConexion.BackColor = ok ? Color.FromArgb(28, 125, 76) : Color.FromArgb(185, 56, 56); }
}
