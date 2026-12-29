using SmartBins.Datos;
using System.Windows;
using System.Windows.Controls;

namespace SmartBins.Preparacion.Vistas;

public partial class MapearColumnasVentana : Window
{
    private readonly string ruta;
    private readonly ExcelImportadorService servicio = new();
    private readonly Dictionary<string, ComboBox> selectores = new();
    private int filaCargada;
    private static readonly (string Clave, string Etiqueta)[] Campos =
    {
        ("NumeroParte", "Número de parte (obligatorio)"),
        ("Descripcion", "Descripción (obligatorio)"),
        ("Referencia", "Referencia (opcional)"),
        ("Estacion", "Estación (opcional)")
    };

    public ConfiguracionColumnasExcel? Configuracion { get; private set; }

    public MapearColumnasVentana(string rutaArchivo)
    {
        InitializeComponent();
        ruta = rutaArchivo;
        foreach (var (clave, etiqueta) in Campos)
        {
            PanelCampos.Children.Add(new TextBlock { Text = etiqueta, Margin = new Thickness(0, 8, 0, 4) });
            var combo = new ComboBox { Height = 30, DisplayMemberPath = nameof(ColumnaExcel.Nombre), SelectedValuePath = nameof(ColumnaExcel.Numero) };
            selectores.Add(clave, combo);
            PanelCampos.Children.Add(combo);
        }
        CmbHoja.ItemsSource = servicio.ObtenerHojas(ruta);
        CmbHoja.SelectedIndex = 0;
    }

    private void Hoja_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (CmbHoja.SelectedItem is not string hoja) return;
        TxtFila.Text = servicio.SugerirFilaEncabezado(ruta, hoja).ToString();
        ActualizarColumnas();
    }

    private void Actualizar_Click(object sender, RoutedEventArgs e) => ActualizarColumnas();

    private void ActualizarColumnas()
    {
        try
        {
            if (CmbHoja.SelectedItem is not string hoja || !int.TryParse(TxtFila.Text, out int fila))
                throw new ArgumentException("Selecciona una hoja y escribe una fila válida.");
            var (columnas, sugerencias) = servicio.ObtenerColumnas(ruta, hoja, fila);
            filaCargada = fila;
            var opciones = new[] { new ColumnaExcel(0, "Sin asignar") }.Concat(columnas).ToList();
            foreach (var (clave, combo) in selectores)
            {
                combo.ItemsSource = opciones;
                combo.SelectedValue = sugerencias.GetValueOrDefault(clave, 0);
            }
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Columnas del Excel", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    private void Continuar_Click(object sender, RoutedEventArgs e)
    {
        if (CmbHoja.SelectedItem is not string hoja || !int.TryParse(TxtFila.Text, out int fila)) return;
        if (fila != filaCargada)
        {
            MessageBox.Show("Actualiza las columnas después de cambiar la fila de encabezados.", "Actualizar columnas");
            return;
        }
        var columnas = selectores.Where(p => p.Value.SelectedValue is int n && n > 0)
            .ToDictionary(p => p.Key, p => (int)p.Value.SelectedValue);
        if (!columnas.ContainsKey("NumeroParte") || !columnas.ContainsKey("Descripcion"))
        {
            MessageBox.Show("Selecciona las columnas de número de parte y descripción.", "Faltan columnas");
            return;
        }
        if (columnas.Values.Distinct().Count() != columnas.Count)
        {
            MessageBox.Show("Selecciona una columna diferente para cada dato.", "Columnas repetidas");
            return;
        }
        Configuracion = new ConfiguracionColumnasExcel(hoja, fila, columnas);
        DialogResult = true;
    }
}
