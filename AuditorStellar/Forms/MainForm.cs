using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using AuditorStellar.Models;
using AuditorStellar.Services;
using Microsoft.Data.SqlClient;

namespace AuditorStellar.Forms;

/// <summary>
/// Ventana principal de la Etapa 1: auditoría de solo lectura de documentos sin productos.
/// La sede se elige por nombre y la conexión se resuelve automáticamente.
/// Se incluyen todos los documentos del concepto, inclusive los anulados.
/// Etapa 2: inyectar IEscalamientoService y conectar la acción de escalamiento sobre
/// _documentos y _ultimoFiltro tras una consulta exitosa.
/// </summary>
public sealed class MainForm : Form
{
    private readonly StellarAuditService _auditService = new();
    private readonly ExcelExportService _excelExportService = new();
    private readonly System.Windows.Forms.Timer _temporizadorCopia = new() { Interval = 2500 };

    // Etapa 2: private readonly IEscalamientoService? _escalamientoService;
    // public MainForm(IEscalamientoService? escalamientoService = null) { _escalamientoService = escalamientoService; ... }

    private CancellationTokenSource? _consultaCts;
    private LoadingForm? _carga;
    private FiltroAuditoria? _ultimoFiltro;
    private IReadOnlyList<DocumentoAfectado> _documentos = Array.Empty<DocumentoAfectado>();

    private readonly ComboBox _cmbSede;
    private readonly ComboBox _cmbConcepto;
    private readonly DateTimePicker _dtpDesde;
    private readonly DateTimePicker _dtpHasta;
    private readonly Button _btnConsultar;
    private readonly Button _btnExportarExcel;
    private readonly Button _btnCopiar;
    private readonly Label _lblCopiaFeedback;

    private readonly Label _lblSedeBadge;
    private readonly CardPanel _banner;
    private readonly Label _lblBanner;
    private readonly Label _lblConteo;
    private readonly DataGridView _grid;

    private Control[] _controlesFiltro = Array.Empty<Control>();

    private enum BannerEstado
    {
        Neutro,
        Informacion,
        SinErrores,
        ConAfectados,
        Error
    }

    public MainForm()
    {
        Icon = CasaproRecursos.LogoIco;

        _cmbSede = UiTheme.CrearCombo(ComboBoxStyle.DropDownList);
        _cmbConcepto = UiTheme.CrearCombo(ComboBoxStyle.DropDownList);
        _dtpDesde = UiTheme.CrearFecha(DateTime.Today.AddDays(-3));
        _dtpHasta = UiTheme.CrearFecha(DateTime.Today);
        _btnConsultar = UiTheme.CrearBoton("Consultar", primario: true, new Size(146, 38));
        _btnExportarExcel = UiTheme.CrearBoton("Exportar Excel", primario: false, new Size(164, 38));
        _btnCopiar = UiTheme.CrearBoton("Copiar Nº", primario: false, new Size(116, 32));
        _btnCopiar.Enabled = false;

        _lblCopiaFeedback = new Label
        {
            AutoSize = true,
            Font = UiTheme.Suave,
            ForeColor = UiTheme.ExitoTexto,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = new Padding(0, 5, 10, 0)
        };

        _lblSedeBadge = new Label
        {
            Dock = DockStyle.Fill,
            AutoSize = false,
            Font = UiTheme.Semibold,
            ForeColor = UiTheme.AmarilloTexto,
            BackColor = UiTheme.AmarilloBadge,
            TextAlign = ContentAlignment.MiddleCenter,
            Margin = Padding.Empty
        };

        _banner = new CardPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(14, 0, 14, 0),
            Margin = Padding.Empty,
            BackColor = UiTheme.NeutralFondo,
            BordeColor = UiTheme.Borde
        };
        _lblBanner = new Label
        {
            Dock = DockStyle.Fill,
            AutoSize = false,
            Font = UiTheme.Regular,
            ForeColor = UiTheme.NeutralTexto,
            TextAlign = ContentAlignment.MiddleLeft
        };
        _banner.Controls.Add(_lblBanner);

        _lblConteo = new Label
        {
            AutoSize = true,
            Dock = DockStyle.Right,
            Font = UiTheme.Suave,
            ForeColor = UiTheme.TextoSuave,
            TextAlign = ContentAlignment.MiddleRight,
            Margin = new Padding(0, 5, 0, 0),
            Text = "0 documento(s)"
        };

        _grid = new DataGridView();
        UiTheme.ConfigurarGrilla(_grid);

        InicializarFormulario();
        InicializarValores();
        ConstruirInterfaz();
        SuscribirEventos();

        EstablecerBanner(
            BannerEstado.Neutro,
            "Listo para consultar. Seleccione la sede, el tipo de documento y el rango de fechas, luego pulse Consultar.");
    }

    private void InicializarFormulario()
    {
        Text = "Auditor de Documentos Stellar · CASAPRO HOMECENTER";
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(980, 690);
        MinimumSize = new Size(900, 630);
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = Color.White; // Se pinta encima con el fondo degradado CASAPRO.
        ForeColor = UiTheme.Texto;
        Font = UiTheme.Regular;
        ShowIcon = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        FondoCasapro.Dibujar(e.Graphics, ClientRectangle);
    }

    private void InicializarValores()
    {
        foreach (var sede in ConexionConfig.Sedes)
            _cmbSede.Items.Add(sede.Nombre);
        _cmbSede.SelectedIndex = 0;

        _cmbConcepto.Items.Add(new ConceptoOption("TRS", "Traslado"));
        _cmbConcepto.Items.Add(new ConceptoOption("TRA", "Transferencia"));
        _cmbConcepto.Items.Add(new ConceptoOption("AJU", "Ajuste"));
        _cmbConcepto.Items.Add(new ConceptoOption("REC", "Recepción"));
        _cmbConcepto.SelectedIndex = 0;

        ActualizarBadgeSede();
        _btnExportarExcel.Enabled = false;

        // Documento más angosto y Fecha más ancho, según requerimiento operativo.
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "Concepto",
            HeaderText = "Concepto",
            FillWeight = 12,
            MinimumWidth = 75
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "Documento",
            HeaderText = "Documento",
            FillWeight = 18,
            MinimumWidth = 90
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "Fecha",
            HeaderText = "Fecha",
            FillWeight = 26,
            MinimumWidth = 120
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "Estatus",
            HeaderText = "Estatus",
            FillWeight = 12,
            MinimumWidth = 70
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "Localidad",
            HeaderText = "Localidad",
            FillWeight = 32,
            MinimumWidth = 130
        });

        _controlesFiltro = new Control[]
        {
            _cmbSede,
            _cmbConcepto,
            _dtpDesde,
            _dtpHasta
        };
    }

    private void ConstruirInterfaz()
    {
        var contenido = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent,
            Padding = new Padding(18, 14, 18, 14)
        };

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent,
            ColumnCount = 1,
            RowCount = 7,
            Margin = Padding.Empty
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 80));  // Header CASAPRO
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 10));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 132)); // Filtros
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 10));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));  // Banner
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 10));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));  // Resultados

        root.Controls.Add(CrearHeaderCasapro(), 0, 0);
        root.Controls.Add(CrearTarjetaFiltros(), 0, 2);
        root.Controls.Add(_banner, 0, 4);
        root.Controls.Add(CrearTarjetaResultados(), 0, 6);

        contenido.Controls.Add(root);
        Controls.Add(contenido);
    }

    private CardPanel CrearHeaderCasapro()
    {
        var header = new CardPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(12, 8, 12, 8),
            Margin = Padding.Empty
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            Margin = Padding.Empty
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 60));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 290));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var logo = new PictureBox
        {
            Image = CasaproRecursos.LogoPng,
            SizeMode = PictureBoxSizeMode.Zoom,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 12, 0)
        };

        var textos = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = Padding.Empty
        };
        textos.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        textos.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        textos.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var titulo = new Label
        {
            Text = "AUDITOR DE DOCUMENTOS STELLAR",
            Font = UiTheme.Titulo,
            ForeColor = UiTheme.AzulCorporativo,
            Dock = DockStyle.Fill,
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = Padding.Empty
        };
        var subtitulo = new Label
        {
            Text = "CASAPRO HOMECENTER · Control de documentos sin productos asociados",
            Font = UiTheme.Regular,
            ForeColor = UiTheme.TextoSuave,
            Dock = DockStyle.Fill,
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = Padding.Empty
        };
        textos.Controls.Add(titulo, 0, 0);
        textos.Controls.Add(subtitulo, 0, 1);

        // Badge ámbar al estilo de Caja.razor.
        var badge = new CardPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(8, 0, 8, 0),
            Margin = new Padding(10, 12, 0, 12),
            BackColor = UiTheme.AmarilloBadge,
            BordeColor = UiTheme.AmarilloBorde
        };
        badge.Controls.Add(_lblSedeBadge);

        layout.Controls.Add(logo, 0, 0);
        layout.Controls.Add(textos, 1, 0);
        layout.Controls.Add(badge, 2, 0);
        header.Controls.Add(layout);
        return header;
    }

    private CardPanel CrearTarjetaFiltros()
    {
        var tarjeta = new CardPanel
        {
            Dock = DockStyle.Fill,
            Margin = Padding.Empty
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 3,
            Margin = Padding.Empty
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 132));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));

        Colocar(layout, UiTheme.CrearEtiqueta("Sede", destacada: true), 0, 0);
        Colocar(layout, _cmbSede, 1, 0);
        Colocar(layout, UiTheme.CrearEtiqueta("Tipo de Documento", destacada: true), 2, 0);
        Colocar(layout, _cmbConcepto, 3, 0);

        Colocar(layout, UiTheme.CrearEtiqueta("Desde", destacada: true), 0, 1);
        Colocar(layout, _dtpDesde, 1, 1);
        Colocar(layout, UiTheme.CrearEtiqueta("Hasta", destacada: true), 2, 1);
        Colocar(layout, _dtpHasta, 3, 1);

        var acciones = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(6, 0, 6, 0),
            Margin = Padding.Empty
        };

        _btnConsultar.Margin = new Padding(0, 0, 10, 0);
        _btnExportarExcel.Margin = new Padding(0, 0, 16, 0);
        acciones.Controls.Add(_btnConsultar);
        acciones.Controls.Add(_btnExportarExcel);
        acciones.Controls.Add(new Label
        {
            Text = "Se incluyen todos los documentos, incluso los anulados",
            Font = UiTheme.Suave,
            ForeColor = UiTheme.TextoSuave,
            AutoSize = true,
            Margin = new Padding(0, 8, 0, 0)
        });

        Colocar(layout, acciones, 0, 2, columnSpan: 4);
        tarjeta.Controls.Add(layout);
        return tarjeta;
    }

    private CardPanel CrearTarjetaResultados()
    {
        var tarjeta = new CardPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(14, 10, 14, 12),
            Margin = Padding.Empty
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = Padding.Empty
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var barra = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        var titulo = new Label
        {
            Text = "Detalle de documentos",
            Font = UiTheme.Semibold,
            ForeColor = UiTheme.AzulCorporativo,
            Dock = DockStyle.Left,
            AutoSize = true,
            TextAlign = ContentAlignment.MiddleLeft
        };

        var herramientas = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = Padding.Empty
        };
        _btnCopiar.Margin = new Padding(0, 0, 10, 0);
        herramientas.Controls.Add(_lblCopiaFeedback);
        herramientas.Controls.Add(_btnCopiar);
        herramientas.Controls.Add(_lblConteo);

        barra.Controls.Add(herramientas);
        barra.Controls.Add(titulo);

        layout.Controls.Add(barra, 0, 0);
        layout.Controls.Add(_grid, 0, 1);
        tarjeta.Controls.Add(layout);
        return tarjeta;
    }

    private static void Colocar(
        TableLayoutPanel layout,
        Control control,
        int columna,
        int fila,
        int columnSpan = 1)
    {
        layout.Controls.Add(control, columna, fila);
        if (columnSpan > 1)
            layout.SetColumnSpan(control, columnSpan);
    }

    private void SuscribirEventos()
    {
        _cmbSede.SelectedIndexChanged += CmbSede_SelectedIndexChanged;
        _btnConsultar.Click += BtnConsultar_Click;
        _btnExportarExcel.Click += BtnExportarExcel_Click;
        _btnCopiar.Click += BtnCopiar_Click;
        _grid.CellDoubleClick += Grid_CellDoubleClick;
        _temporizadorCopia.Tick += TemporizadorCopia_Tick;
        FormClosing += MainForm_FormClosing;
    }

    private void CmbSede_SelectedIndexChanged(object? sender, EventArgs e)
    {
        ActualizarBadgeSede();
    }

    private void ActualizarBadgeSede()
    {
        if (_cmbSede.SelectedItem is not string sede)
            return;

        var conexion = new ConexionConfig(sede);
        _lblSedeBadge.Text = $"{conexion.Sede.ToUpperInvariant()}  ·  Sede seleccionada";
    }

    private async void BtnConsultar_Click(object? sender, EventArgs e)
    {
        if (_consultaCts is not null)
        {
            _consultaCts.Cancel();
            _btnConsultar.Enabled = false;
            _btnConsultar.Text = "Cancelando...";
            if (_carga is not null)
            {
                _carga.Text = "Cancelando consulta...";
            }
            return;
        }

        FiltroAuditoria filtro;
        try
        {
            filtro = ConstruirFiltro();
        }
        catch (ArgumentException ex)
        {
            EstablecerBanner(BannerEstado.Error, "Revise los parámetros: " + ex.Message);
            return;
        }

        _ultimoFiltro = filtro;
        LimpiarResultados();

        using var cts = new CancellationTokenSource();
        _consultaCts = cts;
        EstablecerEstadoConsulta(enConsulta: true);

        var detalle = $"Sede {filtro.Conexion.Sede} · Del {filtro.FechaDesde:dd/MM/yyyy} al {filtro.FechaHasta:dd/MM/yyyy}";
        EstablecerBanner(BannerEstado.Informacion, $"Consultando documentos {filtro.Concepto} en {filtro.Conexion.Sede}...");

        var tareaConsulta = _auditService.EjecutarAsync(filtro, cts.Token);

        _carga = new LoadingForm(
            $"Consultando documentos {filtro.Concepto}...",
            detalle,
            () => cts.Cancel());
        CentrarEnPantalla(_carga);

        // Al mostrarse, espera a que terminen la consulta Y el mínimo de 0,6 s antes de cerrar.
        // Al ser modal, la ventana principal no puede repintar ni adelantar resultados.
        _carga.Shown += async (_, _) =>
        {
            try
            {
                var consultaSinExcepcion = tareaConsulta.ContinueWith(
                    _ => { }, CancellationToken.None,
                    TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
                await Task.WhenAll(consultaSinExcepcion, Task.Delay(600));
            }
            finally
            {
                if (!_carga.IsDisposed)
                    _carga.CerrarAhora();
            }
        };

        try
        {
            _carga.ShowDialog(this);
        }
        finally
        {
            _carga.Dispose();
            _carga = null;
        }

        ResultadoAuditoria? resultado = null;
        string? mensajeError = null;
        var cancelado = false;

        try
        {
            resultado = await tareaConsulta;
        }
        catch (Exception) when (cts.IsCancellationRequested)
        {
            cancelado = true;
        }
        catch (OperationCanceledException)
        {
            cancelado = true;
        }
        catch (Exception ex)
        {
            mensajeError = "No se pudo completar la consulta: " + ObtenerMensajeDetallado(ex);
        }
        finally
        {
            _consultaCts = null;
            EstablecerEstadoConsulta(enConsulta: false);
        }

        if (resultado is not null)
            MostrarResultados(resultado);
        else if (mensajeError is not null)
            EstablecerBanner(BannerEstado.Error, mensajeError);
        else if (cancelado)
            EstablecerBanner(BannerEstado.Informacion, "Consulta cancelada por el usuario.");
    }

    private void CentrarEnPantalla(Form ventana)
    {
        var area = Screen.FromControl(this).WorkingArea;
        ventana.StartPosition = FormStartPosition.Manual;
        ventana.Location = new Point(
            area.Left + (area.Width - ventana.Width) / 2,
            area.Top + (area.Height - ventana.Height) / 2);
    }

    private FiltroAuditoria ConstruirFiltro()
    {
        if (_cmbSede.SelectedItem is not string sede)
            throw new ArgumentException("Seleccione una sede.");

        if (_cmbConcepto.SelectedItem is not ConceptoOption opcion)
            throw new ArgumentException("Seleccione un tipo de documento válido.");

        var filtro = new FiltroAuditoria
        {
            Conexion = new ConexionConfig(sede),
            Concepto = opcion.Codigo,
            FechaDesde = _dtpDesde.Value.Date,
            FechaHasta = _dtpHasta.Value.Date
        };
        filtro.Validar();
        return filtro;
    }

    private void LimpiarResultados()
    {
        _documentos = Array.Empty<DocumentoAfectado>();
        _grid.Rows.Clear();
        _btnExportarExcel.Enabled = false;
        _btnCopiar.Enabled = false;
        _lblConteo.Text = "0 documento(s)";
        _lblCopiaFeedback.Text = string.Empty;
        _temporizadorCopia.Stop();
    }

    private void MostrarResultados(ResultadoAuditoria resultado)
    {
        _documentos = resultado.Documentos;

        foreach (var documento in resultado.Documentos)
        {
            _grid.Rows.Add(
                documento.Concepto,
                documento.Documento,
                documento.FechaMostrable,
                documento.Estatus,
                documento.Localidad);
        }

        if (_grid.Rows.Count > 0)
            _grid.ClearSelection();

        _btnExportarExcel.Enabled = resultado.Total > 0;
        _btnCopiar.Enabled = resultado.Total > 0;
        _lblConteo.Text = $"{resultado.Total} documento(s)";

        var segundos = resultado.Duracion.TotalSeconds.ToString("F2", CultureInfo.InvariantCulture);
        var mensaje = resultado.Total == 0
            ? $"Sin novedades: No se encontraron documentos {resultado.Concepto} sin productos asociados en el rango seleccionado ({segundos} s)."
            : $"Atención: Se detectaron {resultado.Total} documento(s) {resultado.Concepto} sin productos asociados ({segundos} s).";

        EstablecerBanner(resultado.Total == 0 ? BannerEstado.SinErrores : BannerEstado.ConAfectados, mensaje);

        // Etapa 2: si _escalamientoService is not null y resultado.Total > 0,
        // habilitar aquí el botón de escalamiento pasando _documentos y _ultimoFiltro.
    }

    private async void BtnExportarExcel_Click(object? sender, EventArgs e)
    {
        if (_documentos.Count == 0 || _ultimoFiltro is null)
            return;

        using var dialogo = new SaveFileDialog
        {
            Filter = "Libro de Excel (*.xlsx)|*.xlsx",
            FileName = $"AuditorStellar_{_ultimoFiltro.Conexion.Sede}_{_ultimoFiltro.Concepto}_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            OverwritePrompt = true
        };

        if (dialogo.ShowDialog(this) != DialogResult.OK)
            return;

        try
        {
            await _excelExportService.ExportarAsync(dialogo.FileName, _documentos, _ultimoFiltro);
            MessageBox.Show(
                this,
                $"Se exportaron {_documentos.Count} documento(s) a:\n{dialogo.FileName}",
                "Exportación completada",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            EstablecerBanner(BannerEstado.Error, "No se pudo exportar el Excel: " + ex.Message);
        }
    }

    private void BtnCopiar_Click(object? sender, EventArgs e)
    {
        var fila = _grid.CurrentRow;
        if (fila is null || fila.IsNewRow || fila.Cells["Documento"].Value is not string documento)
        {
            MostrarCopiaFeedback("Seleccione una fila para copiar el Nº de documento", exito: false);
            return;
        }

        try
        {
            Clipboard.SetText(documento);
            MostrarCopiaFeedback($"¡Copiado! {documento}", exito: true);
        }
        catch (ExternalException ex)
        {
            MostrarCopiaFeedback("No se pudo copiar: " + ex.Message, exito: false);
        }
    }

    private void Grid_CellDoubleClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex >= 0)
            BtnCopiar_Click(sender, EventArgs.Empty);
    }

    private void MostrarCopiaFeedback(string mensaje, bool exito)
    {
        _lblCopiaFeedback.Text = mensaje;
        _lblCopiaFeedback.ForeColor = exito ? UiTheme.ExitoTexto : UiTheme.TextoSuave;
        _temporizadorCopia.Stop();
        _temporizadorCopia.Start();
    }

    private void TemporizadorCopia_Tick(object? sender, EventArgs e)
    {
        _lblCopiaFeedback.Text = string.Empty;
        _temporizadorCopia.Stop();
    }

    private void EstablecerEstadoConsulta(bool enConsulta)
    {
        Cursor = enConsulta ? Cursors.WaitCursor : Cursors.Default;
        _btnConsultar.Text = enConsulta ? "Cancelar" : "Consultar";
        UiTheme.AplicarEstiloBoton(_btnConsultar, primario: !enConsulta);
        _btnConsultar.Enabled = true;

        foreach (var control in _controlesFiltro)
            control.Enabled = !enConsulta;

        _btnExportarExcel.Enabled = !enConsulta && _documentos.Count > 0;
        _btnCopiar.Enabled = !enConsulta && _documentos.Count > 0;
    }

    private void EstablecerBanner(BannerEstado estado, string mensaje)
    {
        var (fondo, texto) = estado switch
        {
            BannerEstado.SinErrores => (UiTheme.ExitoFondo, UiTheme.ExitoTexto),
            BannerEstado.ConAfectados => (UiTheme.AlertaFondo, UiTheme.AlertaTexto),
            BannerEstado.Error => (UiTheme.AlertaFondo, UiTheme.AlertaTexto),
            _ => (UiTheme.NeutralFondo, UiTheme.NeutralTexto)
        };

        _banner.BackColor = fondo;
        _banner.BordeColor = estado == BannerEstado.Error ? UiTheme.BordeError : UiTheme.Borde;
        _lblBanner.ForeColor = texto;
        _lblBanner.Text = mensaje;
    }

    private static string ObtenerMensajeDetallado(Exception ex)
    {
        // Los mensajes amigables del servicio ya describen el problema para el usuario.
        if (ex is TimeoutException or InvalidOperationException)
            return ex.Message;

        // Evita exponer detalles técnicos de la base de datos en pantalla.
        if (ex is SqlException)
            return "No se pudo establecer comunicación con la sede seleccionada. Intente nuevamente en unos instantes.";

        return ex.InnerException is not null
            ? $"{ex.Message} ({ex.InnerException.Message})"
            : ex.Message;
    }

    private void MainForm_FormClosing(object? sender, FormClosingEventArgs e)
    {
        _consultaCts?.Cancel();
        _temporizadorCopia.Dispose();
    }

    private sealed class ConceptoOption
    {
        public ConceptoOption(string codigo, string descripcion)
        {
            Codigo = codigo;
            Descripcion = descripcion;
        }

        public string Codigo { get; }
        public string Descripcion { get; }

        public override string ToString() => $"{Codigo} - {Descripcion}";
    }
}
