using System.Text.RegularExpressions;
using HoSoMat.BLL.Abstractions;
using HoSoMat.BLL.Exceptions;
using HoSoMat.BLL.Validators;
using HoSoMat.DAL.Entities;
using HoSoMat.DAL.Repositories;
using HoSoMat.DTO;

namespace HoSoMat.BLL.Services;

/// <summary>
/// Chức năng của Quản trị viên: quản lý tài khoản và phân quyền (UC18), cấu hình AI cho từng loại agent (UC19),
/// xem nhật ký agent và thống kê lượt gọi AI (UC20). Mọi phương thức chỉ dành cho vai trò QuanTri; phương thức ghi còn
/// xét lại phiên của người bấm trong CSDL (<see cref="YeuCauConLaQuanTriAsync"/>).
/// </summary>
public class AdminService
{
    /// <summary>Hệ số chi phí BCrypt (2^11 vòng lặp).</summary>
    private const int DoKhoBCrypt = 11;

    // Miền giá trị hợp lệ của cấu hình AI (khớp bảng CauHinhAI).
    private const int ModelDoDaiToiDa = 50;
    private const int MaxTokensToiThieu = 64;
    private const int MaxTokensToiDa = 128_000;
    private const int ThoiGianChoToiThieu = 5;
    private const int ThoiGianChoToiDa = 600;

    // Giới hạn khi xem nhật ký / thống kê để tránh tải quá nhiều dữ liệu.
    private const int SoDongNhatKyMacDinh = 500;
    private const int SoDongNhatKyToiDa = 5000;
    private const int SoNgayThongKeToiDa = 366;

    // Tên model hợp lệ, ví dụ "qwen3:8b", "llama3.1:8b-instruct-q4_K_M", "claude-haiku-5-5".
    private static readonly Regex MauTenModel = new(@"^[A-Za-z0-9._:/-]+$");

    private readonly IUnitOfWorkFactory _uowFactory;
    private readonly PhienLamViec _phien;
    private readonly IKiemTraKetNoiAI _kiemTraKetNoi;
    private readonly GioiHanDangNhap _gioiHanDangNhap;

    public AdminService(IUnitOfWorkFactory uowFactory, PhienLamViec phien, IKiemTraKetNoiAI kiemTraKetNoi,
        GioiHanDangNhap gioiHanDangNhap)
    {
        _uowFactory = uowFactory ?? throw new ArgumentNullException(nameof(uowFactory));
        _phien = phien ?? throw new ArgumentNullException(nameof(phien));
        _kiemTraKetNoi = kiemTraKetNoi ?? throw new ArgumentNullException(nameof(kiemTraKetNoi));
        _gioiHanDangNhap = gioiHanDangNhap ?? throw new ArgumentNullException(nameof(gioiHanDangNhap));
    }

    // ==================================================================================
    // UC18 – Quản lý tài khoản, phân quyền
    // ==================================================================================

    /// <summary>Tìm theo tên đăng nhập/họ tên/email chứa từ khóa; lọc theo vai trò (null hoặc rỗng = tất cả).</summary>
    public async Task<List<TaiKhoanDTO>> TimTaiKhoanAsync(string? tuKhoa, string? tenVaiTro,
        CancellationToken ct = default)
    {
        _phien.YeuCauVaiTro(VaiTroTen.QuanTri);

        string? tuKhoaLoc = string.IsNullOrWhiteSpace(tuKhoa) ? null : tuKhoa.Trim();
        string? vaiTroLoc = string.IsNullOrWhiteSpace(tenVaiTro) ? null : KiemTraTaiKhoan.ChuanHoaTenVaiTro(tenVaiTro);

        await using var uow = _uowFactory.Tao();
        var danhSach = await uow.TaiKhoan.TimKiemAsync(tuKhoaLoc, vaiTroLoc, ct);
        return danhSach.Select(MapTaiKhoan).ToList();
    }

    /// <summary>Quản trị viên tạo tài khoản với vai trò bất kỳ (NguoiChoi, BienKich, QuanTri).</summary>
    public async Task<TaiKhoanDTO> TaoTaiKhoanAsync(TaoTaiKhoanDTO dto, CancellationToken ct = default)
    {
        var toi = _phien.YeuCauVaiTro(VaiTroTen.QuanTri);
        ArgumentNullException.ThrowIfNull(dto);

        string tenDangNhap = KiemTraTaiKhoan.ChuanHoaTenDangNhap(dto.TenDangNhap);
        KiemTraTaiKhoan.KiemTraMatKhau(dto.MatKhau);
        string hoTen = KiemTraTaiKhoan.ChuanHoaHoTen(dto.HoTen);
        string? email = KiemTraTaiKhoan.ChuanHoaEmail(dto.Email);
        string tenVaiTro = KiemTraTaiKhoan.ChuanHoaTenVaiTro(dto.TenVaiTro);

        await using var uow = _uowFactory.Tao();
        await TrungTaiKhoan.KiemTraAsync(uow, tenDangNhap, email, null, ct);
        var vaiTro = await LayVaiTroTheoTenAsync(uow, tenVaiTro, ct);
        string matKhauHash = await BamMatKhauAsync(dto.MatKhau);
        await YeuCauConLaQuanTriAsync(uow, toi, ct); // sau bước băm (chậm): xét xong là ghi ngay
        var taiKhoan = new TaiKhoan
        {
            TenDangNhap = tenDangNhap,
            MatKhauHash = matKhauHash,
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
    /// Khóa tài khoản (TrangThai = false). Không được tự khóa mình và không được khóa
    /// quản trị viên đang hoạt động cuối cùng. Khóa tài khoản đã bị khóa thì không làm gì.
    /// </summary>
    public async Task<TaiKhoanDTO> KhoaTaiKhoanAsync(int maTaiKhoan, CancellationToken ct = default)
    {
        var toi = _phien.YeuCauVaiTro(VaiTroTen.QuanTri);
        if (maTaiKhoan == toi.MaTaiKhoan)
            throw new NghiepVuException("Bạn không thể tự khóa tài khoản của chính mình.");

        await using var uow = _uowFactory.Tao();
        await using var giaoDich = await uow.BatDauGiaoDichAsync(ct);
        // Giữ mọi quản trị viên đang hoạt động TRƯỚC khi đọc: hai yêu cầu khóa/hạ quyền cùng lúc chạy lần lượt.
        int soQuanTri = await uow.TaiKhoan.GiuVaDemTheoVaiTroAsync(VaiTroTen.QuanTri, ct);
        await YeuCauConLaQuanTriAsync(uow, toi, ct); // sau khi giữ: thẻ khác vừa khóa mình xong thì thấy ngay
        var taiKhoan = await LayTaiKhoanAsync(uow, maTaiKhoan, ct);
        if (!taiKhoan.TrangThai)
            return MapTaiKhoan(taiKhoan);

        // Chốt chặn: người bấm đang hoạt động đã được giữ và đếm, nên chỉ một cuộc đua hiếm mới tới được đây.
        if (LaQuanTri(taiKhoan) && soQuanTri <= 1)
            throw new NghiepVuException("Không thể khóa quản trị viên đang hoạt động cuối cùng của hệ thống.");

        taiKhoan.TrangThai = false;
        await uow.SaveChangesAsync(ct);
        await giaoDich.XacNhanAsync(ct);
        return MapTaiKhoan(taiKhoan);
    }

    /// <summary>
    /// Mở khóa: TrangThai = true, đặt lại bộ đếm đăng nhập sai và xóa khóa tạm (cột KhoaDen và khóa theo nguồn của
    /// bản web). Không được tự mở khóa mình.
    /// </summary>
    public async Task<TaiKhoanDTO> MoKhoaTaiKhoanAsync(int maTaiKhoan, CancellationToken ct = default)
    {
        var toi = _phien.YeuCauVaiTro(VaiTroTen.QuanTri);
        if (maTaiKhoan == toi.MaTaiKhoan)
            throw new NghiepVuException("Bạn không thể tự mở khóa tài khoản của chính mình.");

        await using var uow = _uowFactory.Tao();
        await YeuCauConLaQuanTriAsync(uow, toi, ct);
        var taiKhoan = await LayTaiKhoanAsync(uow, maTaiKhoan, ct);
        taiKhoan.TrangThai = true;
        taiKhoan.KhoaDen = null;
        taiKhoan.SoLanSaiMatKhau = 0;
        await uow.SaveChangesAsync(ct);
        _gioiHanDangNhap.DatLaiMoiNguon(maTaiKhoan);
        return MapTaiKhoan(taiKhoan);
    }

    /// <summary>
    /// Đặt lại mật khẩu (người dùng quên mật khẩu). Đồng thời gỡ khóa tạm do đăng nhập sai (cột KhoaDen và khóa theo
    /// nguồn của bản web) để người dùng đăng nhập được ngay bằng mật khẩu mới (không thay đổi khóa của quản trị viên).
    /// Không đặt lại mật khẩu của chính mình: việc đó làm ở trang Đổi mật khẩu, nơi cấp lại cookie đăng nhập.
    /// </summary>
    public async Task<TaiKhoanDTO> DatLaiMatKhauAsync(int maTaiKhoan, string matKhauMoi, CancellationToken ct = default)
    {
        var toi = _phien.YeuCauVaiTro(VaiTroTen.QuanTri);
        if (maTaiKhoan == toi.MaTaiKhoan)
            throw new NghiepVuException("Bạn không thể tự đặt lại mật khẩu của mình: hãy dùng trang Đổi mật khẩu.");
        KiemTraTaiKhoan.KiemTraMatKhau(matKhauMoi);

        await using var uow = _uowFactory.Tao();
        var taiKhoan = await LayTaiKhoanAsync(uow, maTaiKhoan, ct);
        string matKhauHash = await BamMatKhauAsync(matKhauMoi);
        await YeuCauConLaQuanTriAsync(uow, toi, ct); // như TaoTaiKhoanAsync
        taiKhoan.MatKhauHash = matKhauHash;
        taiKhoan.SoLanSaiMatKhau = 0;
        taiKhoan.KhoaDen = null;
        await uow.SaveChangesAsync(ct);
        _gioiHanDangNhap.DatLaiMoiNguon(maTaiKhoan);
        return MapTaiKhoan(taiKhoan);
    }

    /// <summary>
    /// Đổi vai trò. Không được tự hạ quyền của chính mình và không được hạ quyền
    /// quản trị viên đang hoạt động cuối cùng.
    /// </summary>
    public async Task<TaiKhoanDTO> DoiVaiTroAsync(int maTaiKhoan, string tenVaiTro, CancellationToken ct = default)
    {
        var toi = _phien.YeuCauVaiTro(VaiTroTen.QuanTri);
        string vaiTroMoi = KiemTraTaiKhoan.ChuanHoaTenVaiTro(tenVaiTro);

        await using var uow = _uowFactory.Tao();
        await using var giaoDich = await uow.BatDauGiaoDichAsync(ct);
        int soQuanTri = await uow.TaiKhoan.GiuVaDemTheoVaiTroAsync(VaiTroTen.QuanTri, ct); // như KhoaTaiKhoanAsync
        await YeuCauConLaQuanTriAsync(uow, toi, ct);
        var taiKhoan = await LayTaiKhoanAsync(uow, maTaiKhoan, ct);
        if (taiKhoan.VaiTro?.TenVaiTro == vaiTroMoi)
            return MapTaiKhoan(taiKhoan); // không thay đổi

        if (LaQuanTri(taiKhoan))
        {
            if (taiKhoan.MaTaiKhoan == toi.MaTaiKhoan)
                throw new NghiepVuException("Bạn không thể tự hạ quyền quản trị của chính mình.");
            if (taiKhoan.TrangThai && soQuanTri <= 1) // chốt chặn, như KhoaTaiKhoanAsync
                throw new NghiepVuException(
                    "Không thể đổi vai trò của quản trị viên đang hoạt động cuối cùng của hệ thống.");
        }

        var vaiTro = await LayVaiTroTheoTenAsync(uow, vaiTroMoi, ct);
        taiKhoan.MaVaiTro = vaiTro.MaVaiTro;
        taiKhoan.VaiTro = vaiTro;
        await uow.SaveChangesAsync(ct);
        await giaoDich.XacNhanAsync(ct);
        return MapTaiKhoan(taiKhoan);
    }

    /// <summary>Danh sách vai trò (để chọn trong ô "Vai trò").</summary>
    public async Task<List<VaiTroDTO>> LayVaiTroAsync(CancellationToken ct = default)
    {
        _phien.YeuCauVaiTro(VaiTroTen.QuanTri);

        await using var uow = _uowFactory.Tao();
        var danhSach = await uow.VaiTro.LayTatCaAsync(ct);
        return danhSach.Select(MapVaiTro).ToList();
    }

    // ==================================================================================
    // UC19 – Cấu hình AI
    // ==================================================================================

    /// <summary>
    /// Cấu hình của đủ 4 loại agent theo thứ tự NPC, TroLy, ThamPhan, BienKich.
    /// Loại chưa có dòng trong CSDL trả về giá trị mặc định (MaCauHinh = 0); lưu lần đầu sẽ tạo dòng mới.
    /// </summary>
    public async Task<List<CauHinhAIDTO>> LayCauHinhAIAsync(CancellationToken ct = default)
    {
        _phien.YeuCauVaiTro(VaiTroTen.QuanTri);

        await using var uow = _uowFactory.Tao();
        var trongCsdl = await uow.CauHinhAI.LayTatCaAsync(ct);

        var ketQua = new List<CauHinhAIDTO>();
        foreach (string loai in LoaiAgent.TatCa)
        {
            var cauHinh = trongCsdl.FirstOrDefault(c => c.LoaiAgent == loai);
            ketQua.Add(cauHinh is null ? TaoCauHinhMacDinh(loai) : MapCauHinh(cauHinh));
        }
        return ketQua;
    }

    /// <summary>
    /// Cập nhật cấu hình một loại agent (xác định theo LoaiAgent). Kiểm tra: NhaCungCap ∈ {Ollama, Claude},
    /// Model không rỗng ≤ 50 ký tự, MaxTokens 64–128000, SoLuotToiDaMoiNgay ≥ 0, ThoiGianChoGiay 5–600.
    /// </summary>
    public async Task<CauHinhAIDTO> CapNhatCauHinhAIAsync(CauHinhAIDTO dto, CancellationToken ct = default)
    {
        var toi = _phien.YeuCauVaiTro(VaiTroTen.QuanTri);
        ArgumentNullException.ThrowIfNull(dto);

        string loaiAgent = ChuanHoaLoaiAgent(dto.LoaiAgent);
        string nhaCungCap = ChuanHoaNhaCungCap(dto.NhaCungCap);
        string model = ChuanHoaModel(dto.Model);
        if (dto.MaxTokens < MaxTokensToiThieu || dto.MaxTokens > MaxTokensToiDa)
            throw new NghiepVuException(
                $"Số token tối đa (MaxTokens) phải từ {MaxTokensToiThieu} đến {MaxTokensToiDa}.");
        if (dto.SoLuotToiDaMoiNgay < 0)
            throw new NghiepVuException("Số lượt gọi tối đa mỗi ngày không được âm.");
        if (dto.ThoiGianChoGiay < ThoiGianChoToiThieu || dto.ThoiGianChoGiay > ThoiGianChoToiDa)
            throw new NghiepVuException(
                $"Thời gian chờ phải từ {ThoiGianChoToiThieu} đến {ThoiGianChoToiDa} giây.");

        await using var uow = _uowFactory.Tao();
        await YeuCauConLaQuanTriAsync(uow, toi, ct);
        var cauHinh = await uow.CauHinhAI.LayTheoLoaiAsync(loaiAgent, ct);
        if (cauHinh is null)
        {
            // CSDL thiếu dòng cấu hình của loại agent này: tạo mới.
            cauHinh = new CauHinhAI { LoaiAgent = loaiAgent };
            uow.Them(cauHinh);
        }

        cauHinh.NhaCungCap = nhaCungCap;
        cauHinh.Model = model;
        cauHinh.MaxTokens = dto.MaxTokens;
        cauHinh.SoLuotToiDaMoiNgay = dto.SoLuotToiDaMoiNgay;
        cauHinh.ThoiGianChoGiay = dto.ThoiGianChoGiay;
        cauHinh.BatAI = dto.BatAI;
        cauHinh.NgayCapNhat = DateTime.Now;
        await uow.SaveChangesAsync(ct);
        return MapCauHinh(cauHinh);
    }

    /// <summary>
    /// Kiểm tra kết nối tới nhà cung cấp mô hình (Ollama: dịch vụ chạy và đã có model; Claude: khóa API hợp lệ).
    /// Lỗi kết nối không ném ra ngoài mà trả về kết quả thất bại kèm lý do.
    /// </summary>
    public async Task<KetQuaKetNoiAIDTO> KiemTraKetNoiAsync(string nhaCungCap, string model,
        CancellationToken ct = default)
    {
        _phien.YeuCauVaiTro(VaiTroTen.QuanTri);
        string tenNhaCungCap = ChuanHoaNhaCungCap(nhaCungCap);
        string tenModel = ChuanHoaModel(model);

        try
        {
            return await _kiemTraKetNoi.KiemTraAsync(tenNhaCungCap, tenModel, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw; // người dùng chủ động hủy
        }
        catch (Exception ex)
        {
            return new KetQuaKetNoiAIDTO
            {
                ThanhCong = false,
                ThongDiep = $"Không kiểm tra được kết nối tới {tenNhaCungCap}: {ex.Message}"
            };
        }
    }

    // ==================================================================================
    // UC20 – Nhật ký agent và thống kê
    // ==================================================================================

    /// <summary>
    /// Nhật ký agent theo bộ lọc, mới nhất trước. Ngày kết thúc không có giờ (00:00) được hiểu là hết ngày đó.
    /// Số dòng mặc định 500, tối đa 5000.
    /// </summary>
    public async Task<List<AgentLogDTO>> LayNhatKyAsync(BoLocAgentLogDTO? boLoc, CancellationToken ct = default)
    {
        _phien.YeuCauVaiTro(VaiTroTen.QuanTri);
        boLoc ??= new BoLocAgentLogDTO();

        // Chuẩn hóa vào một bản sao để không sửa đối tượng của giao diện.
        var loc = new BoLocAgentLogDTO
        {
            TuNgay = boLoc.TuNgay,
            DenNgay = DenHetNgay(boLoc.DenNgay),
            LoaiAgent = string.IsNullOrWhiteSpace(boLoc.LoaiAgent) ? null : ChuanHoaLoaiAgent(boLoc.LoaiAgent),
            ChiLoi = boLoc.ChiLoi,
            TuKhoa = string.IsNullOrWhiteSpace(boLoc.TuKhoa) ? null : boLoc.TuKhoa.Trim(),
            SoDongToiDa = boLoc.SoDongToiDa <= 0
                ? SoDongNhatKyMacDinh
                : Math.Min(boLoc.SoDongToiDa, SoDongNhatKyToiDa)
        };
        if (loc.TuNgay > loc.DenNgay)
            throw new NghiepVuException("Ngày bắt đầu phải trước hoặc bằng ngày kết thúc.");

        await using var uow = _uowFactory.Tao();
        var danhSach = await uow.AgentLog.TimKiemAsync(loc, ct);
        return danhSach.Select(MapNhatKy).ToList();
    }

    /// <summary>
    /// Thống kê lượt gọi AI theo ngày trong [tuNgay, denNgay] (tính theo ngày, gồm cả hai đầu, tối đa 366 ngày).
    /// Ngày không có lượt gọi nào vẫn có một dòng giá trị 0 để biểu đồ liên tục.
    /// </summary>
    public async Task<List<ThongKeNgayDTO>> ThongKeTheoNgayAsync(DateTime tuNgay, DateTime denNgay,
        CancellationToken ct = default)
    {
        _phien.YeuCauVaiTro(VaiTroTen.QuanTri);

        DateTime tu = tuNgay.Date, den = denNgay.Date;
        if (tu > den)
            throw new NghiepVuException("Ngày bắt đầu phải trước hoặc bằng ngày kết thúc.");
        int soNgay = (den - tu).Days + 1;
        if (soNgay > SoNgayThongKeToiDa)
            throw new NghiepVuException($"Chỉ thống kê tối đa {SoNgayThongKeToiDa} ngày mỗi lần.");

        await using var uow = _uowFactory.Tao();
        var duLieu = await uow.AgentLog.ThongKeTheoNgayAsync(tu, den, ct);

        var theoNgay = new Dictionary<DateTime, ThongKeNgayDTO>();
        foreach (var dong in duLieu)
            theoNgay.TryAdd(dong.Ngay.Date, dong);

        var ketQua = new List<ThongKeNgayDTO>(soNgay);
        for (int i = 0; i < soNgay; i++)
        {
            DateTime ngay = tu.AddDays(i);
            ketQua.Add(theoNgay.TryGetValue(ngay, out var thongKe) ? thongKe : new ThongKeNgayDTO { Ngay = ngay });
        }
        return ketQua;
    }

    // ==================================================================================
    // Hàm hỗ trợ
    // ==================================================================================

    /// <summary>
    /// Phiên trong bộ nhớ chỉ được bản web kiểm tra lại mỗi phút. Thao tác ghi xét lại phiên của người bấm trong CSDL
    /// như <see cref="AuthService.KhoiPhucPhienAsync"/> (còn hoạt động, cùng dấu phiên) và còn là quản trị viên: quản
    /// trị viên vừa bị khóa, hạ quyền hay đặt lại mật khẩu ở thẻ khác không tự mở khóa, tạo hay nâng quyền ai được nữa.
    /// Vai trò xét theo CSDL dù dấu phiên đã gồm vai trò: không trông vào việc vai trò và dấu phiên trong phiên được
    /// ghi cùng một lúc. Gọi trước khi <paramref name="uow"/> nạp dòng của người bấm (vì thế mọi thao tác lên chính
    /// mình bị từ chối từ trước): truy vấn có theo dõi trả lại thực thể đã nạp thay vì đọc lại CSDL.
    /// </summary>
    private static async Task YeuCauConLaQuanTriAsync(IUnitOfWork uow, TaiKhoanDTO toi, CancellationToken ct)
    {
        if (await uow.TaiKhoan.LayTheoIdAsync(toi.MaTaiKhoan, ct) is not { TrangThai: true } tk || !LaQuanTri(tk)
            || AuthService.TinhDauPhien(tk) != toi.DauPhien)
            throw new KhongDuQuyenException("Phiên đăng nhập này không còn quyền quản trị: tài khoản vừa bị khóa, "
                + "đổi vai trò hoặc đổi mật khẩu. Hãy tải lại trang.");
    }

    private static async Task<TaiKhoan> LayTaiKhoanAsync(IUnitOfWork uow, int maTaiKhoan, CancellationToken ct)
        => await uow.TaiKhoan.LayTheoIdAsync(maTaiKhoan, ct)
           ?? throw new KhongTimThayException($"Không tìm thấy tài khoản (mã {maTaiKhoan}).");

    private static async Task<VaiTro> LayVaiTroTheoTenAsync(IUnitOfWork uow, string tenVaiTro, CancellationToken ct)
        => await uow.VaiTro.LayTheoTenAsync(tenVaiTro, ct)
           ?? throw new KhongTimThayException($"Vai trò '{tenVaiTro}' chưa có trong cơ sở dữ liệu.");

    private static bool LaQuanTri(TaiKhoan tk) => tk.VaiTro?.TenVaiTro == VaiTroTen.QuanTri;

    // BCrypt tốn khoảng 0,1–0,3 giây CPU: chạy trên thread pool để không chặn trang Blazor đang gọi.
    private static Task<string> BamMatKhauAsync(string matKhau)
        => Task.Run(() => BCrypt.Net.BCrypt.HashPassword(matKhau, DoKhoBCrypt));

    private static string ChuanHoaLoaiAgent(string? loaiAgent)
    {
        string giaTri = loaiAgent?.Trim() ?? "";
        return LoaiAgent.TatCa.FirstOrDefault(x => string.Equals(x, giaTri, StringComparison.OrdinalIgnoreCase))
               ?? throw new NghiepVuException($"Loại agent '{giaTri}' không hợp lệ.");
    }

    private static string ChuanHoaNhaCungCap(string? nhaCungCap)
    {
        string giaTri = nhaCungCap?.Trim() ?? "";
        return NhaCungCapAI.TatCa.FirstOrDefault(x => string.Equals(x, giaTri, StringComparison.OrdinalIgnoreCase))
               ?? throw new NghiepVuException("Nhà cung cấp AI phải là Ollama hoặc Claude.");
    }

    private static string ChuanHoaModel(string? model)
    {
        string giaTri = model?.Trim() ?? "";
        if (giaTri.Length == 0)
            throw new NghiepVuException("Vui lòng nhập tên model.");
        if (giaTri.Length > ModelDoDaiToiDa)
            throw new NghiepVuException($"Tên model tối đa {ModelDoDaiToiDa} ký tự.");
        if (!MauTenModel.IsMatch(giaTri))
            throw new NghiepVuException(
                "Tên model chỉ gồm chữ cái không dấu, chữ số và các ký tự . _ : / - (không có khoảng trắng).");
        return giaTri;
    }

    /// <summary>Ngày kết thúc chỉ có phần ngày (00:00) → lấy tới cuối ngày đó (23:59:59.9999999).</summary>
    private static DateTime? DenHetNgay(DateTime? denNgay)
        => denNgay is { } d && d.TimeOfDay == TimeSpan.Zero && d < DateTime.MaxValue.Date
            ? d.AddDays(1).AddTicks(-1)
            : denNgay;

    /// <summary>Cấu hình mặc định khi CSDL chưa có dòng của loại agent (giống NhatKyAgentService).</summary>
    private static CauHinhAIDTO TaoCauHinhMacDinh(string loaiAgent) => new()
    {
        MaCauHinh = 0,
        LoaiAgent = loaiAgent,
        NhaCungCap = NhaCungCapAI.Ollama,
        Model = MacDinhAI.ModelOllama,
        MaxTokens = 1024,
        SoLuotToiDaMoiNgay = 200,
        ThoiGianChoGiay = 60,
        BatAI = true,
        NgayCapNhat = DateTime.Now
    };

    private static TaiKhoanDTO MapTaiKhoan(TaiKhoan tk) => new()
    {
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

    private static VaiTroDTO MapVaiTro(VaiTro vt) => new()
    {
        MaVaiTro = vt.MaVaiTro,
        TenVaiTro = vt.TenVaiTro,
        MoTa = vt.MoTa
    };

    private static CauHinhAIDTO MapCauHinh(CauHinhAI ch) => new()
    {
        MaCauHinh = ch.MaCauHinh,
        LoaiAgent = ch.LoaiAgent,
        NhaCungCap = ch.NhaCungCap,
        Model = ch.Model,
        MaxTokens = ch.MaxTokens,
        SoLuotToiDaMoiNgay = ch.SoLuotToiDaMoiNgay,
        ThoiGianChoGiay = ch.ThoiGianChoGiay,
        BatAI = ch.BatAI,
        NgayCapNhat = ch.NgayCapNhat
    };

    private static AgentLogDTO MapNhatKy(AgentLog log) => new()
    {
        MaLog = log.MaLog,
        LoaiAgent = log.LoaiAgent,
        MaTaiKhoan = log.MaTaiKhoan,
        TenDangNhap = log.TaiKhoan?.TenDangNhap ?? "",
        MaLuotChoi = log.MaLuotChoi,
        Model = log.Model,
        TenTool = log.TenTool,
        DauVao = log.DauVao,
        KetQua = log.KetQua,
        TokenVao = log.TokenVao,
        TokenRa = log.TokenRa,
        ThoiGianMs = log.ThoiGianMs,
        CoLoi = log.CoLoi,
        ThoiDiem = log.ThoiDiem
    };
}
