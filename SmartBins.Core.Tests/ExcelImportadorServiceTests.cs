using ClosedXML.Excel;
using SmartBins.Datos;
using Xunit;

public class ExcelImportadorServiceTests
{
    [Fact]
    public void NoDescartaFilasMarcadasComoPhantom()
    {
        string ruta = Path.Combine(Path.GetTempPath(), $"smartbins-{Guid.NewGuid()}.xlsx");
        try
        {
            using (var libro = new XLWorkbook())
            {
                var hoja = libro.AddWorksheet("Datos");
                hoja.Cell(1, 1).Value = "component";
                hoja.Cell(1, 2).Value = "description";
                hoja.Cell(1, 3).Value = "phantom item";
                hoja.Cell(2, 1).Value = "P1";
                hoja.Cell(2, 2).Value = "resistor";
                hoja.Cell(2, 3).Value = "X";
                libro.SaveAs(ruta);
            }
            var resultado = new ExcelImportadorService().ImportarDesdeExcel(ruta);
            Assert.Equal("P1", Assert.Single(resultado.Filas).NumeroParte);
        }
        finally { File.Delete(ruta); }
    }
    [Fact]
    public void ImportaColumnasElegidasEnHojaYFilaIndicadas()
    {
        string ruta = Path.Combine(Path.GetTempPath(), $"smartbins-{Guid.NewGuid()}.xlsx");
        try
        {
            using (var libro = new XLWorkbook())
            {
                libro.AddWorksheet("Otra").Cell(1, 1).Value = "Ignorar";
                var hoja = libro.AddWorksheet("Secuencia");
                hoja.Cell(3, 1).Value = "Texto libre";
                hoja.Cell(3, 2).Value = "Clave";
                hoja.Cell(3, 3).Value = "Ubicación";
                hoja.Cell(4, 1).Value = "resistor";
                hoja.Cell(4, 2).Value = "P42";
                hoja.Cell(4, 3).Value = "R1, R2";
                libro.SaveAs(ruta);
            }
            var servicio = new ExcelImportadorService();
            var config = new ConfiguracionColumnasExcel("Secuencia", 3, new()
            {
                ["NumeroParte"] = 2, ["Descripcion"] = 1, ["Referencia"] = 3
            });
            var resultado = servicio.ImportarDesdeExcel(ruta, config);
            Assert.Equal(new[] { "R1", "R2" }, resultado.Filas.Select(f => f.Referencia));
            Assert.All(resultado.Filas, fila => Assert.Equal("P42", fila.NumeroParte));
            Assert.Equal("Secuencia", resultado.HojaUsada);
        }
        finally { File.Delete(ruta); }
    }
    [Fact]
    public void ImportaFilasSinFiltrarPorNivel()
    {
        string ruta = Path.Combine(Path.GetTempPath(), $"smartbins-{Guid.NewGuid()}.xlsx");
        try
        {
            using (var libro = new XLWorkbook())
            {
                var hoja = libro.AddWorksheet("Datos");
                hoja.Cell(1, 1).Value = "explosion level";
                hoja.Cell(1, 2).Value = "component";
                hoja.Cell(1, 3).Value = "description";
                hoja.Cell(2, 1).Value = "L.1";
                hoja.Cell(2, 2).Value = "P1";
                hoja.Cell(2, 3).Value = "resistor";
                hoja.Cell(3, 1).Value = "L.2";
                hoja.Cell(3, 2).Value = "P2";
                hoja.Cell(3, 3).Value = "resistor";
                hoja.Cell(4, 2).Value = "P3";
                hoja.Cell(4, 3).Value = "resistor";
                libro.SaveAs(ruta);
            }

            var resultado = new ExcelImportadorService().ImportarDesdeExcel(ruta);
            Assert.Equal(new[] { "P1", "P2", "P3" }, resultado.Filas.Select(f => f.NumeroParte));
        }
        finally
        {
            File.Delete(ruta);
        }
    }

    [Theory]
    [InlineData("estacion")]
    [InlineData("Estación")]
    [InlineData("Station")]
    [InlineData("Estacion de trabajo")]
    public void ImportaEstacionEnTodasLasReferencias(string encabezado)
    {
        string ruta = Path.Combine(Path.GetTempPath(), $"smartbins-{Guid.NewGuid()}.xlsx");
        try
        {
            using (var libro = new XLWorkbook())
            {
                var hoja = libro.AddWorksheet("Datos");
                hoja.Cell(1, 1).Value = encabezado;
                hoja.Cell(1, 2).Value = "component";
                hoja.Cell(1, 3).Value = "description";
                hoja.Cell(1, 4).Value = "reference";
                hoja.Cell(2, 1).Value = 3;
                hoja.Cell(2, 2).Value = "P1";
                hoja.Cell(2, 3).Value = "resistor";
                hoja.Cell(2, 4).Value = "R1, R2";
                hoja.Cell(3, 1).Value = "incorrecta";
                hoja.Cell(3, 2).Value = "P2";
                hoja.Cell(3, 3).Value = "resistor";
                libro.SaveAs(ruta);
            }

            var resultado = new ExcelImportadorService().ImportarDesdeExcel(ruta);
            Assert.Equal(3, resultado.Filas.Count);
            Assert.All(resultado.Filas.Take(2), fila => Assert.Equal(3, fila.EstacionAsignada));
            Assert.Equal(0, resultado.Filas[2].EstacionAsignada);
            Assert.Contains("Estación inválida", resultado.Filas[2].Advertencia);
        }
        finally
        {
            File.Delete(ruta);
        }
    }
}
