using HoSoMat.DAL.Entities;

namespace HoSoMat.DAL.Repositories;

/// <summary>Truy cập vụ án và toàn bộ nội dung con (địa điểm, nhân vật, bí mật, ký ức, manh mối, dòng thời gian).</summary>
public interface IVuAnRepository
{
    /// <summary>Vụ án TrangThai = XuatBan, kèm NhanVats và NguoiTao.</summary>
    Task<List<VuAn>> LayDaXuatBanAsync(CancellationToken ct = default);
    /// <summary>Vụ án do tài khoản tạo (mọi trạng thái), kèm NhanVats và NguoiTao.</summary>
    Task<List<VuAn>> LayTheoNguoiTaoAsync(int maTaiKhoan, CancellationToken ct = default);
    /// <summary>Chỉ bản ghi VuAn (kèm NguoiTao).</summary>
    Task<VuAn?> LayTheoIdAsync(int maVuAn, CancellationToken ct = default);
    /// <summary>Kèm DiaDiems, NhanVats (BiMats, KyUcs), ManhMois, DongThoiGians, NguoiTao, HungThu.</summary>
    Task<VuAn?> LayDayDuAsync(int maVuAn, CancellationToken ct = default);
    /// <summary>
    /// Như <see cref="LayDayDuAsync"/> nhưng không theo dõi thay đổi: đọc đúng dữ liệu đang có trong CSDL
    /// (kể cả thay đổi chưa xác nhận của giao dịch hiện tại), không lẫn thực thể cũ trong context.
    /// </summary>
    Task<VuAn?> LayDayDuKhongTheoDoiAsync(int maVuAn, CancellationToken ct = default);
    /// <summary>Vụ án có lượt chơi của tài khoản khác tác giả hay không (lượt chơi thử của tác giả không tính).</summary>
    Task<bool> CoLuotChoiCuaNguoiKhacAsync(int maVuAn, int maTacGia, CancellationToken ct = default);
    /// <summary>
    /// Xóa mọi lượt chơi của một tài khoản trên vụ án cùng bản ghi con; AgentLog giữ lại, bỏ liên kết MaLuotChoi.
    /// Thực thi NGAY (không chờ SaveChanges) nên phải gọi trong giao dịch.
    /// </summary>
    Task XoaLuotChoiAsync(int maVuAn, int maTaiKhoan, CancellationToken ct = default);
    /// <summary>Xóa vụ án cùng mọi bảng con (kể cả CauTraLoiDuPhong của nhân vật). Chưa SaveChanges.</summary>
    Task XoaDayDuAsync(int maVuAn, CancellationToken ct = default);

    /// <summary>Kèm VuAn.</summary>
    Task<NhanVat?> LayNhanVatAsync(int maNhanVat, CancellationToken ct = default);
    Task<List<NhanVat>> LayNhanVatTheoVuAnAsync(int maVuAn, CancellationToken ct = default);

    Task<DiaDiem?> LayDiaDiemAsync(int maDiaDiem, CancellationToken ct = default);
    Task<List<DiaDiem>> LayDiaDiemTheoVuAnAsync(int maVuAn, CancellationToken ct = default);

    /// <summary>Kèm DiaDiem, NhanVatNguon.</summary>
    Task<ManhMoi?> LayManhMoiAsync(int maManhMoi, CancellationToken ct = default);
    /// <summary>Kèm DiaDiem, NhanVatNguon.</summary>
    Task<List<ManhMoi>> LayManhMoiTheoVuAnAsync(int maVuAn, CancellationToken ct = default);
    Task<List<ManhMoi>> LayManhMoiTheoDiaDiemAsync(int maDiaDiem, CancellationToken ct = default);
    /// <summary>Manh mối có MaNhanVatNguon = nhân vật (manh mối lời khai của nhân vật).</summary>
    Task<List<ManhMoi>> LayManhMoiTheoNguonNhanVatAsync(int maNhanVat, CancellationToken ct = default);

    Task<BiMat?> LayBiMatAsync(int maBiMat, CancellationToken ct = default);
    Task<List<BiMat>> LayBiMatTheoNhanVatAsync(int maNhanVat, CancellationToken ct = default);

    Task<KyUc?> LayKyUcAsync(int maKyUc, CancellationToken ct = default);
    Task<List<KyUc>> LayKyUcTheoNhanVatAsync(int maNhanVat, CancellationToken ct = default);

    Task<DongThoiGian?> LaySuKienAsync(int maSuKien, CancellationToken ct = default);
    /// <summary>Kèm NhanVat, DiaDiem; sắp theo ThoiDiem. laSuThat = null: lấy tất cả.</summary>
    Task<List<DongThoiGian>> LayDongThoiGianAsync(int maVuAn, bool? laSuThat = null, CancellationToken ct = default);

    /// <summary>Manh mối có đang được tham chiếu (BiMat, KyUc, TinNhan, ManhMoiDaThu) hay không.</summary>
    Task<bool> ManhMoiDangDuocDungAsync(int maManhMoi, CancellationToken ct = default);

    /// <summary>
    /// Gỡ một manh mối khỏi mọi lượt chơi của một tài khoản (bản ghi đã thu thập, đính kèm tin nhắn); lượt chơi giữ lại.
    /// Thực thi NGAY (không chờ SaveChanges) nên phải gọi trong giao dịch.
    /// </summary>
    Task GoManhMoiKhoiLuotChoiAsync(int maManhMoi, int maTaiKhoan, CancellationToken ct = default);
}
