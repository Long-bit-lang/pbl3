using HoSoMat.DTO;

namespace HoSoMat.BLL.Services;

/// <summary>
/// Khóa tạm đăng nhập theo (tài khoản, nguồn gửi) cho bản web (singleton, giữ trong bộ nhớ): sai mật khẩu 5 lần liên
/// tiếp từ một nguồn (đăng nhập hay đổi mật khẩu) thì nguồn đó bị chặn 15 phút với tài khoản ấy. Người ngoài biết tên đăng nhập (vd "quantri") không
/// khóa được chủ tài khoản đăng nhập từ nơi khác. Khởi động lại máy chủ thì bộ đếm về 0; tầng web vẫn giới hạn số lần
/// gửi biểu mẫu theo IP.
/// </summary>
public sealed class GioiHanDangNhap
{
    // Quá số mục này thì dọn các bộ đếm đã nguội (không còn khóa, lần thử cuối cách đây quá một chu kỳ khóa).
    private const int SoMucToiDa = 10_000;

    private readonly object _khoa = new();
    private readonly Dictionary<(int MaTaiKhoan, string Nguon), DemSai> _dem = new();

    /// <summary>
    /// Ghi nhận một lần thử TRƯỚC khi so mật khẩu, nên gửi song song cũng chỉ có tối đa 5 lần thử mỗi chu kỳ khóa. Lần
    /// thứ 5 khóa ngay; nếu mật khẩu đúng, <see cref="DatLai"/> gỡ khóa. Trả false nếu nguồn đang bị khóa với tài
    /// khoản, kèm thời điểm hết khóa.
    /// </summary>
    public bool GhiNhanLanThu(int maTaiKhoan, string nguon, DateTime bayGio, out DateTime khoaDen)
    {
        lock (_khoa)
        {
            var khoa = (maTaiKhoan, nguon);
            if (_dem.TryGetValue(khoa, out var dem) && dem.KhoaDen > bayGio)
            {
                khoaDen = dem.KhoaDen.Value;
                return false;
            }
            if (_dem.Count >= SoMucToiDa)
                DonDep(bayGio);

            // Giống câu UPDATE của nhánh không nguồn (TaiKhoanRepository.GhiNhanLanThuMatKhauAsync): lần thứ 5 về 0 và
            // khóa; khóa hết hạn thì đếm lại từ đầu.
            var soLan = (dem?.SoLanSai ?? 0) + 1;
            khoaDen = bayGio.AddMinutes(LuatChoi.SoPhutKhoaTaiKhoan);
            _dem[khoa] = soLan >= LuatChoi.SoLanSaiMatKhauToiDa
                ? new DemSai(0, khoaDen, bayGio)
                : new DemSai(soLan, null, bayGio);
            return true;
        }
    }

    /// <summary>Nguồn đang bị khóa với tài khoản (vd lần thử vừa ghi nhận là lần sai thứ 5).</summary>
    public bool DangKhoa(int maTaiKhoan, string nguon, DateTime bayGio)
    {
        lock (_khoa)
            return _dem.TryGetValue((maTaiKhoan, nguon), out var dem) && dem.KhoaDen > bayGio;
    }

    /// <summary>Nhập đúng mật khẩu: xóa bộ đếm của nguồn với tài khoản.</summary>
    public void DatLai(int maTaiKhoan, string nguon)
    {
        lock (_khoa)
            _dem.Remove((maTaiKhoan, nguon));
    }

    /// <summary>
    /// Quản trị viên đặt lại mật khẩu hoặc mở khóa: xóa bộ đếm của mọi nguồn với tài khoản, để chủ tài khoản vào được
    /// ngay cả từ nơi vừa bị khóa tạm.
    /// </summary>
    public void DatLaiMoiNguon(int maTaiKhoan)
    {
        lock (_khoa)
            foreach (var khoa in _dem.Keys.Where(k => k.MaTaiKhoan == maTaiKhoan).ToList())
                _dem.Remove(khoa);
    }

    private void DonDep(DateTime bayGio)
    {
        var nguoi = bayGio.AddMinutes(-LuatChoi.SoPhutKhoaTaiKhoan);
        foreach (var khoa in _dem.Where(m => !(m.Value.KhoaDen > bayGio) && m.Value.LanThuCuoi < nguoi)
                     .Select(m => m.Key).ToList())
            _dem.Remove(khoa);
    }

    private sealed record DemSai(int SoLanSai, DateTime? KhoaDen, DateTime LanThuCuoi);
}
