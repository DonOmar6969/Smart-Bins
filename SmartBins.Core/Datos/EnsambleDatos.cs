using Microsoft.Data.Sqlite;
using SmartBins.Modelos;
using System.Windows;


namespace SmartBins.Datos
{
    public class EnsambleDatos
    {
        private readonly Conexion conexion = new Conexion();
        public List<Ensamble> ObtenerTodos()
        {
            List<Ensamble> lista = new List<Ensamble>();
            using (SqliteConnection con = conexion.ObtenerConexion())
            {

                string query = "SELECT Nombre, TiempoEstimado, UnidadTrabajo, NumeroOperadoresDefault FROM Ensambles";
                SqliteCommand cmd = new SqliteCommand(query, con);
                SqliteDataReader reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    lista.Add(new Ensamble
                    {
                        Nombre = reader["Nombre"].ToString(),
                        TiempoEstimado = reader["TiempoEstimado"] == DBNull.Value ? 0 : Convert.ToInt32(reader["TiempoEstimado"]),
                        UnidadTrabajo = reader["UnidadTrabajo"].ToString(),
                        NumeroOperadoresDefault = reader["NumeroOperadoresDefault"] == DBNull.Value ? 0 : Convert.ToInt32(reader["NumeroOperadoresDefault"])
                    });
                }
            }
            lista.ForEach(Servicios.ControlEnsambleService.Aplicar);
            return lista;
        }

        public void Agregar(Ensamble ensamble)
        {
            using (SqliteConnection con = conexion.ObtenerConexion())
            {

                string query = "INSERT INTO Ensambles (Nombre, NumeroParte, TiempoEstimado, UnidadTrabajo, NumeroOperadoresDefault) VALUES (@Nombre, @NumeroParte, @TiempoEstimado, @UnidadTrabajo, @NumeroOperadoresDefault)";
                SqliteCommand cmd = new SqliteCommand(query, con);
                cmd.Parameters.AddWithValue("@Nombre", ensamble.Nombre);
                cmd.Parameters.AddWithValue("@NumeroParte", ensamble.NumeroParte ?? (object)DBNull.Value);
                cmd.Parameters.AddWithValue("@TiempoEstimado", ensamble.TiempoEstimado == 0 ? (object)DBNull.Value : ensamble.TiempoEstimado);
                cmd.Parameters.AddWithValue("@UnidadTrabajo", ensamble.UnidadTrabajo ?? (object)DBNull.Value);
                cmd.Parameters.AddWithValue("@NumeroOperadoresDefault", ensamble.NumeroOperadoresDefault == 0 ? (object)DBNull.Value : ensamble.NumeroOperadoresDefault);
                cmd.ExecuteNonQuery();
            }
        }
        public List<Ensamble> ObtenerPorFiltro(string nombre, string unidadTrabajo)
        {
            List<Ensamble> lista = new List<Ensamble>();
            using (SqliteConnection con = conexion.ObtenerConexion())
            {

                string query = "SELECT Nombre, TiempoEstimado, UnidadTrabajo, NumeroOperadoresDefault FROM Ensambles WHERE 1=1";

                if (!string.IsNullOrWhiteSpace(nombre))
                    query += " AND Nombre LIKE @Nombre";
                if (!string.IsNullOrWhiteSpace(unidadTrabajo))
                    query += " AND UnidadTrabajo = @UnidadTrabajo";

                SqliteCommand cmd = new SqliteCommand(query, con);

                if (!string.IsNullOrWhiteSpace(nombre))
                    cmd.Parameters.AddWithValue("@Nombre", "%" + nombre + "%");
                if (!string.IsNullOrWhiteSpace(unidadTrabajo))
                    cmd.Parameters.AddWithValue("@UnidadTrabajo", unidadTrabajo);

                SqliteDataReader reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    lista.Add(new Ensamble
                    {
                        Nombre = reader["Nombre"].ToString(),
                        TiempoEstimado = reader["TiempoEstimado"] == DBNull.Value ? 0 : Convert.ToInt32(reader["TiempoEstimado"]),
                        UnidadTrabajo = reader["UnidadTrabajo"].ToString(),
                        NumeroOperadoresDefault = reader["NumeroOperadoresDefault"] == DBNull.Value ? 0 : Convert.ToInt32(reader["NumeroOperadoresDefault"])
                    });
                }
            }
            lista.ForEach(Servicios.ControlEnsambleService.Aplicar);
            return lista;
        }
        public void Actualizar(Ensamble ensamble)
        {
            using (SqliteConnection con = conexion.ObtenerConexion())
            {

                string query = "UPDATE Ensambles SET TiempoEstimado = @TiempoEstimado, UnidadTrabajo = @UnidadTrabajo, NumeroOperadoresDefault = @NumeroOperadoresDefault WHERE Nombre = @Nombre";
                SqliteCommand cmd = new SqliteCommand(query, con);
                cmd.Parameters.AddWithValue("@Nombre", ensamble.Nombre);
                cmd.Parameters.AddWithValue("@TiempoEstimado", ensamble.TiempoEstimado);
                cmd.Parameters.AddWithValue("@UnidadTrabajo", ensamble.UnidadTrabajo ?? (object)DBNull.Value);
                cmd.Parameters.AddWithValue("@NumeroOperadoresDefault", ensamble.NumeroOperadoresDefault);
                cmd.ExecuteNonQuery();
            }
        }
        public bool Existe(string nombre)
        {
            using (SqliteConnection con = conexion.ObtenerConexion())
            {

                string query = "SELECT COUNT(*) FROM Ensambles WHERE Nombre = @Nombre";
                SqliteCommand cmd = new SqliteCommand(query, con);
                cmd.Parameters.AddWithValue("@Nombre", nombre);
                return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
            }
        }
        public void Eliminar(string nombre)
        {
            using (SqliteConnection con = conexion.ObtenerConexion())
            {

                string query = "DELETE FROM Ensambles WHERE Nombre = @Nombre";
                SqliteCommand cmd = new SqliteCommand(query, con);
                cmd.Parameters.AddWithValue("@Nombre", nombre);
                cmd.ExecuteNonQuery();
            }
        }
    }
}
