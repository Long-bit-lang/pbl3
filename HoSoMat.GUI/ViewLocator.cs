using System.Windows;
using System.Windows.Controls;

namespace HoSoMat.GUI;

/// <summary>
/// Chọn giao diện theo ViewModel: HoSoMat.GUI.ViewModels.XxxViewModel → HoSoMat.GUI.Views.XxxView.
/// Thêm màn hình mới chỉ cần đặt tên đúng quy ước, không phải đăng ký ở đâu cả.
/// </summary>
public sealed class ViewLocator : DataTemplateSelector
{
    private const string HauToVm = "ViewModel";

    // Cache kiểu View theo kiểu ViewModel (null = không có View).
    private readonly Dictionary<Type, Type?> _kieuView = new();

    public override DataTemplate? SelectTemplate(object? item, DependencyObject container)
    {
        if (item is null) return null;

        var kieuVm = item.GetType();
        if (!_kieuView.TryGetValue(kieuVm, out var kieuView))
            _kieuView[kieuVm] = kieuView = TimKieuView(kieuVm);

        FrameworkElementFactory goc;
        if (kieuView is not null)
        {
            goc = new FrameworkElementFactory(kieuView);
        }
        else
        {
            goc = new FrameworkElementFactory(typeof(TextBlock));
            goc.SetValue(TextBlock.TextProperty, $"Chưa có giao diện cho {kieuVm.Name}.");
            goc.SetValue(FrameworkElement.MarginProperty, new Thickness(24));
        }

        // Trả DataTemplate MỚI mỗi lần để mỗi ViewModel mới nhận một View mới (không dùng lại
        // nội dung PasswordBox, vị trí cuộn… của màn hình trước cùng kiểu).
        return new DataTemplate { VisualTree = goc };
    }

    private static Type? TimKieuView(Type kieuVm)
    {
        var ten = kieuVm.FullName;
        if (ten is null || !ten.EndsWith(HauToVm, StringComparison.Ordinal)) return null;

        ten = ten[..^HauToVm.Length].Replace(".ViewModels.", ".Views.", StringComparison.Ordinal) + "View";
        var kieu = kieuVm.Assembly.GetType(ten);
        return kieu is not null && typeof(FrameworkElement).IsAssignableFrom(kieu) ? kieu : null;
    }
}
