using System.Security.Cryptography;
using HoSoMat.BLL.Exceptions;
using HoSoMat.BLL.Validators;
using HoSoMat.DAL.Repositories;
using HoSoMat.DAL.Seed;

namespace HoSoMat.BLL.Services;

/// <summary>
/// Dùng khi chạy công khai (web, môi trường Production). Mật khẩu của 3 tài khoản mặc định đã công khai trong README
/// và mã nguồn, và dữ liệu mẫu tạo lại tài khoản nào bị thiếu. Vì vậy tài khoản mặc định còn dùng mật khẩu công khai
/// được đổi sang mật khẩu cấu hình, hoặc mật khẩu ngẫu nhiên không ai biết (quản trị viên đặt lại khi cần dùng).
/// Tài khoản quản trị bắt buộc có mật khẩu cấu hình để hệ thống không mất quyền quản trị.
/// </summary>
public static class BaoVeTaiKhoanMau
{
    private static readonly (string TenDangNhap, string MatKhauCongKhai)[] TaiKhoanMacDinh =
    [
        (DuLieuMau.TenDangNhapQuanTri, DuLieuMau.MatKhauQuanTri),
        (DuLieuMau.TenDangNhapBienKich, DuLieuMau.MatKhauBienKich),
        (DuLieuMau.TenDangNhapNguoiChoi, DuLieuMau.MatKhauNguoiChoi),
    ];

    /// <param name="matKhauCauHinh">Mật khẩu mới theo tên đăng nhập mặc định; thiếu hoặc rỗng = chưa cấu hình.</param>
    /// <returns>Mô tả từng tài khoản đã đổi mật khẩu, để ghi nhật ký. Chạy lại lần sau thì rỗng.</returns>
    /// <exception cref="InvalidOperationException">
    /// Tài khoản quản trị còn mật khẩu công khai mà chưa cấu hình mật khẩu mới, hoặc mật khẩu cấu hình không hợp lệ.
    /// </exception>
    public static async Task<List<string>> DoiMatKhauCongKhaiAsync(IUnitOfWorkFactory uowFactory,
        IReadOnlyDictionary<string, string?> matKhauCauHinh, CancellationToken ct = default)
    {
        var daDoi = new List<string>();
        await using var uow = uowFactory.Tao();
        foreach (var (ten, congKhai) in TaiKhoanMacDinh)
        {
            var taiKhoan = await uow.TaiKhoan.LayTheoTenDangNhapAsync(ten, ct);
            if (taiKhoan is null || !await AuthService.KhopMatKhauAsync(congKhai, taiKhoan.MatKhauHash))
                continue;

            var moi = matKhauCauHinh.GetValueOrDefault(ten);
            if (string.IsNullOrWhiteSpace(moi))
            {
                if (ten == DuLieuMau.TenDangNhapQuanTri)
                    throw new InvalidOperationException(
                        $"Tài khoản quản trị mặc định '{ten}' đang dùng mật khẩu công khai. " +
                        "Hãy cấu hình mật khẩu mới cho nó (TaiKhoanMau:QuanTri) rồi chạy lại.");
                moi = Convert.ToBase64String(RandomNumberGenerator.GetBytes(24));
                daDoi.Add($"{ten}: mật khẩu công khai → mật khẩu ngẫu nhiên (quản trị viên đặt lại nếu cần dùng)");
            }
            else
            {
                try
                {
                    KiemTraTaiKhoan.KiemTraMatKhau(moi);
                }
                catch (NghiepVuException ex)
                {
                    throw new InvalidOperationException($"Mật khẩu cấu hình cho '{ten}' không hợp lệ: {ex.Message}", ex);
                }
                if (moi == congKhai)
                    throw new InvalidOperationException($"Mật khẩu cấu hình cho '{ten}' trùng mật khẩu công khai.");
                daDoi.Add($"{ten}: mật khẩu công khai → mật khẩu đã cấu hình");
            }

            taiKhoan.MatKhauHash = await AuthService.BamMatKhauAsync(moi);
        }

        await uow.SaveChangesAsync(ct);
        return daDoi;
    }
}
