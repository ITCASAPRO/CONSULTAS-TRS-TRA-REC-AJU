using System.Windows.Forms;

namespace AuditorStellar.Forms;

/// <summary>
/// Ventana de carga liviana y no modal que acompaña la consulta asíncrona
/// sin bloquear ni congelar la interfaz principal.
/// </summary>
internal sealed class LoadingForm : Form
{
    private readonly Action _alCancelar;
    private readonly Button _btnCancelar;
    private bool _cerrandoProgramaticamente;

    public LoadingForm(string titulo, string detalle, Action alCancelar)
    {
        _alCancelar = alCancelar;

        // Centro de la pantalla, no del formulario principal.
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ControlBox = false;
        Size = new Size(440, 168);
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = Color.White;
        ForeColor = UiTheme.Texto;
        Font = UiTheme.Regular;
        Icon = CasaproRecursos.LogoIco;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 3,
            Padding = new Padding(16, 14, 16, 14)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 44));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var logo = new PictureBox
        {
            Image = CasaproRecursos.LogoPng,
            SizeMode = PictureBoxSizeMode.Zoom,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 12, 0)
        };

        var tituloLabel = new Label
        {
            Text = titulo,
            Font = UiTheme.Semibold,
            ForeColor = UiTheme.AzulCorporativo,
            Dock = DockStyle.Fill,
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleLeft
        };

        var detalleLabel = new Label
        {
            Text = detalle,
            Font = UiTheme.Suave,
            ForeColor = UiTheme.TextoSuave,
            Dock = DockStyle.Fill,
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = Padding.Empty
        };

        var inferior = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        var barra = new ProgressBar
        {
            Style = ProgressBarStyle.Marquee,
            MarqueeAnimationSpeed = 28,
            ForeColor = UiTheme.Dorado,
            Dock = DockStyle.Top,
            Height = 8,
            Margin = new Padding(0, 2, 0, 10)
        };

        _btnCancelar = UiTheme.CrearBoton("Cancelar", primario: false, new Size(116, 34));
        _btnCancelar.Click += (_, _) => SolicitarCancelacion();

        var pie = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Margin = Padding.Empty
        };
        pie.Controls.Add(_btnCancelar);
        pie.Controls.Add(new Label
        {
            Text = "Tiempo máximo de espera: 8 s",
            Font = UiTheme.Suave,
            ForeColor = UiTheme.TextoSuave,
            AutoSize = true,
            Margin = new Padding(0, 6, 12, 0)
        });

        inferior.Controls.Add(pie);
        inferior.Controls.Add(barra);

        layout.Controls.Add(logo, 0, 0);
        layout.SetRowSpan(logo, 2);
        layout.Controls.Add(tituloLabel, 1, 0);
        layout.Controls.Add(detalleLabel, 1, 1);
        layout.Controls.Add(inferior, 0, 2);
        layout.SetColumnSpan(inferior, 2);

        Controls.Add(layout);
    }

    public void CerrarAhora()
    {
        _cerrandoProgramaticamente = true;
        Close();
    }

    private void SolicitarCancelacion()
    {
        _btnCancelar.Enabled = false;
        _btnCancelar.Text = "Cancelando...";
        _alCancelar();
        CerrarAhora();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!_cerrandoProgramaticamente && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            SolicitarCancelacion();
            return;
        }

        base.OnFormClosing(e);
    }
}
