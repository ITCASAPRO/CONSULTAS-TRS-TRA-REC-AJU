using System.Globalization;

namespace AuditorStellar.Models;

/// <summary>
/// Documento de dbo.MA_INVENTARIO sin líneas en dbo.TR_INVENTARIO.
/// </summary>
public sealed class DocumentoAfectado
{
    private static readonly string[] FormatosFecha =
    {
        "yyyy-MM-dd HH:mm:ss",
        "yyyy-MM-dd HH:mm:ss.fff",
        "yyyy-MM-dd",
        "dd/MM/yyyy HH:mm:ss",
        "dd/MM/yyyy",
        "yyyyMMdd",
        "MM/dd/yyyy"
    };

    private static readonly Dictionary<string, string> NombresLocalidad = new(StringComparer.OrdinalIgnoreCase)
    {
        ["01"] = "Barinas",
        ["03"] = "Cabudare",
        ["04"] = "Guanare",
        ["05"] = "Araure"
    };

    public string Concepto { get; init; } = string.Empty;
    public string Documento { get; init; } = string.Empty;
    public string FechaTexto { get; init; } = string.Empty;
    public DateTime? Fecha { get; init; }
    public string Estatus { get; init; } = string.Empty;
    public string Localidad { get; init; } = string.Empty;

    /// <summary>Valor mostrado en grilla y exportado al Excel: 'dd/MM/yyyy' cuando se pudo interpretar.</summary>
    public string FechaMostrable =>
        Fecha?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) ?? FechaTexto;

    public static DateTime? IntentarParsearFecha(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
            return null;

        return DateTime.TryParseExact(
            texto.Trim(),
            FormatosFecha,
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var fecha)
            ? fecha
            : null;
    }

    /// <summary>Convierte el código de localidad en una descripción legible: «01 Barinas», «05 Araure», etc.</summary>
    public static string FormatearLocalidad(string? codigo)
    {
        var texto = codigo?.Trim() ?? string.Empty;
        if (texto.Length == 0)
            return string.Empty;

        var codigoNormalizado = texto.Length == 1 ? "0" + texto : texto;
        if (NombresLocalidad.TryGetValue(codigoNormalizado, out var nombre))
            return $"{codigoNormalizado} {nombre}";

        return texto;
    }
}
