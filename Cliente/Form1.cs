using System.ComponentModel;
using Cliente.Models;
using Cliente.Services;

namespace Cliente;

public partial class Form1 : Form
{
    private readonly CafeteriaApiClient _api;
    private readonly System.Windows.Forms.Timer _timerRefresco = new() { Interval = 3000 };
    private readonly List<AlimentoDto> _catalogoCompleto = [];
    private readonly BindingList<ItemCarrito> _carrito = [];
    private readonly HashSet<int> _misPedidosIds = [];
    private List<PedidoDto> _pedidosCargados = [];

    private bool _actualizandoCatalogo, _actualizandoPedidos, _actualizandoGridPedidos, _splitterPedidosAjustado;

    private TextBox _txtServidorUrl = null!, _txtBuscarAlimento = null!, _txtNombreCliente = null!, _txtIdentificador = null!, _txtNotas = null!, _txtBuscarPedido = null!;
    private Label _lblEstadoConexion = null!, _lblBarraEstado = null!, _lblIdentificador = null!, _lblTotalCarrito = null!, _lblDetallePedidoInfo = null!;
    private Button _btnConectar = null!, _btnActualizarMenu = null!, _btnAgregarCarrito = null!, _btnEnviarPedido = null!, _btnActualizarPedidos = null!, _btnCancelarPedido = null!;
    private ComboBox _cmbCategoria = null!;
    private CheckBox _chkSoloDisponibles = null!, _chkSoloMisPedidos = null!, _chkAutoActualizarPedidos = null!;
    private NumericUpDown _numCantidad = null!;
    private RadioButton _rbAlumno = null!, _rbProfesor = null!;
    private TabControl _tabs = null!;
    private SplitContainer _splitCatalogoCarrito = null!, _splitPedidosDetalle = null!;
    private BufferedDataGridView _dgvMenu = null!, _dgvCarrito = null!, _dgvMisPedidos = null!, _dgvDetallePedido = null!;

    public Form1()
    {
        InitializeComponent();
        var urlInicial = Environment.GetEnvironmentVariable("CAFETERIA_API_URL") ?? "http://localhost:5050";
        _api = new CafeteriaApiClient(urlInicial);
        _timerRefresco.Tick += async (_, _) => await RefrescarPeriodicamenteAsync();
        ConstruirInterfaz(urlInicial);
        ConfigurarEventos();
    }

    private void ConstruirInterfaz(string urlInicial)
    {
        Text = "Cafetería — Cliente de Pedidos (Alumnos y Profesores)";
        MinimumSize = new Size(1060, 680);
        Size = new Size(1240, 770);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9.5f);
        BackColor = Color.FromArgb(245, 247, 250);

        var header = new Panel { Dock = DockStyle.Top, Height = 68, BackColor = Color.FromArgb(36, 52, 71), Padding = new Padding(16, 10, 16, 10) };
        var panelTitulos = new Panel { Dock = DockStyle.Left, Width = 460, BackColor = Color.Transparent };
        panelTitulos.Controls.Add(new Label { Text = "Cafetería — Realizar Pedido", ForeColor = Color.White, Font = new Font("Segoe UI", 14f, FontStyle.Bold), AutoSize = true, Location = new Point(0, 2) });
        panelTitulos.Controls.Add(new Label { Text = "Servicio REST para Alumnos y Profesores", ForeColor = Color.FromArgb(198, 212, 226), Font = new Font("Segoe UI", 9f), AutoSize = true, Location = new Point(2, 30) });

        var panelConexion = Flow(DockStyle.Right, 0, true);
        panelConexion.Padding = new Padding(0, 10, 0, 0);
        _txtServidorUrl = new TextBox { Text = urlInicial, Width = 215, Margin = new Padding(0, 4, 6, 0) };
        _btnConectar = Btn("Conectar", Color.FromArgb(59, 130, 246), 92, 30);
        _btnConectar.Margin = new Padding(0, 2, 10, 0);
        _lblEstadoConexion = new Label
        {
            Text = "Sin conectar",
            BackColor = Color.FromArgb(100, 116, 139),
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Size = new Size(125, 28),
            TextAlign = ContentAlignment.MiddleCenter,
            Margin = new Padding(0, 3, 0, 0)
        };
        panelConexion.Controls.AddRange([Lbl("Servidor REST:", Color.White, 7), _txtServidorUrl, _btnConectar, _lblEstadoConexion]);
        header.Controls.Add(panelConexion);
        header.Controls.Add(panelTitulos);

        var footer = new Panel { Dock = DockStyle.Bottom, Height = 30, BackColor = Color.FromArgb(230, 235, 241), Padding = new Padding(12, 6, 12, 4) };
        _lblBarraEstado = new Label { Dock = DockStyle.Fill, Text = "Listo. Conéctese al servidor REST para cargar los alimentos.", ForeColor = Color.FromArgb(51, 65, 85), TextAlign = ContentAlignment.MiddleLeft };
        footer.Controls.Add(_lblBarraEstado);

        _tabs = new TabControl { Dock = DockStyle.Fill, Padding = new Point(14, 6) };
        var tabPedido = new TabPage("Carta y Nuevo Pedido") { BackColor = BackColor, Padding = new Padding(8) };
        var tabSeguimiento = new TabPage("Estado de Pedidos") { BackColor = BackColor, Padding = new Padding(8) };

        ConstruirTabNuevoPedido(tabPedido);
        ConstruirTabSeguimiento(tabSeguimiento);
        _tabs.TabPages.AddRange([tabPedido, tabSeguimiento]);

        Controls.AddRange([_tabs, footer, header]);
    }

    private void ConstruirTabNuevoPedido(TabPage tab)
    {
        _splitCatalogoCarrito = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Vertical, SplitterWidth = 8 };

        var gbCatalogo = new GroupBox { Text = "Carta de Alimentos Disponibles", Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10f, FontStyle.Bold), Padding = new Padding(10) };
        var filtros = Flow(DockStyle.Top, 42);
        filtros.Font = Font;

        _cmbCategoria = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 135, Margin = new Padding(0, 4, 10, 0) };
        _cmbCategoria.Items.AddRange(["Todas", "Desayunos", "Bocadillos", "Platos", "Bebidas", "Postres"]);
        _cmbCategoria.SelectedIndex = 0;
        _txtBuscarAlimento = new TextBox { Width = 165, PlaceholderText = "Ej. tortilla, café...", Margin = new Padding(0, 4, 10, 0) };
        _chkSoloDisponibles = new CheckBox { Text = "Solo disponibles", AutoSize = true, Margin = new Padding(0, 7, 10, 0) };
        _btnActualizarMenu = Btn("Actualizar", Color.FromArgb(71, 85, 105), 92, 30);
        _btnActualizarMenu.Margin = new Padding(0, 2, 0, 0);
        filtros.Controls.AddRange([Lbl("Categoría:", null, 7), _cmbCategoria, Lbl("Buscar:", null, 7), _txtBuscarAlimento, _chkSoloDisponibles, _btnActualizarMenu]);

        _dgvMenu = CrearDataGrid();
        Col(_dgvMenu, "Nombre", "Alimento", 135);
        Col(_dgvMenu, "Categoria", "Categoría", 80);
        Col(_dgvMenu, "Descripcion", "Descripción", 175);
        Col(_dgvMenu, "Precio", "Precio", 65, DataGridViewContentAlignment.MiddleRight);
        Col(_dgvMenu, "Stock", "Stock", 50, DataGridViewContentAlignment.MiddleCenter);
        Col(_dgvMenu, "Estado", "Disponibilidad", 85, DataGridViewContentAlignment.MiddleCenter);

        var panelAgregar = Flow(DockStyle.Bottom, 46);
        panelAgregar.Padding = new Padding(0, 8, 0, 0);
        panelAgregar.Font = Font;
        _numCantidad = new NumericUpDown { Minimum = 1, Maximum = 50, Value = 1, Width = 65, Margin = new Padding(0, 4, 12, 0) };
        _btnAgregarCarrito = Btn("Añadir al Carrito", Color.FromArgb(37, 99, 235), 155, 34);
        _btnAgregarCarrito.Margin = new Padding(0, 0, 12, 0);
        panelAgregar.Controls.AddRange([Lbl("Cantidad:", null, 7), _numCantidad, _btnAgregarCarrito, Lbl("Doble clic en un alimento para añadir 1 ud.", Color.FromArgb(100, 116, 139), 8)]);

        gbCatalogo.Controls.AddRange([_dgvMenu, panelAgregar, filtros]);
        _splitCatalogoCarrito.Panel1.Controls.Add(gbCatalogo);

        var panelDerecho = new Panel { Dock = DockStyle.Fill };
        var gbCliente = new GroupBox { Text = "1. Datos del Solicitante", Dock = DockStyle.Top, Height = 185, Font = new Font("Segoe UI", 10f, FontStyle.Bold), Padding = new Padding(10) };

        var tabla = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 4, Font = Font };
        tabla.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 135));
        tabla.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var i = 0; i < 4; i++) tabla.RowStyles.Add(new RowStyle(SizeType.Absolute, i == 0 ? 34 : 36));

        var radios = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, Padding = new Padding(0, 4, 0, 0) };
        _rbAlumno = new RadioButton { Text = "Alumno", Checked = true, AutoSize = true, Margin = new Padding(0, 0, 20, 0) };
        _rbProfesor = new RadioButton { Text = "Profesor", AutoSize = true };
        radios.Controls.AddRange([_rbAlumno, _rbProfesor]);

        _txtNombreCliente = new TextBox { Dock = DockStyle.Fill, PlaceholderText = "Ej. María García" };
        _lblIdentificador = new Label { Text = "Aula / Grupo:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        _txtIdentificador = new TextBox { Dock = DockStyle.Fill, PlaceholderText = "Ej. 2ºB / Aula 14 (opcional)" };
        _txtNotas = new TextBox { Dock = DockStyle.Fill, PlaceholderText = "Ej. Sin cebolla, para llevar... (opcional)" };

        tabla.Controls.Add(new Label { Text = "Tipo de usuario:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
        tabla.Controls.Add(radios, 1, 0);
        tabla.Controls.Add(new Label { Text = "Nombre completo:*", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 1);
        tabla.Controls.Add(_txtNombreCliente, 1, 1);
        tabla.Controls.Add(_lblIdentificador, 0, 2);
        tabla.Controls.Add(_txtIdentificador, 1, 2);
        tabla.Controls.Add(new Label { Text = "Notas del pedido:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 3);
        tabla.Controls.Add(_txtNotas, 1, 3);
        gbCliente.Controls.Add(tabla);

        var gbCarrito = new GroupBox { Text = "2. Tu Pedido (Carrito)", Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10f, FontStyle.Bold), Padding = new Padding(10) };
        _dgvCarrito = CrearDataGrid();
        Col(_dgvCarrito, "Nombre", "Alimento", 150);
        Col(_dgvCarrito, "Cantidad", "Cant.", 55, DataGridViewContentAlignment.MiddleCenter);
        Col(_dgvCarrito, "Precio", "P. Unit.", 70, DataGridViewContentAlignment.MiddleRight);
        Col(_dgvCarrito, "Subtotal", "Subtotal", 75, DataGridViewContentAlignment.MiddleRight);

        var pieCarrito = new Panel { Dock = DockStyle.Bottom, Height = 100, Font = Font };
        var accCarrito = Flow(DockStyle.Top, 40);
        accCarrito.Padding = new Padding(0, 6, 0, 0);
        accCarrito.Controls.AddRange([
            Btn("+1", Color.FromArgb(71, 85, 105), 55, 30, (_, _) => ModificarCantidadCarrito(+1)),
            Btn("-1", Color.FromArgb(71, 85, 105), 55, 30, (_, _) => ModificarCantidadCarrito(-1)),
            Btn("Quitar", Color.FromArgb(220, 38, 38), 85, 30, (_, _) => QuitarSeleccionadoCarrito()),
            Btn("Vaciar", Color.FromArgb(148, 163, 184), 85, 30, (_, _) => VaciarCarrito())
        ]);

        var panelEnviar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(0, 8, 0, 0) };
        panelEnviar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        panelEnviar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        _lblTotalCarrito = new Label { Text = "Total: 0,00 €", Font = new Font("Segoe UI", 13.5f, FontStyle.Bold), ForeColor = Color.FromArgb(30, 41, 59), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        _btnEnviarPedido = Btn("Enviar Pedido", Color.FromArgb(22, 163, 74), 160, 42);
        _btnEnviarPedido.Dock = DockStyle.Fill;
        _btnEnviarPedido.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
        panelEnviar.Controls.Add(_lblTotalCarrito, 0, 0);
        panelEnviar.Controls.Add(_btnEnviarPedido, 1, 0);

        pieCarrito.Controls.AddRange([panelEnviar, accCarrito]);
        gbCarrito.Controls.AddRange([_dgvCarrito, pieCarrito]);
        panelDerecho.Controls.AddRange([gbCarrito, gbCliente]);
        _splitCatalogoCarrito.Panel2.Controls.Add(panelDerecho);
        tab.Controls.Add(_splitCatalogoCarrito);
    }

    private void ConstruirTabSeguimiento(TabPage tab)
    {
        var filtros = Flow(DockStyle.Top, 46);
        filtros.Padding = new Padding(0, 4, 0, 4);
        _txtBuscarPedido = new TextBox { Width = 200, PlaceholderText = "Ej. María o PED-0001", Margin = new Padding(0, 4, 12, 0) };
        _chkSoloMisPedidos = new CheckBox { Text = "Solo pedidos de esta ventana", AutoSize = true, Margin = new Padding(0, 7, 12, 0) };
        _chkAutoActualizarPedidos = new CheckBox { Text = "Auto-actualizar (3s)", Checked = true, AutoSize = true, Margin = new Padding(0, 7, 12, 0) };
        _btnActualizarPedidos = Btn("Actualizar", Color.FromArgb(59, 130, 246), 100, 30);
        _btnActualizarPedidos.Margin = new Padding(0, 2, 10, 0);
        _btnCancelarPedido = Btn("Cancelar Pedido", Color.FromArgb(220, 38, 38), 140, 30);
        _btnCancelarPedido.Margin = new Padding(0, 2, 0, 0);
        _btnCancelarPedido.Enabled = false;
        filtros.Controls.AddRange([Lbl("Buscar (nombre o ticket):", null, 7), _txtBuscarPedido, _chkSoloMisPedidos, _chkAutoActualizarPedidos, _btnActualizarPedidos, _btnCancelarPedido]);

        _splitPedidosDetalle = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterWidth = 8 };
        _dgvMisPedidos = CrearDataGrid();
        Col(_dgvMisPedidos, "Ticket", "Ticket", 70);
        Col(_dgvMisPedidos, "Hora", "Fecha y Hora", 110);
        Col(_dgvMisPedidos, "Cliente", "Cliente", 120);
        Col(_dgvMisPedidos, "Tipo", "Tipo", 70);
        Col(_dgvMisPedidos, "Identificador", "Aula / Despacho", 95);
        Col(_dgvMisPedidos, "Resumen", "Artículos", 170);
        Col(_dgvMisPedidos, "Total", "Total", 65, DataGridViewContentAlignment.MiddleRight);
        Col(_dgvMisPedidos, "Estado", "Estado", 105, DataGridViewContentAlignment.MiddleCenter);

        var gbDetalle = new GroupBox { Text = "Detalle del Pedido Seleccionado", Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10f, FontStyle.Bold), Padding = new Padding(10) };
        _lblDetallePedidoInfo = new Label { Dock = DockStyle.Top, Height = 32, Font = Font, Text = "Seleccione un pedido para ver sus alimentos y notas.", TextAlign = ContentAlignment.MiddleLeft };
        _dgvDetallePedido = CrearDataGrid();
        Col(_dgvDetallePedido, "Alimento", "Alimento", 180);
        Col(_dgvDetallePedido, "Cantidad", "Cantidad", 65, DataGridViewContentAlignment.MiddleCenter);
        Col(_dgvDetallePedido, "Precio", "Precio Unit.", 80, DataGridViewContentAlignment.MiddleRight);
        Col(_dgvDetallePedido, "Subtotal", "Subtotal", 85, DataGridViewContentAlignment.MiddleRight);

        gbDetalle.Controls.AddRange([_dgvDetallePedido, _lblDetallePedidoInfo]);
        _splitPedidosDetalle.Panel1.Controls.Add(_dgvMisPedidos);
        _splitPedidosDetalle.Panel2.Controls.Add(gbDetalle);
        tab.Controls.AddRange([_splitPedidosDetalle, filtros]);
    }

    private void ConfigurarEventos()
    {
        Load += async (_, _) =>
        {
            AjustarSplitterSeguro(_splitCatalogoCarrito, 0.56, 320, 320);
            await ConectarYRefrescarTodoAsync(false);
            _timerRefresco.Start();
        };
        FormClosed += (_, _) => { _timerRefresco.Stop(); _timerRefresco.Dispose(); _api.Dispose(); };

        _btnConectar.Click += async (_, _) => await ConectarYRefrescarTodoAsync(true);
        _txtServidorUrl.KeyDown += async (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await ConectarYRefrescarTodoAsync(true); } };

        _cmbCategoria.SelectedIndexChanged += (_, _) => RenderizarMenu();
        _txtBuscarAlimento.TextChanged += (_, _) => RenderizarMenu();
        _chkSoloDisponibles.CheckedChanged += (_, _) => RenderizarMenu();
        _btnActualizarMenu.Click += async (_, _) => await CargarCatalogoAsync(true);
        _btnAgregarCarrito.Click += (_, _) => AgregarSeleccionadoAlCarrito();
        _dgvMenu.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) { _numCantidad.Value = 1; AgregarSeleccionadoAlCarrito(); } };

        _rbAlumno.CheckedChanged += (_, _) => ActualizarEtiquetasTipoUsuario();
        _rbProfesor.CheckedChanged += (_, _) => ActualizarEtiquetasTipoUsuario();
        _btnEnviarPedido.Click += async (_, _) => await EnviarPedidoAsync();

        _txtBuscarPedido.TextChanged += (_, _) => RenderizarPedidos();
        _chkSoloMisPedidos.CheckedChanged += (_, _) => RenderizarPedidos();
        _chkAutoActualizarPedidos.CheckedChanged += (_, _) => _timerRefresco.Enabled = _chkAutoActualizarPedidos.Checked;
        _btnActualizarPedidos.Click += async (_, _) => await CargarPedidosAsync(true);
        _btnCancelarPedido.Click += async (_, _) => await CancelarPedidoSeleccionadoAsync();
        _dgvMisPedidos.SelectionChanged += (_, _) => { if (!_actualizandoGridPedidos) ActualizarDetallePedidoSeleccionado(); };

        _tabs.SelectedIndexChanged += async (_, _) =>
        {
            if (_tabs.SelectedIndex == 0) await CargarCatalogoAsync(false);
            else
            {
                if (!_splitterPedidosAjustado) { _splitterPedidosAjustado = true; AjustarSplitterSeguro(_splitPedidosDetalle, 0.58, 180, 150); }
                await CargarPedidosAsync(false);
            }
        };
    }

    private void ActualizarEtiquetasTipoUsuario()
    {
        _lblIdentificador.Text = _rbProfesor.Checked ? "Despacho / Dpto.:" : "Aula / Grupo:";
        _txtIdentificador.PlaceholderText = _rbProfesor.Checked ? "Ej. Despacho 204 / Informática (opcional)" : "Ej. 2ºB / Aula 14 (opcional)";
    }

    private Task RefrescarPeriodicamenteAsync() =>
        !_chkAutoActualizarPedidos.Checked || IsDisposed ? Task.CompletedTask :
        _tabs.SelectedIndex == 1 ? CargarPedidosAsync(false) : CargarCatalogoAsync(false);

    private async Task ConectarYRefrescarTodoAsync(bool mostrarErrorModal)
    {
        _api.EstablecerBaseUrl(_txtServidorUrl.Text);
        _txtServidorUrl.Text = _api.BaseUrl;
        try
        {
            var salud = await _api.ObtenerSaludAsync();
            if (IsDisposed) return;
            ActualizarBadgeConexion(true, $"Conectado ({salud.AlimentosDisponibles} platos)");
            await Task.WhenAll(CargarCatalogoAsync(false), CargarPedidosAsync(false));
            _lblBarraEstado.Text = $"Conectado a {_api.BaseUrl}. Carta actualizada ({DateTime.Now:HH:mm:ss}).";
        }
        catch (Exception ex)
        {
            if (IsDisposed) return;
            ActualizarBadgeConexion(false, "Sin conexión");
            _lblBarraEstado.Text = $"No se pudo conectar con {_api.BaseUrl}: {ex.Message}";
            if (mostrarErrorModal) MessageBox.Show($"No se pudo conectar con {_api.BaseUrl}.\n\n{ex.Message}", "Error de conexión", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private async Task CargarCatalogoAsync(bool mostrarErrorModal)
    {
        if (_actualizandoCatalogo) return;
        _actualizandoCatalogo = true;
        try
        {
            var alimentos = await _api.ObtenerAlimentosAsync();
            if (IsDisposed) return;
            _catalogoCompleto.Clear();
            _catalogoCompleto.AddRange(alimentos);
            ActualizarCategoriasDisponibles();
            RenderizarMenu();
            SincronizarStockEnCarrito();
            ActualizarBadgeConexion(true, "Conectado");
        }
        catch (Exception ex)
        {
            if (IsDisposed) return;
            ActualizarBadgeConexion(false, "Sin conexión");
            _lblBarraEstado.Text = $"Error al obtener alimentos: {ex.Message}";
            if (mostrarErrorModal) MessageBox.Show($"No se pudo cargar la carta.\n\n{ex.Message}", "Error REST", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally { _actualizandoCatalogo = false; }
    }

    private void ActualizarCategoriasDisponibles()
    {
        var actual = _cmbCategoria.SelectedItem?.ToString() ?? "Todas";
        var cats = new[] { "Todas" }
            .Concat(_catalogoCompleto.Select(a => a.Categoria).Where(c => !string.IsNullOrWhiteSpace(c)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(c => c, StringComparer.OrdinalIgnoreCase))
            .ToArray();
        if (_cmbCategoria.Items.Cast<string>().SequenceEqual(cats)) return;
        _cmbCategoria.Items.Clear();
        _cmbCategoria.Items.AddRange(cats);
        _cmbCategoria.SelectedIndex = Math.Max(0, _cmbCategoria.Items.IndexOf(actual));
    }

    private void RenderizarMenu()
    {
        var idSel = (_dgvMenu.CurrentRow?.Tag as AlimentoDto)?.Id;
        var scroll = _dgvMenu.FirstDisplayedScrollingRowIndex;
        var cat = _cmbCategoria.SelectedItem?.ToString() ?? "Todas";
        var busq = _txtBuscarAlimento.Text.Trim();

        var filtrados = _catalogoCompleto.Where(a =>
            (cat.Equals("Todas", StringComparison.OrdinalIgnoreCase) || a.Categoria.Equals(cat, StringComparison.OrdinalIgnoreCase)) &&
            (!_chkSoloDisponibles.Checked || a.SePuedePedir) &&
            (string.IsNullOrWhiteSpace(busq) || a.Nombre.Contains(busq, StringComparison.OrdinalIgnoreCase) || a.Descripcion.Contains(busq, StringComparison.OrdinalIgnoreCase))
        ).ToList();

        _dgvMenu.Rows.Clear();
        int? restaurar = null;
        foreach (var a in filtrados)
        {
            var estado = !a.Disponible ? "No disponible" : (a.Stock <= 0 ? "Agotado" : "Disponible");
            var idx = _dgvMenu.Rows.Add(a.Nombre, a.Categoria, a.Descripcion, CafeteriaFormato.Euros(a.Precio), a.Stock, estado);
            var row = _dgvMenu.Rows[idx];
            row.Tag = a;
            if (!a.SePuedePedir)
            {
                row.DefaultCellStyle.ForeColor = Color.FromArgb(148, 163, 184);
                row.DefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
                row.Cells["Estado"].Style.ForeColor = Color.FromArgb(185, 28, 28);
            }
            else
            {
                row.Cells["Estado"].Style.ForeColor = Color.FromArgb(21, 128, 61);
                row.Cells["Estado"].Style.Font = new Font(_dgvMenu.Font, FontStyle.Bold);
            }
            if (idSel == a.Id) restaurar = idx;
        }
        if (restaurar.HasValue) _dgvMenu.CurrentCell = _dgvMenu.Rows[restaurar.Value].Cells[0];
        if (scroll >= 0 && scroll < _dgvMenu.Rows.Count) _dgvMenu.FirstDisplayedScrollingRowIndex = scroll;
    }

    private void AgregarSeleccionadoAlCarrito()
    {
        if (_dgvMenu.CurrentRow?.Tag is not AlimentoDto alim) { MessageBox.Show("Seleccione un alimento de la carta.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
        if (!alim.Disponible) { MessageBox.Show($"'{alim.Nombre}' no está disponible.", "No disponible", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
        if (alim.Stock <= 0) { MessageBox.Show($"'{alim.Nombre}' está agotado.", "Sin stock", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }

        var cant = (int)_numCantidad.Value;
        var existente = _carrito.FirstOrDefault(c => c.AlimentoId == alim.Id);
        if ((existente?.Cantidad ?? 0) + cant > alim.Stock)
        {
            MessageBox.Show($"Stock insuficiente para '{alim.Nombre}'. Disponible: {alim.Stock}.", "Stock insuficiente", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (existente is not null)
        {
            existente.Cantidad += cant;
            existente.PrecioUnitario = alim.Precio;
            existente.StockDisponible = alim.Stock;
        }
        else
        {
            _carrito.Add(new ItemCarrito { AlimentoId = alim.Id, Nombre = alim.Nombre, PrecioUnitario = alim.Precio, Cantidad = cant, StockDisponible = alim.Stock });
        }

        _numCantidad.Value = 1;
        RenderizarCarrito();
        _lblBarraEstado.Text = $"Añadido al carrito: {cant} x {alim.Nombre}.";
    }

    private void SincronizarStockEnCarrito()
    {
        foreach (var item in _carrito)
        {
            if (_catalogoCompleto.FirstOrDefault(a => a.Id == item.AlimentoId) is { } a)
            {
                item.PrecioUnitario = a.Precio;
                item.StockDisponible = a.Stock;
                item.Nombre = a.Nombre;
            }
        }
        RenderizarCarrito();
    }

    private void RenderizarCarrito()
    {
        var idSel = (_dgvCarrito.CurrentRow?.Tag as ItemCarrito)?.AlimentoId;
        _dgvCarrito.Rows.Clear();
        int? restaurar = null;
        foreach (var item in _carrito)
        {
            var idx = _dgvCarrito.Rows.Add(item.Nombre, item.Cantidad, CafeteriaFormato.Euros(item.PrecioUnitario), CafeteriaFormato.Euros(item.Subtotal));
            _dgvCarrito.Rows[idx].Tag = item;
            if (idSel == item.AlimentoId) restaurar = idx;
        }
        if (restaurar.HasValue) _dgvCarrito.CurrentCell = _dgvCarrito.Rows[restaurar.Value].Cells[0];
        _lblTotalCarrito.Text = $"Total: {CafeteriaFormato.Euros(_carrito.Sum(c => c.Subtotal))}";
    }

    private void ModificarCantidadCarrito(int delta)
    {
        if (_dgvCarrito.CurrentRow?.Tag is not ItemCarrito item) return;
        var nueva = item.Cantidad + delta;
        if (nueva <= 0) _carrito.Remove(item);
        else if (nueva > item.StockDisponible) { MessageBox.Show($"Solo quedan {item.StockDisponible} uds. de '{item.Nombre}'.", "Stock máximo", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
        else item.Cantidad = nueva;
        RenderizarCarrito();
    }

    private void QuitarSeleccionadoCarrito()
    {
        if (_dgvCarrito.CurrentRow?.Tag is ItemCarrito item) { _carrito.Remove(item); RenderizarCarrito(); }
    }

    private void VaciarCarrito()
    {
        if (_carrito.Count == 0) return;
        _carrito.Clear();
        RenderizarCarrito();
        _lblBarraEstado.Text = "Carrito vaciado.";
    }

    private async Task EnviarPedidoAsync()
    {
        if (_carrito.Count == 0) { MessageBox.Show("Añada al menos un alimento al carrito.", "Carrito vacío", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
        var nombre = _txtNombreCliente.Text.Trim();
        if (string.IsNullOrWhiteSpace(nombre)) { MessageBox.Show("Introduzca su nombre.", "Nombre obligatorio", MessageBoxButtons.OK, MessageBoxIcon.Warning); _txtNombreCliente.Focus(); return; }

        var req = new CrearPedidoRequest
        {
            NombreCliente = nombre,
            TipoCliente = _rbProfesor.Checked ? "Profesor" : "Alumno",
            Identificador = string.IsNullOrWhiteSpace(_txtIdentificador.Text) ? null : _txtIdentificador.Text.Trim(),
            Notas = string.IsNullOrWhiteSpace(_txtNotas.Text) ? null : _txtNotas.Text.Trim(),
            Items = _carrito.Select(c => new CrearPedidoItemRequest { AlimentoId = c.AlimentoId, Cantidad = c.Cantidad }).ToList()
        };

        _btnEnviarPedido.Enabled = false;
        try
        {
            var creado = await _api.CrearPedidoAsync(req);
            if (IsDisposed) return;
            _misPedidosIds.Add(creado.Id);
            _carrito.Clear();
            _txtNotas.Clear();
            RenderizarCarrito();
            await Task.WhenAll(CargarCatalogoAsync(false), CargarPedidosAsync(false));
            _lblBarraEstado.Text = $"Pedido {creado.NumeroTicket} enviado ({CafeteriaFormato.Euros(creado.Total)}).";
            MessageBox.Show($"Ticket: {creado.NumeroTicket}\nCliente: {creado.NombreCliente} ({creado.TipoCliente})\nTotal: {CafeteriaFormato.Euros(creado.Total)}\nEstado: {CafeteriaFormato.EstadoLegible(creado.Estado)}", "Pedido Confirmado", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            if (IsDisposed) return;
            _lblBarraEstado.Text = $"Error al enviar pedido: {ex.Message}";
            MessageBox.Show($"No se pudo registrar el pedido:\n\n{ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            await CargarCatalogoAsync(false);
        }
        finally { if (!IsDisposed) _btnEnviarPedido.Enabled = true; }
    }

    private async Task CargarPedidosAsync(bool mostrarErrorModal)
    {
        if (_actualizandoPedidos) return;
        _actualizandoPedidos = true;
        try
        {
            _pedidosCargados = await _api.ObtenerPedidosAsync();
            if (IsDisposed) return;
            RenderizarPedidos();
            ActualizarBadgeConexion(true, "Conectado");
        }
        catch (Exception ex)
        {
            if (IsDisposed) return;
            ActualizarBadgeConexion(false, "Sin conexión");
            _lblBarraEstado.Text = $"Error al consultar pedidos: {ex.Message}";
            if (mostrarErrorModal) MessageBox.Show($"No se pudieron obtener los pedidos.\n\n{ex.Message}", "Error REST", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally { _actualizandoPedidos = false; }
    }

    private void RenderizarPedidos()
    {
        var idSel = (_dgvMisPedidos.CurrentRow?.Tag as PedidoDto)?.Id;
        var scroll = _dgvMisPedidos.FirstDisplayedScrollingRowIndex;
        var filtro = _txtBuscarPedido.Text.Trim();

        var filtrados = _pedidosCargados.Where(p =>
            (!_chkSoloMisPedidos.Checked || _misPedidosIds.Contains(p.Id)) &&
            (string.IsNullOrWhiteSpace(filtro) || p.NombreCliente.Contains(filtro, StringComparison.OrdinalIgnoreCase) || p.NumeroTicket.Contains(filtro, StringComparison.OrdinalIgnoreCase))
        ).ToList();

        _actualizandoGridPedidos = true;
        try
        {
            _dgvMisPedidos.Rows.Clear();
            int? restaurar = null;
            foreach (var p in filtrados)
            {
                var idx = _dgvMisPedidos.Rows.Add(
                    p.NumeroTicket,
                    p.FechaCreacionUtc.ToLocalTime().ToString("dd/MM HH:mm:ss"),
                    _misPedidosIds.Contains(p.Id) ? $"{p.NombreCliente} (Tú)" : p.NombreCliente,
                    p.TipoCliente,
                    p.Identificador ?? "-",
                    string.Join(", ", p.Items.Select(x => $"{x.Cantidad}x {x.NombreAlimento}")),
                    CafeteriaFormato.Euros(p.Total),
                    CafeteriaFormato.EstadoLegible(p.Estado));
                var row = _dgvMisPedidos.Rows[idx];
                row.Tag = p;
                AplicarEstiloEstadoCelda(row.Cells["Estado"], p.Estado);
                if (idSel == p.Id) restaurar = idx;
            }
            if (restaurar.HasValue) _dgvMisPedidos.CurrentCell = _dgvMisPedidos.Rows[restaurar.Value].Cells[0];
            else if (_dgvMisPedidos.Rows.Count > 0) _dgvMisPedidos.CurrentCell = _dgvMisPedidos.Rows[0].Cells[0];
            if (scroll >= 0 && scroll < _dgvMisPedidos.Rows.Count) _dgvMisPedidos.FirstDisplayedScrollingRowIndex = scroll;
        }
        finally { _actualizandoGridPedidos = false; }
        ActualizarDetallePedidoSeleccionado();
    }

    private void ActualizarDetallePedidoSeleccionado()
    {
        _dgvDetallePedido.Rows.Clear();
        if (_dgvMisPedidos.CurrentRow?.Tag is not PedidoDto p)
        {
            _lblDetallePedidoInfo.Text = "Seleccione un pedido para ver sus alimentos y notas.";
            _btnCancelarPedido.Enabled = false;
            return;
        }
        _lblDetallePedidoInfo.Text = $"{p.NumeroTicket} | {p.NombreCliente} ({p.TipoCliente}) | Ubicación: {p.Identificador ?? "-"} | Estado: {CafeteriaFormato.EstadoLegible(p.Estado)} | Notas: {p.Notas ?? "Sin notas"}";
        foreach (var i in p.Items) _dgvDetallePedido.Rows.Add(i.NombreAlimento, i.Cantidad, CafeteriaFormato.Euros(i.PrecioUnitario), CafeteriaFormato.Euros(i.Subtotal));
        _btnCancelarPedido.Enabled = p.Estado == "Pendiente";
    }

    private async Task CancelarPedidoSeleccionadoAsync()
    {
        if (_dgvMisPedidos.CurrentRow?.Tag is not PedidoDto p) return;
        if (MessageBox.Show($"¿Cancelar el pedido {p.NumeroTicket}?", "Confirmar", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        try
        {
            await _api.CancelarPedidoAsync(p.Id);
            if (IsDisposed) return;
            _lblBarraEstado.Text = $"Pedido {p.NumeroTicket} cancelado.";
            await Task.WhenAll(CargarPedidosAsync(false), CargarCatalogoAsync(false));
        }
        catch (Exception ex)
        {
            if (!IsDisposed) MessageBox.Show($"No se pudo cancelar el pedido:\n\n{ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ActualizarBadgeConexion(bool ok, string texto)
    {
        _lblEstadoConexion.Text = texto;
        _lblEstadoConexion.BackColor = ok ? Color.FromArgb(22, 163, 74) : Color.FromArgb(220, 38, 38);
    }

    private static void AplicarEstiloEstadoCelda(DataGridViewCell cell, string estado)
    {
        cell.Style.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
        (cell.Style.BackColor, cell.Style.ForeColor) = estado switch
        {
            "Pendiente" => (Color.FromArgb(254, 243, 199), Color.FromArgb(146, 64, 14)),
            "EnPreparacion" => (Color.FromArgb(219, 234, 254), Color.FromArgb(30, 64, 175)),
            "Listo" => (Color.FromArgb(220, 252, 231), Color.FromArgb(22, 101, 52)),
            "Entregado" => (Color.FromArgb(226, 232, 240), Color.FromArgb(51, 65, 85)),
            "Cancelado" => (Color.FromArgb(254, 226, 226), Color.FromArgb(153, 27, 27)),
            _ => (Color.White, Color.Black)
        };
    }

    private static void AjustarSplitterSeguro(SplitContainer split, double prop, int min1, int min2)
    {
        var total = split.Orientation == Orientation.Vertical ? split.Width : split.Height;
        if (total <= min1 + min2 + split.SplitterWidth) return;
        split.Panel1MinSize = min1;
        split.Panel2MinSize = min2;
        split.SplitterDistance = Math.Clamp((int)(total * prop), min1, total - min2 - split.SplitterWidth);
    }

    private static FlowLayoutPanel Flow(DockStyle dock, int h, bool autoSize = false) => new()
    {
        Dock = dock,
        Height = h,
        AutoSize = autoSize,
        FlowDirection = FlowDirection.LeftToRight,
        WrapContents = false,
        BackColor = Color.Transparent
    };

    private static Label Lbl(string text, Color? fore, int topMargin) => new()
    {
        Text = text,
        ForeColor = fore ?? Color.FromArgb(30, 41, 59),
        AutoSize = true,
        Margin = new Padding(0, topMargin, 6, 0)
    };

    private static Button Btn(string text, Color bg, int w, int h, EventHandler? click = null)
    {
        var b = new Button { Text = text, BackColor = bg, ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Size = new Size(w, h), Cursor = Cursors.Hand };
        b.FlatAppearance.BorderSize = 0;
        if (click is not null) b.Click += click;
        return b;
    }

    private static void Col(DataGridView g, string name, string header, float weight, DataGridViewContentAlignment align = DataGridViewContentAlignment.MiddleLeft) =>
        g.Columns.Add(new DataGridViewTextBoxColumn { Name = name, HeaderText = header, FillWeight = weight, DefaultCellStyle = new DataGridViewCellStyle { Alignment = align } });

    private static BufferedDataGridView CrearDataGrid()
    {
        var dgv = new BufferedDataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            MultiSelect = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            RowHeadersVisible = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            GridColor = Color.FromArgb(226, 232, 240),
            EnableHeadersVisualStyles = false,
            ColumnHeadersHeight = 34,
            RowTemplate = { Height = 30 },
            Font = new Font("Segoe UI", 9.5f)
        };
        dgv.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
        dgv.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(30, 41, 59);
        dgv.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        dgv.DefaultCellStyle.SelectionBackColor = Color.FromArgb(219, 234, 254);
        dgv.DefaultCellStyle.SelectionForeColor = Color.FromArgb(15, 23, 42);
        return dgv;
    }

    private sealed class BufferedDataGridView : DataGridView
    {
        public BufferedDataGridView() => DoubleBuffered = true;
    }
}
