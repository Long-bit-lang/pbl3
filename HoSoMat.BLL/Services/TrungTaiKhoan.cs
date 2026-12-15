using HoSoMat.BLL.Exceptions;
using HoSoMat.DAL.Repositories;
using Microsoft.EntityFrameworkCore;

namespace HoSoMat.BLL.Services;

/// <summary>
/// Tên đăng nhập và email (nếu có) là duy nhất (chỉ mục duy nhất trong CSDL). Kiểm tra trước khi ghi để báo lỗi dễ hiểu;
/// giữa bước kiểm tra và lúc ghi, yêu cầu khác (hai thẻ, hai người cùng lúc) có thể ghi trùng trước: chỉ mục từ chối và
/// <see cref="LuuAsync"/> báo đúng lỗi như bước kiểm tra thay cho lỗi CSDL.
/// </summary>
internal static class TrungTaiKhoan
{
    /// <param name="tenDangNhap">Tên đăng nhập sẽ ghi; null khi không đổi tên.</param>
    /// <param name="maTaiKhoanDangSua">Tài khoản đang sửa (email của chính nó không tính là trùng).</param>
    public static async Task KiemTraAsync(IUnitOfWork uow, string? tenDangNhap, string? email, int? maTaiKhoanDangSua,
        CancellationToken ct)
    {
        if (tenDangNhap is not null && await uow.TaiKhoan.TonTaiTenDangNhapAsync(tenDangNhap, ct))
            throw new NghiepVuException("Tên đăng nhập đã tồn tại.");
        if (email is not null && await uow.TaiKhoan.TonTaiEmailAsync(email, maTaiKhoanDangSua, ct))
            throw new NghiepVuException("Email đã được sử dụng bởi tài khoản khác.");
    }

    /// <summary>Lưu thay đổi; ghi bị từ chối vì trùng thì báo lỗi trùng, lỗi ghi khác giữ nguyên.</summary>
    public static async Task LuuAsync(IUnitOfWork uow, string? tenDangNhap, string? email, int? maTaiKhoanDangSua,
        CancellationToken ct)
    {
        try
        {
            await uow.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            try
            {
                await KiemTraAsync(uow, tenDangNhap, email, maTaiKhoanDangSua, ct); // truy vấn thẳng CSDL, không đọc bản chưa lưu
            }
            catch (Exception loiKiemTra) when (loiKiemTra is not (NghiepVuException or OperationCanceledException))
            {
                // Kiểm tra lại cũng lỗi (vd mất kết nối CSDL): ném lỗi ghi gốc bên dưới, không để lỗi phụ che mất nó.
            }
            throw;
        }
    }
}
