using Microsoft.Data.Sqlite;

namespace SmartBins.Preparacion.Vistas;

internal static class DisenosEstacionDatos
{
    public static string? SiguienteLetra(SqliteConnection con, string linea, int estacion, SqliteTransaction? tx = null)
    {
        using var cmd = con.CreateCommand(); cmd.Transaction = tx;
        cmd.CommandText = "SELECT Nombre FROM DisenoMesa WHERE Linea=$linea COLLATE NOCASE AND Estacion=$estacion";
        cmd.Parameters.AddWithValue("$linea", linea); cmd.Parameters.AddWithValue("$estacion", estacion);
        using var reader = cmd.ExecuteReader();
        var usadas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (reader.Read()) usadas.Add(reader.GetString(0).Trim());
        for (char letra = 'A'; letra <= 'Z'; letra++)
            if (!usadas.Contains(letra.ToString())) return letra.ToString();
        return null;
    }

    public static void Preparar(SqliteConnection con)
    {
        using var tx = con.BeginTransaction();
        using var cmd = con.CreateCommand(); cmd.Transaction = tx;
        cmd.CommandText = "CREATE TABLE IF NOT EXISTS DisenoMesa (Id INTEGER PRIMARY KEY, Linea TEXT NOT NULL, Estacion INTEGER NOT NULL, Nombre TEXT NOT NULL, OrigenEstacion INTEGER UNIQUE); CREATE TABLE IF NOT EXISTS DisenoMesaSlot (DisenoId INTEGER NOT NULL, Slot INTEGER NOT NULL, X REAL NOT NULL, Y REAL NOT NULL, Ancho REAL NOT NULL DEFAULT 165, PRIMARY KEY (DisenoId, Slot), FOREIGN KEY (DisenoId) REFERENCES DisenoMesa(Id)); CREATE TABLE IF NOT EXISTS DisenoMesaMigracion (Id INTEGER PRIMARY KEY)";
        cmd.ExecuteNonQuery();
        cmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='DisenoEstacionSlot'";
        bool existeAnterior = Convert.ToInt32(cmd.ExecuteScalar()) > 0;
        cmd.CommandText = "SELECT COUNT(*) FROM DisenoMesaMigracion WHERE Id=1";
        if (existeAnterior && Convert.ToInt32(cmd.ExecuteScalar()) == 0)
        {
            cmd.CommandText = "SELECT COUNT(*) FROM pragma_table_info('DisenoEstacionSlot') WHERE name='Ancho'";
            bool ancho = Convert.ToInt32(cmd.ExecuteScalar()) > 0;
            cmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='DisenoEstacion'";
            bool nombres = Convert.ToInt32(cmd.ExecuteScalar()) > 0;
            string nombre = nombres ? "COALESCE((SELECT Nombre FROM DisenoEstacion d WHERE d.Estacion=s.Estacion), 'Diseño anterior')" : "'Diseño anterior'";
            cmd.CommandText = $"INSERT OR IGNORE INTO DisenoMesa (Linea, Estacion, Nombre, OrigenEstacion) SELECT 'Sin asignar', s.Estacion, {nombre}, s.Estacion FROM DisenoEstacionSlot s GROUP BY s.Estacion";
            cmd.ExecuteNonQuery();
            cmd.CommandText = $"INSERT OR IGNORE INTO DisenoMesaSlot (DisenoId, Slot, X, Y, Ancho) SELECT d.Id, s.Slot, s.X, s.Y, {(ancho ? "s.Ancho" : "165")} FROM DisenoEstacionSlot s JOIN DisenoMesa d ON d.OrigenEstacion=s.Estacion";
            cmd.ExecuteNonQuery();
        }
        cmd.CommandText = "INSERT OR IGNORE INTO DisenoMesaMigracion (Id) VALUES (1)";
        cmd.ExecuteNonQuery();
        cmd.CommandText = "SELECT COUNT(*) FROM pragma_table_info('DisenoMesa') WHERE name='NombreAnterior'";
        if (Convert.ToInt32(cmd.ExecuteScalar()) == 0)
        {
            cmd.CommandText = "ALTER TABLE DisenoMesa ADD COLUMN NombreAnterior TEXT";
            cmd.ExecuteNonQuery();
        }
        cmd.CommandText = "SELECT COUNT(*) FROM DisenoMesaMigracion WHERE Id=2";
        if (Convert.ToInt32(cmd.ExecuteScalar()) == 0)
        {
            cmd.CommandText = "SELECT Id, Linea, Estacion, Nombre FROM DisenoMesa ORDER BY Id";
            var anteriores = new List<(long Id, string Linea, int Estacion, string Nombre)>();
            using (var reader = cmd.ExecuteReader())
                while (reader.Read()) anteriores.Add((reader.GetInt64(0), reader.GetString(1), reader.GetInt32(2), reader.GetString(3)));
            foreach (var anterior in anteriores)
            {
                string nombre = anterior.Nombre.Trim();
                if (nombre.Length == 1 && char.ToUpperInvariant(nombre[0]) is >= 'A' and <= 'Z') continue;
                string letra = SiguienteLetra(con, anterior.Linea, anterior.Estacion, tx)
                    ?? throw new InvalidOperationException($"No hay letras disponibles para migrar los diseños de {anterior.Linea}, estación {anterior.Estacion}.");
                cmd.Parameters.Clear();
                cmd.CommandText = "UPDATE DisenoMesa SET NombreAnterior=Nombre, Nombre=$nombre WHERE Id=$id";
                cmd.Parameters.AddWithValue("$nombre", letra); cmd.Parameters.AddWithValue("$id", anterior.Id); cmd.ExecuteNonQuery();
            }
            cmd.Parameters.Clear(); cmd.CommandText = "INSERT INTO DisenoMesaMigracion (Id) VALUES (2)"; cmd.ExecuteNonQuery();
        }
        tx.Commit();
    }
}
