using SmartBins.Datos;
using Microsoft.Data.Sqlite;
using SmartBins.Preparacion.Modelos;

namespace SmartBins.Preparacion.Datos;

public sealed class PreparacionDatos
{
    public async Task<List<EnsambleOpcion>> ObtenerEnsamblesAsync()
    {
        const string sql = """
            SELECT e.Nombre, e.NumeroParte, e.UnidadTrabajo,
                   IFNULL(MAX(s.EstacionAsignada), 0) AS NumeroEstaciones
            FROM Ensambles e
            LEFT JOIN SecuenciaEnsamble s ON s.EnsambleNombre = e.Nombre
            GROUP BY e.Nombre, e.NumeroParte, e.UnidadTrabajo
            ORDER BY e.Nombre;
            """;

        var resultado = new List<EnsambleOpcion>();
        await using var conexion = AlmacenamientoLocal.Abrir();
        await using var comando = new SqliteCommand(sql, conexion);
        await using var lector = await comando.ExecuteReaderAsync();
        while (await lector.ReadAsync())
        {
            resultado.Add(new EnsambleOpcion
            {
                Nombre = lector["Nombre"]?.ToString() ?? string.Empty,
                NumeroParte = lector["NumeroParte"] == DBNull.Value ? string.Empty : lector["NumeroParte"].ToString() ?? string.Empty,
                UnidadTrabajo = lector["UnidadTrabajo"] == DBNull.Value ? string.Empty : lector["UnidadTrabajo"].ToString() ?? string.Empty,
                NumeroEstaciones = Convert.ToInt32(lector["NumeroEstaciones"])
            });
        }
        return resultado;
    }

    public async Task<List<ElementoPreparacion>> CrearPlanAsync(string ensamble)
    {
        const string sql = """
            SELECT s.EstacionAsignada, MIN(s.OrdenSecuencia) AS Orden,
                   s.ComponenteID, s.NombreComponente,
                   COALESCE(c.NumeroParte, '') AS NumeroParte,
                   COALESCE(c.FotoRuta, '') AS FotoRuta,
                   COUNT(*) AS Cantidad
            FROM SecuenciaEnsamble s
            LEFT JOIN Componentes c ON c.ComponenteID = s.ComponenteID
            WHERE s.EnsambleNombre = @Ensamble
            GROUP BY s.EstacionAsignada, s.ComponenteID, s.NombreComponente,
                     c.NumeroParte, c.FotoRuta
            ORDER BY s.EstacionAsignada, MIN(s.OrdenSecuencia);
            """;

        var resultado = new List<ElementoPreparacion>();
        await using var conexion = AlmacenamientoLocal.Abrir();
        await using var comando = new SqliteCommand(sql, conexion);
        comando.Parameters.AddWithValue("@Ensamble", ensamble);
        await using var lector = await comando.ExecuteReaderAsync();
        while (await lector.ReadAsync())
        {
            int estacion = Math.Max(1, Convert.ToInt32(lector["EstacionAsignada"]));
            resultado.Add(new ElementoPreparacion
            {
                Estacion = estacion,
                Orden = Convert.ToInt32(lector["Orden"]),
                Componente = lector["NombreComponente"]?.ToString() ?? "Componente",
                NumeroParte = lector["NumeroParte"]?.ToString() ?? string.Empty,
                FotoRuta = AlmacenamientoLocal.ResolverRuta(lector["FotoRuta"]?.ToString() ?? string.Empty),
                Cantidad = Convert.ToInt32(lector["Cantidad"])
            });
        }
        return resultado;
    }

    public async Task<bool> ExisteBinAsync(string codigoBin)
    {
        if (string.IsNullOrWhiteSpace(codigoBin))
            return false;

        const string sql = "SELECT COUNT(1) FROM Bins WHERE Codigo = @Codigo;";
        await using var conexion = AlmacenamientoLocal.Abrir();
        await using var comando = new SqliteCommand(sql, conexion);
        comando.Parameters.AddWithValue("@Codigo", codigoBin.Trim());
        return Convert.ToInt32(await comando.ExecuteScalarAsync()) > 0;
    }
}
