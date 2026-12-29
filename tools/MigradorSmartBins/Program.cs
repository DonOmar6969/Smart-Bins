using System.Data;
using System.Globalization;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;

// CAMBIA ESTA CADENA por la conexión de SQL Server en la computadora del trabajo.
// La cuenta necesita permisos de lectura de las tablas del esquema SB.
const string cadenaSqlServer = @"Server=(localdb)\MSSQLLocalDB;Database=SmartBins;Integrated Security=True;TrustServerCertificate=True;";

// La carpeta se crea en el escritorio del usuario. No se sobrescribe si ya existe.
string escritorio = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
string destino = Path.Combine(escritorio, "SmartBins_migrado");
string temporal = Path.Combine(escritorio, $"SmartBins_temporal_{Guid.NewGuid():N}");
string[] tablas = ["Bins", "Componentes", "Ensambles", "SecuenciaEnsamble"];

try
{
    // Inicializa el proveedor nativo antes de abrir la base SQLite.
    SQLitePCL.Batteries_V2.Init();

    if (Directory.Exists(destino) || File.Exists(destino))
        throw new IOException($"Ya existe el destino: {destino}. Elige otra ubicación o nombre.");

    Directory.CreateDirectory(Path.Combine(temporal, "Datos"));
    string carpetaImagenes = Path.Combine(temporal, "Imagenes");
    Directory.CreateDirectory(carpetaImagenes);
    var imagenes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    using (var origen = new SqlConnection(cadenaSqlServer))
    using (var sqlite = new SqliteConnection(new SqliteConnectionStringBuilder
    {
        DataSource = Path.Combine(temporal, "Datos", "SmartBins.db"),
        Pooling = false
    }.ToString()))
    {
        origen.Open();
        sqlite.Open();
        using var transaccion = sqlite.BeginTransaction();

        foreach (string tabla in tablas)
        {
            var columnas = ObtenerColumnas(origen, tabla);
            if (columnas.Count == 0)
                throw new InvalidOperationException($"No se encontró SB.{tabla} o faltan permisos para leerla.");

            var definiciones = columnas.Select(c => $"{Identificador(c.Nombre)} {TipoSqlite(c.Tipo)}" +
                (c.Nullable ? "" : " NOT NULL")).ToList();
            var claves = columnas.Where(c => c.OrdenClave > 0).OrderBy(c => c.OrdenClave).ToList();
            if (claves.Count > 0)
                definiciones.Add("PRIMARY KEY (" + string.Join(", ", claves.Select(c => Identificador(c.Nombre))) + ")");
            using (var crear = sqlite.CreateCommand())
            {
                crear.Transaction = transaccion;
                crear.CommandText = $"CREATE TABLE {Identificador(tabla)} ({string.Join(", ", definiciones)})";
                crear.ExecuteNonQuery();
            }

            using var consulta = origen.CreateCommand();
            consulta.CommandText = $"SELECT {string.Join(", ", columnas.Select(c => Corchetes(c.Nombre)))} FROM [SB].{Corchetes(tabla)}";
            using var lector = consulta.ExecuteReader();
            using var insertar = sqlite.CreateCommand();
            insertar.Transaction = transaccion;
            insertar.CommandText = $"INSERT INTO {Identificador(tabla)} VALUES ({string.Join(", ", columnas.Select((_, i) => "$p" + i))})";
            for (int i = 0; i < columnas.Count; i++) insertar.Parameters.AddWithValue("$p" + i, DBNull.Value);
            int total = 0;
            while (lector.Read())
            {
                for (int i = 0; i < columnas.Count; i++)
                {
                    object valor = lector.GetValue(i);
                    if (valor != DBNull.Value &&
                        ((tabla == "Componentes" && columnas[i].Nombre.Equals("FotoRuta", StringComparison.OrdinalIgnoreCase)) ||
                         (tabla == "SecuenciaEnsamble" && columnas[i].Nombre.Equals("ImagenRuta", StringComparison.OrdinalIgnoreCase))))
                        valor = CopiarImagenes(Convert.ToString(valor) ?? "", carpetaImagenes, imagenes);
                    insertar.Parameters[i].Value = ConvertirValor(valor);
                }
                insertar.ExecuteNonQuery();
                total++;
            }
            using var contar = sqlite.CreateCommand();
            contar.Transaction = transaccion;
            contar.CommandText = $"SELECT COUNT(*) FROM {Identificador(tabla)}";
            if (Convert.ToInt64(contar.ExecuteScalar()) != total)
                throw new InvalidOperationException($"No coincide el número de filas de {tabla}.");
            Console.WriteLine($"{tabla}: {total} filas copiadas");
        }

        using (var comprobar = sqlite.CreateCommand())
        {
            comprobar.Transaction = transaccion;
            comprobar.CommandText = "PRAGMA integrity_check";
            if (!string.Equals(Convert.ToString(comprobar.ExecuteScalar()), "ok", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Falló la comprobación de integridad de SQLite.");
        }
        transaccion.Commit();
    }

    Directory.Move(temporal, destino);
    Console.WriteLine($"Migración terminada: {destino}");
    Console.WriteLine($"Imágenes copiadas: {imagenes.Count}");
}
catch (Exception ex)
{
    Console.Error.WriteLine($"No se completó la migración: {ex.Message}");
    if (Directory.Exists(temporal))
    {
        try { Directory.Delete(temporal, recursive: true); }
        catch (Exception limpieza) { Console.Error.WriteLine($"No se pudo borrar la carpeta temporal {temporal}: {limpieza.Message}"); }
    }
    Environment.ExitCode = 1;
}

static List<Columna> ObtenerColumnas(SqlConnection conexion, string tabla)
{
    using var comando = conexion.CreateCommand();
    comando.CommandText = @"SELECT c.name, t.name, c.is_nullable, COALESCE(ic.key_ordinal, 0)
        FROM sys.columns c
        JOIN sys.tables tb ON tb.object_id = c.object_id
        JOIN sys.schemas s ON s.schema_id = tb.schema_id
        JOIN sys.types t ON t.user_type_id = c.user_type_id
        LEFT JOIN sys.indexes ix ON ix.object_id = tb.object_id AND ix.is_primary_key = 1
        LEFT JOIN sys.index_columns ic ON ic.object_id = c.object_id AND ic.column_id = c.column_id AND ic.index_id = ix.index_id
        WHERE s.name = 'SB' AND tb.name = @tabla ORDER BY c.column_id";
    comando.Parameters.Add("@tabla", SqlDbType.NVarChar, 128).Value = tabla;
    using var lector = comando.ExecuteReader();
    var columnas = new List<Columna>();
    while (lector.Read()) columnas.Add(new(lector.GetString(0), lector.GetString(1), lector.GetBoolean(2), Convert.ToInt32(lector.GetValue(3))));
    return columnas;
}

static string Identificador(string nombre) => "\"" + nombre.Replace("\"", "\"\"") + "\"";
static string Corchetes(string nombre) => "[" + nombre.Replace("]", "]]") + "]";
static string TipoSqlite(string tipo) => tipo.ToLowerInvariant() switch
{
    "tinyint" or "smallint" or "int" or "bigint" or "bit" => "INTEGER",
    "real" or "float" => "REAL",
    "decimal" or "numeric" or "money" or "smallmoney" => "NUMERIC",
    "binary" or "varbinary" or "image" or "timestamp" or "rowversion" => "BLOB",
    _ => "TEXT"
};
static object ConvertirValor(object valor) => valor switch
{
    DBNull => DBNull.Value,
    decimal numero => numero.ToString(CultureInfo.InvariantCulture),
    DateTime fecha => fecha.ToString("O", CultureInfo.InvariantCulture),
    DateTimeOffset fecha => fecha.ToString("O", CultureInfo.InvariantCulture),
    TimeSpan hora => hora.ToString("c", CultureInfo.InvariantCulture),
    Guid id => id.ToString(),
    _ => valor
};
static string CopiarImagenes(string valor, string carpeta, Dictionary<string, string> imagenes)
{
    var resultado = new List<string>();
    foreach (string texto in valor.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
    {
        if (!Path.IsPathFullyQualified(texto)) throw new IOException($"La ruta de imagen no es absoluta: {texto}");
        string ruta = Path.GetFullPath(texto);
        if (!File.Exists(ruta)) throw new FileNotFoundException($"No se encontró la imagen: {ruta}");
        if (!imagenes.TryGetValue(ruta, out string? relativa))
        {
            string nombre = $"{imagenes.Count + 1:D6}_{Path.GetFileName(ruta)}";
            File.Copy(ruta, Path.Combine(carpeta, nombre));
            relativa = $"Imagenes/{nombre}";
            imagenes.Add(ruta, relativa);
        }
        resultado.Add(relativa);
    }
    return string.Join(";", resultado);
}

record Columna(string Nombre, string Tipo, bool Nullable, int OrdenClave);
