using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Reflection;
using System.Windows.Forms;

namespace AuditorStellar.Forms;

/// <summary>
/// Recursos gráficos corporativos tomados directamente de TICKETS-CASAPRO
/// (wwwroot/Logo.ico y wwwroot/Logo.png), incrustados en el ensamblado.
/// </summary>
internal static class CasaproRecursos
{
    private static readonly Assembly Ensamblado = typeof(CasaproRecursos).Assembly;

    public static Image LogoPng { get; } = CargarImagen("AuditorStellar.Assets.Logo.png");

    public static Icon LogoIco
    {
        get
        {
            using var stream = Ensamblado.GetManifestResourceStream("AuditorStellar.Assets.Logo.ico")
                ?? throw new InvalidOperationException("No se encontró el recurso Logo.ico.");
            return new Icon(stream);
        }
    }

    private static Image CargarImagen(string nombre)
    {
        using var stream = Ensamblado.GetManifestResourceStream(nombre)
            ?? throw new InvalidOperationException($"No se encontró el recurso {nombre}.");
        var memoria = new MemoryStream();
        stream.CopyTo(memoria);
        memoria.Position = 0;
        return Image.FromStream(memoria, useEmbeddedColorManagement: false, validateImageData: false);
    }
}

/// <summary>
/// Fondo CASAPRO basado en wwwroot/app.css (.app-background y ::before) y
/// wwwroot/pos-theme.css: degradado ámbar/azul suave con marcas de agua dispersas del Logo.png.
/// Se cachea por tamaño para que el redimensionado sea instantáneo.
/// </summary>
internal static class FondoCasapro
{
    private static readonly (float X, float Y, int Tamano)[] Posiciones =
    [
        (0.05f, 0.08f, 90),  (0.88f, 0.12f, 110), (0.22f, 0.35f, 80),  (0.78f, 0.38f, 120),
        (0.12f, 0.62f, 130), (0.85f, 0.65f, 75),  (0.32f, 0.88f, 105), (0.68f, 0.92f, 95),
        (0.03f, 0.38f, 70),  (0.95f, 0.42f, 115), (0.48f, 0.10f, 85),  (0.52f, 0.85f, 100),
        (0.18f, 0.15f, 125), (0.82f, 0.82f, 65),  (0.40f, 0.55f, 140), (0.60f, 0.25f, 75)
    ];

    private static Bitmap? _cache;
    private static Size _cacheTamano;

    public static void Dibujar(Graphics graficos, Rectangle area)
    {
        if (area.Width <= 0 || area.Height <= 0)
            return;

        if (_cache is null || _cacheTamano != area.Size)
        {
            _cache?.Dispose();
            _cacheTamano = area.Size;
            _cache = CrearFondo(area.Size);
        }

        graficos.DrawImageUnscaled(_cache, area.Location);
    }

    private static Bitmap CrearFondo(Size tamano)
    {
        var ancho = Math.Max(1, tamano.Width);
        var alto = Math.Max(1, tamano.Height);
        var mapa = new Bitmap(ancho, alto);

        using var g = Graphics.FromImage(mapa);
        using (var degradado = new LinearGradientBrush(
            new Rectangle(0, 0, ancho, alto),
            Color.FromArgb(0xFF, 0xF7, 0xE6),   // #ffc30045 diluido sobre blanco
            Color.FromArgb(0xD9, 0xE6, 0xFB),   // #0046ff59 diluido sobre blanco
            64f))
        {
            g.FillRectangle(degradado, 0, 0, ancho, alto);
        }

        // Destello ámbar corporativo (#e1ac39) en la esquina superior derecha.
        using var halo = new GraphicsPath();
        halo.AddEllipse(ancho * 0.55f, -alto * 0.25f, ancho * 0.65f, alto * 0.75f);
        using (var brillo = new PathGradientBrush(halo))
        {
            brillo.CenterColor = Color.FromArgb(45, 225, 172, 57);
            brillo.SurroundColors = [Color.FromArgb(0, 225, 172, 57)];
            g.FillRectangle(brillo, 0, 0, ancho, alto);
        }

        // Marcas de agua del Logo.png con opacidad muy baja (equivalente a opacity: 0.6 + mix-blend-mode: screen).
        using var atributos = new ImageAttributes();
        var matriz = new ColorMatrix { Matrix33 = 0.12f };
        atributos.SetColorMatrix(matriz, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);

        var logo = CasaproRecursos.LogoPng;
        foreach (var (x, y, tamanoLogo) in Posiciones)
        {
            var px = (int)(ancho * x) - tamanoLogo / 2;
            var py = (int)(alto * y) - tamanoLogo / 2;
            g.DrawImage(
                logo,
                new Rectangle(px, py, tamanoLogo, tamanoLogo),
                0, 0, logo.Width, logo.Height,
                GraphicsUnit.Pixel,
                atributos);
        }

        return mapa;
    }
}

/// <summary>
/// Paleta y fábrica de controles alineada con TICKETS-CASAPRO:
/// wwwroot/app.css, wwwroot/pos-theme.css, Components/Pages/Caja.razor(.css) y MainLayout.razor.css.
/// </summary>
internal static class UiTheme
{
    public const string NombreFuente = "Segoe UI";

    // Azules CASAPRO
    public static readonly Color AzulCorporativo = Color.FromArgb(0x0F, 0x35, 0x74);
    public static readonly Color AzulMedio = Color.FromArgb(0x37, 0x5A, 0xA6);
    public static readonly Color AzulOscuro = Color.FromArgb(0x09, 0x24, 0x4E);
    public static readonly Color AzulTexto = Color.FromArgb(0x1B, 0x36, 0x5D);

    // Dorados / ámbar CASAPRO
    public static readonly Color Dorado = Color.FromArgb(0xD9, 0x77, 0x06);
    public static readonly Color DoradoHover = Color.FromArgb(0xB4, 0x53, 0x09);
    public static readonly Color Amarillo = Color.FromArgb(0xE1, 0xAC, 0x39);
    public static readonly Color AmarilloBadge = Color.FromArgb(0xFE, 0xF3, 0xC7);
    public static readonly Color AmarilloBorde = Color.FromArgb(0xF5, 0x9E, 0x0B);
    public static readonly Color AmarilloTexto = Color.FromArgb(0xB4, 0x53, 0x09);

    // Superficies, bordes y textos
    public static readonly Color Fondo = Color.FromArgb(0xF8, 0xFA, 0xFC);
    public static readonly Color Superficie = Color.White;
    public static readonly Color Borde = Color.FromArgb(0xCB, 0xD5, 0xE1);
    public static readonly Color BordeSuave = Color.FromArgb(0xE2, 0xE8, 0xF0);
    public static readonly Color Texto = Color.FromArgb(0x1E, 0x29, 0x3B);
    public static readonly Color TextoSuave = Color.FromArgb(0x64, 0x74, 0x8B);
    public static readonly Color Secundario = Color.FromArgb(0xE2, 0xE8, 0xF0);
    public static readonly Color SecundarioHover = Color.FromArgb(0xCB, 0xD5, 0xE1);

    // Banner / Badges de diagnóstico
    public static readonly Color NeutralFondo = Color.FromArgb(0xF1, 0xF5, 0xF9);
    public static readonly Color NeutralTexto = Color.FromArgb(0x33, 0x41, 0x55);
    public static readonly Color ExitoFondo = Color.FromArgb(0xDC, 0xFC, 0xE7);
    public static readonly Color ExitoTexto = Color.FromArgb(0x16, 0x65, 0x34);
    public static readonly Color AlertaFondo = Color.FromArgb(0xFE, 0xE2, 0xE2);
    public static readonly Color AlertaTexto = Color.FromArgb(0x99, 0x1B, 0x1B);
    public static readonly Color BordeError = Color.FromArgb(0xFC, 0xA5, 0xA5);

    // Grilla
    public static readonly Color SeleccionFondo = Color.FromArgb(0xDB, 0xEA, 0xFE);
    public static readonly Color SeleccionTexto = Color.FromArgb(0x0F, 0x35, 0x74);
    public static readonly Color FilaSeleccionadaFondo = Color.FromArgb(0xEF, 0xF6, 0xFF);

    public static Font Regular { get; } = new(NombreFuente, 9.5f);
    // WinForms no expone Semibold: Bold a 10 pt es la aproximación más cercana.
    public static Font Semibold { get; } = new(NombreFuente, 10f, FontStyle.Bold);
    public static Font Titulo { get; } = new(NombreFuente, 13f, FontStyle.Bold);
    public static Font Suave { get; } = new(NombreFuente, 9f);
    public static Font CabeceraGridFuente { get; } = new(NombreFuente, 9.5f, FontStyle.Bold);

    public static Label CrearEtiqueta(string texto, bool destacada = false)
    {
        return new Label
        {
            Text = texto,
            Font = destacada ? Semibold : Regular,
            ForeColor = destacada ? AzulCorporativo : NeutralTexto,
            AutoSize = false,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = Padding.Empty
        };
    }

    public static TextBox CrearCuadroTexto(string? placeholder = null, bool contrasena = false)
    {
        return new TextBox
        {
            Font = Regular,
            ForeColor = Texto,
            BackColor = Superficie,
            BorderStyle = BorderStyle.FixedSingle,
            AutoSize = false,
            Dock = DockStyle.Fill,
            Margin = new Padding(6, 2, 6, 2),
            PlaceholderText = placeholder ?? string.Empty,
            UseSystemPasswordChar = contrasena
        };
    }

    public static ComboBox CrearCombo(ComboBoxStyle estilo)
    {
        return new ComboBox
        {
            // FlatStyle.Standard dibuja un borde nativo bien visible (FlatStyle.Flat lo dejaba sin borde).
            Font = Semibold,
            ForeColor = AzulTexto,
            BackColor = Superficie,
            FlatStyle = FlatStyle.Standard,
            DropDownStyle = estilo,
            AutoSize = false,
            Dock = DockStyle.Fill,
            Margin = new Padding(6, 2, 6, 2)
        };
    }

    public static DateTimePicker CrearFecha(DateTime valor)
    {
        return new DateTimePicker
        {
            Font = Regular,
            ForeColor = Texto,
            BackColor = Superficie,
            Format = DateTimePickerFormat.Custom,
            CustomFormat = "dd/MM/yyyy",
            Value = valor,
            AutoSize = false,
            Dock = DockStyle.Fill,
            Margin = new Padding(6, 2, 6, 2)
        };
    }

    public static Button CrearBoton(string texto, bool primario, Size tamano)
        => new BotonCasapro(texto, primario, tamano);

    public static void AplicarEstiloBoton(Button boton, bool primario)
    {
        if (boton is BotonCasapro casapro)
            casapro.AplicarEstilo(primario);
        else
        {
            boton.BackColor = primario ? Dorado : Superficie;
            boton.ForeColor = primario ? Color.White : AzulCorporativo;
        }
    }

    public static void ConfigurarGrilla(DataGridView grilla)
    {
        grilla.Dock = DockStyle.Fill;
        grilla.BackgroundColor = Superficie;
        grilla.GridColor = BordeSuave;
        grilla.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        grilla.BorderStyle = BorderStyle.None;
        grilla.RowHeadersVisible = false;
        grilla.ColumnHeadersVisible = true;
        grilla.ColumnHeadersHeight = 32;
        grilla.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        grilla.EnableHeadersVisualStyles = false;

        grilla.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = AzulCorporativo,
            ForeColor = Color.White,
            Font = CabeceraGridFuente,
            Alignment = DataGridViewContentAlignment.MiddleLeft,
            Padding = new Padding(10, 0, 6, 0),
            SelectionBackColor = AzulCorporativo,
            SelectionForeColor = Color.White,
            WrapMode = DataGridViewTriState.False
        };

        grilla.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Superficie,
            ForeColor = Texto,
            Font = Regular,
            Alignment = DataGridViewContentAlignment.MiddleLeft,
            Padding = new Padding(10, 0, 6, 0),
            SelectionBackColor = SeleccionFondo,
            SelectionForeColor = SeleccionTexto,
            WrapMode = DataGridViewTriState.False
        };

        grilla.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Fondo,
            ForeColor = Texto,
            SelectionBackColor = SeleccionFondo,
            SelectionForeColor = SeleccionTexto
        };

        grilla.RowTemplate.Height = 30;
        grilla.AllowUserToAddRows = false;
        grilla.AllowUserToDeleteRows = false;
        grilla.AllowUserToResizeRows = false;
        grilla.AllowUserToOrderColumns = false;
        grilla.ReadOnly = true;
        grilla.MultiSelect = true;
        grilla.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grilla.ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableWithAutoHeaderText;
        grilla.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        grilla.ScrollBars = ScrollBars.Vertical;
    }
}

/// <summary>Tarjeta "glass" con bordes redondeados y sombra sutil, sin dependencias externas.</summary>
internal sealed class CardPanel : Panel
{
    private const int Radio = 16;
    private Color _bordeColor = UiTheme.Borde;

    public Color BordeColor
    {
        get => _bordeColor;
        set
        {
            if (_bordeColor == value)
                return;

            _bordeColor = value;
            Invalidate();
        }
    }

    public CardPanel()
    {
        BackColor = UiTheme.Superficie;
        Padding = new Padding(16, 12, 16, 12);
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.ResizeRedraw |
            ControlStyles.DoubleBuffer,
            true);
    }

    protected override void OnCreateControl()
    {
        base.OnCreateControl();
        ActualizarRegion();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        ActualizarRegion();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);

        if (Width < 2 || Height < 2)
            return;

        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

        // Sombra suave tipo glass-container (app.css / Caja.razor.css).
        using (var sombra = new SolidBrush(Color.FromArgb(18, 9, 36, 78)))
        {
            for (var i = 3; i >= 1; i--)
            {
                using var caminoSombra = CrearCamino(new Rectangle(0, i, Width - 1, Height - 1 - i));
                e.Graphics.FillPath(sombra, caminoSombra);
            }
        }

        using var camino = CrearCamino(ClientRectangle);
        using var brocha = new SolidBrush(BackColor);
        e.Graphics.FillPath(brocha, camino);

        using var lapiz = new Pen(BordeColor, 1f);
        e.Graphics.DrawPath(lapiz, camino);
    }

    private void ActualizarRegion()
    {
        if (Width < 2 || Height < 2)
        {
            Region = null;
            return;
        }

        using var camino = CrearCamino(ClientRectangle);
        Region = new Region(camino);
    }

    private static GraphicsPath CrearCamino(Rectangle rect)
    {
        var r = new Rectangle(rect.X, rect.Y, rect.Width - 1, rect.Height - 1);
        var radio = Math.Max(1, Math.Min(Radio, Math.Min(r.Width, r.Height) / 2));
        var diametro = radio * 2;

        var camino = new GraphicsPath();
        camino.StartFigure();
        camino.AddArc(r.X, r.Y, diametro, diametro, 180, 90);
        camino.AddArc(r.Right - diametro, r.Y, diametro, diametro, 270, 90);
        camino.AddArc(r.Right - diametro, r.Bottom - diametro, diametro, diametro, 0, 90);
        camino.AddArc(r.X, r.Bottom - diametro, diametro, diametro, 90, 90);
        camino.CloseFigure();
        return camino;
    }
}

/// <summary>Botón CASAPRO con esquinas redondeadas, borde definido y estados hover/presionado/enfocado.</summary>
internal sealed class BotonCasapro : Button
{
    private const int Radio = 8;
    private Color _fondo;
    private Color _fondoHover;
    private Color _fondoPresionado;
    private Color _borde;
    private Color _texto;
    private bool _enHover;
    private bool _presionado;

    public BotonCasapro(string texto, bool primario, Size tamano)
    {
        Text = texto;
        Font = UiTheme.Semibold;
        AutoSize = false;
        Size = tamano;
        FlatStyle = FlatStyle.Flat;
        UseVisualStyleBackColor = false;
        Cursor = Cursors.Hand;
        Padding = new Padding(10, 0, 10, 0);
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.ResizeRedraw |
            ControlStyles.DoubleBuffer,
            true);
        AplicarEstilo(primario);
    }

    public void AplicarEstilo(bool primario)
    {
        if (primario)
        {
            _fondo = UiTheme.Dorado;
            _fondoHover = UiTheme.DoradoHover;
            _fondoPresionado = UiTheme.AzulCorporativo;
            _borde = UiTheme.DoradoHover;
            _texto = Color.White;
        }
        else
        {
            _fondo = UiTheme.Superficie;
            _fondoHover = UiTheme.SeleccionFondo;
            _fondoPresionado = UiTheme.SecundarioHover;
            _borde = UiTheme.Borde;
            _texto = UiTheme.AzulCorporativo;
        }

        ForeColor = _texto;
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        _enHover = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _enHover = false;
        _presionado = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        _presionado = true;
        Invalidate();
        base.OnMouseDown(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        _presionado = false;
        Invalidate();
        base.OnMouseUp(e);
    }

    protected override void OnGotFocus(EventArgs e)
    {
        Invalidate();
        base.OnGotFocus(e);
    }

    protected override void OnLostFocus(EventArgs e)
    {
        Invalidate();
        base.OnLostFocus(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width < 2 || Height < 2)
            return;

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        var fondo = !Enabled
            ? UiTheme.Secundario
            : _presionado ? _fondoPresionado : _enHover ? _fondoHover : _fondo;
        var borde = !Enabled ? UiTheme.BordeSuave : _borde;
        var texto = !Enabled ? UiTheme.TextoSuave : _texto;

        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (var camino = CrearCamino(rect))
        using (var brocha = new SolidBrush(fondo))
            e.Graphics.FillPath(brocha, camino);

        using (var camino = CrearCamino(rect))
        using (var lapiz = new Pen(borde, 1.25f))
            e.Graphics.DrawPath(lapiz, camino);

        if (Focused && Enabled)
        {
            using var foco = CrearCamino(new Rectangle(2, 2, Width - 5, Height - 5));
            using var lapizFoco = new Pen(UiTheme.AzulMedio, 1.5f);
            e.Graphics.DrawPath(lapizFoco, foco);
        }

        TextRenderer.DrawText(
            e.Graphics,
            Text,
            Font,
            rect,
            texto,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
            TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
    }

    private static GraphicsPath CrearCamino(Rectangle rect)
    {
        var r = new Rectangle(rect.X, rect.Y, rect.Width, rect.Height);
        var radio = Math.Max(1, Math.Min(Radio, Math.Min(r.Width, r.Height) / 2));
        var diametro = radio * 2;

        var camino = new GraphicsPath();
        camino.StartFigure();
        camino.AddArc(r.X, r.Y, diametro, diametro, 180, 90);
        camino.AddArc(r.Right - diametro, r.Y, diametro, diametro, 270, 90);
        camino.AddArc(r.Right - diametro, r.Bottom - diametro, diametro, diametro, 0, 90);
        camino.AddArc(r.X, r.Bottom - diametro, diametro, diametro, 90, 90);
        camino.CloseFigure();
        return camino;
    }
}
