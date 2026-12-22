namespace AuditorStellar.Models;

/// <summary>
/// Resultado de una consulta de auditoría junto con su duración medida.
/// </summary>
public sealed class ResultadoAuditoria
{
    public required IReadOnlyList<DocumentoAfectado> Documentos { get; init; }
    public required TimeSpan Duracion { get; init; }
    public required string Concepto { get; init; }
    public DateTime EjecutadoEn { get; init; } = DateTime.Now;
    public int Total => Documentos.Count;
}
