using Microsoft.Data.Sqlite;
using SmartBins.Modelos;
using System.Windows;

namespace SmartBins.Datos
{
    public class SecuenciaEnsambleDatos
    {
        private readonly Conexion conexion = new Conexion();

        public void AgregarLista(List<SecuenciaEnsamble> lista)
        {
            using (SqliteConnection con = conexion.ObtenerConexion())
            {
                using var transaccion = con.BeginTransaction();
                foreach (var item in lista)
                {
                    string query =  @"INSERT INTO SecuenciaEnsamble
                                    (EnsambleNombre, ComponenteID,
                                    OrdenSecuencia, TiempoEstimado,
                                    NombreComponente,
                                    EspecificacionComponente,
                                    EstacionAsignada,
                                    Referencia,
                                    OrdenPrecedente,
                                    ImagenRuta)
                                    VALUES
                                    (@EnsambleNombre,
                                    @ComponenteID,
                                    @OrdenSecuencia,
                                    @TiempoEstimado,
                                    @NombreComponente,
                                    @EspecificacionComponente,
                                    @EstacionAsignada,
                                    @Referencia,
                                    @OrdenPrecedente,
                                    @ImagenRuta)";
                    using SqliteCommand cmd = new SqliteCommand(query, con, transaccion);
                    cmd.Parameters.AddWithValue("@ImagenRuta", string.IsNullOrWhiteSpace(item.ImagenRuta) ? (object)DBNull.Value : AlmacenamientoLocal.GuardarRutas(item.ImagenRuta));
                    cmd.Parameters.AddWithValue("@EnsambleNombre", item.EnsambleNombre);
                    cmd.Parameters.AddWithValue("@ComponenteID", item.ComponenteID);
                    cmd.Parameters.AddWithValue("@OrdenSecuencia", item.OrdenSecuencia);
                    cmd.Parameters.AddWithValue("@TiempoEstimado", item.TiempoEstimado);
                    cmd.Parameters.AddWithValue("@NombreComponente", item.NombreComponente);
                    cmd.Parameters.AddWithValue("@EspecificacionComponente", item.EspecificacionComponente);
                    cmd.Parameters.AddWithValue("@EstacionAsignada", item.EstacionAsignada);
                    cmd.Parameters.AddWithValue("@Referencia", string.IsNullOrWhiteSpace(item.Referencia) ? (object)DBNull.Value : item.Referencia);
                    cmd.Parameters.AddWithValue("@OrdenPrecedente", item.OrdenPrecedente == 0 ? (object)DBNull.Value : item.OrdenPrecedente);
                    cmd.ExecuteNonQuery();
                }
                transaccion.Commit();
            }
        }

        public List<SecuenciaEnsamble> ObtenerPorEnsamble(string ensambleNombre)
        {
            List<SecuenciaEnsamble> lista = new List<SecuenciaEnsamble>();
            try
            {
                using (SqliteConnection con = conexion.ObtenerConexion())
                {

                    // El número de parte no se replica en la secuencia. Se resuelve a
                    // partir de ComponenteID para que las secuencias ya guardadas sigan
                    // mostrando el dato sin necesitar una migración destructiva.
                    string query = @"SELECT s.SecuenciaID, s.EnsambleNombre, s.ComponenteID,
                                            s.OrdenSecuencia, s.TiempoEstimado,
                                            s.NombreComponente, s.EspecificacionComponente,
                                            s.EstacionAsignada, s.Referencia,
                                            s.OrdenPrecedente, s.ImagenRuta,
                                            COALESCE(c.NumeroParte, '') AS NumeroParte
                                     FROM SecuenciaEnsamble s
                                     LEFT JOIN Componentes c ON c.ComponenteID = s.ComponenteID
                                     WHERE s.EnsambleNombre = @EnsambleNombre
                                     ORDER BY s.OrdenSecuencia";
                    SqliteCommand cmd = new SqliteCommand(query, con);
                    cmd.Parameters.AddWithValue("@EnsambleNombre", ensambleNombre);
                    SqliteDataReader reader = cmd.ExecuteReader();
                    while (reader.Read())
                    {

                        lista.Add(new SecuenciaEnsamble
                        {
                            SecuenciaID = Convert.ToInt32(reader["SecuenciaID"]),
                            EnsambleNombre = reader["EnsambleNombre"].ToString(),
                            ComponenteID = Convert.ToInt32(reader["ComponenteID"]),
                            NumeroParte = reader["NumeroParte"]?.ToString() ?? string.Empty,
                            OrdenSecuencia = Convert.ToInt32(reader["OrdenSecuencia"]),
                            TiempoEstimado = Convert.ToDecimal(reader["TiempoEstimado"]),
                            NombreComponente = reader["NombreComponente"].ToString(),
                            EspecificacionComponente = reader["EspecificacionComponente"].ToString(),
                            EstacionAsignada = Convert.ToInt32(reader["EstacionAsignada"]),
                            Referencia = reader["Referencia"] == DBNull.Value ? null : reader["Referencia"].ToString(),
                            OrdenPrecedente = reader["OrdenPrecedente"] == DBNull.Value ? 0 : Convert.ToInt32(reader["OrdenPrecedente"]),
                            ImagenRuta = reader["ImagenRuta"] == DBNull.Value ? null : AlmacenamientoLocal.ResolverRutas(reader["ImagenRuta"].ToString() ?? "")
                        });

                    }
                }
            }
            catch //
            {
                global::SmartBins.Servicios.DialogoSmart.Mostrar("Error: al leer la secuencia de ensamble. Verifique que los datos en la base de datos sean correctos.", "Error de secuencia", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            return lista;
        }

        public void EliminarPorEnsamble(string ensambleNombre)
        {
            using (SqliteConnection con = conexion.ObtenerConexion())
            {

                string query = "DELETE FROM SecuenciaEnsamble WHERE EnsambleNombre = @EnsambleNombre";
                SqliteCommand cmd = new SqliteCommand(query, con);
                cmd.Parameters.AddWithValue("@EnsambleNombre", ensambleNombre);
                cmd.ExecuteNonQuery();
            }
        }
    }
}
