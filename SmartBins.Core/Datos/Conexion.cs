using Microsoft.Data.Sqlite;
using System.IO;

namespace SmartBins.Datos
{
    public static class AlmacenamientoLocal
    {
        public static string Raiz => Environment.GetEnvironmentVariable("SMARTBINS_CARPETA") is string ruta && !string.IsNullOrWhiteSpace(ruta)
            ? Path.GetFullPath(ruta) : AppContext.BaseDirectory;
        public static string Datos => Path.Combine(Raiz, "Datos");
        public static string Imagenes => Path.Combine(Raiz, "Imagenes");
        public static string ResolverRuta(string ruta) => string.IsNullOrWhiteSpace(ruta) ? ruta :
            Path.IsPathFullyQualified(ruta) ? ruta : Path.GetFullPath(Path.Combine(Raiz, ruta));
        public static string ResolverRutas(string rutas) => string.Join(";", (rutas ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries).Select(ResolverRuta));
        public static string GuardarRutas(string rutas) => string.Join(";", (rutas ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries).Select(r =>
            Path.IsPathFullyQualified(r) && Path.GetRelativePath(Raiz, r) is string rel && !Path.IsPathFullyQualified(rel) && !rel.StartsWith(".." + Path.DirectorySeparatorChar) ? rel : r));

        public static SqliteConnection Abrir()
        {
            SQLitePCL.Batteries_V2.Init();
            Directory.CreateDirectory(Datos);
            string archivo = Path.Combine(Datos, "SmartBins.db");
            if (!File.Exists(archivo)) CrearBase(archivo);
            var con = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = archivo, Pooling = false }.ToString());
            con.Open();
            return con;
        }

        private static void CrearBase(string archivo)
        {
            string temporal = archivo + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var con = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = temporal, Pooling = false }.ToString()))
                {
                    con.Open();
                    using var tx = con.BeginTransaction();
                    using var cmd = con.CreateCommand();
                    cmd.Transaction = tx;
                    cmd.CommandText = @"CREATE TABLE Bins (Codigo TEXT PRIMARY KEY, Descripcion TEXT);
CREATE TABLE Componentes (ComponenteID INTEGER PRIMARY KEY, Nombre TEXT, Descripcion TEXT, FotoRuta TEXT, NumeroParte TEXT, TiempoCiclo NUMERIC, Estatus TEXT);
CREATE TABLE Ensambles (Nombre TEXT PRIMARY KEY, NumeroParte TEXT, TiempoEstimado INTEGER, UnidadTrabajo TEXT, NumeroOperadoresDefault INTEGER);
CREATE TABLE SecuenciaEnsamble (SecuenciaID INTEGER PRIMARY KEY, EnsambleNombre TEXT, ComponenteID INTEGER, OrdenSecuencia INTEGER, TiempoEstimado NUMERIC, NombreComponente TEXT, EspecificacionComponente TEXT, EstacionAsignada INTEGER, Referencia TEXT, OrdenPrecedente INTEGER, ImagenRuta TEXT);";
                    cmd.ExecuteNonQuery();
                    tx.Commit();
                }
                try { File.Move(temporal, archivo); }
                catch (IOException) when (File.Exists(archivo)) { }
            }
            finally { if (File.Exists(temporal)) File.Delete(temporal); }
        }
    }

    internal class Conexion
    {
        public SqliteConnection ObtenerConexion() => AlmacenamientoLocal.Abrir();
    }
}
