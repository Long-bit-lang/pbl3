using HoSoMat.DTO;

namespace HoSoMat.BLL.Services;

/// <summary>
/// Giới hạn số lần thử đổi email ở hồ sơ cá nhân (singleton, giữ trong bộ nhớ): mỗi tài khoản 5 lần trong 60 phút, tính
/// cả lần bị từ chối vì trùng. Câu "Email đã được sử dụng bởi tài khoản khác." cho biết địa chỉ đã có tài khoản, mà sự
/// kiện của mạch Blazor không đi qua bộ giới hạn yêu cầu HTTP, nên không có giới hạn này thì một tài khoản dò được hàng
/// nghìn địa chỉ mỗi phút. Khởi động lại máy chủ thì bộ đếm về 0. Mỗi tài khoản một mục, số mục không vượt số tài khoản
/// nên không cần dọn.
/// </summary>
public sealed class GioiHanDoiEmail
{
    private static readonly TimeSpan ChuKy = TimeSpan.FromMinutes(LuatChoi.SoPhutDemDoiEmail);

    private readonly object _khoa = new();
    private readonly Dictionary<int, (DateTime BatDau, int SoLan)> _dem = new();

    /// <summary>
    /// Ghi nhận một lần thử đổi email TRƯỚC khi kiểm tra trùng, nên gửi song song từ nhiều thẻ cũng không vượt giới
    /// hạn. Trả false nếu tài khoản đã dùng hết lượt của chu kỳ đếm hiện tại, kèm thời điểm hết chu kỳ.
    /// </summary>
    public bool GhiNhanLanDoi(int maTaiKhoan, DateTime bayGio, out DateTime hetChuKy)
    {
        lock (_khoa)
        {
            if (!_dem.TryGetValue(maTaiKhoan, out var dem) || bayGio >= dem.BatDau + ChuKy)
                dem = (bayGio, 0); // chu kỳ mới
            hetChuKy = dem.BatDau + ChuKy;
            if (dem.SoLan >= LuatChoi.SoLanDoiEmailToiDa)
                return false;
            _dem[maTaiKhoan] = (dem.BatDau, dem.SoLan + 1);
            return true;
        }
    }
}
