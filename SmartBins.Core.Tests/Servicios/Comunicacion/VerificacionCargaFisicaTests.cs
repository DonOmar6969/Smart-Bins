using SmartBins.Core.Servicios.Comunicacion;
using Xunit;

public class VerificacionCargaFisicaTests
{
    [Fact]
    public void ValidaBinYSlotAntesDeMarcarLaColocacion()
    {
        var carga = new VerificacionCargaFisica([new("P1", 1), new("P2", 2)]);
        Assert.Throws<InvalidOperationException>(() => carga.DetectarColocacion(1));
        Assert.Throws<InvalidOperationException>(() => carga.Escanear("B1"));
        carga.SeleccionarSlot(1);
        carga.Escanear("b1");
        Assert.Throws<InvalidOperationException>(() => carga.Escanear("B2"));
        Assert.Throws<InvalidOperationException>(() => carga.DetectarColocacion(2));
        Assert.Equal(0, carga.TotalVerificados);
        carga.DetectarColocacion(1);
        carga.SeleccionarSlot(2);
        Assert.Throws<InvalidOperationException>(() => carga.Escanear("B1"));
        carga.Escanear("B2"); carga.DetectarColocacion(2);
        Assert.True(carga.Completa);
    }

    [Fact]
    public void RechazaUbicacionesDuplicadas()
    {
        Assert.Throws<ArgumentException>(() => new VerificacionCargaFisica([new("P1", 1), new("P2", 1)]));
    }
}
