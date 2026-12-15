using System.Globalization;
using System.Windows.Data;
using HoSoMat.DTO;

namespace HoSoMat.GUI.Converters;

/// <summary>
/// Đổi mã lưu trong CSDL (vai trò, trạng thái, loại manh mối, nguồn thu, loại agent) thành chữ tiếng Việt có dấu.
/// Mã không biết được giữ nguyên. Trong C# có thể gọi trực tiếp <see cref="Doi"/>.
/// </summary>
public sealed class MaSangChuConverter : IValueConverter
{
    public static string Doi(string? ma) => ma switch
    {
        // Vai trò, người gửi
        VaiTroTen.NguoiChoi => "Người chơi",
        VaiTroTen.BienKich => "Biên kịch",          // trùng mã với LoaiAgent.BienKich
        VaiTroTen.QuanTri => "Quản trị viên",
        // Trạng thái vụ án
        TrangThaiVuAn.Nhap => "Bản nháp",
        TrangThaiVuAn.XuatBan => "Đã xuất bản",
        TrangThaiVuAn.An => "Đã ẩn",
        // Trạng thái lượt chơi / trạng thái của tôi
        TrangThaiLuotChoi.DangChoi => "Đang điều tra",
        TrangThaiLuotChoi.Thang => "Phá án thành công",
        TrangThaiLuotChoi.Thua => "Phá án thất bại",
        TrangThaiLuotChoi.Bo => "Đã bỏ cuộc",
        TrangThaiCuaNguoiChoi.ChuaChoi => "Chưa chơi",
        TrangThaiCuaNguoiChoi.DaPha => "Đã phá án",
        TrangThaiCuaNguoiChoi.ThatBai => "Thất bại",
        // Trạng thái bản nháp
        TrangThaiBanNhap.ChoDuyet => "Chờ duyệt",
        TrangThaiBanNhap.DaDuyet => "Đã duyệt",
        TrangThaiBanNhap.TuChoi => "Từ chối",
        // Manh mối
        LoaiManhMoi.VatChung => "Vật chứng",
        LoaiManhMoi.LoiKhai => "Lời khai",
        LoaiManhMoi.TaiLieu => "Tài liệu",
        NguonThuManhMoi.KhamPha => "Khám phá hiện trường",
        NguonThuManhMoi.ThamVan => "Thẩm vấn",
        NguonThuManhMoi.GoiY => "Gợi ý",
        // Loại agent
        LoaiAgent.NPC => "Nghi phạm",
        LoaiAgent.TroLy => "Trợ lý",
        LoaiAgent.ThamPhan => "Thẩm phán",
        null => "",
        _ => ma,
    };

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => Doi(value as string);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => Binding.DoNothing;
}
