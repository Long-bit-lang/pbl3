using HoSoMat.DAL.Entities;

namespace HoSoMat.DAL.Repositories;

public interface ITaiKhoanRepository
{
    /// <summary>Kèm VaiTro.</summary>
    Task<TaiKhoan?> LayTheoIdAsync(int maTaiKhoan, CancellationToken ct = default);
    /// <summary>Kèm VaiTro. So khớp không phân biệt hoa thường.</summary>
    Task<TaiKhoan?> LayTheoTenDangNhapAsync(string tenDangNhap, CancellationToken ct = default);
    Task<bool> TonTaiTenDangNhapAsync(string tenDangNhap, CancellationToken ct = default);
    Task<bool> TonTaiEmailAsync(string email, int? boQuaMaTaiKhoan = null, CancellationToken ct = default);
    /// <summary>Tìm theo tên đăng nhập/họ tên/email chứa từ khóa và lọc vai trò (null = tất cả). Kèm VaiTro.</summary>
    Task<List<TaiKhoan>> TimKiemAsync(string? tuKhoa, string? tenVaiTro, CancellationToken ct = default);
    /// <summary>
    /// Số tài khoản đang hoạt động thuộc vai trò, đồng thời GIỮ các dòng đó tới hết giao dịch hiện tại (UPDATE không
    /// đổi giá trị, thực thi ngay). UPDATE chờ khóa của dòng nó quét – SELECT thì không khi CSDL bật
    /// READ_COMMITTED_SNAPSHOT (CSDL do EF tạo) – nên hai giao dịch cùng gọi chạy lần lượt: giao dịch sau đếm sau khi
    /// giao dịch trước xác nhận. Gọi trong giao dịch, trước khi đọc tài khoản sắp sửa.
    /// </summary>
    Task<int> GiuVaDemTheoVaiTroAsync(string tenVaiTro, CancellationToken ct = default);

    /// <summary>
    /// Ghi nhận một lần thử mật khẩu bằng một câu UPDATE nguyên tử (chạy ngay, không chờ SaveChanges), nên các
    /// lần thử song song không ghi đè bộ đếm của nhau: tăng bộ đếm; lần thứ <paramref name="soLanToiDa"/> thì
    /// khóa đến <paramref name="khoaDen"/> và đặt lại bộ đếm. Trả false, không ghi gì, nếu đang bị khóa tạm.
    /// </summary>
    Task<bool> GhiNhanLanThuMatKhauAsync(int maTaiKhoan, int soLanToiDa, DateTime bayGio, DateTime khoaDen,
        CancellationToken ct = default);
    /// <summary>Đăng nhập thành công: đặt lại bộ đếm sai, gỡ khóa tạm, ghi thời điểm đăng nhập (chạy ngay).</summary>
    Task DatLaiSauDangNhapAsync(int maTaiKhoan, DateTime bayGio, CancellationToken ct = default);
    /// <summary>Thời điểm hết khóa tạm đọc thẳng từ CSDL (bỏ qua thực thể đang theo dõi, có thể đã cũ).</summary>
    Task<DateTime?> LayKhoaDenAsync(int maTaiKhoan, CancellationToken ct = default);
}
