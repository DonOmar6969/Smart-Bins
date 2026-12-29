using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SmartBins.Datos;

namespace SmartBins.Preparacion.Vistas;

public partial class SeleccionarDisenoVentana : Window
{
    private sealed record Opcion(long Id, string Linea, int Estacion, string Nombre)
    {
        public string Etiqueta => $"{Linea} · Estación {Estacion}\n{Nombre}";
    }

    public long? DisenoSeleccionado { get; private set; }
    public int? EstacionSeleccionada { get; private set; }

    public SeleccionarDisenoVentana(int? estacion = null)
    {
        InitializeComponent();
        using var con = AlmacenamientoLocal.Abrir();
        DisenosEstacionDatos.Preparar(con);
        using var cmd = con.CreateCommand();
        cmd.CommandText = "SELECT Id, Linea, Estacion, Nombre FROM DisenoMesa WHERE ($estacion IS NULL OR Estacion=$estacion) ORDER BY Linea COLLATE NOCASE, Estacion, Nombre COLLATE NOCASE, Id";
        cmd.Parameters.AddWithValue("$estacion", estacion.HasValue ? estacion.Value : DBNull.Value);
        using var reader = cmd.ExecuteReader();
        var opciones = new List<Opcion>();
        while (reader.Read()) opciones.Add(new Opcion(reader.GetInt64(0), reader.GetString(1), reader.GetInt32(2), reader.GetString(3)));
        ListaDisenos.ItemsSource = opciones;
        TxtConteo.Text = $"Diseños guardados: {opciones.Count}";
        if (opciones.Count > 0) ListaDisenos.SelectedIndex = 0;
        else TxtVista.Text = "Aún no hay diseños guardados";
    }

    private void Seleccion_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (ListaDisenos.SelectedItem is not Opcion opcion) return;
        using var con = AlmacenamientoLocal.Abrir();
        using var cmd = con.CreateCommand();
        cmd.CommandText = "SELECT Slot, X, Y, Ancho FROM DisenoMesaSlot WHERE DisenoId=$id ORDER BY Slot";
        cmd.Parameters.AddWithValue("$id", opcion.Id);
        using var reader = cmd.ExecuteReader();
        var vista = new MesaEstacionControl();
        while (reader.Read())
        {
            double ancho = reader.GetDouble(3) > 190 ? 220 : 165;
            var bin = new Border { Width = ancho, Height = 115, Background = new SolidColorBrush(Color.FromRgb(25, 35, 39)), BorderBrush = Brushes.LightBlue, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Child = new TextBlock { Text = $"Slot {reader.GetInt32(0)}", Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            Canvas.SetLeft(bin, Math.Clamp(reader.GetDouble(1), 0, vista.Mesa.Width - ancho));
            Canvas.SetTop(bin, Math.Clamp(reader.GetDouble(2), 0, vista.Mesa.Height - bin.Height));
            vista.Mesa.Children.Add(bin);
        }
        ContenidoVista.Content = vista;
        TxtVista.Text = opcion.Etiqueta;
    }

    private void Abrir_Click(object sender, RoutedEventArgs e)
    {
        if (ListaDisenos.SelectedItem is not Opcion opcion) { MessageBox.Show("Selecciona un diseño."); return; }
        EstacionSeleccionada = opcion.Estacion;
        DisenoSeleccionado = opcion.Id;
        DialogResult = true;
    }
}
