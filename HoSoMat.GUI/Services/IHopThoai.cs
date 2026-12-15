using HoSoMat.DTO;

namespace HoSoMat.GUI.Services;

/// <summary>Các hộp thoại dùng chung (cửa sổ tự vẽ theo giao diện của game). Chỉ gọi từ luồng giao diện.</summary>
public interface IHopThoai
{
    void ThongBao(string noiDung, string tieuDe = "Thông báo");
    void Loi(string noiDung, string tieuDe = "Lỗi");
    /// <summary>true nếu người dùng bấm "Đồng ý".</summary>
    bool XacNhan(string noiDung, string tieuDe = "Xác nhận");
    /// <summary>Trả về chuỗi người dùng nhập (có thể rỗng), null nếu bấm "Hủy".</summary>
    string? NhapChuoi(string nhan, string tieuDe, string giaTriMacDinh = "", bool laMatKhau = false, bool nhieuDong = false);
    /// <summary>Chọn một manh mối trong sổ tay để đưa ra làm bằng chứng; null nếu hủy.</summary>
    ManhMoiDaThuDTO? ChonBangChung(IReadOnlyList<ManhMoiDaThuDTO> dsManhMoi);
}
