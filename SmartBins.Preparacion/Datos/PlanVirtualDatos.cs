using Microsoft.Data.Sqlite;
using SmartBins.Datos;

namespace SmartBins.Preparacion.Datos;

public sealed record SlotVirtual(int Numero, double X, double Y, double Ancho);
public sealed record AsignacionVirtual(int Orden, string NumeroParte, int Slot);
public sealed record EstacionVirtual(long Id, string Linea, int Estacion, string Distribucion, List<SlotVirtual> Slots);
public sealed record PreparacionPendiente(string Modelo, int EstacionModelo, string Linea, int EstacionFisica, string Distribucion, DateTimeOffset? Actualizada, int Asignados);

public sealed class PlanVirtualDatos
{
    private static void Preparar(SqliteConnection con)
    {
        using var tx = con.BeginTransaction();
        using var cmd = con.CreateCommand(); cmd.Transaction = tx;
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS PreparacionVirtualEstacion (
                Modelo TEXT NOT NULL, EstacionModelo INTEGER NOT NULL, DisenoId INTEGER NOT NULL,
                PRIMARY KEY (Modelo, EstacionModelo));
            CREATE TABLE IF NOT EXISTS PreparacionVirtualBin (
                Modelo TEXT NOT NULL, EstacionModelo INTEGER NOT NULL, Orden INTEGER NOT NULL,
                Bin TEXT NOT NULL COLLATE NOCASE, NumeroParte TEXT NOT NULL, Slot INTEGER NOT NULL,
                PRIMARY KEY (Modelo, EstacionModelo, Orden),
                UNIQUE (Modelo, Bin), UNIQUE (Modelo, EstacionModelo, Slot));
            CREATE TABLE IF NOT EXISTS PreparacionVirtualSlot (
                Modelo TEXT NOT NULL, EstacionModelo INTEGER NOT NULL, Slot INTEGER NOT NULL,
                X REAL NOT NULL, Y REAL NOT NULL, Ancho REAL NOT NULL,
                PRIMARY KEY (Modelo, EstacionModelo, Slot));
            CREATE TABLE IF NOT EXISTS PreparacionVirtualMaterial (
                Modelo TEXT NOT NULL, EstacionModelo INTEGER NOT NULL, Orden INTEGER NOT NULL,
                NumeroParte TEXT NOT NULL, Slot INTEGER NOT NULL,
                PRIMARY KEY (Modelo, EstacionModelo, Orden), UNIQUE (Modelo, EstacionModelo, Slot));
            CREATE TABLE IF NOT EXISTS PreparacionVirtualMigracion (Id INTEGER PRIMARY KEY);
            """;
        cmd.ExecuteNonQuery();
        cmd.CommandText = "SELECT COUNT(*) FROM pragma_table_info('PreparacionVirtualEstacion') WHERE name='ActualizadoUtc'";
        if (Convert.ToInt32(cmd.ExecuteScalar()) == 0)
        {
            cmd.CommandText = "ALTER TABLE PreparacionVirtualEstacion ADD COLUMN ActualizadoUtc TEXT";
            cmd.ExecuteNonQuery();
        }
        cmd.CommandText = "SELECT COUNT(*) FROM PreparacionVirtualMigracion WHERE Id=1";
        if (Convert.ToInt32(cmd.ExecuteScalar()) == 0)
        {
            cmd.CommandText = "INSERT OR IGNORE INTO PreparacionVirtualMaterial (Modelo,EstacionModelo,Orden,NumeroParte,Slot) SELECT Modelo,EstacionModelo,Orden,NumeroParte,Slot FROM PreparacionVirtualBin; INSERT INTO PreparacionVirtualMigracion (Id) VALUES (1)";
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
    }

    public List<PreparacionPendiente> ObtenerPreparacionesPendientes()
    {
        using var con = AlmacenamientoLocal.Abrir(); Preparar(con);
        using var cmd = con.CreateCommand();
        cmd.CommandText = """
            SELECT p.Modelo,p.EstacionModelo,COALESCE(d.Linea,'Diseño no disponible'),
                   COALESCE(d.Estacion,0),COALESCE(d.Nombre,'?'),p.ActualizadoUtc,
                   (SELECT COUNT(*) FROM PreparacionVirtualMaterial m WHERE m.Modelo=p.Modelo AND m.EstacionModelo=p.EstacionModelo)
            FROM PreparacionVirtualEstacion p LEFT JOIN DisenoMesa d ON d.Id=p.DisenoId
            ORDER BY p.ActualizadoUtc DESC,p.Modelo,p.EstacionModelo
            """;
        using var reader = cmd.ExecuteReader(); var lista = new List<PreparacionPendiente>();
        while (reader.Read())
        {
            DateTimeOffset? fecha = !reader.IsDBNull(5) && DateTimeOffset.TryParse(reader.GetString(5), out var valor) ? valor : null;
            lista.Add(new PreparacionPendiente(reader.GetString(0), reader.GetInt32(1), reader.GetString(2), reader.GetInt32(3), reader.GetString(4), fecha, reader.GetInt32(6)));
        }
        return lista;
    }

    public bool EliminarPreparacion(string modelo, int estacion)
    {
        using var con = AlmacenamientoLocal.Abrir(); Preparar(con);
        using var tx = con.BeginTransaction();
        using var cmd = con.CreateCommand(); cmd.Transaction = tx;
        cmd.Parameters.AddWithValue("$m", modelo); cmd.Parameters.AddWithValue("$e", estacion);
        cmd.CommandText = "DELETE FROM PreparacionVirtualMaterial WHERE Modelo=$m AND EstacionModelo=$e";
        cmd.ExecuteNonQuery();
        cmd.CommandText = "DELETE FROM PreparacionVirtualSlot WHERE Modelo=$m AND EstacionModelo=$e";
        cmd.ExecuteNonQuery();
        cmd.CommandText = "DELETE FROM PreparacionVirtualEstacion WHERE Modelo=$m AND EstacionModelo=$e";
        bool eliminada = cmd.ExecuteNonQuery() > 0;
        tx.Commit();
        return eliminada;
    }

    private static void MarcarActualizacion(SqliteConnection con, SqliteTransaction tx, string modelo, int estacion)
    {
        using var cmd = con.CreateCommand(); cmd.Transaction = tx;
        cmd.CommandText = "UPDATE PreparacionVirtualEstacion SET ActualizadoUtc=$fecha WHERE Modelo=$m AND EstacionModelo=$e";
        cmd.Parameters.AddWithValue("$fecha", DateTimeOffset.UtcNow.ToString("O"));
        cmd.Parameters.AddWithValue("$m", modelo); cmd.Parameters.AddWithValue("$e", estacion); cmd.ExecuteNonQuery();
    }

    public EstacionVirtual ObtenerDiseno(long id)
    {
        using var con = AlmacenamientoLocal.Abrir();
        using var cmd = con.CreateCommand();
        cmd.CommandText = "SELECT Linea, Estacion, Nombre FROM DisenoMesa WHERE Id=$id";
        cmd.Parameters.AddWithValue("$id", id);
        string linea, nombre; int estacion;
        using (var r = cmd.ExecuteReader())
        {
            if (!r.Read()) throw new InvalidOperationException("El diseño seleccionado ya no existe.");
            linea = r.GetString(0); estacion = r.GetInt32(1); nombre = r.GetString(2);
        }
        cmd.CommandText = "SELECT Slot, X, Y, Ancho FROM DisenoMesaSlot WHERE DisenoId=$id ORDER BY Slot";
        using var lector = cmd.ExecuteReader();
        var slots = new List<SlotVirtual>();
        while (lector.Read()) slots.Add(new SlotVirtual(lector.GetInt32(0), lector.GetDouble(1), lector.GetDouble(2), lector.GetDouble(3)));
        return new EstacionVirtual(id, linea, estacion, nombre, slots);
    }

    public long? ObtenerDisenoGuardado(string modelo, int estacion)
    {
        using var con = AlmacenamientoLocal.Abrir(); Preparar(con);
        using var cmd = con.CreateCommand(); cmd.CommandText = "SELECT DisenoId FROM PreparacionVirtualEstacion WHERE Modelo=$m AND EstacionModelo=$e";
        cmd.Parameters.AddWithValue("$m", modelo); cmd.Parameters.AddWithValue("$e", estacion);
        object? valor = cmd.ExecuteScalar(); return valor == null ? null : Convert.ToInt64(valor);
    }

    public EstacionVirtual? ObtenerDisenoPreparado(string modelo, int estacion)
    {
        long? id = ObtenerDisenoGuardado(modelo, estacion);
        if (!id.HasValue) return null;
        EstacionVirtual diseno = ObtenerDiseno(id.Value);
        using var con = AlmacenamientoLocal.Abrir(); Preparar(con);
        using var cmd = con.CreateCommand();
        cmd.CommandText = "SELECT Slot, X, Y, Ancho FROM PreparacionVirtualSlot WHERE Modelo=$m AND EstacionModelo=$e ORDER BY Slot";
        cmd.Parameters.AddWithValue("$m", modelo); cmd.Parameters.AddWithValue("$e", estacion);
        using var lector = cmd.ExecuteReader(); var slots = new List<SlotVirtual>();
        while (lector.Read()) slots.Add(new SlotVirtual(lector.GetInt32(0), lector.GetDouble(1), lector.GetDouble(2), lector.GetDouble(3)));
        return diseno with { Slots = slots };
    }

    public List<AsignacionVirtual> ObtenerAsignaciones(string modelo, int estacion)
    {
        using var con = AlmacenamientoLocal.Abrir(); Preparar(con);
        using var cmd = con.CreateCommand(); cmd.CommandText = "SELECT Orden, NumeroParte, Slot FROM PreparacionVirtualMaterial WHERE Modelo=$m AND EstacionModelo=$e ORDER BY Orden";
        cmd.Parameters.AddWithValue("$m", modelo); cmd.Parameters.AddWithValue("$e", estacion);
        using var r = cmd.ExecuteReader(); var lista = new List<AsignacionVirtual>();
        while (r.Read()) lista.Add(new AsignacionVirtual(r.GetInt32(0), r.GetString(1), r.GetInt32(2)));
        return lista;
    }

    public void ElegirDiseno(string modelo, int estacion, long id, bool reemplazar)
    {
        using var con = AlmacenamientoLocal.Abrir(); Preparar(con); using var tx = con.BeginTransaction();
        using var cmd = con.CreateCommand(); cmd.Transaction = tx;
        cmd.CommandText = "SELECT DisenoId FROM PreparacionVirtualEstacion WHERE Modelo=$m AND EstacionModelo=$e";
        cmd.Parameters.AddWithValue("$m", modelo); cmd.Parameters.AddWithValue("$e", estacion);
        object? anterior = cmd.ExecuteScalar();
        if (anterior != null && Convert.ToInt64(anterior) != id)
        {
            if (!reemplazar) throw new InvalidOperationException("Confirma el cambio de diseño.");
            cmd.CommandText = "DELETE FROM PreparacionVirtualMaterial WHERE Modelo=$m AND EstacionModelo=$e"; cmd.ExecuteNonQuery();
        }
        if (anterior == null || Convert.ToInt64(anterior) != id)
        {
            cmd.CommandText = "DELETE FROM PreparacionVirtualSlot WHERE Modelo=$m AND EstacionModelo=$e"; cmd.ExecuteNonQuery();
            cmd.CommandText = "INSERT INTO PreparacionVirtualSlot (Modelo,EstacionModelo,Slot,X,Y,Ancho) SELECT $m,$e,Slot,X,Y,Ancho FROM DisenoMesaSlot WHERE DisenoId=$id";
            cmd.Parameters.AddWithValue("$id", id);
            if (cmd.ExecuteNonQuery() == 0) throw new InvalidOperationException("El diseño seleccionado no tiene slots.");
        }
        cmd.CommandText = "INSERT INTO PreparacionVirtualEstacion (Modelo,EstacionModelo,DisenoId) VALUES ($m,$e,$id) ON CONFLICT(Modelo,EstacionModelo) DO UPDATE SET DisenoId=excluded.DisenoId";
        if (!cmd.Parameters.Contains("$id")) cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery(); MarcarActualizacion(con, tx, modelo, estacion); tx.Commit();
    }

    public void GuardarAsignacion(string modelo, int estacion, long diseno, int orden, string parte, int slot)
    {
        using var con = AlmacenamientoLocal.Abrir(); Preparar(con); using var tx = con.BeginTransaction();
        using var cmd = con.CreateCommand(); cmd.Transaction = tx;
        cmd.CommandText = "SELECT COUNT(*) FROM PreparacionVirtualEstacion p JOIN PreparacionVirtualSlot s ON s.Modelo=p.Modelo AND s.EstacionModelo=p.EstacionModelo WHERE p.Modelo=$m AND p.EstacionModelo=$e AND p.DisenoId=$d AND s.Slot=$s";
        cmd.Parameters.AddWithValue("$m", modelo); cmd.Parameters.AddWithValue("$e", estacion); cmd.Parameters.AddWithValue("$d", diseno); cmd.Parameters.AddWithValue("$s", slot);
        if (Convert.ToInt32(cmd.ExecuteScalar()) != 1) throw new InvalidOperationException("El slot ya no pertenece al diseño seleccionado.");
        cmd.CommandText = "INSERT INTO PreparacionVirtualMaterial (Modelo,EstacionModelo,Orden,NumeroParte,Slot) VALUES ($m,$e,$o,$p,$s)";
        cmd.Parameters.AddWithValue("$o", orden); cmd.Parameters.AddWithValue("$p", parte);
        try { cmd.ExecuteNonQuery(); MarcarActualizacion(con, tx, modelo, estacion); tx.Commit(); }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19) { throw new InvalidOperationException("El componente o el slot ya están asignados en esta preparación.", ex); }
    }

    public void QuitarAsignacion(string modelo, int estacion, int orden)
    {
        using var con = AlmacenamientoLocal.Abrir(); Preparar(con); using var tx = con.BeginTransaction();
        using var cmd = con.CreateCommand(); cmd.Transaction = tx; cmd.CommandText = "DELETE FROM PreparacionVirtualMaterial WHERE Modelo=$m AND EstacionModelo=$e AND Orden=$o";
        cmd.Parameters.AddWithValue("$m", modelo); cmd.Parameters.AddWithValue("$e", estacion); cmd.Parameters.AddWithValue("$o", orden);
        if (cmd.ExecuteNonQuery() > 0) MarcarActualizacion(con, tx, modelo, estacion);
        tx.Commit();
    }
}
