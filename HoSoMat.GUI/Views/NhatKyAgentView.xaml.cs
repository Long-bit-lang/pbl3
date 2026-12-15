using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace HoSoMat.GUI.Views;

public partial class NhatKyAgentView : UserControl
{
    public NhatKyAgentView() => InitializeComponent();

    /// <summary>ScrollViewer ngang của biểu đồ nuốt bánh xe chuột: chuyển sự kiện ra vùng cuộn dọc bên ngoài.</summary>
    private void BieuDo_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        e.Handled = true;
        var cha = (UIElement)((FrameworkElement)sender).Parent;
        cha.RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = MouseWheelEvent });
    }
}
