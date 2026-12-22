using AuditorStellar.Models;
using ClosedXML.Excel;

namespace AuditorStellar.Services;

/// <summary>
/// Exporta los documentos afectados a un archivo Excel (.xlsx) con una tabla con formato
/// para lectura rápida en revisión operativa.
/// </summary>
public sealed class ExcelExportService
{
    public Task ExportarAsync(
        string rutaArchivo,
        IReadOnlyList<DocumentoAfectado> documentos,
        FiltroAuditoria filtro,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rutaArchivo);
        ArgumentNullException.ThrowIfNull(documentos);
        ArgumentNullException.ThrowIfNull(filtro);

        // ClosedXML no expone escritura asíncrona real; se ejecuta en hilo de fondo
        // para no bloquear la UI de WinForms.
        return Task.Run(() => Exportar(rutaArchivo, documentos, filtro, cancellationToken), cancellationToken);
    }

    private static void Exportar(
        string rutaArchivo,
        IReadOnlyList<DocumentoAfectado> documentos,
        FiltroAuditoria filtro,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var libro = new XLWorkbook();
        var hoja = libro.Worksheets.Add("Auditoría");

        // Encabezado de contexto (como reporte operativo).
        hoja.Cell(1, 1).Value = "AUDITOR DE DOCUMENTOS STELLAR · CASAPRO HOMECENTER";
        hoja.Range(1, 1, 1, 5).Merge();
        EstilizarTitulo(hoja.Cell(1, 1), XLColor.FromHtml("#0F3574"), XLColor.White, 14, true);

        hoja.Cell(2, 1).Value = $"Sede: {filtro.Conexion.Sede}   |   Tipo de documento: {filtro.Concepto}   |   Rango: {filtro.FechaDesde:dd/MM/yyyy} al {filtro.FechaHasta:dd/MM/yyyy}   |   Incluye documentos anulados: Sí";
        hoja.Range(2, 1, 2, 5).Merge();
        EstilizarTitulo(hoja.Cell(2, 1), XLColor.FromHtml("#FEF3C7"), XLColor.FromHtml("#92400E"), 10, false);

        hoja.Cell(3, 1).Value = $"Generado: {DateTime.Now:dd/MM/yyyy HH:mm:ss}   |   Total documentos sin productos: {documentos.Count}";
        hoja.Range(3, 1, 3, 5).Merge();
        EstilizarTitulo(hoja.Cell(3, 1), XLColor.FromHtml("#F8FAFC"), XLColor.FromHtml("#334155"), 10, false);

        // Tabla de datos.
        var filaEncabezado = 5;
        string[] encabezados = ["Concepto", "Documento", "Fecha", "Estatus", "Localidad"];
        for (var i = 0; i < encabezados.Length; i++)
        {
            var celda = hoja.Cell(filaEncabezado, i + 1);
            celda.Value = encabezados[i];
            celda.Style.Font.Bold = true;
            celda.Style.Font.FontColor = XLColor.White;
            celda.Style.Fill.BackgroundColor = XLColor.FromHtml("#0F3574");
            celda.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
            celda.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            celda.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            celda.Style.Border.OutsideBorderColor = XLColor.FromHtml("#0F3574");
        }

        var fila = filaEncabezado + 1;
        foreach (var documento in documentos)
        {
            cancellationToken.ThrowIfCancellationRequested();

            hoja.Cell(fila, 1).Value = documento.Concepto;
            hoja.Cell(fila, 2).Value = documento.Documento;
            hoja.Cell(fila, 3).Value = documento.FechaMostrable;
            hoja.Cell(fila, 4).Value = documento.Estatus;
            hoja.Cell(fila, 5).Value = documento.Localidad;

            // Formato tipo "código" para documento (evita notación científica si es numérico largo).
            hoja.Cell(fila, 2).Style.NumberFormat.Format = "@";

            // Resalte suave para ANU.
            if (string.Equals(documento.Estatus, "ANU", StringComparison.OrdinalIgnoreCase))
            {
                hoja.Range(fila, 1, fila, 5).Style.Font.FontColor = XLColor.FromHtml("#991B1B");
                hoja.Range(fila, 1, fila, 5).Style.Fill.BackgroundColor = XLColor.FromHtml("#FEF2F2");
            }
            else if ((fila - filaEncabezado) % 2 == 0)
            {
                hoja.Range(fila, 1, fila, 5).Style.Fill.BackgroundColor = XLColor.FromHtml("#F8FAFC");
            }

            fila++;
        }

        var ultimaFila = Math.Max(fila - 1, filaEncabezado);
        var rangoTabla = hoja.Range(filaEncabezado, 1, ultimaFila, 5);
        var tabla = rangoTabla.CreateTable("DocumentosSinProductos");
        tabla.Theme = XLTableTheme.None;

        // Reaplicar estilo de encabezado (CreateTable puede alterarlo).
        var encabezadoTabla = hoja.Range(filaEncabezado, 1, filaEncabezado, 5);
        encabezadoTabla.Style.Font.Bold = true;
        encabezadoTabla.Style.Font.FontColor = XLColor.White;
        encabezadoTabla.Style.Fill.BackgroundColor = XLColor.FromHtml("#0F3574");
        encabezadoTabla.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;

        rangoTabla.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        rangoTabla.Style.Border.OutsideBorderColor = XLColor.FromHtml("#CBD5E1");
        rangoTabla.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
        rangoTabla.Style.Border.InsideBorderColor = XLColor.FromHtml("#E2E8F0");
        rangoTabla.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;

        hoja.Column(1).Width = 12; // Concepto
        hoja.Column(2).Width = 18; // Documento (más angosto, como pidió)
        hoja.Column(3).Width = 30; // Fecha (más ancho, como pidió)
        hoja.Column(4).Width = 12; // Estatus
        hoja.Column(5).Width = 25; // Localidad

        hoja.SheetView.FreezeRows(filaEncabezado);
        hoja.Row(filaEncabezado).Height = 20;
        hoja.Row(1).Height = 24;
        hoja.Row(2).Height = 18;
        hoja.Row(3).Height = 18;

        // El auto-filtro lo provee exclusivamente la tabla (CreateTable).
        // No llamar a SetAutoFilter() sobre RangeUsed(): incluiría los renglones de título.

        libro.SaveAs(rutaArchivo);
    }

    private static void EstilizarTitulo(IXLCell celda, XLColor fondo, XLColor texto, double tamano, bool negrita)
    {
        celda.Style.Fill.BackgroundColor = fondo;
        celda.Style.Font.FontColor = texto;
        celda.Style.Font.FontSize = tamano;
        celda.Style.Font.Bold = negrita;
        celda.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        celda.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
        celda.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        celda.Style.Border.OutsideBorderColor = XLColor.FromHtml("#CBD5E1");
    }
}
