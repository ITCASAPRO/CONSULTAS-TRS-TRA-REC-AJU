using System.Data;
using System.Diagnostics;
using AuditorStellar.Models;
using Microsoft.Data.SqlClient;

namespace AuditorStellar.Services;

/// <summary>
/// Servicio de solo lectura sobre MA_INVENTARIO / TR_INVENTARIO.
/// Consulta 100% asíncrona, parametrizada y compatible con SQL Server 2016 en niveles
/// de compatibilidad antiguos (sin TRY_CONVERT ni FORMAT).
/// </summary>
public sealed class StellarAuditService
{
    /// <summary>
    /// SET LOCK_TIMEOUT 5000 evita bloquear la sesión ante locks activos en producción.
    /// ISDATE + CONVERT(..., 120) + CONVERT(..., 112) filtra d_FECHA (varchar) sin funciones
    /// de niveles de compatibilidad modernos.
    /// No se excluyen anulados: los documentos con c_STATUS = 'ANU' también deben tener productos.
    /// NOT EXISTS cruza por c_CONCEPTO + c_DOCUMENTO contra TR_INVENTARIO.
    /// OPTION (MAXDOP 2) limita el uso de CPU del servidor.
    /// </summary>
    internal const string ConsultaSql = """
        SET LOCK_TIMEOUT 5000;

        SELECT
            m.c_CONCEPTO,
            m.c_DOCUMENTO,
            m.d_FECHA,
            m.c_STATUS,
            m.c_CODLOCALIDAD
        FROM dbo.MA_INVENTARIO AS m
        WHERE m.c_CONCEPTO = @Concepto
          AND ISDATE(m.d_FECHA) = 1
          AND CONVERT(varchar(8), CONVERT(datetime, m.d_FECHA, 120), 112) >= @FechaDesde
          AND CONVERT(varchar(8), CONVERT(datetime, m.d_FECHA, 120), 112) <  @FechaHastaExclusiva
          AND NOT EXISTS
          (
              SELECT 1
              FROM dbo.TR_INVENTARIO AS t
              WHERE t.c_CONCEPTO = m.c_CONCEPTO
                AND t.c_DOCUMENTO = m.c_DOCUMENTO
          )
        ORDER BY m.c_DOCUMENTO
        OPTION (MAXDOP 2);
        """;

    public async Task<ResultadoAuditoria> EjecutarAsync(
        FiltroAuditoria filtro,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        filtro.Validar();

        var cronometro = Stopwatch.StartNew();
        var documentos = new List<DocumentoAfectado>();

        await using var conexion = new SqlConnection(filtro.Conexion.BuildConnectionString());
        await using var comando = new SqlCommand(ConsultaSql, conexion)
        {
            CommandType = CommandType.Text,
            CommandTimeout = 30
        };

        comando.Parameters.Add("@Concepto", SqlDbType.VarChar, 8).Value = filtro.Concepto;
        comando.Parameters.Add("@FechaDesde", SqlDbType.VarChar, 8).Value = filtro.FechaDesdeTexto;
        comando.Parameters.Add("@FechaHastaExclusiva", SqlDbType.VarChar, 8).Value = filtro.FechaHastaExclusivaTexto;

        // Cota adicional de espera de conexión: además de ConnectTimeout del string de conexión,
        // garantiza que un servidor inalcanzable nunca deje la consulta colgada indefinidamente.
        using var esperaConexion = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        esperaConexion.CancelAfter(TimeSpan.FromSeconds(ConexionConfig.ConnectTimeoutSegundos + 2));

        try
        {
            try
            {
                await conexion.OpenAsync(esperaConexion.Token).ConfigureAwait(false);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested &&
                                      (ex is OperationCanceledException || (ex is SqlException sqlAbrir && sqlAbrir.Number == -2)))
            {
                throw new TimeoutException(
                    $"No se pudo conectar con la sede {filtro.Conexion.Sede} en {ConexionConfig.ConnectTimeoutSegundos} s. " +
                    "Verifique que esté disponible y vuelva a intentar.",
                    ex);
            }

            await using var lector = await comando
                .ExecuteReaderAsync(cancellationToken)
                .ConfigureAwait(false);

            while (await lector.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                documentos.Add(MapearFila(lector));
            }
        }
        catch (SqlException ex) when (ex.Number == 1222)
        {
            // 1222 = LOCK_TIMEOUT expirado.
            throw new InvalidOperationException(
                "La información está temporalmente ocupada. Intente nuevamente en unos segundos.",
                ex);
        }
        catch (SqlException ex) when (ex.Number == -2)
        {
            // -2 = Timeout expired durante la ejecución del comando (CommandTimeout 30 s).
            throw new TimeoutException(
                "La consulta tardó más de lo esperado. Intente nuevamente en unos momentos.",
                ex);
        }
        finally
        {
            // SET LOCK_TIMEOUT pertenece a la sesión: se restaura antes de devolver la
            // conexión al pool para no afectar otras consultas de la aplicación.
            await RestablecerLockTimeoutAsync(conexion).ConfigureAwait(false);
            cronometro.Stop();
        }

        return new ResultadoAuditoria
        {
            Documentos = documentos,
            Duracion = cronometro.Elapsed,
            Concepto = filtro.Concepto
        };
    }

    private static async Task RestablecerLockTimeoutAsync(SqlConnection conexion)
    {
        if (conexion.State != ConnectionState.Open)
            return;

        try
        {
            await using var comando = new SqlCommand("SET LOCK_TIMEOUT -1;", conexion)
            {
                CommandTimeout = 5
            };
            await comando.ExecuteNonQueryAsync(CancellationToken.None).ConfigureAwait(false);
        }
        catch (SqlException)
        {
            // Mejor esfuerzo: nunca enmascarar el resultado o el error original de la auditoría.
        }
    }

    private static DocumentoAfectado MapearFila(SqlDataReader lector)
    {
        var fechaTexto = ObtenerTexto(lector, 2);

        return new DocumentoAfectado
        {
            Concepto = ObtenerTexto(lector, 0),
            Documento = ObtenerTexto(lector, 1),
            FechaTexto = fechaTexto,
            Fecha = DocumentoAfectado.IntentarParsearFecha(fechaTexto),
            Estatus = ObtenerTexto(lector, 3),
            Localidad = DocumentoAfectado.FormatearLocalidad(ObtenerTexto(lector, 4))
        };
    }

    private static string ObtenerTexto(SqlDataReader lector, int ordinal)
    {
        if (lector.IsDBNull(ordinal))
            return string.Empty;

        return lector.GetValue(ordinal).ToString()?.Trim() ?? string.Empty;
    }
}
