using HoSoMat.BLL.Exceptions;
using HoSoMat.DTO;

namespace HoSoMat.BLL.Services;

/// <summary>
/// Phiên đăng nhập của MỘT người dùng (scoped: desktop một phạm vi DI cho cả cửa sổ, web một phạm vi cho mỗi
/// mạch Blazor). Các service đọc người dùng từ đây để kiểm tra quyền ở tầng nghiệp vụ – không tin vào việc
/// giao diện đã ẩn nút.
/// </summary>
public class PhienLamViec
{
    private TaiKhoanDTO? _nguoiDung;

    public TaiKhoanDTO? NguoiDung => _nguoiDung;
    public bool DaDangNhap => _nguoiDung is not null;

    public event EventHandler? NguoiDungThayDoi;

    public void DatNguoiDung(TaiKhoanDTO taiKhoan)
    {
        _nguoiDung = taiKhoan ?? throw new ArgumentNullException(nameof(taiKhoan));
        NguoiDungThayDoi?.Invoke(this, EventArgs.Empty);
    }

    public void DangXuat()
    {
        _nguoiDung = null;
        NguoiDungThayDoi?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Trả về người dùng hiện tại hoặc ném KhongDuQuyenException nếu chưa đăng nhập.</summary>
    public TaiKhoanDTO YeuCauDangNhap()
        => _nguoiDung ?? throw new KhongDuQuyenException("Bạn cần đăng nhập để thực hiện thao tác này.");

    /// <summary>Yêu cầu người dùng hiện tại thuộc một trong các vai trò; trả về người dùng.</summary>
    public TaiKhoanDTO YeuCauVaiTro(params string[] vaiTros)
    {
        var nd = YeuCauDangNhap();
        if (!vaiTros.Contains(nd.TenVaiTro))
            throw new KhongDuQuyenException();
        return nd;
    }
}
