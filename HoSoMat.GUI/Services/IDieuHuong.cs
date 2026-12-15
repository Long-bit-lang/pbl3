using HoSoMat.GUI.ViewModels;

namespace HoSoMat.GUI.Services;

/// <summary>
/// Điều hướng giữa các màn hình. Mỗi lần điều hướng tạo MỘT ViewModel mới (phụ thuộc lấy từ DI qua constructor)
/// rồi gọi <see cref="ViewModelBase.KhiMoAsync"/> để tải dữ liệu; màn hình cũ được gọi <see cref="ViewModelBase.KhiRoi"/>.
/// </summary>
public interface IDieuHuong
{
    /// <summary>ViewModel của màn hình đang hiển thị.</summary>
    ViewModelBase? ManHinhHienTai { get; }

    /// <summary>Phát ra ngay khi màn hình hiện tại đổi (trước khi KhiMoAsync chạy xong).</summary>
    event EventHandler? ManHinhThayDoi;

    bool CoTheQuayLai { get; }

    /// <summary>Đi tới màn hình mới; màn hình đang mở được đưa vào lịch sử để quay lại.</summary>
    Task DiToiAsync<TViewModel>(object? thamSo = null) where TViewModel : ViewModelBase;

    /// <summary>Như trên nhưng truyền kiểu ViewModel lúc chạy (dùng cho menu).</summary>
    Task DiToiAsync(Type kieuViewModel, object? thamSo = null);

    /// <summary>Đổi tham số lưu cho màn hình đang mở, để "Quay lại" sau đó mở đúng nội dung đang xem.</summary>
    void CapNhatThamSo(object? thamSo);

    /// <summary>Quay lại màn hình trước (tạo ViewModel mới cùng tham số cũ). Không làm gì nếu hết lịch sử.</summary>
    Task QuayLaiAsync();

    /// <summary>
    /// Xóa toàn bộ lịch sử, KỂ CẢ màn hình đang mở: màn hình đi tới ngay sau đó sẽ không quay lại được nó.
    /// Dùng khi chuyển mục menu, sau khi nộp kết luận, bỏ cuộc, đăng xuất…
    /// </summary>
    void XoaLichSu();
}
