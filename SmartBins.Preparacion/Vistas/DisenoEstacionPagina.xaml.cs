using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Data.Sqlite;
using SmartBins.Datos;

namespace SmartBins.Preparacion.Vistas;

public partial class DisenoEstacionPagina : Page
{
    private int estacion = 1;
    private long? disenoId;
    private string lineaGuardada = "";
    private string distribucionGuardada = "";
    private bool actualizando;
    private Border? seleccionado;
    private Point inicioRaton;
    private Point inicioSlot;
    private bool moviendo;
    private bool modificado;
    private Canvas Mesa => VistaMesa.Mesa;

    public DisenoEstacionPagina()
    {
        InitializeComponent();
        Loaded += (_, _) => { using var con = AlmacenamientoLocal.Abrir(); DisenosEstacionDatos.Preparar(con); ActualizarDistribucion(); modificado = false; };
    }

    private void Nombre_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (actualizando || !IsLoaded) return;
        modificado = true;
        ActualizarDistribucion();
    }

    private void AbrirAcciones_Click(object sender, RoutedEventArgs e)
    {
        BtnAcciones.ContextMenu.PlacementTarget = BtnAcciones;
        BtnAcciones.ContextMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        BtnAcciones.ContextMenu.IsOpen = true;
    }

    private void IncrementarEstacion_Click(object sender, RoutedEventArgs e)
    {
        int numero = int.TryParse(TxtEstacion.Text, out int valor) && valor > 0 ? valor : 0;
        if (numero < int.MaxValue) TxtEstacion.Text = (numero + 1).ToString();
    }

    private void DecrementarEstacion_Click(object sender, RoutedEventArgs e)
    {
        int numero = int.TryParse(TxtEstacion.Text, out int valor) ? valor : 1;
        TxtEstacion.Text = Math.Max(1, numero - (numero > 1 ? 1 : 0)).ToString();
    }

    private void ActualizarDistribucion()
    {
        if (string.IsNullOrWhiteSpace(TxtLinea.Text) || !int.TryParse(TxtEstacion.Text, out int numero) || numero < 1)
        { TxtDistribucion.Text = "—"; return; }
        if (disenoId.HasValue && numero == estacion && string.Equals(TxtLinea.Text.Trim(), lineaGuardada, StringComparison.OrdinalIgnoreCase))
        { TxtDistribucion.Text = distribucionGuardada; return; }
        try
        {
            using var con = AlmacenamientoLocal.Abrir();
            TxtDistribucion.Text = DisenosEstacionDatos.SiguienteLetra(con, TxtLinea.Text.Trim(), numero) ?? "Sin letras";
        }
        catch (Exception ex) { TxtDistribucion.Text = "No disponible"; TxtEstado.Text = $"No se pudo consultar la distribución: {ex.Message}"; }
    }

    private void Abrir_Click(object sender, RoutedEventArgs e)
    {
        if (!ConfirmarDescartar()) return;
        try
        {
            var ventana = new SeleccionarDisenoVentana { Owner = Window.GetWindow(this) };
            if (ventana.ShowDialog() == true && ventana.DisenoSeleccionado is long id)
            { disenoId = id; Cargar(); }
        }
        catch (Exception ex) { MessageBox.Show($"No se pudieron consultar los diseños: {ex.Message}"); }
    }

    private bool ConfirmarDescartar() => !modificado || MessageBox.Show("Hay cambios sin guardar. ¿Deseas descartarlos?", "Cambios sin guardar", MessageBoxButton.YesNo) == MessageBoxResult.Yes;

    private void Nueva_Click(object sender, RoutedEventArgs e)
    {
        if (!ConfirmarDescartar()) return;
        disenoId = null; Mesa.Children.Clear(); seleccionado = null; ActualizarDistribucion(); modificado = false;
        TxtEstado.Text = "Nuevo diseño: indica línea y estación; la distribución se asigna automáticamente.";
    }

    private void Cargar()
    {
        try
        {
            using var con = AlmacenamientoLocal.Abrir();
            DisenosEstacionDatos.Preparar(con);
            using var cmd = con.CreateCommand();
            cmd.CommandText = "SELECT Linea, Estacion, Nombre FROM DisenoMesa WHERE Id=$id";
            cmd.Parameters.AddWithValue("$id", disenoId);
            using (var datos = cmd.ExecuteReader())
            {
                if (!datos.Read()) throw new InvalidOperationException("No se encontró el diseño.");
                actualizando = true;
                lineaGuardada = datos.GetString(0); estacion = datos.GetInt32(1); distribucionGuardada = datos.GetString(2);
                TxtLinea.Text = lineaGuardada;
            }
            cmd.CommandText = "SELECT Slot, X, Y, Ancho FROM DisenoMesaSlot WHERE DisenoId=$id ORDER BY Slot";
            using var reader = cmd.ExecuteReader();
            Mesa.Children.Clear(); seleccionado = null;
            while (reader.Read()) AgregarSlot(reader.GetInt32(0), reader.GetDouble(1), reader.GetDouble(2), reader.GetDouble(3) > 190);
            reader.Close();
            TxtEstacion.Text = estacion.ToString();
            actualizando = false; ActualizarDistribucion();
            TxtEstado.Text = $"Estación {estacion}: {Mesa.Children.Count} slots en el diseño.";
            modificado = false;
        }
        catch (Exception ex) { actualizando = false; MessageBox.Show($"No se pudo abrir el diseño: {ex.Message}"); }
    }

    private void Agregar_Click(object sender, RoutedEventArgs e)
    {
        int numero = Mesa.Children.OfType<Border>().Select(s => (int)s.Tag).DefaultIfEmpty(0).Max() + 1;
        double ancho = ChkAncho.IsChecked == true ? 220 : 165;
        Point? libre = BuscarEspacio(ancho);
        if (libre == null) { MessageBox.Show("No hay espacio libre para este bin. Reacomoda los slots o usa un bin estándar."); return; }
        AgregarSlot(numero, libre.Value.X, libre.Value.Y, ChkAncho.IsChecked == true);
        modificado = true;
        TxtEstado.Text = "Arrastra el slot a su posición y guarda el diseño.";
    }

    private bool Disponible(double x, double y, double ancho, double alto, Border? excluir = null)
    {
        var rect = new Rect(x, y, ancho, alto);
        return Mesa.Children.OfType<Border>().Where(s => s != excluir).All(s =>
            !rect.IntersectsWith(new Rect(Canvas.GetLeft(s), Canvas.GetTop(s), s.Width, s.Height)));
    }

    private Point? BuscarEspacio(double ancho)
    {
        for (double y = 0; y <= Mesa.Height - 115; y += 5)
            for (double x = 0; x <= Mesa.Width - ancho; x += 5)
                if (Disponible(x, y, ancho, 115)) return new Point(x, y);
        return null;
    }

    private void AgregarSlot(int numero, double x, double y, bool ancho)
    {
        var tarjeta = new Border { Width = ancho ? 220 : 165, Height = 115, Background = new SolidColorBrush(Color.FromRgb(25, 35, 39)), BorderBrush = Brushes.LightBlue, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Tag = numero, Cursor = Cursors.Hand,
            Child = new TextBlock { Text = $"Slot {numero}", Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
        tarjeta.MouseLeftButtonDown += Slot_MouseDown;
        tarjeta.MouseMove += Slot_MouseMove;
        tarjeta.MouseLeftButtonUp += Slot_MouseUp;
        Canvas.SetLeft(tarjeta, Math.Clamp(x, 0, Mesa.Width - tarjeta.Width)); Canvas.SetTop(tarjeta, Math.Clamp(y, 0, Mesa.Height - tarjeta.Height)); Mesa.Children.Add(tarjeta);
    }

    private void Slot_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (seleccionado != null) seleccionado.BorderThickness = new Thickness(1);
        seleccionado = (Border)sender; seleccionado.BorderThickness = new Thickness(3);
        inicioRaton = e.GetPosition(Mesa); inicioSlot = new Point(Canvas.GetLeft(seleccionado), Canvas.GetTop(seleccionado));
        moviendo = true; seleccionado.CaptureMouse(); e.Handled = true;
    }
    private void Slot_MouseMove(object sender, MouseEventArgs e)
    {
        if (!moviendo || seleccionado != sender) return;
        Point p = e.GetPosition(Mesa);
        double x = Math.Clamp(inicioSlot.X + p.X - inicioRaton.X, 0, Mesa.Width - seleccionado.Width);
        double y = Math.Clamp(inicioSlot.Y + p.Y - inicioRaton.Y, 0, Mesa.Height - seleccionado.Height);
        if (!Disponible(x, y, seleccionado.Width, seleccionado.Height, seleccionado)) return;
        if (x != Canvas.GetLeft(seleccionado) || y != Canvas.GetTop(seleccionado)) modificado = true;
        Canvas.SetLeft(seleccionado, x); Canvas.SetTop(seleccionado, y);
    }
    private void Slot_MouseUp(object sender, MouseButtonEventArgs e) { moviendo = false; ((Border)sender).ReleaseMouseCapture(); }
    private void Quitar_Click(object sender, RoutedEventArgs e)
    {
        if (seleccionado == null) { MessageBox.Show("Selecciona un slot en la mesa."); return; }
        int numeroEliminado = (int)seleccionado.Tag;
        Mesa.Children.Remove(seleccionado); seleccionado = null;
        foreach (Border slot in Mesa.Children.OfType<Border>().Where(s => (int)s.Tag > numeroEliminado))
        {
            int nuevoNumero = (int)slot.Tag - 1;
            slot.Tag = nuevoNumero;
            if (slot.Child is TextBlock etiqueta) etiqueta.Text = $"Slot {nuevoNumero}";
        }
        modificado = true;
        TxtEstado.Text = "Slot eliminado. Los números posteriores se actualizaron; verifica que coincidan con los slots físicos antes de usar el diseño.";
    }
    private void Guardar_Click(object sender, RoutedEventArgs e)
    {
        Guardar(false);
    }

    private void GuardarCopia_Click(object sender, RoutedEventArgs e) => Guardar(true);

    private void Guardar(bool copia)
    {
        if (!int.TryParse(TxtEstacion.Text, out int numero) || numero < 1) { MessageBox.Show("Introduce un número de estación válido."); return; }
        if (string.IsNullOrWhiteSpace(TxtLinea.Text)) { MessageBox.Show("Escribe la línea."); return; }
        if (Mesa.Children.OfType<Border>().Any(s => !Disponible(Canvas.GetLeft(s), Canvas.GetTop(s), s.Width, s.Height, s)))
        { MessageBox.Show("Hay slots encimados. Reacomódalos antes de guardar."); return; }
        try
        {
            using var con = AlmacenamientoLocal.Abrir(); DisenosEstacionDatos.Preparar(con);
            using var tx = con.BeginTransaction();
            using var cmd = con.CreateCommand(); cmd.Transaction = tx;
            string linea = TxtLinea.Text.Trim();
            bool mismaUbicacion = disenoId.HasValue && numero == estacion && string.Equals(linea, lineaGuardada, StringComparison.OrdinalIgnoreCase);
            string? nombre = !copia && mismaUbicacion ? distribucionGuardada : DisenosEstacionDatos.SiguienteLetra(con, linea, numero, tx);
            if (nombre == null) { MessageBox.Show("Esta línea y estación ya tienen distribuciones de la A a la Z."); return; }
            if (disenoId == null || copia || !mismaUbicacion)
            {
                cmd.CommandText = "INSERT INTO DisenoMesa (Linea, Estacion, Nombre) VALUES ($linea,$e,$nombre); SELECT last_insert_rowid()";
            }
            else
            {
                cmd.CommandText = "UPDATE DisenoMesa SET Linea=$linea, Estacion=$e, Nombre=$nombre WHERE Id=$id; SELECT $id";
                cmd.Parameters.AddWithValue("$id", disenoId.Value);
            }
            cmd.Parameters.AddWithValue("$linea", linea); cmd.Parameters.AddWithValue("$e", numero); cmd.Parameters.AddWithValue("$nombre", nombre);
            long idGuardado = Convert.ToInt64(cmd.ExecuteScalar());
            cmd.Parameters.Clear();
            cmd.CommandText = "DELETE FROM DisenoMesaSlot WHERE DisenoId = $id"; cmd.Parameters.AddWithValue("$id", idGuardado); cmd.ExecuteNonQuery();
            foreach (Border slot in Mesa.Children.OfType<Border>())
            {
                using var insert = con.CreateCommand(); insert.Transaction = tx;
                insert.CommandText = "INSERT INTO DisenoMesaSlot (DisenoId, Slot, X, Y, Ancho) VALUES ($id, $s, $x, $y, $ancho)";
                insert.Parameters.AddWithValue("$id", idGuardado); insert.Parameters.AddWithValue("$s", (int)slot.Tag);
                insert.Parameters.AddWithValue("$x", Canvas.GetLeft(slot)); insert.Parameters.AddWithValue("$y", Canvas.GetTop(slot)); insert.Parameters.AddWithValue("$ancho", slot.Width); insert.ExecuteNonQuery();
            }
            tx.Commit(); disenoId = idGuardado; estacion = numero; lineaGuardada = linea; distribucionGuardada = nombre; ActualizarDistribucion(); modificado = false; TxtEstado.Text = $"Distribución {nombre} de {linea}, estación {estacion}, guardada con {Mesa.Children.Count} slots.";
        }
        catch (Exception ex) { MessageBox.Show($"No se pudo guardar el diseño: {ex.Message}"); }
    }
}
