using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace Compartido;

public static class TemaAtlantico
{
    public static readonly Color AzulMarino = Color.FromArgb(13, 44, 84);
    public static readonly Color AzulAtlantico = Color.FromArgb(22, 70, 130);
    public static readonly Color AzulLogo = Color.FromArgb(46, 94, 153);
    public static readonly Color FondoTop = Color.FromArgb(220, 232, 242);
    public static readonly Color FondoBottom = Color.FromArgb(200, 216, 230);
    public static readonly Color TarjetaFondo = Color.FromArgb(238, 245, 251);
    public static readonly Color BordeSuave = Color.FromArgb(176, 200, 222);
    public static readonly Color TextoOscuro = Color.FromArgb(24, 28, 34);
    public static readonly Color TextoSecundario = Color.FromArgb(52, 64, 78);

    public static readonly Font FuenteCategoria = new("Segoe Print", 14.5f, FontStyle.Bold);
    public static readonly Font FuentePlato = new("Arial", 9.5f, FontStyle.Bold);
    public static readonly Font FuenteDescripcion = new("Georgia", 9f);
    public static readonly Font FuenteNota = new("Georgia", 8.8f, FontStyle.Italic);
    public static readonly Font FuenteUi = new("Segoe UI", 9.5f);
    public static readonly Font FuenteUiBold = new("Segoe UI", 9.5f, FontStyle.Bold);

    public static void AplicarFondoCarta(Control c)
    {
        c.Paint += (_, e) =>
        {
            if (c.ClientRectangle.Width <= 0 || c.ClientRectangle.Height <= 0) return;
            using var b = new LinearGradientBrush(c.ClientRectangle, FondoTop, FondoBottom, LinearGradientMode.Vertical);
            e.Graphics.FillRectangle(b, c.ClientRectangle);
        };
        c.Resize += (_, _) => c.Invalidate();
    }

    public static Panel CrearHeader(string subtitulo, TextBox txtUrl, Button btnConectar, Label lblEstado)
    {
        var header = new Panel { Dock = DockStyle.Top, Height = 74, Padding = new Padding(14, 10, 14, 10) };
        header.Paint += (_, e) =>
        {
            if (header.ClientRectangle.Width <= 0 || header.ClientRectangle.Height <= 0) return;
            using var bg = new LinearGradientBrush(header.ClientRectangle, AzulMarino, AzulAtlantico, LinearGradientMode.Horizontal);
            e.Graphics.FillRectangle(bg, header.ClientRectangle);
            using var pen = new Pen(Color.FromArgb(120, 175, 225), 2);
            e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
        };

        var logo = CrearLogo100Cia();
        var titulos = new Panel { Dock = DockStyle.Left, Width = 380, BackColor = Color.Transparent, Padding = new Padding(10, 2, 0, 0) };
        titulos.Controls.Add(new Label { Text = "100CIA café · ATLÁNTICO", ForeColor = Color.White, Font = new("Segoe Print", 13.5f, FontStyle.Bold), AutoSize = true, Location = new(6, 2) });
        titulos.Controls.Add(new Label { Text = subtitulo, ForeColor = Color.FromArgb(204, 224, 245), Font = FuenteNota, AutoSize = true, Location = new(8, 34) });

        var conn = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, WrapContents = false, BackColor = Color.Transparent, Padding = new Padding(0, 12, 0, 0) };
        txtUrl.Width = 175; txtUrl.Margin = new(0, 4, 6, 0);
        btnConectar.Margin = new(0, 2, 8, 0);
        lblEstado.Size = new(140, 28); lblEstado.ForeColor = Color.White; lblEstado.Font = FuenteUiBold;
        lblEstado.TextAlign = ContentAlignment.MiddleCenter; lblEstado.Margin = new(0, 3, 0, 0);
        conn.Controls.AddRange([Lbl("Servidor:", FuenteUi, Color.FromArgb(215, 232, 248), new(0, 7, 6, 0)), txtUrl, btnConectar, lblEstado]);
        header.Controls.AddRange([conn, titulos, logo]);
        return header;
    }

    private static Panel CrearLogo100Cia()
    {
        var panel = new Panel { Dock = DockStyle.Left, Width = 162, BackColor = Color.Transparent };
        panel.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };
            using var bLogo = new SolidBrush(AzulLogo); using var pBorde = new Pen(Color.FromArgb(215, 232, 248), 1.5f);
            using var f100 = new Font("Arial Black", 9.5f, FontStyle.Bold); using var fCia = new Font("Arial Black", 10.5f, FontStyle.Bold);
            using var fCafe = new Font("Arial", 8.5f, FontStyle.Bold); using var fAtl = new Font("Cambria", 8f, FontStyle.Bold);
            using var bPill = new SolidBrush(FondoTop); using var pPill = new Pen(AzulLogo, 1.5f); using var bAtl = new SolidBrush(AzulAtlantico);
            var caja = new Rectangle(4, 4, 52, 48);
            e.Graphics.FillRectangle(bLogo, caja); e.Graphics.DrawRectangle(pBorde, caja);
            e.Graphics.DrawString("100", f100, Brushes.White, new RectangleF(4, 5, 52, 16), sf);
            e.Graphics.DrawString("CIA", fCia, Brushes.White, new RectangleF(4, 19, 52, 17), sf);
            e.Graphics.DrawString("café", fCafe, Brushes.White, new RectangleF(4, 35, 52, 14), sf);
            var pill = new Rectangle(62, 12, 94, 30);
            e.Graphics.FillRectangle(bPill, pill); e.Graphics.DrawRectangle(pPill, pill);
            e.Graphics.DrawString("ATLÁNTICO", fAtl, bAtl, pill, sf);
        };
        return panel;
    }

    public static Label Lbl(string text, Font? f = null, Color? color = null, Padding? margin = null) =>
        new() { Text = text, Font = f ?? FuenteUi, ForeColor = color ?? TextoOscuro, AutoSize = true, Margin = margin ?? new(0, 6, 6, 0) };

    public static Button CrearBoton(string texto, Color color, int w, int h, EventHandler? onClick = null)
    {
        var btn = new Button { Text = texto, Size = new(w, h), FlatStyle = FlatStyle.Flat, BackColor = color, ForeColor = Color.White, Font = FuenteUiBold, Cursor = Cursors.Hand };
        btn.FlatAppearance.BorderSize = 0;
        if (onClick is not null) btn.Click += onClick;
        return btn;
    }

    public static DataGridView CrearGrid()
    {
        var dgv = new DataGridView
        {
            Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false, MultiSelect = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor = TarjetaFondo, BorderStyle = BorderStyle.FixedSingle, GridColor = BordeSuave,
            EnableHeadersVisualStyles = false, ColumnHeadersHeight = 32, RowTemplate = { Height = 28 }, Font = FuenteUi
        };
        dgv.ColumnHeadersDefaultCellStyle.BackColor = AzulAtlantico;
        dgv.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
        dgv.ColumnHeadersDefaultCellStyle.Font = FuenteUiBold;
        dgv.DefaultCellStyle.BackColor = TarjetaFondo;
        dgv.DefaultCellStyle.ForeColor = TextoOscuro;
        dgv.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(228, 238, 248);
        dgv.DefaultCellStyle.SelectionBackColor = Color.FromArgb(182, 208, 234);
        dgv.DefaultCellStyle.SelectionForeColor = AzulMarino;
        return dgv;
    }

    public static void AgregarColumna(DataGridView g, string nombre, string titulo, float peso, DataGridViewContentAlignment align = DataGridViewContentAlignment.MiddleLeft) =>
        g.Columns.Add(new DataGridViewTextBoxColumn { Name = nombre, HeaderText = titulo, FillWeight = peso, DefaultCellStyle = new() { Alignment = align } });

    public static (Color Fondo, Color Texto) ColoresEstado(string estado) => estado switch
    {
        EstadoPedido.Pendiente => (Color.FromArgb(254, 243, 199), Color.FromArgb(146, 64, 14)),
        EstadoPedido.EnPreparacion => (Color.FromArgb(219, 234, 254), AzulAtlantico),
        EstadoPedido.Listo => (Color.FromArgb(215, 244, 224), Color.FromArgb(22, 101, 52)),
        EstadoPedido.Entregado => (Color.FromArgb(226, 232, 240), Color.FromArgb(51, 65, 85)),
        EstadoPedido.Cancelado => (Color.FromArgb(254, 226, 226), Color.FromArgb(153, 27, 27)),
        _ => (Color.White, TextoOscuro)
    };
}
