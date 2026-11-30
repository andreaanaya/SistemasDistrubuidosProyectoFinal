using System.Drawing.Drawing2D;

namespace Cliente.UI;

public static class TemaAtlantico
{
    public static readonly Color AzulMarino = Color.FromArgb(12, 45, 87);
    public static readonly Color AzulAtlantico = Color.FromArgb(24, 90, 157);
    public static readonly Color AzulClaro = Color.FromArgb(219, 234, 254);
    public static readonly Color FondoTop = Color.FromArgb(232, 242, 252);
    public static readonly Color FondoBottom = Color.FromArgb(210, 228, 247);
    public static readonly Color TarjetaFondo = Color.FromArgb(246, 250, 255);
    public static readonly Color BordeSuave = Color.FromArgb(186, 211, 238);
    public static readonly Color TextoOscuro = Color.FromArgb(15, 39, 68);

    public static void AplicarFondoDegradado(Control control)
    {
        control.Paint += (_, e) =>
        {
            if (control.ClientRectangle.Width <= 0 || control.ClientRectangle.Height <= 0) return;
            using var brush = new LinearGradientBrush(control.ClientRectangle, FondoTop, FondoBottom, LinearGradientMode.Vertical);
            e.Graphics.FillRectangle(brush, control.ClientRectangle);
        };
        control.Resize += (_, _) => control.Invalidate();
    }

    public static Panel CrearHeaderDegradado(int height = 82)
    {
        var header = new Panel { Dock = DockStyle.Top, Height = height, Padding = new Padding(20, 12, 20, 12) };
        header.Paint += (_, e) =>
        {
            if (header.ClientRectangle.Width <= 0 || header.ClientRectangle.Height <= 0) return;
            using var brush = new LinearGradientBrush(header.ClientRectangle, AzulMarino, AzulAtlantico, LinearGradientMode.Horizontal);
            e.Graphics.FillRectangle(brush, header.ClientRectangle);
            using var pen = new Pen(Color.FromArgb(100, 170, 235), 2);
            e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
        };
        return header;
    }

    public static Panel CrearLogoAtlantico()
    {
        var panel = new Panel { Dock = DockStyle.Left, Width = 148, BackColor = Color.Transparent };
        panel.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

            var pill = new Rectangle(2, 6, 138, 46);
            using var pillBg = new SolidBrush(Color.FromArgb(235, 245, 255));
            using var pillPen = new Pen(Color.FromArgb(96, 165, 250), 2f);
            using var path = RedondearRect(pill, 10);
            e.Graphics.FillPath(pillBg, path);
            e.Graphics.DrawPath(pillPen, path);

            using var fMarca = new Font("Segoe UI", 11.5f, FontStyle.Bold);
            using var fSub = new Font("Segoe UI", 7.5f, FontStyle.Bold);
            var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

            e.Graphics.DrawString("ATLÁNTICO", fMarca, new SolidBrush(AzulAtlantico), new RectangleF(2, 9, 138, 24), sf);
            e.Graphics.DrawString("100CIA café", fSub, new SolidBrush(AzulMarino), new RectangleF(2, 31, 138, 16), sf);
        };
        return panel;
    }

    public static Button CrearBoton(string texto, Color colorBase, int width, int height, EventHandler? onClick = null)
    {
        var btn = new Button
        {
            Text = texto,
            Width = width,
            Height = height,
            FlatStyle = FlatStyle.Flat,
            BackColor = colorBase,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btn.FlatAppearance.BorderSize = 0;
        btn.FlatAppearance.MouseOverBackColor = ControlPaint.Light(colorBase, 0.12f);
        btn.FlatAppearance.MouseDownBackColor = ControlPaint.Dark(colorBase, 0.1f);
        if (onClick is not null) btn.Click += onClick;
        return btn;
    }

    public static void EstilizarGrid(DataGridView dgv)
    {
        dgv.BackgroundColor = TarjetaFondo;
        dgv.BorderStyle = BorderStyle.None;
        dgv.GridColor = BordeSuave;
        dgv.ColumnHeadersHeight = 38;
        dgv.RowTemplate.Height = 34;
        dgv.ColumnHeadersDefaultCellStyle.BackColor = AzulAtlantico;
        dgv.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
        dgv.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        dgv.DefaultCellStyle.BackColor = TarjetaFondo;
        dgv.DefaultCellStyle.ForeColor = TextoOscuro;
        dgv.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(236, 244, 253);
        dgv.DefaultCellStyle.SelectionBackColor = Color.FromArgb(191, 219, 254);
        dgv.DefaultCellStyle.SelectionForeColor = AzulMarino;
    }

    private static GraphicsPath RedondearRect(Rectangle r, int radius)
    {
        var d = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
