using System.Media;
using Compartido;

namespace Pedidos;

public sealed class PedidosFrm : Form
{
    private readonly CafeteriaApiClient _api;
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 2000 };
    private List<Pedido> _pedidos = [];
    private int _ultimoMaxId;
    private bool _inicioOk, _actualizandoGrid;

    private readonly TextBox _txtUrl = new();
    private readonly Label _lblConexion = new() { Text = "Sin conectar", BackColor = Color.FromArgb(60, 95, 138) }, _lblBarraEstado = new() { Dock = DockStyle.Fill, Text = "Esperando conexión con 100CIA café..." };
    private readonly Label _lblTicket = new() { Text = "Sin pedido seleccionado", Font = new("Arial", 12.5f, FontStyle.Bold), ForeColor = TemaAtlantico.AzulMarino, Dock = DockStyle.Left, Width = 200 };
    private readonly Label _lblEstadoBadge = new() { Text = "-", BackColor = Color.FromArgb(226, 232, 240), Font = TemaAtlantico.FuenteUiBold, Dock = DockStyle.Right, Width = 145, TextAlign = ContentAlignment.MiddleCenter };
    private readonly Label _lblCliente = new() { Text = "Solicitante: -", Font = TemaAtlantico.FuenteDescripcion, Dock = DockStyle.Top, Height = 24 };
    private readonly Label _lblNotas = new() { Text = "Notas: -", Font = TemaAtlantico.FuenteNota, ForeColor = TemaAtlantico.TextoSecundario, Dock = DockStyle.Top, Height = 36 };
    private readonly Label _lblTotal = new() { Text = "Total: 0,00 €", Font = new("Arial", 12f, FontStyle.Bold), ForeColor = TemaAtlantico.AzulMarino, Dock = DockStyle.Top, Height = 28 };
    private readonly ComboBox _cmbEstado = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 140 }, _cmbTipo = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 110 };
    private readonly CheckBox _chkAuto = new() { Text = "Auto-actualizar (2s)", Checked = true, AutoSize = true };
    private readonly Button _btnConectar = TemaAtlantico.CrearBoton("Conectar", TemaAtlantico.AzulLogo, 88, 28);
    private readonly Button _btnPrep = TemaAtlantico.CrearBoton("1. En Preparación", TemaAtlantico.AzulAtlantico, 175, 34);
    private readonly Button _btnListo = TemaAtlantico.CrearBoton("2. Listo para Recoger", Color.FromArgb(28, 125, 76), 175, 34);
    private readonly Button _btnEntregado = TemaAtlantico.CrearBoton("3. Entregado", Color.FromArgb(25, 95, 110), 175, 34);
    private readonly Button _btnCancelar = TemaAtlantico.CrearBoton("Cancelar Pedido", Color.FromArgb(185, 56, 56), 175, 34);
    private readonly Button _btnEliminar = TemaAtlantico.CrearBoton("Eliminar del Historial", Color.FromArgb(100, 116, 139), 360, 30);
    private readonly DataGridView _dgvPedidos = TemaAtlantico.CrearGrid(), _dgvItems = TemaAtlantico.CrearGrid();

    public PedidosFrm()
    {
        AutoScaleMode = AutoScaleMode.Font;
        var urlInicial = Environment.GetEnvironmentVariable("CAFETERIA_API_URL") ?? "http://localhost:5050";
        _api = new CafeteriaApiClient(urlInicial); _txtUrl.Text = urlInicial;
        Text = "100CIA café · ATLÁNTICO — Panel de Cocina"; MinimumSize = new(1020, 640); Size = new(1220, 720);
        StartPosition = FormStartPosition.CenterScreen; Font = TemaAtlantico.FuenteUi; BackColor = TemaAtlantico.FondoTop;
        ConstruirUi();
        ConfigurarEventos();
    }

    private void ConstruirUi()
    {
        var header = TemaAtlantico.CrearHeader("Panel de Cocina · Recepción y Estado de Pedidos REST", _txtUrl, _btnConectar, _lblConexion);
        var footer = new Panel { Dock = DockStyle.Bottom, Height = 28, BackColor = TemaAtlantico.FondoBottom, Padding = new(12, 4, 12, 4) };
        _lblBarraEstado.ForeColor = TemaAtlantico.AzulMarino; footer.Controls.Add(_lblBarraEstado);

        var cuerpo = new Panel { Dock = DockStyle.Fill, Padding = new(12) };
        TemaAtlantico.AplicarFondoCarta(cuerpo);
        var filtros = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 40, BackColor = Color.Transparent, WrapContents = false };
        _cmbEstado.Items.AddRange(["Todos", "Activos", "Pendiente", "EnPreparacion", "Listo", "Entregado", "Cancelado"]); _cmbEstado.SelectedIndex = 0;
        _cmbTipo.Items.AddRange(["Todos", "Alumno", "Profesor"]); _cmbTipo.SelectedIndex = 0;
        _chkAuto.Margin = new(10, 6, 10, 0);
        filtros.Controls.AddRange([
            TemaAtlantico.Lbl("Estado:", TemaAtlantico.FuenteUiBold, TemaAtlantico.AzulMarino), _cmbEstado,
            TemaAtlantico.Lbl("Tipo:", TemaAtlantico.FuenteUiBold, TemaAtlantico.AzulMarino, new(10, 6, 4, 0)), _cmbTipo,
            _chkAuto, TemaAtlantico.CrearBoton("Actualizar", TemaAtlantico.AzulLogo, 96, 28, async (_, _) => await CargarPedidosAsync(true))
        ]);

        TemaAtlantico.AgregarColumna(_dgvPedidos, "Ticket", "Ticket", 12); TemaAtlantico.AgregarColumna(_dgvPedidos, "Hora", "Hora", 10);
        TemaAtlantico.AgregarColumna(_dgvPedidos, "Cliente", "Solicitante", 15); TemaAtlantico.AgregarColumna(_dgvPedidos, "Tipo", "Tipo", 9, DataGridViewContentAlignment.MiddleCenter);
        TemaAtlantico.AgregarColumna(_dgvPedidos, "Ubicacion", "Ubicación", 13); TemaAtlantico.AgregarColumna(_dgvPedidos, "Resumen", "Artículos", 19);
        TemaAtlantico.AgregarColumna(_dgvPedidos, "Total", "Total", 10, DataGridViewContentAlignment.MiddleRight); TemaAtlantico.AgregarColumna(_dgvPedidos, "Estado", "Estado", 12, DataGridViewContentAlignment.MiddleCenter);

        var panelDer = new Panel { Dock = DockStyle.Right, Width = 395, BackColor = TemaAtlantico.TarjetaFondo, Padding = new(12), BorderStyle = BorderStyle.FixedSingle };
        var cabTicket = new Panel { Dock = DockStyle.Top, Height = 32, Padding = new(0, 2, 0, 4) };
        cabTicket.Controls.AddRange([_lblTicket, _lblEstadoBadge]);
        TemaAtlantico.AgregarColumna(_dgvItems, "Alimento", "Plato", 50); TemaAtlantico.AgregarColumna(_dgvItems, "Cantidad", "Ud.", 14, DataGridViewContentAlignment.MiddleCenter);
        TemaAtlantico.AgregarColumna(_dgvItems, "Precio", "P.U.", 18, DataGridViewContentAlignment.MiddleRight); TemaAtlantico.AgregarColumna(_dgvItems, "Subtotal", "Subt.", 18, DataGridViewContentAlignment.MiddleRight);

        var acciones = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 120, ColumnCount = 2, RowCount = 3, Padding = new(0, 8, 0, 0) };
        acciones.ColumnStyles.Add(new(SizeType.Percent, 50)); acciones.ColumnStyles.Add(new(SizeType.Percent, 50));
        foreach (var b in new[] { _btnPrep, _btnListo, _btnEntregado, _btnCancelar, _btnEliminar }) { b.Dock = DockStyle.Fill; b.Margin = new(3); b.Enabled = false; }
        acciones.Controls.Add(_btnPrep, 0, 0); acciones.Controls.Add(_btnListo, 1, 0);
        acciones.Controls.Add(_btnEntregado, 0, 1); acciones.Controls.Add(_btnCancelar, 1, 1);
        acciones.Controls.Add(_btnEliminar, 0, 2); acciones.SetColumnSpan(_btnEliminar, 2);

        panelDer.Controls.AddRange([_dgvItems, acciones, _lblTotal, _lblNotas, _lblCliente, cabTicket, new Label { Text = "Detalle del Pedido", Font = TemaAtlantico.FuenteCategoria, ForeColor = TemaAtlantico.AzulAtlantico, Dock = DockStyle.Top, Height = 36 }]);
        var espacio = new Panel { Dock = DockStyle.Fill, Padding = new(0, 0, 10, 0) }; espacio.Controls.Add(_dgvPedidos);
        cuerpo.Controls.AddRange([espacio, panelDer, filtros]);
        Controls.AddRange([cuerpo, footer, header]);
    }

    private void ConfigurarEventos()
    {
        Load += async (_, _) => { await ConectarAsync(false); _timer.Start(); };
        FormClosed += (_, _) => { _timer.Dispose(); _api.Dispose(); };
        _timer.Tick += async (_, _) => { if (_chkAuto.Checked) await CargarPedidosAsync(false); };
        _btnConectar.Click += async (_, _) => await ConectarAsync(true);
        _txtUrl.KeyDown += async (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await ConectarAsync(true); } };
        _cmbEstado.SelectedIndexChanged += async (_, _) => await CargarPedidosAsync(false);
        _cmbTipo.SelectedIndexChanged += async (_, _) => await CargarPedidosAsync(false);
        _dgvPedidos.SelectionChanged += (_, _) => { if (!_actualizandoGrid) MostrarDetalle(); };
        _btnPrep.Click += async (_, _) => await CambiarEstadoAsync(EstadoPedido.EnPreparacion);
        _btnListo.Click += async (_, _) => await CambiarEstadoAsync(EstadoPedido.Listo);
        _btnEntregado.Click += async (_, _) => await CambiarEstadoAsync(EstadoPedido.Entregado);
        _btnCancelar.Click += async (_, _) => await CambiarEstadoAsync(EstadoPedido.Cancelado);
        _btnEliminar.Click += async (_, _) => await EliminarPedidoAsync();
    }

    private async Task ConectarAsync(bool modal) { _api.EstablecerBaseUrl(_txtUrl.Text); _txtUrl.Text = _api.BaseUrl; await CargarPedidosAsync(modal); }

    private async Task CargarPedidosAsync(bool modal)
    {
        try
        {
            var saludTask = _api.ObtenerSaludAsync();
            var pedidosTask = _api.ObtenerPedidosAsync(_cmbEstado.SelectedItem?.ToString(), _cmbTipo.SelectedItem?.ToString());
            var salud = await saludTask; var lista = await pedidosTask;
            if (IsDisposed) return;

            var maxId = lista.Count > 0 ? lista.Max(p => p.Id) : 0;
            if (_inicioOk && maxId > _ultimoMaxId) SystemSounds.Asterisk.Play();
            _ultimoMaxId = Math.Max(_ultimoMaxId, maxId); _inicioOk = true;
            _pedidos = lista; RenderizarPedidos();
            SetConexion(true, $"Conectado ({salud.PedidosPendientes})");
            _lblBarraEstado.Text = $"Conectado a {_api.BaseUrl} · Pendientes: {salud.PedidosPendientes} | En preparación: {salud.PedidosEnPreparacion} | Listos: {salud.PedidosListos} · Sync {DateTime.Now:HH:mm:ss}";
        }
        catch (Exception ex) { if (!IsDisposed) { SetConexion(false, "Sin conexión"); _lblBarraEstado.Text = $"Sin conexión: {ex.Message}"; if (modal) MessageBox.Show(ex.Message, "Error REST", MessageBoxButtons.OK, MessageBoxIcon.Error); } }
    }

    private void RenderizarPedidos()
    {
        var selId = (_dgvPedidos.CurrentRow?.Tag as Pedido)?.Id;
        _actualizandoGrid = true;
        try
        {
            _dgvPedidos.Rows.Clear();
            foreach (var p in _pedidos)
            {
                var row = _dgvPedidos.Rows[_dgvPedidos.Rows.Add(p.NumeroTicket, p.FechaCreacionUtc.ToLocalTime().ToString("HH:mm:ss"), p.NombreCliente, p.TipoCliente, p.Identificador ?? "-", string.Join(", ", p.Items.Select(x => $"{x.Cantidad}x {x.NombreAlimento}")), CafeteriaFormato.Euros(p.Total), EstadoPedido.Legible(p.Estado))];
                row.Tag = p;
                (row.Cells["Estado"].Style.BackColor, row.Cells["Estado"].Style.ForeColor) = TemaAtlantico.ColoresEstado(p.Estado);
                row.Cells["Estado"].Style.Font = TemaAtlantico.FuenteUiBold;
                if (selId == p.Id) _dgvPedidos.CurrentCell = row.Cells[0];
            }
            if (_dgvPedidos.CurrentRow is null && _dgvPedidos.Rows.Count > 0) _dgvPedidos.CurrentCell = _dgvPedidos.Rows[0].Cells[0];
        }
        finally { _actualizandoGrid = false; }
        MostrarDetalle();
    }

    private void MostrarDetalle()
    {
        _dgvItems.Rows.Clear();
        if (_dgvPedidos.CurrentRow?.Tag is not Pedido p)
        {
            _lblTicket.Text = "Sin pedido seleccionado"; _lblEstadoBadge.Text = "-"; _lblEstadoBadge.BackColor = Color.FromArgb(226, 232, 240);
            _lblCliente.Text = "Solicitante: -"; _lblNotas.Text = "Notas: -"; _lblTotal.Text = "Total: 0,00 €";
            foreach (var b in new[] { _btnPrep, _btnListo, _btnEntregado, _btnCancelar, _btnEliminar }) b.Enabled = false;
            return;
        }
        _lblTicket.Text = $"Ticket {p.NumeroTicket}"; _lblEstadoBadge.Text = EstadoPedido.Legible(p.Estado);
        (_lblEstadoBadge.BackColor, _lblEstadoBadge.ForeColor) = TemaAtlantico.ColoresEstado(p.Estado);
        _lblCliente.Text = $"{p.NombreCliente} ({p.TipoCliente}) · {p.Identificador ?? "Sin ubicación"}";
        _lblNotas.Text = $"Notas: {(string.IsNullOrWhiteSpace(p.Notas) ? "Ninguna" : p.Notas)}";
        _lblTotal.Text = $"Total: {CafeteriaFormato.Euros(p.Total)}";
        foreach (var i in p.Items) _dgvItems.Rows.Add(i.NombreAlimento, i.Cantidad, CafeteriaFormato.Euros(i.PrecioUnitario), CafeteriaFormato.Euros(i.Subtotal));
        _btnPrep.Enabled = p.Estado == EstadoPedido.Pendiente;
        _btnListo.Enabled = p.Estado is EstadoPedido.Pendiente or EstadoPedido.EnPreparacion;
        _btnEntregado.Enabled = EstadoPedido.EsActivo(p.Estado); _btnCancelar.Enabled = EstadoPedido.EsActivo(p.Estado); _btnEliminar.Enabled = true;
    }

    private async Task CambiarEstadoAsync(string estado)
    {
        if (_dgvPedidos.CurrentRow?.Tag is not Pedido p) return;
        if (estado == EstadoPedido.Cancelado && MessageBox.Show($"¿Cancelar {p.NumeroTicket}? Se restaurará el stock.", "Confirmar", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        try { await _api.ActualizarEstadoPedidoAsync(p.Id, estado); await CargarPedidosAsync(false); }
        catch (Exception ex) { if (!IsDisposed) MessageBox.Show(ex.Message, "Error REST", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private async Task EliminarPedidoAsync()
    {
        if (_dgvPedidos.CurrentRow?.Tag is not Pedido p || MessageBox.Show($"¿Eliminar {p.NumeroTicket} del historial?", "Confirmar", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        try { await _api.EliminarPedidoAsync(p.Id); await CargarPedidosAsync(false); }
        catch (Exception ex) { if (!IsDisposed) MessageBox.Show(ex.Message, "Error REST", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private void SetConexion(bool ok, string texto) { _lblConexion.Text = texto; _lblConexion.BackColor = ok ? Color.FromArgb(28, 125, 76) : Color.FromArgb(185, 56, 56); }
}
