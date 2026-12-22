using System.Globalization;

namespace AuditorStellar.Models;

/// <summary>
/// Criterios de una ejecución de auditoría. Las fechas se envían a SQL Server como cadenas
/// 'yyyyMMdd' para compararlas contra CONVERT(varchar(8), CONVERT(datetime, d_FECHA, 120), 112).
/// Se auditan TODOS los documentos del concepto, incluidos los anulados (c_STATUS = 'ANU').
/// </summary>
public sealed class FiltroAuditoria
{
    public required ConexionConfig Conexion { get; init; }
    public required string Concepto { get; init; }
    public DateTime FechaDesde { get; init; }
    public DateTime FechaHasta { get; init; }

    public string FechaDesdeTexto =>
        FechaDesde.Date.ToString("yyyyMMdd", CultureInfo.InvariantCulture);

    /// <summary>Límite exclusivo: día siguiente a FechaHasta.</summary>
    public string FechaHastaExclusivaTexto =>
        FechaHasta.Date.AddDays(1).ToString("yyyyMMdd", CultureInfo.InvariantCulture);

    public void Validar()
    {
        if (Conexion is null)
            throw new ArgumentException("Debe seleccionar una sede.");

        if (Concepto is not ("TRS" or "TRA" or "AJU" or "REC"))
            throw new ArgumentException("El tipo de documento debe ser TRS, TRA, AJU o REC.");

        if (FechaDesde.Date > FechaHasta.Date)
            throw new ArgumentException("La fecha 'Desde' no puede ser posterior a la fecha 'Hasta'.");
    }
}
