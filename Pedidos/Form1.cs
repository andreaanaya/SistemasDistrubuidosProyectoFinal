using System.Media;
using Pedidos.Models;
using Pedidos.Services;

namespace Pedidos;

public partial class Form1 : Form
{
    private readonly CafeteriaApiClient _api;
    private readonly System.Windows.Forms.Timer _timerRefresco = new() { Interval = 2000 };

    private List<PedidoDto> _pedidosVisibles = [];
    private List<AlimentoDto> _alimentos = [];
    private int? _alimentoEditandoId;
    private int _ultimoMaxPedidoId;
    private bool _cargaInicialCompletada, _actualizandoPedidos, _actualizandoGridPedidos, _actualizandoAlimentos, _actualizandoGridAlimentos, _splitterAlimentosAjustado;

    private TextBox _txtServidorUrl = null!, _txtBuscarPedido = null!, _txtAlimentoNombre = null!, _txtAlimentoDescripcion = null!;
    private Label _lblEstadoConexion = null!, _lblUltimaSync = null!, _lblBarraEstado = null!, _lblKpiTotal = null!, _lblKpiPendientes = null!, _lblKpiEnPrep = null!, _lblKpiListos = null!, _lblKpiPlatos = null!;
    private Label _lblTicketDetalle = null!, _lblEstadoDetalle = null!, _lblClienteDetalle = null!, _lblUbicacionDetalle = null!, _lblFechaDetalle = null!, _lblNotasDetalle = null!, _lblTotalDetalle = null!, _lblModoEditor = null!;
    private Button _btnConectar = null!, _btnActualizarPedidos = null!, _btnEnPreparacion = null!, _btnListo = null!, _btnEntregado = null!, _btnCancelarPedido = null!, _btnEliminarPedido = null!;
    private Button _btnGuardarAlimento = null!, _btnNuevoAlimento = null!, _btnAlternarDisp = null!, _btnEliminarAlimento = null!, _btnActualizarAlimentos = null!;
    private ComboBox _cmbFiltroEstado = null!, _cmbFiltroTipo = null!, _cmbAlimentoCategoria = null!;
    private CheckBox _chkAutoActualizar = null!, _chkAlimentoDisponible = null!;
    private NumericUpDown _numAlimentoPrecio = null!, _numAlimentoStock = null!;
    private TabControl _tabs = null!;
    private SplitContainer _splitPedidos = null!, _splitAlimentos = null!;
    private BufferedDataGridView _dgvPedidos = null!, _dgvDetalleItems = null!, _dgvAlimentos = null!;

    public Form1()
    {
        InitializeComponent();
        var urlInicial = Environment.GetEnvironmentVariable("CAFETERIA_API_URL") ?? "http://localhost:5050";
        _api = new CafeteriaApiClient(urlInicial);
        _timerRefresco.Tick += async (_, _) => await RefrescarAutomaticamenteAsync();
        ConstruirInterfaz(urlInicial);
        ConfigurarEventos();
    }

    private void ConstruirInterfaz(string urlInicial)
    {
        Text = "Cafetería — Panel de Pedidos y Gestión de Alimentos";
        MinimumSize = new Size(1120, 700);
        Size = new Size(1280, 790);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9.5f);
        BackColor = Color.FromArgb(245, 247, 250);

        var header = new Panel { Dock = DockStyle.Top, Height = 68, BackColor = Color.FromArgb(30, 41, 59), Padding = new Padding(16, 10, 16, 10) };
        var panelTitulos = new Panel { Dock = DockStyle.Left, Width = 500, BackColor = Color.Transparent };
        panelTitulos.Controls.Add(new Label { Text = "Cafetería — Monitor de Pedidos (Cocina)", ForeColor = Color.White, Font = new Font("Segoe UI", 14f, FontStyle.Bold), AutoSize = true, Location = new Point(0, 2) });
        panelTitulos.Controls.Add(new Label { Text = "Recepción en tiempo real de pedidos de Alumnos y Profesores vía REST", ForeColor = Color.FromArgb(198, 212, 226), Font = new Font("Segoe UI", 9f), AutoSize = true, Location = new Point(2, 30) });

        var panelConexion = Flow(DockStyle.Right, 0, true);
        panelConexion.Padding = new Padding(0, 10, 0, 0);
        _txtServidorUrl = new TextBox { Text = urlInicial, Width = 210, Margin = new Padding(0, 4, 6, 0) };
        _btnConectar = Btn("Conectar", Color.FromArgb(59, 130, 246), 92, 30);
        _btnConectar.Margin = new Padding(0, 2, 10, 0);
        _lblEstadoConexion = new Label { Text = "Sin conectar", BackColor = Color.FromArgb(100, 116, 139), ForeColor = Color.White, Font = new Font("Segoe UI", 9f, FontStyle.Bold), Size = new Size(115, 28), TextAlign = ContentAlignment.MiddleCenter, Margin = new Padding(0, 3, 10, 0) };
        _lblUltimaSync = Lbl("Sync: --:--:--", Color.FromArgb(203, 213, 225), 7);
        _lblUltimaSync.Margin = new Padding(0, 7, 0, 0);
        panelConexion.Controls.AddRange([Lbl("Servidor REST:", Color.White, 7), _txtServidorUrl, _btnConectar, _lblEstadoConexion, _lblUltimaSync]);
        header.Controls.Add(panelConexion);
        header.Controls.Add(panelTitulos);

        var panelKpis = new TableLayoutPanel { Dock = DockStyle.Top, Height = 64, ColumnCount = 5, RowCount = 1, BackColor = Color.FromArgb(238, 242, 247), Padding = new Padding(12, 8, 12, 8) };
        for (var i = 0; i < 5; i++) panelKpis.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20));
        _lblKpiTotal = CrearTarjetaKpi(panelKpis, 0, "TOTAL PEDIDOS", Color.FromArgb(51, 65, 85));
        _lblKpiPendientes = CrearTarjetaKpi(panelKpis, 1, "PENDIENTES", Color.FromArgb(180, 83, 9));
        _lblKpiEnPrep = CrearTarjetaKpi(panelKpis, 2, "EN PREPARACIÓN", Color.FromArgb(29, 78, 216));
        _lblKpiListos = CrearTarjetaKpi(panelKpis, 3, "LISTOS", Color.FromArgb(21, 128, 61));
        _lblKpiPlatos = CrearTarjetaKpi(panelKpis, 4, "ALIMENTOS DISP.", Color.FromArgb(15, 118, 110));

        var footer = new Panel { Dock = DockStyle.Bottom, Height = 30, BackColor = Color.FromArgb(230, 235, 241), Padding = new Padding(12, 6, 12, 4) };
        _lblBarraEstado = new Label { Dock = DockStyle.Fill, Text = "Esperando conexión con el servidor REST...", ForeColor = Color.FromArgb(51, 65, 85), TextAlign = ContentAlignment.MiddleLeft };
        footer.Controls.Add(_lblBarraEstado);

        _tabs = new TabControl { Dock = DockStyle.Fill, Padding = new Point(14, 6) };
        var tabPedidos = new TabPage("Pedidos Recibidos") { BackColor = BackColor, Padding = new Padding(8) };
        var tabAlimentos = new TabPage("Gestión de Alimentos (Carta)") { BackColor = BackColor, Padding = new Padding(8) };
        ConstruirTabPedidos(tabPedidos);
        ConstruirTabAlimentos(tabAlimentos);
        _tabs.TabPages.AddRange([tabPedidos, tabAlimentos]);

        Controls.AddRange([_tabs, footer, panelKpis, header]);
    }

    private void ConstruirTabPedidos(TabPage tab)
    {
        var filtros = Flow(DockStyle.Top, 46);
        filtros.Padding = new Padding(0, 4, 0, 4);
        _cmbFiltroEstado = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 145, Margin = new Padding(0, 4, 12, 0) };
        _cmbFiltroEstado.Items.AddRange(["Todos", "Activos", "Pendiente", "EnPreparacion", "Listo", "Entregado", "Cancelado"]);
        _cmbFiltroEstado.SelectedIndex = 0;

        _cmbFiltroTipo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 115, Margin = new Padding(0, 4, 12, 0) };
        _cmbFiltroTipo.Items.AddRange(["Todos", "Alumno", "Profesor"]);
        _cmbFiltroTipo.SelectedIndex = 0;

        _txtBuscarPedido = new TextBox { Width = 190, PlaceholderText = "Ticket o nombre...", Margin = new Padding(0, 4, 12, 0) };
        _chkAutoActualizar = new CheckBox { Text = "Auto-actualizar (2s)", Checked = true, AutoSize = true, Margin = new Padding(0, 7, 12, 0) };
        _btnActualizarPedidos = Btn("Actualizar Ahora", Color.FromArgb(59, 130, 246), 130, 30);
        _btnActualizarPedidos.Margin = new Padding(0, 2, 0, 0);
        filtros.Controls.AddRange([Lbl("Estado:", null, 7), _cmbFiltroEstado, Lbl("Cliente:", null, 7), _cmbFiltroTipo, Lbl("Buscar:", null, 7), _txtBuscarPedido, _chkAutoActualizar, _btnActualizarPedidos]);

        _splitPedidos = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Vertical, SplitterWidth = 8 };
        _dgvPedidos = CrearDataGrid();
        Col(_dgvPedidos, "Ticket", "Ticket", 72);
        Col(_dgvPedidos, "Hora", "Hora", 85);
        Col(_dgvPedidos, "Cliente", "Solicitante", 115);
        Col(_dgvPedidos, "Tipo", "Tipo", 72, DataGridViewContentAlignment.MiddleCenter);
        Col(_dgvPedidos, "Ubicacion", "Aula / Desp.", 90);
        Col(_dgvPedidos, "Resumen", "Artículos", 145);
        Col(_dgvPedidos, "Total", "Total", 68, DataGridViewContentAlignment.MiddleRight);
        Col(_dgvPedidos, "Estado", "Estado", 105, DataGridViewContentAlignment.MiddleCenter);
        _splitPedidos.Panel1.Controls.Add(_dgvPedidos);

        var gbDetalle = new GroupBox { Text = "Detalle y Gestión del Pedido", Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10f, FontStyle.Bold), Padding = new Padding(12) };
        var cab = new TableLayoutPanel { Dock = DockStyle.Top, Height = 136, ColumnCount = 2, RowCount = 4, Font = Font };
        cab.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60));
        cab.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
        cab.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        cab.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        cab.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        cab.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));

        _lblTicketDetalle = new Label { Text = "Sin pedido seleccionado", Font = new Font("Segoe UI", 13f, FontStyle.Bold), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        _lblEstadoDetalle = new Label { Text = "-", BackColor = Color.FromArgb(226, 232, 240), ForeColor = Color.FromArgb(51, 65, 85), Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, Margin = new Padding(4) };
        _lblClienteDetalle = new Label { Text = "Solicitante: -", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        _lblFechaDetalle = new Label { Text = "Hora: -", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight };
        _lblUbicacionDetalle = new Label { Text = "Ubicación: -", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        _lblTotalDetalle = new Label { Text = "Total: 0,00 €", Font = new Font("Segoe UI", 11f, FontStyle.Bold), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight };
        _lblNotasDetalle = new Label { Text = "Notas: -", Dock = DockStyle.Fill, ForeColor = Color.FromArgb(71, 85, 105), TextAlign = ContentAlignment.MiddleLeft };

        cab.Controls.Add(_lblTicketDetalle, 0, 0);
        cab.Controls.Add(_lblEstadoDetalle, 1, 0);
        cab.Controls.Add(_lblClienteDetalle, 0, 1);
        cab.Controls.Add(_lblFechaDetalle, 1, 1);
        cab.Controls.Add(_lblUbicacionDetalle, 0, 2);
        cab.Controls.Add(_lblTotalDetalle, 1, 2);
        cab.Controls.Add(_lblNotasDetalle, 0, 3);
        cab.SetColumnSpan(_lblNotasDetalle, 2);

        _dgvDetalleItems = CrearDataGrid();
        Col(_dgvDetalleItems, "Alimento", "Alimento", 165);
        Col(_dgvDetalleItems, "Cantidad", "Cant.", 55, DataGridViewContentAlignment.MiddleCenter);
        Col(_dgvDetalleItems, "Precio", "P. Unit.", 70, DataGridViewContentAlignment.MiddleRight);
        Col(_dgvDetalleItems, "Subtotal", "Subtotal", 75, DataGridViewContentAlignment.MiddleRight);

        var acciones = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 138, ColumnCount = 2, RowCount = 3, Padding = new Padding(0, 8, 0, 0), Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) };
        acciones.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        acciones.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        for (var i = 0; i < 3; i++) acciones.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));

        _btnEnPreparacion = Btn("1. En Preparación", Color.FromArgb(37, 99, 235), 160, 36);
        _btnListo = Btn("2. Listo para Recoger", Color.FromArgb(22, 163, 74), 160, 36);
        _btnEntregado = Btn("3. Entregado", Color.FromArgb(15, 118, 110), 160, 36);
        _btnCancelarPedido = Btn("Cancelar Pedido", Color.FromArgb(220, 38, 38), 160, 36);
        _btnEliminarPedido = Btn("Eliminar del Historial", Color.FromArgb(100, 116, 139), 160, 34);
        foreach (var b in new[] { _btnEnPreparacion, _btnListo, _btnEntregado, _btnCancelarPedido, _btnEliminarPedido })
        {
            b.Dock = DockStyle.Fill;
            b.Margin = new Padding(4);
            b.Enabled = false;
        }
        acciones.Controls.Add(_btnEnPreparacion, 0, 0);
        acciones.Controls.Add(_btnListo, 1, 0);
        acciones.Controls.Add(_btnEntregado, 0, 1);
        acciones.Controls.Add(_btnCancelarPedido, 1, 1);
        acciones.Controls.Add(_btnEliminarPedido, 0, 2);
        acciones.SetColumnSpan(_btnEliminarPedido, 2);

        gbDetalle.Controls.AddRange([_dgvDetalleItems, acciones, cab]);
        _splitPedidos.Panel2.Controls.Add(gbDetalle);
        tab.Controls.AddRange([_splitPedidos, filtros]);
    }

    private void ConstruirTabAlimentos(TabPage tab)
    {
        var toolbar = Flow(DockStyle.Top, 46);
        toolbar.Padding = new Padding(0, 4, 0, 4);
        _btnActualizarAlimentos = Btn("Actualizar Carta", Color.FromArgb(59, 130, 246), 135, 30);
        _btnNuevoAlimento = Btn("Nuevo Alimento", Color.FromArgb(22, 163, 74), 135, 30);
        _btnAlternarDisp = Btn("Activar / Desactivar", Color.FromArgb(217, 119, 6), 150, 30);
        _btnEliminarAlimento = Btn("Eliminar Alimento", Color.FromArgb(220, 38, 38), 145, 30);
        foreach (var b in new[] { _btnActualizarAlimentos, _btnNuevoAlimento, _btnAlternarDisp, _btnEliminarAlimento }) b.Margin = new Padding(0, 2, 10, 0);
        toolbar.Controls.AddRange([_btnActualizarAlimentos, _btnNuevoAlimento, _btnAlternarDisp, _btnEliminarAlimento]);

        _splitAlimentos = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Vertical, SplitterWidth = 8 };
        _dgvAlimentos = CrearDataGrid();
        Col(_dgvAlimentos, "Id", "Id", 40);
        Col(_dgvAlimentos, "Nombre", "Alimento", 135);
        Col(_dgvAlimentos, "Categoria", "Categoría", 85);
        Col(_dgvAlimentos, "Precio", "Precio", 65, DataGridViewContentAlignment.MiddleRight);
        Col(_dgvAlimentos, "Stock", "Stock", 55, DataGridViewContentAlignment.MiddleCenter);
        Col(_dgvAlimentos, "Disponible", "Disponible", 75, DataGridViewContentAlignment.MiddleCenter);
        Col(_dgvAlimentos, "Descripcion", "Descripción", 160);
        _splitAlimentos.Panel1.Controls.Add(_dgvAlimentos);

        var gbEditor = new GroupBox { Text = "Crear o Editar Alimento", Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10f, FontStyle.Bold), Padding = new Padding(14) };
        var tabla = new TableLayoutPanel { Dock = DockStyle.Top, Height = 320, ColumnCount = 2, RowCount = 7, Font = Font };
        tabla.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 115));
        tabla.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        int[] alturas = [32, 36, 36, 76, 36, 36, 36];
        foreach (var h in alturas) tabla.RowStyles.Add(new RowStyle(SizeType.Absolute, h));

        _lblModoEditor = new Label { Text = "Modo: Creando nuevo alimento", ForeColor = Color.FromArgb(37, 99, 235), Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        _txtAlimentoNombre = new TextBox { Dock = DockStyle.Fill, PlaceholderText = "Ej. Bocadillo de Calamares" };
        _cmbAlimentoCategoria = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDown };
        _cmbAlimentoCategoria.Items.AddRange(["Desayunos", "Bocadillos", "Platos", "Bebidas", "Postres"]);
        _cmbAlimentoCategoria.SelectedIndex = 0;
        _txtAlimentoDescripcion = new TextBox { Dock = DockStyle.Fill, Multiline = true, ScrollBars = ScrollBars.Vertical, PlaceholderText = "Descripción breve del alimento..." };
        _numAlimentoPrecio = new NumericUpDown { DecimalPlaces = 2, Increment = 0.10m, Minimum = 0, Maximum = 500, Value = 2.00m, Width = 120 };
        _numAlimentoStock = new NumericUpDown { Minimum = 0, Maximum = 9999, Value = 20, Width = 120 };
        _chkAlimentoDisponible = new CheckBox { Text = "Disponible para pedidos", Checked = true, AutoSize = true, Margin = new Padding(0, 6, 0, 0) };

        tabla.Controls.Add(_lblModoEditor, 0, 0);
        tabla.SetColumnSpan(_lblModoEditor, 2);
        tabla.Controls.Add(new Label { Text = "Nombre:*", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 1);
        tabla.Controls.Add(_txtAlimentoNombre, 1, 1);
        tabla.Controls.Add(new Label { Text = "Categoría:*", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 2);
        tabla.Controls.Add(_cmbAlimentoCategoria, 1, 2);
        tabla.Controls.Add(new Label { Text = "Descripción:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.TopLeft, Padding = new Padding(0, 6, 0, 0) }, 0, 3);
        tabla.Controls.Add(_txtAlimentoDescripcion, 1, 3);
        tabla.Controls.Add(new Label { Text = "Precio (€):*", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 4);
        tabla.Controls.Add(_numAlimentoPrecio, 1, 4);
        tabla.Controls.Add(new Label { Text = "Stock:*", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 5);
        tabla.Controls.Add(_numAlimentoStock, 1, 5);
        tabla.Controls.Add(new Label { Text = "Estado:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 6);
        tabla.Controls.Add(_chkAlimentoDisponible, 1, 6);

        var panelGuardar = Flow(DockStyle.Top, 52);
        panelGuardar.Padding = new Padding(0, 10, 0, 0);
        _btnGuardarAlimento = Btn("Guardar Alimento", Color.FromArgb(22, 163, 74), 165, 38);
        _btnGuardarAlimento.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
        var btnLimpiar = Btn("Limpiar / Nuevo", Color.FromArgb(100, 116, 139), 135, 38, (_, _) => LimpiarEditorAlimento());
        btnLimpiar.Margin = new Padding(10, 0, 0, 0);
        panelGuardar.Controls.AddRange([_btnGuardarAlimento, btnLimpiar]);

        gbEditor.Controls.AddRange([panelGuardar, tabla]);
        _splitAlimentos.Panel2.Controls.Add(gbEditor);
        tab.Controls.AddRange([_splitAlimentos, toolbar]);
    }

    private void ConfigurarEventos()
    {
        Load += async (_, _) =>
        {
            AjustarSplitterSeguro(_splitPedidos, 0.58, 350, 350);
            await ConectarYRefrescarTodoAsync(false);
            _timerRefresco.Start();
        };
        FormClosed += (_, _) => { _timerRefresco.Stop(); _timerRefresco.Dispose(); _api.Dispose(); };

        _btnConectar.Click += async (_, _) => await ConectarYRefrescarTodoAsync(true);
        _txtServidorUrl.KeyDown += async (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await ConectarYRefrescarTodoAsync(true); } };

        _cmbFiltroEstado.SelectedIndexChanged += async (_, _) => await CargarPedidosYSaludAsync(false);
        _cmbFiltroTipo.SelectedIndexChanged += async (_, _) => await CargarPedidosYSaludAsync(false);
        _txtBuscarPedido.TextChanged += async (_, _) => await CargarPedidosYSaludAsync(false);
        _btnActualizarPedidos.Click += async (_, _) => await CargarPedidosYSaludAsync(true);
        _chkAutoActualizar.CheckedChanged += (_, _) => _timerRefresco.Enabled = _chkAutoActualizar.Checked;
        _dgvPedidos.SelectionChanged += (_, _) => { if (!_actualizandoGridPedidos) ActualizarDetallePedidoSeleccionado(); };

        _btnEnPreparacion.Click += async (_, _) => await CambiarEstadoSeleccionadoAsync("EnPreparacion");
        _btnListo.Click += async (_, _) => await CambiarEstadoSeleccionadoAsync("Listo");
        _btnEntregado.Click += async (_, _) => await CambiarEstadoSeleccionadoAsync("Entregado");
        _btnCancelarPedido.Click += async (_, _) => await CambiarEstadoSeleccionadoAsync("Cancelado");
        _btnEliminarPedido.Click += async (_, _) => await EliminarPedidoSeleccionadoAsync();

        _tabs.SelectedIndexChanged += async (_, _) =>
        {
            if (_tabs.SelectedIndex == 0) await CargarPedidosYSaludAsync(false);
            else
            {
                if (!_splitterAlimentosAjustado) { _splitterAlimentosAjustado = true; AjustarSplitterSeguro(_splitAlimentos, 0.58, 360, 320); }
                await CargarAlimentosAsync(false);
            }
        };

        _btnActualizarAlimentos.Click += async (_, _) => await CargarAlimentosAsync(true);
        _btnNuevoAlimento.Click += (_, _) => LimpiarEditorAlimento();
        _btnGuardarAlimento.Click += async (_, _) => await GuardarAlimentoAsync();
        _btnAlternarDisp.Click += async (_, _) => await AlternarDisponibilidadAlimentoAsync();
        _btnEliminarAlimento.Click += async (_, _) => await EliminarAlimentoSeleccionadoAsync();
        _dgvAlimentos.SelectionChanged += (_, _) =>
        {
            if (!_actualizandoGridAlimentos && _dgvAlimentos.CurrentRow?.Tag is AlimentoDto a) CargarAlimentoEnEditor(a);
        };
    }

    private Task RefrescarAutomaticamenteAsync() =>
        !_chkAutoActualizar.Checked || IsDisposed ? Task.CompletedTask : CargarPedidosYSaludAsync(false);

    private async Task ConectarYRefrescarTodoAsync(bool mostrarErrorModal)
    {
        _api.EstablecerBaseUrl(_txtServidorUrl.Text);
        _txtServidorUrl.Text = _api.BaseUrl;
        try
        {
            await Task.WhenAll(CargarPedidosYSaludAsync(false), CargarAlimentosAsync(false));
            if (!IsDisposed) _lblBarraEstado.Text = $"Conectado a {_api.BaseUrl}. Datos sincronizados correctamente.";
        }
        catch (Exception ex)
        {
            if (IsDisposed) return;
            ActualizarBadgeConexion(false, "Sin conexión");
            _lblBarraEstado.Text = $"Error de conexión con {_api.BaseUrl}: {ex.Message}";
            if (mostrarErrorModal) MessageBox.Show($"No se pudo conectar con {_api.BaseUrl}.\n\n{ex.Message}", "Error de conexión", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private async Task CargarPedidosYSaludAsync(bool mostrarErrorModal)
    {
        if (_actualizandoPedidos) return;
        _actualizandoPedidos = true;
        try
        {
            var saludTask = _api.ObtenerSaludAsync();
            var pedidosTask = _api.ObtenerPedidosAsync(_cmbFiltroEstado.SelectedItem?.ToString(), _cmbFiltroTipo.SelectedItem?.ToString(), _txtBuscarPedido.Text.Trim());
            await Task.WhenAll(saludTask, pedidosTask);
            if (IsDisposed) return;

            var salud = saludTask.Result;
            var pedidos = pedidosTask.Result;

            _lblKpiTotal.Text = salud.TotalPedidos.ToString();
            _lblKpiPendientes.Text = salud.PedidosPendientes.ToString();
            _lblKpiEnPrep.Text = salud.PedidosEnPreparacion.ToString();
            _lblKpiListos.Text = salud.PedidosListos.ToString();
            _lblKpiPlatos.Text = $"{salud.AlimentosDisponibles}/{salud.TotalAlimentos}";
            ActualizarBadgeConexion(true, "Conectado");
            _lblUltimaSync.Text = $"Sync: {DateTime.Now:HH:mm:ss}";

            var maxId = pedidos.Count > 0 ? pedidos.Max(p => p.Id) : 0;
            if (_cargaInicialCompletada && maxId > _ultimoMaxPedidoId && pedidos.FirstOrDefault(p => p.Id == maxId) is { } nuevo)
            {
                _lblBarraEstado.Text = $"¡Nuevo pedido recibido! {nuevo.NumeroTicket} de {nuevo.NombreCliente} ({nuevo.TipoCliente}).";
                SystemSounds.Asterisk.Play();
            }
            _ultimoMaxPedidoId = Math.Max(_ultimoMaxPedidoId, maxId);
            _cargaInicialCompletada = true;

            _pedidosVisibles = pedidos;
            RenderizarPedidos();
        }
        catch (Exception ex)
        {
            if (IsDisposed) return;
            ActualizarBadgeConexion(false, "Sin conexión");
            _lblBarraEstado.Text = $"Sin conexión con {_api.BaseUrl}: {ex.Message}";
            if (mostrarErrorModal) MessageBox.Show($"Error al actualizar pedidos:\n\n{ex.Message}", "Error REST", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally { _actualizandoPedidos = false; }
    }

    private void RenderizarPedidos()
    {
        var idSel = (_dgvPedidos.CurrentRow?.Tag as PedidoDto)?.Id;
        var scroll = _dgvPedidos.FirstDisplayedScrollingRowIndex;

        _actualizandoGridPedidos = true;
        try
        {
            _dgvPedidos.Rows.Clear();
            int? restaurar = null;
            foreach (var p in _pedidosVisibles)
            {
                var idx = _dgvPedidos.Rows.Add(
                    p.NumeroTicket,
                    p.FechaCreacionUtc.ToLocalTime().ToString("dd/MM HH:mm:ss"),
                    p.NombreCliente,
                    p.TipoCliente,
                    p.Identificador ?? "-",
                    string.Join(", ", p.Items.Select(x => $"{x.Cantidad}x {x.NombreAlimento}")),
                    CafeteriaFormato.Euros(p.Total),
                    CafeteriaFormato.EstadoLegible(p.Estado));
                var row = _dgvPedidos.Rows[idx];
                row.Tag = p;
                AplicarEstiloTipoCelda(row.Cells["Tipo"], p.TipoCliente);
                AplicarEstiloEstadoCelda(row.Cells["Estado"], p.Estado);
                if (idSel == p.Id) restaurar = idx;
            }
            if (restaurar.HasValue) _dgvPedidos.CurrentCell = _dgvPedidos.Rows[restaurar.Value].Cells[0];
            else if (_dgvPedidos.Rows.Count > 0) _dgvPedidos.CurrentCell = _dgvPedidos.Rows[0].Cells[0];
            if (scroll >= 0 && scroll < _dgvPedidos.Rows.Count) _dgvPedidos.FirstDisplayedScrollingRowIndex = scroll;
        }
        finally { _actualizandoGridPedidos = false; }
        ActualizarDetallePedidoSeleccionado();
    }

    private void ActualizarDetallePedidoSeleccionado()
    {
        _dgvDetalleItems.Rows.Clear();
        if (_dgvPedidos.CurrentRow?.Tag is not PedidoDto p)
        {
            _lblTicketDetalle.Text = "Sin pedido seleccionado";
            _lblEstadoDetalle.Text = "-";
            _lblEstadoDetalle.BackColor = Color.FromArgb(226, 232, 240);
            _lblEstadoDetalle.ForeColor = Color.FromArgb(51, 65, 85);
            _lblClienteDetalle.Text = "Solicitante: -";
            _lblFechaDetalle.Text = "Hora: -";
            _lblUbicacionDetalle.Text = "Ubicación: -";
            _lblTotalDetalle.Text = "Total: 0,00 €";
            _lblNotasDetalle.Text = "Notas: -";
            foreach (var b in new[] { _btnEnPreparacion, _btnListo, _btnEntregado, _btnCancelarPedido, _btnEliminarPedido }) b.Enabled = false;
            return;
        }

        _lblTicketDetalle.Text = $"Ticket {p.NumeroTicket}";
        _lblEstadoDetalle.Text = CafeteriaFormato.EstadoLegible(p.Estado);
        (_lblEstadoDetalle.BackColor, _lblEstadoDetalle.ForeColor) = ObtenerColoresEstado(p.Estado);
        _lblClienteDetalle.Text = $"Solicitante: {p.NombreCliente} ({p.TipoCliente})";
        _lblFechaDetalle.Text = p.FechaCreacionUtc.ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss");
        _lblUbicacionDetalle.Text = $"Ubicación: {(string.IsNullOrWhiteSpace(p.Identificador) ? "-" : p.Identificador)}";
        _lblTotalDetalle.Text = $"Total: {CafeteriaFormato.Euros(p.Total)}";
        _lblNotasDetalle.Text = $"Notas: {(string.IsNullOrWhiteSpace(p.Notas) ? "Ninguna" : p.Notas)}";
        foreach (var i in p.Items) _dgvDetalleItems.Rows.Add(i.NombreAlimento, i.Cantidad, CafeteriaFormato.Euros(i.PrecioUnitario), CafeteriaFormato.Euros(i.Subtotal));

        _btnEnPreparacion.Enabled = p.Estado == "Pendiente";
        _btnListo.Enabled = p.Estado is "Pendiente" or "EnPreparacion";
        _btnEntregado.Enabled = p.Estado is "Pendiente" or "EnPreparacion" or "Listo";
        _btnCancelarPedido.Enabled = p.Estado is "Pendiente" or "EnPreparacion" or "Listo";
        _btnEliminarPedido.Enabled = true;
    }

    private async Task CambiarEstadoSeleccionadoAsync(string nuevoEstado)
    {
        if (_dgvPedidos.CurrentRow?.Tag is not PedidoDto p) return;
        if (nuevoEstado == "Cancelado" && MessageBox.Show($"¿Cancelar el pedido {p.NumeroTicket} de {p.NombreCliente}? Se restaurará el stock.", "Confirmar cancelación", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        try
        {
            var act = await _api.ActualizarEstadoPedidoAsync(p.Id, nuevoEstado);
            if (IsDisposed) return;
            _lblBarraEstado.Text = $"Pedido {act.NumeroTicket} actualizado a '{CafeteriaFormato.EstadoLegible(act.Estado)}'.";
            await CargarPedidosYSaludAsync(false);
            if (nuevoEstado == "Cancelado") await CargarAlimentosAsync(false);
        }
        catch (Exception ex)
        {
            if (!IsDisposed) MessageBox.Show($"No se pudo actualizar el estado:\n\n{ex.Message}", "Error REST", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task EliminarPedidoSeleccionadoAsync()
    {
        if (_dgvPedidos.CurrentRow?.Tag is not PedidoDto p) return;
        if (MessageBox.Show($"¿Eliminar el pedido {p.NumeroTicket} del historial?", "Eliminar pedido", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        try
        {
            await _api.EliminarPedidoAsync(p.Id);
            if (IsDisposed) return;
            _lblBarraEstado.Text = $"Pedido {p.NumeroTicket} eliminado.";
            await Task.WhenAll(CargarPedidosYSaludAsync(false), CargarAlimentosAsync(false));
        }
        catch (Exception ex)
        {
            if (!IsDisposed) MessageBox.Show($"No se pudo eliminar el pedido:\n\n{ex.Message}", "Error REST", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task CargarAlimentosAsync(bool mostrarErrorModal)
    {
        if (_actualizandoAlimentos) return;
        _actualizandoAlimentos = true;
        try
        {
            _alimentos = await _api.ObtenerAlimentosAsync();
            if (!IsDisposed) RenderizarAlimentos();
        }
        catch (Exception ex)
        {
            if (!IsDisposed && mostrarErrorModal) MessageBox.Show($"Error al cargar los alimentos:\n\n{ex.Message}", "Error REST", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally { _actualizandoAlimentos = false; }
    }

    private void RenderizarAlimentos()
    {
        var idSel = (_dgvAlimentos.CurrentRow?.Tag as AlimentoDto)?.Id ?? _alimentoEditandoId;
        var scroll = _dgvAlimentos.FirstDisplayedScrollingRowIndex;

        _actualizandoGridAlimentos = true;
        try
        {
            _dgvAlimentos.Rows.Clear();
            int? restaurar = null;
            foreach (var a in _alimentos)
            {
                var idx = _dgvAlimentos.Rows.Add(a.Id, a.Nombre, a.Categoria, CafeteriaFormato.Euros(a.Precio), a.Stock, a.Disponible ? "Sí" : "No", a.Descripcion);
                var row = _dgvAlimentos.Rows[idx];
                row.Tag = a;
                if (!a.Disponible || a.Stock <= 0)
                {
                    row.DefaultCellStyle.ForeColor = Color.FromArgb(148, 163, 184);
                    row.Cells["Disponible"].Style.ForeColor = Color.FromArgb(185, 28, 28);
                }
                else
                {
                    row.Cells["Disponible"].Style.ForeColor = Color.FromArgb(21, 128, 61);
                    row.Cells["Disponible"].Style.Font = new Font(_dgvAlimentos.Font, FontStyle.Bold);
                }
                if (idSel == a.Id) restaurar = idx;
            }
            if (restaurar.HasValue) _dgvAlimentos.CurrentCell = _dgvAlimentos.Rows[restaurar.Value].Cells[0];
            if (scroll >= 0 && scroll < _dgvAlimentos.Rows.Count) _dgvAlimentos.FirstDisplayedScrollingRowIndex = scroll;
        }
        finally { _actualizandoGridAlimentos = false; }
    }

    private void CargarAlimentoEnEditor(AlimentoDto a)
    {
        _alimentoEditandoId = a.Id;
        _lblModoEditor.Text = $"Modo: Editando alimento #{a.Id}";
        _lblModoEditor.ForeColor = Color.FromArgb(180, 83, 9);
        _txtAlimentoNombre.Text = a.Nombre;
        _cmbAlimentoCategoria.Text = a.Categoria;
        _txtAlimentoDescripcion.Text = a.Descripcion;
        _numAlimentoPrecio.Value = Math.Clamp(a.Precio, _numAlimentoPrecio.Minimum, _numAlimentoPrecio.Maximum);
        _numAlimentoStock.Value = Math.Clamp(a.Stock, _numAlimentoStock.Minimum, _numAlimentoStock.Maximum);
        _chkAlimentoDisponible.Checked = a.Disponible;
        _btnGuardarAlimento.Text = "Guardar Cambios";
    }

    private void LimpiarEditorAlimento()
    {
        _alimentoEditandoId = null;
        _lblModoEditor.Text = "Modo: Creando nuevo alimento";
        _lblModoEditor.ForeColor = Color.FromArgb(37, 99, 235);
        _txtAlimentoNombre.Clear();
        _cmbAlimentoCategoria.SelectedIndex = 0;
        _txtAlimentoDescripcion.Clear();
        _numAlimentoPrecio.Value = 2.00m;
        _numAlimentoStock.Value = 20;
        _chkAlimentoDisponible.Checked = true;
        _btnGuardarAlimento.Text = "Crear Alimento";
        _dgvAlimentos.ClearSelection();
        _txtAlimentoNombre.Focus();
    }

    private async Task GuardarAlimentoAsync()
    {
        var nombre = _txtAlimentoNombre.Text.Trim();
        var categoria = _cmbAlimentoCategoria.Text.Trim();
        if (string.IsNullOrWhiteSpace(nombre)) { MessageBox.Show("El nombre es obligatorio.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning); _txtAlimentoNombre.Focus(); return; }
        if (string.IsNullOrWhiteSpace(categoria)) { MessageBox.Show("La categoría es obligatoria.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning); _cmbAlimentoCategoria.Focus(); return; }

        var req = new CrearActualizarAlimentoRequest
        {
            Nombre = nombre,
            Categoria = categoria,
            Descripcion = _txtAlimentoDescripcion.Text.Trim(),
            Precio = _numAlimentoPrecio.Value,
            Stock = (int)_numAlimentoStock.Value,
            Disponible = _chkAlimentoDisponible.Checked
        };

        try
        {
            var guardado = _alimentoEditandoId.HasValue
                ? await _api.ActualizarAlimentoAsync(_alimentoEditandoId.Value, req)
                : await _api.CrearAlimentoAsync(req);
            if (IsDisposed) return;
            _alimentoEditandoId = guardado.Id;
            _lblBarraEstado.Text = $"Alimento '{guardado.Nombre}' guardado correctamente.";
            await Task.WhenAll(CargarAlimentosAsync(false), CargarPedidosYSaludAsync(false));
            CargarAlimentoEnEditor(guardado);
        }
        catch (Exception ex)
        {
            if (!IsDisposed) MessageBox.Show($"No se pudo guardar el alimento:\n\n{ex.Message}", "Error REST", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task AlternarDisponibilidadAlimentoAsync()
    {
        if (_dgvAlimentos.CurrentRow?.Tag is not AlimentoDto a) { MessageBox.Show("Seleccione un alimento de la tabla.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
        try
        {
            var act = await _api.ActualizarDisponibilidadAlimentoAsync(a.Id, !a.Disponible);
            if (IsDisposed) return;
            _lblBarraEstado.Text = $"'{act.Nombre}' ahora está {(act.Disponible ? "disponible" : "no disponible")}.";
            await Task.WhenAll(CargarAlimentosAsync(false), CargarPedidosYSaludAsync(false));
            CargarAlimentoEnEditor(act);
        }
        catch (Exception ex)
        {
            if (!IsDisposed) MessageBox.Show($"No se pudo cambiar la disponibilidad:\n\n{ex.Message}", "Error REST", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task EliminarAlimentoSeleccionadoAsync()
    {
        if (_dgvAlimentos.CurrentRow?.Tag is not AlimentoDto a) { MessageBox.Show("Seleccione un alimento de la tabla.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
        if (MessageBox.Show($"¿Eliminar '{a.Nombre}' de la carta?", "Confirmar eliminación", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        try
        {
            await _api.EliminarAlimentoAsync(a.Id);
            if (IsDisposed) return;
            _lblBarraEstado.Text = $"Alimento '{a.Nombre}' eliminado.";
            LimpiarEditorAlimento();
            await Task.WhenAll(CargarAlimentosAsync(false), CargarPedidosYSaludAsync(false));
        }
        catch (Exception ex)
        {
            if (!IsDisposed) MessageBox.Show($"No se pudo eliminar el alimento:\n\n{ex.Message}", "Error REST", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ActualizarBadgeConexion(bool ok, string texto)
    {
        _lblEstadoConexion.Text = texto;
        _lblEstadoConexion.BackColor = ok ? Color.FromArgb(22, 163, 74) : Color.FromArgb(220, 38, 38);
    }

    private static Label CrearTarjetaKpi(TableLayoutPanel parent, int col, string titulo, Color colorValor)
    {
        var tarjeta = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Margin = new Padding(4, 0, 4, 0), Padding = new Padding(10, 4, 10, 4) };
        var lblVal = new Label { Text = "0", ForeColor = colorValor, Font = new Font("Segoe UI", 14f, FontStyle.Bold), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        tarjeta.Controls.Add(lblVal);
        tarjeta.Controls.Add(new Label { Text = titulo, ForeColor = Color.FromArgb(100, 116, 139), Font = new Font("Segoe UI", 7.5f, FontStyle.Bold), Dock = DockStyle.Top, Height = 16 });
        parent.Controls.Add(tarjeta, col, 0);
        return lblVal;
    }

    private static void AplicarEstiloTipoCelda(DataGridViewCell cell, string tipo)
    {
        cell.Style.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
        (cell.Style.BackColor, cell.Style.ForeColor) = tipo == "Profesor"
            ? (Color.FromArgb(232, 234, 246), Color.FromArgb(40, 53, 147))
            : (Color.FromArgb(224, 242, 241), Color.FromArgb(0, 77, 64));
    }

    private static void AplicarEstiloEstadoCelda(DataGridViewCell cell, string estado)
    {
        cell.Style.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
        (cell.Style.BackColor, cell.Style.ForeColor) = ObtenerColoresEstado(estado);
    }

    private static (Color Fondo, Color Texto) ObtenerColoresEstado(string estado) => estado switch
    {
        "Pendiente" => (Color.FromArgb(254, 243, 199), Color.FromArgb(146, 64, 14)),
        "EnPreparacion" => (Color.FromArgb(219, 234, 254), Color.FromArgb(30, 64, 175)),
        "Listo" => (Color.FromArgb(220, 252, 231), Color.FromArgb(22, 101, 52)),
        "Entregado" => (Color.FromArgb(226, 232, 240), Color.FromArgb(51, 65, 85)),
        "Cancelado" => (Color.FromArgb(254, 226, 226), Color.FromArgb(153, 27, 27)),
        _ => (Color.White, Color.Black)
    };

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
