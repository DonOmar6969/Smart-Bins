using SmartBins.Datos;
using SmartBins.Modelos;
using Xunit;

[Collection("Almacenamiento local")]
public class AlmacenamientoLocalTests
{
    [Fact]
    public void CreaBaseYGuardaDatosConRutasPortables()
    {
        string carpeta = Path.Combine(Path.GetTempPath(), "smartbins-test-" + Guid.NewGuid());
        string? anterior = Environment.GetEnvironmentVariable("SMARTBINS_CARPETA");
        Environment.SetEnvironmentVariable("SMARTBINS_CARPETA", carpeta);
        try
        {
            string foto = Path.Combine(carpeta, "Imagenes", "foto.png");
            var componentes = new ComponentesDatos();
            Assert.True(componentes.Agregar(new Componente { Nombre = "Resistencia", NumeroParte = "P1", FotoRuta = foto, TiempoCiclo = 2, Estatus = "Actualizado" }));
            Assert.False(componentes.Agregar(new Componente { Nombre = "Otro", NumeroParte = " p1 " }));
            var componente = componentes.ObtenerPorNumeroParte("P1");
            Assert.Equal(foto, componente.FotoRuta);
            using (var con = AlmacenamientoLocal.Abrir())
            using (var cmd = con.CreateCommand())
            {
                cmd.CommandText = "SELECT FotoRuta FROM Componentes";
                Assert.Equal(Path.Combine("Imagenes", "foto.png"), cmd.ExecuteScalar());
            }
            var secuencias = new SecuenciaEnsambleDatos();
            secuencias.AgregarLista([new SecuenciaEnsamble { EnsambleNombre = "Modelo", ComponenteID = componente.ComponenteID, NombreComponente = "Resistencia", EspecificacionComponente = "Prueba", OrdenSecuencia = 1, EstacionAsignada = 2, TiempoEstimado = 2, ImagenRuta = foto }]);
            var paso = Assert.Single(secuencias.ObtenerPorEnsamble("Modelo"));
            Assert.Equal("P1", paso.NumeroParte);
            Assert.Equal(2, paso.EstacionAsignada);
            Assert.Equal(foto, paso.ImagenRuta);
        }
        finally
        {
            Environment.SetEnvironmentVariable("SMARTBINS_CARPETA", anterior);
            if (Directory.Exists(carpeta)) Directory.Delete(carpeta, true);
        }
    }
}
