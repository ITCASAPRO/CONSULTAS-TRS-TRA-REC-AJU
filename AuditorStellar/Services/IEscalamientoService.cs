using AuditorStellar.Models;

namespace AuditorStellar.Services;

/// <summary>
/// Resultado preliminar del proceso de escalamiento de la Etapa 2.
/// </summary>
public sealed record ResultadoEscalamiento(int DocumentosEscalados, string Mensaje);

/// <summary>
/// PUNTO DE EXTENSIÓN PARA LA ETAPA 2.
/// En esta etapa no se realiza ninguna escritura en base de datos: la auditoría es 100% de solo lectura.
/// La Etapa 2 implementará este contrato para escalar y remediar los documentos detectados
/// (por ejemplo, generación de incidencias, notificaciones o ajustes autorizados), inyectándolo
/// en MainForm y habilitando las acciones sobre la grilla de resultados.
/// </summary>
public interface IEscalamientoService
{
    Task<ResultadoEscalamiento> EscalarAsync(
        IReadOnlyList<DocumentoAfectado> documentos,
        FiltroAuditoria filtro,
        CancellationToken cancellationToken = default);
}
