using System.Security.Cryptography;
using System.Text;
using HoSoMat.BLL.Exceptions;
using HoSoMat.BLL.Validators;
using HoSoMat.DAL.Entities;
using HoSoMat.DAL.Repositories;
using HoSoMat.DTO;

namespace HoSoMat.BLL.Services;

/// <summary>
/// Đăng ký (UC01), đăng nhập (UC02), đăng xuất, cập nhật hồ sơ và đổi mật khẩu (UC12).
/// Mật khẩu chỉ lưu dạng băm BCrypt; đăng nhập sai 5 lần liên tiếp thì tài khoản bị tạm khóa 15 phút.
/// </summary>
public class AuthService
{
    /// <summary>Hệ số chi phí BCrypt (2^11 vòng lặp).</summary>
    private const int DoKhoBCrypt = 11;

    /// <summary>Thông điệp chung khi sai tên đăng nhập hoặc mật khẩu – không nói rõ sai trường nào.</summary>
    private const string ThongDiepSaiThongTin = "Tên đăng nhập hoặc mật khẩu không đúng.";

    private readonly IUnitOfWorkFactory _uowFactory;
    private readonly PhienLamViec _phien;
    private readonly GioiHanDangNhap _gioiHanDangNhap;
    private readonly GioiHanDoiEmail _gioiHanDoiEmail;

    public AuthService(IUnitOfWorkFactory uowFactory, PhienLamViec phien, GioiHanDangNhap gioiHanDangNhap,
        GioiHanDoiEmail gioiHanDoiEmail)
    {
        _uowFactory = uowFactory ?? throw new ArgumentNullException(nameof(uowFactory));
        _phien = phien ?? throw new ArgumentNullException(nameof(phien));
        _gioiHanDangNhap = gioiHanDangNhap ?? throw new ArgumentNullException(nameof(gioiHanDangNhap));
        _gioiHanDoiEmail = gioiHanDoiEmail ?? throw new ArgumentNullException(nameof(gioiHanDoiEmail));
    }

    /// <summary>
    /// UC01 – Khách tự đăng ký tài khoản vai trò Người chơi. Không tự đăng nhập sau khi đăng ký.
    /// </summary>
    public async Task<TaiKhoanDTO> DangKyAsync(DangKyDTO dto, CancellationToken ct = default)
    {
        // Thao tác của Khách: không yêu cầu đăng nhập.
        ArgumentNullException.ThrowIfNull(dto);

        // 1. Kiểm tra dữ liệu nhập trước khi truy cập CSDL.
        string tenDangNhap = KiemTraTaiKhoan.ChuanHoaTenDangNhap(dto.TenDangNhap);
        KiemTraTaiKhoan.KiemTraMatKhau(dto.MatKhau);
        KiemTraTaiKhoan.KiemTraXacNhanMatKhau(dto.MatKhau, dto.XacNhanMatKhau);
        string hoTen = KiemTraTaiKhoan.ChuanHoaHoTen(dto.HoTen);
        string? email = KiemTraTaiKhoan.ChuanHoaEmail(dto.Email);

        await using var uow = _uowFactory.Tao();

        // 2. Kiểm tra trùng (TC05).
        await TrungTaiKhoan.KiemTraAsync(uow, tenDangNhap, email, null, ct);

        var vaiTro = await uow.VaiTro.LayTheoTenAsync(VaiTroTen.NguoiChoi, ct)
                     ?? throw new NghiepVuException(
                         "Hệ thống chưa có vai trò Người chơi. Vui lòng liên hệ quản trị viên.");

        // 3. Tạo tài khoản với mật khẩu đã băm.
        var taiKhoan = new TaiKhoan
        {
            TenDangNhap = tenDangNhap,
            MatKhauHash = await BamMatKhauAsync(dto.MatKhau),
            HoTen = hoTen,
            Email = email,
            MaVaiTro = vaiTro.MaVaiTro,
            VaiTro = vaiTro,
            TrangThai = true,
            SoLanSaiMatKhau = 0,
            NgayTao = DateTime.Now
        };
        uow.Them(taiKhoan);
        await TrungTaiKhoan.LuuAsync(uow, tenDangNhap, email, null, ct);

        return MapTaiKhoan(taiKhoan);
    }

    /// <summary>
    /// UC02 – Đăng nhập. Thành công: đặt lại bộ đếm sai, lưu thời điểm đăng nhập và ghi vào phiên làm việc.
    /// Sai mật khẩu 5 lần liên tiếp thì khóa tạm 15 phút (TC02, TC03).
    /// </summary>
    /// <param name="nguon">
    /// Nơi gửi yêu cầu (bản web: địa chỉ IP của người dùng). Có nguồn thì chỉ nguồn đó bị khóa tạm
    /// (<see cref="GioiHanDangNhap"/>): người ngoài nhập sai không khóa được chủ tài khoản. Không có nguồn thì khóa cả
    /// tài khoản trong CSDL.
    /// </param>
    public async Task<TaiKhoanDTO> DangNhapAsync(string tenDangNhap, string matKhau, string? nguon = null,
        CancellationToken ct = default)
    {
        // Thao tác của Khách: không yêu cầu đăng nhập.
        // 1. Dữ liệu không rỗng.
        if (string.IsNullOrWhiteSpace(tenDangNhap) || string.IsNullOrWhiteSpace(matKhau))
            throw new NghiepVuException("Vui lòng nhập tên đăng nhập và mật khẩu.");

        await using var uow = _uowFactory.Tao();

        // 2. Tìm tài khoản (không phân biệt hoa thường). Không tồn tại → thông điệp chung.
        var taiKhoan = await uow.TaiKhoan.LayTheoTenDangNhapAsync(tenDangNhap.Trim(), ct)
                       ?? throw new NghiepVuException(ThongDiepSaiThongTin);

        // 3c. Bị quản trị viên khóa.
        if (!taiKhoan.TrangThai)
            throw new NghiepVuException("Tài khoản đã bị khóa. Vui lòng liên hệ quản trị viên.");

        DateTime bayGio = DateTime.Now;
        bool dungMatKhau;
        if (nguon is not null)
        {
            // 3a–3b theo nguồn (bản web): ghi nhận lần thử TRƯỚC khi so mật khẩu; nguồn đang bị khóa thì không so.
            if (!_gioiHanDangNhap.GhiNhanLanThu(taiKhoan.MaTaiKhoan, nguon, bayGio, out var khoaDen))
                throw DangKhoaTam(khoaDen, bayGio);
            dungMatKhau = await KhopMatKhauAsync(matKhau, taiKhoan.MatKhauHash);
            if (!dungMatKhau && _gioiHanDangNhap.DangKhoa(taiKhoan.MaTaiKhoan, nguon, bayGio))
                throw VuaBiKhoaTam();
            if (dungMatKhau)
                _gioiHanDangNhap.DatLai(taiKhoan.MaTaiKhoan, nguon);
        }
        else
        {
            // 3b. Đang trong thời gian khóa tạm: không kiểm tra mật khẩu để chặn dò mật khẩu.
            if (taiKhoan.KhoaDen is { } khoaDen && khoaDen > bayGio)
                throw DangKhoaTam(khoaDen, bayGio);

            // 3a. Ghi nhận lần thử TRƯỚC khi so mật khẩu, bằng một câu UPDATE nguyên tử: dù gửi song song, mỗi chu kỳ
            //     khóa chỉ có tối đa 5 lần thử. Lần thứ 5 khóa tạm 15 phút ngay; nếu mật khẩu đúng, bước 4 gỡ khóa.
            DateTime khoaMoi = bayGio.AddMinutes(LuatChoi.SoPhutKhoaTaiKhoan);
            if (!await uow.TaiKhoan.GhiNhanLanThuMatKhauAsync(
                    taiKhoan.MaTaiKhoan, LuatChoi.SoLanSaiMatKhauToiDa, bayGio, khoaMoi, ct))
                throw DangKhoaTam(khoaMoi, bayGio); // một lần thử song song vừa khóa tài khoản

            dungMatKhau = await KhopMatKhauAsync(matKhau, taiKhoan.MatKhauHash);
            // Báo theo trạng thái trong CSDL sau lần thử, không theo bộ đếm đã đọc ở bước 2: lần thử song song có thể
            // đã khóa tài khoản, hoặc lần đăng nhập đúng song song đã đặt lại bộ đếm.
            if (!dungMatKhau && await uow.TaiKhoan.LayKhoaDenAsync(taiKhoan.MaTaiKhoan, ct) > bayGio)
                throw VuaBiKhoaTam();
        }
        if (!dungMatKhau)
            throw new NghiepVuException(ThongDiepSaiThongTin);

        // 4. Thành công: đặt lại bộ đếm, gỡ khóa tạm, cập nhật lần đăng nhập cuối, lưu phiên làm việc.
        await uow.TaiKhoan.DatLaiSauDangNhapAsync(taiKhoan.MaTaiKhoan, bayGio, ct);
        taiKhoan.SoLanSaiMatKhau = 0;
        taiKhoan.KhoaDen = null;
        taiKhoan.LanDangNhapCuoi = bayGio;

        var nguoiDung = MapTaiKhoan(taiKhoan);
        _phien.DatNguoiDung(nguoiDung);
        return nguoiDung;
    }

    /// <summary>Kết thúc phiên làm việc hiện tại (không lỗi nếu chưa đăng nhập).</summary>
    public void DangXuat()
    {
        _phien.DangXuat();
    }

    /// <summary>
    /// Dựng lại phiên từ CSDL theo mã tài khoản và dấu phiên lưu lúc đăng nhập (web: mỗi yêu cầu HTTP, mỗi mạch Blazor
    /// và mỗi lần kiểm tra định kỳ). Tài khoản không còn, bị quản trị viên khóa, hoặc đã đổi mật khẩu/vai trò (dấu phiên
    /// khác) thì phiên này bị đăng xuất và trả null. Khóa tạm do người khác nhập sai mật khẩu không cắt phiên đang dùng.
    /// </summary>
    public async Task<TaiKhoanDTO?> KhoiPhucPhienAsync(int maTaiKhoan, string? dauPhien, CancellationToken ct = default)
    {
        await using var uow = _uowFactory.Tao();
        var taiKhoan = await uow.TaiKhoan.LayTheoIdAsync(maTaiKhoan, ct);
        if (taiKhoan is null || !taiKhoan.TrangThai || TinhDauPhien(taiKhoan) != dauPhien)
        {
            _phien.DangXuat();
            return null;
        }

        var nguoiDung = MapTaiKhoan(taiKhoan);
        _phien.DatNguoiDung(nguoiDung);
        return nguoiDung;
    }

    /// <summary>
    /// UC12 – Người dùng đang đăng nhập cập nhật họ tên và email của chính mình. Mỗi lần đổi sang email khác, kể cả
    /// lần bị từ chối vì trùng, tính vào <see cref="GioiHanDoiEmail"/>; giữ nguyên hay xóa email thì không tính.
    /// </summary>
    public async Task<TaiKhoanDTO> CapNhatHoSoAsync(string hoTen, string? email, CancellationToken ct = default)
    {
        var nguoiDung = _phien.YeuCauDangNhap();

        string hoTenMoi = KiemTraTaiKhoan.ChuanHoaHoTen(hoTen);
        string? emailMoi = KiemTraTaiKhoan.ChuanHoaEmail(email);

        await using var uow = _uowFactory.Tao();
        var taiKhoan = await uow.TaiKhoan.LayTheoIdAsync(nguoiDung.MaTaiKhoan, ct)
                       ?? throw new KhongTimThayException("Không tìm thấy tài khoản của bạn.");

        // Ghi nhận lần đổi email TRƯỚC khi kiểm tra trùng: hết lượt thì không báo địa chỉ đã có tài khoản hay chưa.
        DateTime bayGio = DateTime.Now;
        if (emailMoi is not null && !string.Equals(emailMoi, taiKhoan.Email, StringComparison.OrdinalIgnoreCase)
            && !_gioiHanDoiEmail.GhiNhanLanDoi(taiKhoan.MaTaiKhoan, bayGio, out var hetChuKy))
            throw new NghiepVuException($"Bạn chỉ được thử đổi email {LuatChoi.SoLanDoiEmailToiDa} lần trong " +
                $"{LuatChoi.SoPhutDemDoiEmail} phút. Hãy thử lại sau {SoPhutConLai(hetChuKy, bayGio)} phút.");

        await TrungTaiKhoan.KiemTraAsync(uow, null, emailMoi, taiKhoan.MaTaiKhoan, ct);

        taiKhoan.HoTen = hoTenMoi;
        taiKhoan.Email = emailMoi;
        await TrungTaiKhoan.LuuAsync(uow, null, emailMoi, taiKhoan.MaTaiKhoan, ct);

        // Cập nhật phiên để giao diện hiển thị ngay họ tên mới. Phiên đã cũ (mật khẩu hay vai trò đổi ở nơi khác) chỉ
        // nhận họ tên và email, giữ vai trò và dấu phiên cũ: lưu hồ sơ không làm mới được nó. Phiên bị đăng xuất trong
        // lúc lưu (lần kiểm tra định kỳ chạy xen vào) thì không được dựng lại.
        var dto = MapTaiKhoan(taiKhoan);
        if (dto.DauPhien != nguoiDung.DauPhien)
        {
            nguoiDung.HoTen = dto.HoTen;
            nguoiDung.Email = dto.Email;
            dto = nguoiDung;
        }
        if (_phien.NguoiDung is { } hienTai && hienTai.MaTaiKhoan == dto.MaTaiKhoan && hienTai.DauPhien == dto.DauPhien)
            _phien.DatNguoiDung(dto);
        return dto;
    }

    /// <summary>
    /// UC12 – Đổi mật khẩu: phải nhập đúng mật khẩu hiện tại; mật khẩu mới hợp lệ và khớp xác nhận. Trả về người dùng
    /// với dấu phiên mới (đã ghi vào phiên này); web phải cấp lại cookie, các phiên khác của tài khoản hết hiệu lực.
    /// </summary>
    /// <param name="nguon">
    /// Nơi gửi yêu cầu (bản web): nhập sai mật khẩu hiện tại tính chung bộ đếm khóa tạm với đăng nhập
    /// (<see cref="GioiHanDangNhap"/>), để người cầm được cookie của chủ tài khoản không dò được mật khẩu.
    /// </param>
    public async Task<TaiKhoanDTO> DoiMatKhauAsync(string matKhauCu, string matKhauMoi, string xacNhan,
        string? nguon = null, CancellationToken ct = default)
    {
        var nguoiDung = _phien.YeuCauDangNhap();

        if (string.IsNullOrEmpty(matKhauCu))
            throw new NghiepVuException("Vui lòng nhập mật khẩu hiện tại.");
        KiemTraTaiKhoan.KiemTraMatKhau(matKhauMoi);
        KiemTraTaiKhoan.KiemTraXacNhanMatKhau(matKhauMoi, xacNhan);
        if (string.Equals(matKhauMoi, matKhauCu, StringComparison.Ordinal))
            throw new NghiepVuException("Mật khẩu mới phải khác mật khẩu hiện tại.");

        await using var uow = _uowFactory.Tao();
        var taiKhoan = await uow.TaiKhoan.LayTheoIdAsync(nguoiDung.MaTaiKhoan, ct)
                       ?? throw new KhongTimThayException("Không tìm thấy tài khoản của bạn.");

        // Như đăng nhập theo nguồn: ghi nhận lần thử TRƯỚC khi so mật khẩu; nguồn đang bị khóa thì không so.
        DateTime bayGio = DateTime.Now;
        if (nguon is not null && !_gioiHanDangNhap.GhiNhanLanThu(taiKhoan.MaTaiKhoan, nguon, bayGio, out var khoaDen))
            throw DangKhoaTam(khoaDen, bayGio);
        if (!await KhopMatKhauAsync(matKhauCu, taiKhoan.MatKhauHash))
        {
            if (nguon is not null && _gioiHanDangNhap.DangKhoa(taiKhoan.MaTaiKhoan, nguon, bayGio))
                throw VuaBiKhoaTam();
            throw new NghiepVuException("Mật khẩu hiện tại không đúng.");
        }
        if (nguon is not null)
            _gioiHanDangNhap.DatLai(taiKhoan.MaTaiKhoan, nguon);

        taiKhoan.MatKhauHash = await BamMatKhauAsync(matKhauMoi);
        await uow.SaveChangesAsync(ct);

        var dto = MapTaiKhoan(taiKhoan);
        _phien.DatNguoiDung(dto);
        return dto;
    }

    // ----------------------------------------------------------------------------------
    // Hàm hỗ trợ
    // ----------------------------------------------------------------------------------

    private static NghiepVuException DangKhoaTam(DateTime khoaDen, DateTime bayGio) => new(
        "Tài khoản đang bị tạm khóa do nhập sai mật khẩu nhiều lần. " +
        $"Thử lại sau {SoPhutConLai(khoaDen, bayGio)} phút.");

    private static NghiepVuException VuaBiKhoaTam() => new(
        $"Bạn đã nhập sai mật khẩu {LuatChoi.SoLanSaiMatKhauToiDa} lần liên tiếp. " +
        $"Tài khoản bị tạm khóa {LuatChoi.SoPhutKhoaTaiKhoan} phút.");

    /// <summary>Số phút (làm tròn lên, ít nhất 1) từ <paramref name="bayGio"/> tới <paramref name="den"/>.</summary>
    private static int SoPhutConLai(DateTime den, DateTime bayGio)
        => Math.Max(1, (int)Math.Ceiling((den - bayGio).TotalMinutes));

    // BCrypt tốn khoảng 0,1–0,3 giây CPU: chạy trên thread pool để không chặn trang Blazor đang gọi.
    internal static Task<string> BamMatKhauAsync(string matKhau)
        => Task.Run(() => BCrypt.Net.BCrypt.HashPassword(matKhau, DoKhoBCrypt));

    /// <summary>So khớp mật khẩu với chuỗi băm; chuỗi băm hỏng được coi là không khớp.</summary>
    internal static Task<bool> KhopMatKhauAsync(string matKhau, string matKhauHash)
        => Task.Run(() =>
        {
            try
            {
                return BCrypt.Net.BCrypt.Verify(matKhau, matKhauHash);
            }
            catch (BCrypt.Net.SaltParseException)
            {
                return false;
            }
            catch (ArgumentException)
            {
                return false;
            }
        });

    /// <summary>Băm (vai trò, chuỗi băm mật khẩu): BCrypt sinh muối mới mỗi lần đổi mật khẩu nên dấu luôn đổi theo.</summary>
    internal static string TinhDauPhien(TaiKhoan tk)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{tk.MaVaiTro}|{tk.MatKhauHash}")), 0, 12);

    private static TaiKhoanDTO MapTaiKhoan(TaiKhoan tk) => new()
    {
        DauPhien = TinhDauPhien(tk),
        MaTaiKhoan = tk.MaTaiKhoan,
        TenDangNhap = tk.TenDangNhap,
        HoTen = tk.HoTen,
        Email = tk.Email,
        MaVaiTro = tk.MaVaiTro,
        TenVaiTro = tk.VaiTro?.TenVaiTro ?? "",
        TrangThai = tk.TrangThai,
        SoLanSaiMatKhau = tk.SoLanSaiMatKhau,
        KhoaDen = tk.KhoaDen,
        NgayTao = tk.NgayTao,
        LanDangNhapCuoi = tk.LanDangNhapCuoi
    };
}
