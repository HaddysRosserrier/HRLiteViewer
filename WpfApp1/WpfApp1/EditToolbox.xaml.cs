using System.Windows.Controls;
using System.Windows.Media;

namespace Core
{
    /// <summary>Pen / text tools for edit mode. MainWindow wires the events and owns the editing logic.</summary>
    public partial class EditToolbox : UserControl
    {
        public EditToolbox()
        {
            InitializeComponent();
        }

        public IEnumerable<RadioButton> Swatches =>
            ((Panel)((Border)Content).Child).Children.OfType<RadioButton>().Where(r => r.GroupName == "PenColor");

        public SolidColorBrush SelectedBrush =>
            Swatches.FirstOrDefault(r => r.IsChecked == true)?.Background as SolidColorBrush ?? Brushes.Black;
    }
}
