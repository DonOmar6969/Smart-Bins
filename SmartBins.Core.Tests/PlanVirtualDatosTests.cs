using SmartBins.Datos;
using SmartBins.Preparacion.Datos;
using Xunit;

[CollectionDefinition("Almacenamiento local", DisableParallelization = true)]
public class ColeccionAlmacenamiento { }

[Collection("Almacenamiento local")]
public class PlanVirtualDatosTests
{
    [Fact]
    public void MigraAsignacionesAnterioresSinReintroducirlasAlQuitarlas()
    {
        string carpeta = Path.Combine(Path.GetTempPath(), "smartbins-virtual-" + Guid.NewGuid());
        string? anterior = Environment.GetEnvironmentVariable("SMARTBINS_CARPETA");
        Environment.SetEnvironmentVariable("SMARTBINS_CARPETA", carpeta);
        try
        {
            using (var con = AlmacenamientoLocal.Abrir())
            using (var cmd = con.CreateCommand())
            {
                cmd.CommandText = "CREATE TABLE PreparacionVirtualBin (Modelo TEXT, EstacionModelo INTEGER, Orden INTEGER, Bin TEXT, NumeroParte TEXT, Slot INTEGER); INSERT INTO PreparacionVirtualBin VALUES ('M',1,2,'BIN-ANTERIOR','P1',3)";
                cmd.ExecuteNonQuery();
            }
            var servicio = new PlanVirtualDatos();
            Assert.Equal("P1", Assert.Single(servicio.ObtenerAsignaciones("M", 1)).NumeroParte);
            servicio.QuitarAsignacion("M", 1, 2);
            Assert.Empty(servicio.ObtenerAsignaciones("M", 1));
            using var con2 = AlmacenamientoLocal.Abrir(); using var cmd2 = con2.CreateCommand();
            cmd2.CommandText = "SELECT COUNT(*) FROM PreparacionVirtualBin";
            Assert.Equal(1L, cmd2.ExecuteScalar());
        }
        finally
        {
            Environment.SetEnvironmentVariable("SMARTBINS_CARPETA", anterior);
            if (Directory.Exists(carpeta)) Directory.Delete(carpeta, true);
        }
    }

    [Fact]
    public void PersisteAsignacionesEvitaConflictosYCambioDeDisenoNoTocaOtroModelo()
    {
        string carpeta = Path.Combine(Path.GetTempPath(), "smartbins-virtual-" + Guid.NewGuid());
        string? anterior = Environment.GetEnvironmentVariable("SMARTBINS_CARPETA");
        Environment.SetEnvironmentVariable("SMARTBINS_CARPETA", carpeta);
        try
        {
            using (var con = AlmacenamientoLocal.Abrir())
            using (var cmd = con.CreateCommand())
            {
                cmd.CommandText = "CREATE TABLE DisenoMesa(Id INTEGER PRIMARY KEY, Linea TEXT, Estacion INTEGER, Nombre TEXT); CREATE TABLE DisenoMesaSlot(DisenoId INTEGER, Slot INTEGER, X REAL, Y REAL, Ancho REAL); INSERT INTO DisenoMesa VALUES(1,'Línea',3,'A'),(2,'Línea',3,'B'); INSERT INTO DisenoMesaSlot VALUES(1,1,10,20,165),(1,2,200,20,220),(2,5,10,20,165)";
                cmd.ExecuteNonQuery();
            }
            var servicio = new PlanVirtualDatos();
            servicio.ElegirDiseno("Modelo A", 1, 1, false);
            servicio.GuardarAsignacion("Modelo A", 1, 1, 10, "P1", 1);
            var pendiente = Assert.Single(servicio.ObtenerPreparacionesPendientes());
            Assert.Equal("Modelo A", pendiente.Modelo);
            Assert.Equal(1, pendiente.Asignados);
            Assert.NotNull(pendiente.Actualizada);
            using (var con = AlmacenamientoLocal.Abrir())
            using (var cmd = con.CreateCommand())
            { cmd.CommandText = "UPDATE DisenoMesaSlot SET X=400 WHERE DisenoId=1 AND Slot=1"; cmd.ExecuteNonQuery(); }
            Assert.Equal(10, servicio.ObtenerDisenoPreparado("Modelo A", 1)!.Slots[0].X);
            Assert.Equal("P1", Assert.Single(servicio.ObtenerAsignaciones("Modelo A", 1)).NumeroParte);
            Assert.Throws<InvalidOperationException>(() => servicio.GuardarAsignacion("Modelo A", 1, 1, 20, "P2", 1));
            Assert.Throws<InvalidOperationException>(() => servicio.GuardarAsignacion("Modelo A", 1, 1, 20, "P2", 9));
            servicio.ElegirDiseno("Modelo B", 1, 1, false);
            servicio.GuardarAsignacion("Modelo B", 1, 1, 10, "P1", 1);
            Assert.Throws<InvalidOperationException>(() => servicio.ElegirDiseno("Modelo A", 1, 2, false));
            Assert.Single(servicio.ObtenerAsignaciones("Modelo A", 1));
            servicio.ElegirDiseno("Modelo A", 1, 2, true);
            Assert.Empty(servicio.ObtenerAsignaciones("Modelo A", 1));
            Assert.Single(servicio.ObtenerAsignaciones("Modelo B", 1));
            Assert.Equal(2, servicio.ObtenerDisenoGuardado("Modelo A", 1));
            Assert.True(servicio.EliminarPreparacion("Modelo A", 1));
            Assert.Null(servicio.ObtenerDisenoGuardado("Modelo A", 1));
            Assert.Single(servicio.ObtenerAsignaciones("Modelo B", 1));
            Assert.Equal(2, servicio.ObtenerDiseno(1).Slots.Count);
            Assert.False(servicio.EliminarPreparacion("Modelo A", 1));
        }
        finally
        {
            Environment.SetEnvironmentVariable("SMARTBINS_CARPETA", anterior);
            if (Directory.Exists(carpeta)) Directory.Delete(carpeta, true);
        }
    }
}
