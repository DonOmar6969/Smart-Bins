using System.Windows.Controls;

namespace SmartBins.Preparacion.Vistas;

public partial class MesaEstacionControl : UserControl
{
    public MesaEstacionControl() => InitializeComponent();
    public Canvas Mesa => SuperficieSlots;
}
