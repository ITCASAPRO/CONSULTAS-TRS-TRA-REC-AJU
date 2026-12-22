using Microsoft.Data.SqlClient;

namespace AuditorStellar.Models;

public sealed record SedeInfo(string Nombre, string Servidor);

/// <summary>
/// Configuración fija de conexión para las sedes CASAPRO.
/// Todas las sedes usan la misma base de datos (VAD10), las mismas tablas
/// (dbo.MA_INVENTARIO / dbo.TR_INVENTARIO) y la misma cuenta interna (sa sin contraseña),
/// coincidiendo con Services/DatabaseSettings.cs de TICKETS-CASAPRO.
/// </summary>
public sealed class ConexionConfig
{
    public const string BaseDatos = "VAD10";
    public const string UsuarioSql = "sa";
    public const string ContrasenaSql = "";
    /// <summary>Tiempo máximo de espera de conexión ante un servidor que no responde.</summary>
    public const int ConnectTimeoutSegundos = 8;

    public static readonly IReadOnlyList<SedeInfo> Sedes =
    [
        new SedeInfo("Barinas", "192.168.5.2"),
        new SedeInfo("Guanare", "172.16.250.4"),
        new SedeInfo("Cabudare", "186.167.48.141"),
        new SedeInfo("Araure", "172.16.8.254")
    ];

    public ConexionConfig(string sede)
    {
        var seleccionada = Sedes.FirstOrDefault(s =>
            s.Nombre.Equals(sede?.Trim(), StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException("Seleccione una sede válida (Barinas, Guanare, Cabudare o Araure).", nameof(sede));

        Sede = seleccionada.Nombre;
        Servidor = seleccionada.Servidor;
    }

    public string Sede { get; }
    public string Servidor { get; }

    public string BuildConnectionString()
    {
        var builder = new SqlConnectionStringBuilder
        {
            DataSource = Servidor,
            InitialCatalog = BaseDatos,
            UserID = UsuarioSql,
            Password = ContrasenaSql,
            // Tiempo máximo de espera ante un servidor que no responde (sin reintentos).
            ConnectTimeout = ConnectTimeoutSegundos,
            ConnectRetryCount = 0,
            ApplicationName = "AuditorStellar",
            // Evita fallos de certificado en servidores internos / SQL Server 2016.
            Encrypt = false,
            TrustServerCertificate = true,
            Pooling = true
        };

        return builder.ConnectionString;
    }
}
