using HoSoMat.DAL.Entities;

namespace HoSoMat.DAL.Repositories;

public interface IBanNhapRepository
{
    /// <summary>Kèm NguoiYeuCau.</summary>
    Task<BanNhapVuAn?> LayTheoIdAsync(int maBanNhap, CancellationToken ct = default);
    /// <summary>Bản nháp do tài khoản yêu cầu; trangThai = null: tất cả. Mới nhất trước, kèm NguoiYeuCau.</summary>
    Task<List<BanNhapVuAn>> LayTheoNguoiYeuCauAsync(int maTaiKhoan, string? trangThai = null, CancellationToken ct = default);

    /// <summary>
    /// Chốt bản nháp còn ChoDuyet sang <paramref name="trangThai"/> (DaDuyet/TuChoi) bằng một lệnh UPDATE có điều kiện,
    /// thực thi ngay (nằm trong giao dịch nếu đang mở). false: bản nháp đã rời ChoDuyet (thẻ hoặc cửa sổ khác vừa
    /// duyệt/từ chối) – không ghi đè. UPDATE chờ khóa dòng của giao dịch đang ghi dòng đó rồi mới so điều kiện, kể cả
    /// khi CSDL bật READ_COMMITTED_SNAPSHOT.
    /// </summary>
    Task<bool> ChotAsync(int maBanNhap, string trangThai, int maNguoiDuyet, DateTime ngayDuyet, string? ghiChuDuyet,
        int? maVuAnTao, CancellationToken ct = default);

    /// <summary>
    /// Ghi nội dung JSON và kết quả kiểm tra mới nếu bản nháp còn ChoDuyet (UPDATE có điều kiện, thực thi ngay).
    /// false: bản nháp vừa được duyệt/từ chối – không ghi đè.
    /// </summary>
    Task<bool> SuaNoiDungAsync(int maBanNhap, string noiDungJson, string? ketQuaKiemTra,
        CancellationToken ct = default);
}
