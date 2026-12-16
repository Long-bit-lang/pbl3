using System.Text.Json;
using HoSoMat.BLL.Abstractions;
using HoSoMat.BLL.Exceptions;
using HoSoMat.BLL.Validators;
using HoSoMat.DAL.Entities;
using HoSoMat.DAL.Repositories;
using HoSoMat.DTO;

namespace HoSoMat.BLL.Services;

/// <summary>
/// Bản nháp vụ án do AI sinh (UC16 – sinh bản nháp, UC17 – duyệt bản nháp). Chỉ vai trò BienKich,
/// chỉ thao tác trên bản nháp do chính mình yêu cầu.
/// Bản nháp lưu dạng JSON (VuAnNhapDTO, tham chiếu bằng ma_tam); khi duyệt, toàn bộ nội dung được ghi vào
/// các bảng thật trong MỘT giao dịch – lỗi ở bất kỳ bước nào thì hoàn tác và bản nháp giữ nguyên.
/// </summary>
public class DraftService
{
    /// <summary>Giới hạn độ dài bối cảnh trong yêu cầu gửi cho agent biên kịch (tránh prompt quá dài).</summary>
    public const int DoDaiBoiCanhYeuCauToiDa = 4000;
    public const int DoDaiThoiDaiToiDa = 100;
    public const int DoDaiGhiChuThemToiDa = 2000;
    public const int DoDaiGhiChuDuyetToiDa = 500;

    /// <summary>Bản nháp rời ChoDuyet giữa lúc đọc và lúc ghi (thẻ hoặc cửa sổ khác vừa duyệt/từ chối).</summary>
    internal const string BanNhapVuaDoi =
        "Bản nháp vừa được duyệt hoặc từ chối ở một thẻ hoặc cửa sổ khác, không thể thay đổi nữa.";

    private readonly IUnitOfWorkFactory _uowFactory;
    private readonly PhienLamViec _phien;
    private readonly CaseValidator _validator;
    private readonly ICaseWriterAgent _bienKichAgent;
    private readonly INhatKyAgentService _nhatKy;
    private readonly GioiHanYeuCauAI _gioiHanAI;

    public DraftService(
        IUnitOfWorkFactory uowFactory,
        PhienLamViec phien,
        CaseValidator validator,
        ICaseWriterAgent bienKichAgent,
        INhatKyAgentService nhatKy,
        GioiHanYeuCauAI gioiHanAI)
    {
        _uowFactory = uowFactory ?? throw new ArgumentNullException(nameof(uowFactory));
        _phien = phien ?? throw new ArgumentNullException(nameof(phien));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _bienKichAgent = bienKichAgent ?? throw new ArgumentNullException(nameof(bienKichAgent));
        _nhatKy = nhatKy ?? throw new ArgumentNullException(nameof(nhatKy));
        _gioiHanAI = gioiHanAI ?? throw new ArgumentNullException(nameof(gioiHanAI));
    }

    // =====================================================================
    // UC16 – Sinh bản nháp bằng AI
    // =====================================================================

    /// <summary>
    /// Gọi agent biên kịch sinh vụ án, kiểm tra bằng CaseValidator và LUÔN lưu bản nháp ở trạng thái ChoDuyet
    /// (kể cả khi kiểm tra thất bại – luồng 3a, để biên kịch sửa tay hoặc sinh lại).
    /// </summary>
    public async Task<BanNhapVuAnDTO> SinhBanNhapAsync(YeuCauSinhVuAnDTO yeuCau, CancellationToken ct = default)
    {
        var toi = YeuCauBienKich();
        KiemTraYeuCau(yeuCau);
        using var luotAI = _gioiHanAI.Giu(toi.MaTaiKhoan);
        // Một lần soạn chiếm máy chủ mô hình nhiều phút (người chơi chờ theo): cả máy chủ chỉ soạn một vụ án mỗi lúc.
        using var luotSoan = _gioiHanAI.GiuSoanVuAn();

        if (!await _nhatKy.ConLuotAsync(toi.MaTaiKhoan, LoaiAgent.BienKich, ct))
            throw new NghiepVuException("Agent biên kịch đang tắt hoặc bạn đã dùng hết lượt sinh vụ án hôm nay. " +
                                        "Vui lòng thử lại sau hoặc liên hệ quản trị viên.");

        VuAnNhapDTO? vuAnNhap;
        try
        {
            vuAnNhap = await _bienKichAgent.SinhBanNhapAsync(toi.MaTaiKhoan, yeuCau, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (NghiepVuException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new NghiepVuException($"Agent biên kịch không sinh được vụ án: {ex.Message}", ex);
        }
        if (vuAnNhap is null)
            throw new NghiepVuException("Agent biên kịch không trả về nội dung vụ án. Vui lòng thử lại.");

        var ketQua = _validator.KiemTra(vuAnNhap);
        var banNhap = new BanNhapVuAn
        {
            MaNguoiYeuCau = toi.MaTaiKhoan,
            YeuCauDauVao = JsonSerializer.Serialize(yeuCau, JsonVuAnNhap.TuyChon),
            NoiDungJson = JsonVuAnNhap.GhiJson(vuAnNhap),
            KetQuaKiemTra = JsonVuAnNhap.GhiKetQuaKiemTra(ketQua),
            TrangThai = TrangThaiBanNhap.ChoDuyet,
            NgayTao = DateTime.Now,
        };

        await using var uow = _uowFactory.Tao();
        uow.Them(banNhap);
        await uow.SaveChangesAsync(ct);

        var dto = SangDTO(banNhap);
        dto.TenNguoiYeuCau = toi.HoTen;
        return dto;
    }

    private static void KiemTraYeuCau(YeuCauSinhVuAnDTO? yeuCau)
    {
        if (yeuCau is null)
            throw new NghiepVuException("Chưa nhập yêu cầu sinh vụ án.");
        var boiCanh = (yeuCau.BoiCanh ?? "").Trim();
        if (boiCanh.Length == 0)
            throw new NghiepVuException("Vui lòng nhập bối cảnh cho vụ án.");
        if (boiCanh.Length > DoDaiBoiCanhYeuCauToiDa)
            throw new NghiepVuException($"Bối cảnh tối đa {DoDaiBoiCanhYeuCauToiDa} ký tự.");
        // Cả hai đi thẳng vào prompt của agent: giới hạn ở đây, không chỉ ở giao diện.
        if ((yeuCau.ThoiDai ?? "").Trim().Length > DoDaiThoiDaiToiDa)
            throw new NghiepVuException($"Thời đại tối đa {DoDaiThoiDaiToiDa} ký tự.");
        if ((yeuCau.GhiChuThem ?? "").Trim().Length > DoDaiGhiChuThemToiDa)
            throw new NghiepVuException($"Ghi chú thêm tối đa {DoDaiGhiChuThemToiDa} ký tự.");
        if (yeuCau.SoNghiPham < CaseValidator.SoNghiPhamToiThieu || yeuCau.SoNghiPham > CaseValidator.SoNghiPhamToiDa)
            throw new NghiepVuException($"Số nghi phạm phải từ {CaseValidator.SoNghiPhamToiThieu} đến {CaseValidator.SoNghiPhamToiDa}.");
        if (yeuCau.DoKho < 1 || yeuCau.DoKho > 5)
            throw new NghiepVuException("Độ khó phải từ 1 đến 5.");
    }

    // =====================================================================
    // Danh sách, chi tiết, sửa nội dung
    // =====================================================================

    /// <summary>Bản nháp của tôi, mới nhất trước; trangThai = null: tất cả.</summary>
    public async Task<List<BanNhapVuAnDTO>> LayDanhSachAsync(string? trangThai = null, CancellationToken ct = default)
    {
        var toi = YeuCauBienKich();
        var loc = string.IsNullOrWhiteSpace(trangThai) ? null : trangThai.Trim();
        if (loc is not null && loc != TrangThaiBanNhap.ChoDuyet && loc != TrangThaiBanNhap.DaDuyet && loc != TrangThaiBanNhap.TuChoi)
            throw new NghiepVuException($"Trạng thái bản nháp \"{trangThai}\" không hợp lệ.");

        await using var uow = _uowFactory.Tao();
        var banNhaps = await uow.BanNhap.LayTheoNguoiYeuCauAsync(toi.MaTaiKhoan, loc, ct);
        return banNhaps.Select(SangDTO).ToList();
    }

    public async Task<BanNhapVuAnDTO> LayChiTietAsync(int maBanNhap, CancellationToken ct = default)
    {
        var toi = YeuCauBienKich();
        await using var uow = _uowFactory.Tao();
        var banNhap = await LayBanNhapCuaToiAsync(uow, maBanNhap, toi, ct);
        return SangDTO(banNhap);
    }

    /// <summary>Biên kịch sửa tay nội dung JSON (chỉ khi ChoDuyet); nội dung được kiểm tra lại và lưu kết quả mới.</summary>
    public async Task<BanNhapVuAnDTO> CapNhatNoiDungAsync(int maBanNhap, string noiDungJson, CancellationToken ct = default)
    {
        var toi = YeuCauBienKich();
        if (!JsonVuAnNhap.ThuDoc(noiDungJson, out var vuAnNhap, out var loi) || vuAnNhap is null)
            throw new NghiepVuException($"Nội dung bản nháp không hợp lệ. {loi}");

        await using var uow = _uowFactory.Tao();
        var banNhap = await LayBanNhapCuaToiAsync(uow, maBanNhap, toi, ct);
        YeuCauChoDuyet(banNhap);

        var ketQua = _validator.KiemTra(vuAnNhap);
        var noiDung = JsonVuAnNhap.GhiJson(vuAnNhap); // ghi lại dạng chuẩn (luôn là JSON hợp lệ)
        var ketQuaJson = JsonVuAnNhap.GhiKetQuaKiemTra(ketQua);
        if (!await uow.BanNhap.SuaNoiDungAsync(maBanNhap, noiDung, ketQuaJson, ct))
            throw new NghiepVuException(BanNhapVuaDoi);
        banNhap.NoiDungJson = noiDung; // chỉ để SangDTO trả đúng bản vừa lưu, không SaveChanges
        banNhap.KetQuaKiemTra = ketQuaJson;
        return SangDTO(banNhap);
    }

    // =====================================================================
    // UC17 – Duyệt / từ chối
    // =====================================================================

    /// <summary>
    /// Duyệt bản nháp: tạo VuAn (TrangThai Nhap, người tạo = tôi) cùng toàn bộ bảng con trong MỘT giao dịch,
    /// rồi chốt bản nháp DaDuyet trong cùng giao dịch, chỉ khi nó còn ChoDuyet. Trả về mã vụ án mới.
    /// </summary>
    public async Task<int> DuyetAsync(int maBanNhap, CancellationToken ct = default)
    {
        var toi = YeuCauBienKich(); // TC04: người chơi gọi → KhongDuQuyenException

        await using var uow = _uowFactory.Tao();
        var banNhap = await LayBanNhapCuaToiAsync(uow, maBanNhap, toi, ct);
        YeuCauChoDuyet(banNhap);

        if (!JsonVuAnNhap.ThuDoc(banNhap.NoiDungJson, out var vuAnNhap, out var loiJson) || vuAnNhap is null)
            throw new NghiepVuException($"Không đọc được nội dung bản nháp. {loiJson}");

        // Luôn kiểm tra lại (không tin kết quả đã lưu) – TC18: còn lỗi thì không cho duyệt.
        var ketQua = _validator.KiemTra(vuAnNhap);
        if (!ketQua.HopLe)
            throw new NghiepVuException("Bản nháp còn lỗi nên chưa thể duyệt:\n- " + string.Join("\n- ", ketQua.Loi));

        await using var giaoDich = await uow.BatDauGiaoDichAsync(ct);
        try
        {
            var maVuAn = await GhiVuAnTuBanNhapAsync(uow, vuAnNhap, toi.MaTaiKhoan, ct);

            // Chốt trong giao dịch: thẻ khác vừa duyệt/từ chối thì không ghi, catch bên dưới hoàn tác vụ án vừa tạo.
            if (!await uow.BanNhap.ChotAsync(maBanNhap, TrangThaiBanNhap.DaDuyet, toi.MaTaiKhoan, DateTime.Now,
                    null, maVuAn, ct))
                throw new NghiepVuException(BanNhapVuaDoi);

            await giaoDich.XacNhanAsync(ct);
            return maVuAn;
        }
        catch (Exception ex)
        {
            // 4a: hoàn tác mọi thay đổi; bản nháp giữ nguyên trạng thái đang có trong CSDL.
            try { await giaoDich.HoanTacAsync(CancellationToken.None); }
            catch (Exception) { /* Dispose của giao dịch cũng sẽ hoàn tác */ }

            if (ex is NghiepVuException or OperationCanceledException)
                throw;
            throw new NghiepVuException(
                $"Không thể tạo vụ án từ bản nháp, mọi thay đổi đã được hoàn tác. Chi tiết: {ex.GetBaseException().Message}", ex);
        }
    }

    /// <summary>Từ chối bản nháp (chỉ khi ChoDuyet), kèm ghi chú lý do.</summary>
    public async Task TuChoiAsync(int maBanNhap, string ghiChu, CancellationToken ct = default)
    {
        var toi = YeuCauBienKich();
        var ghiChuChuan = (ghiChu ?? "").Trim();
        if (ghiChuChuan.Length > DoDaiGhiChuDuyetToiDa)
            throw new NghiepVuException($"Ghi chú tối đa {DoDaiGhiChuDuyetToiDa} ký tự.");

        await using var uow = _uowFactory.Tao();
        var banNhap = await LayBanNhapCuaToiAsync(uow, maBanNhap, toi, ct);
        YeuCauChoDuyet(banNhap);

        if (!await uow.BanNhap.ChotAsync(maBanNhap, TrangThaiBanNhap.TuChoi, toi.MaTaiKhoan, DateTime.Now,
                ghiChuChuan.Length == 0 ? null : ghiChuChuan, null, ct))
            throw new NghiepVuException(BanNhapVuaDoi);
    }

    /// <summary>
    /// Ghi nội dung bản nháp vào CSDL, chuyển ma_tam → khóa thật theo thứ tự phụ thuộc khóa ngoại:
    /// VuAn → DiaDiem, NhanVat → ManhMoi → BiMat, KyUc → DongThoiGian → cập nhật MaHungThu.
    /// Phải gọi bên trong giao dịch.
    /// </summary>
    private static async Task<int> GhiVuAnTuBanNhapAsync(IUnitOfWork uow, VuAnNhapDTO nhap, int maNguoiTao, CancellationToken ct)
    {
        // 1. Vụ án (chưa có hung thủ vì liên kết vòng VuAn ↔ NhanVat)
        var vuAn = VuAnNhapMapper.TaoVuAn(nhap, maNguoiTao);
        uow.Them(vuAn);
        await uow.SaveChangesAsync(ct);

        // 2. Địa điểm và nhân vật
        var diaDiems = new Dictionary<string, DiaDiem>(StringComparer.OrdinalIgnoreCase);
        foreach (var dd in nhap.DiaDiem ?? new())
        {
            var thucThe = VuAnNhapMapper.TaoDiaDiem(dd, vuAn.MaVuAn);
            diaDiems[VuAnNhapMapper.ChuanHoa(dd.MaTam)] = thucThe;
            uow.Them(thucThe);
        }
        var nhanVats = new List<(NhanVatNhapDTO Nhap, NhanVat ThucThe)>();
        foreach (var nv in nhap.NhanVat ?? new())
        {
            var thucThe = VuAnNhapMapper.TaoNhanVat(nv, vuAn.MaVuAn);
            nhanVats.Add((nv, thucThe));
            uow.Them(thucThe);
        }
        await uow.SaveChangesAsync(ct);
        var maNhanVat = nhanVats.ToDictionary(
            x => VuAnNhapMapper.ChuanHoa(x.Nhap.MaTam), x => x.ThucThe.MaNhanVat, StringComparer.OrdinalIgnoreCase);
        var maDiaDiem = diaDiems.ToDictionary(x => x.Key, x => x.Value.MaDiaDiem, StringComparer.OrdinalIgnoreCase);

        // 3. Manh mối (tham chiếu địa điểm, nhân vật nguồn)
        var manhMois = new Dictionary<string, ManhMoi>(StringComparer.OrdinalIgnoreCase);
        foreach (var mm in nhap.ManhMoi ?? new())
        {
            var thucThe = VuAnNhapMapper.TaoManhMoi(mm, vuAn.MaVuAn, TraKhoa(maDiaDiem, mm.DiaDiem), TraKhoa(maNhanVat, mm.NhanVatNguon));
            manhMois[VuAnNhapMapper.ChuanHoa(mm.MaTam)] = thucThe;
            uow.Them(thucThe);
        }
        await uow.SaveChangesAsync(ct);
        var maManhMoi = manhMois.ToDictionary(x => x.Key, x => x.Value.MaManhMoi, StringComparer.OrdinalIgnoreCase);

        // 4. Bí mật và ký ức của từng nhân vật (tham chiếu manh mối)
        foreach (var (nvNhap, nvThucThe) in nhanVats)
        {
            foreach (var bm in nvNhap.BiMat ?? new())
                uow.Them(VuAnNhapMapper.TaoBiMat(bm, nvThucThe.MaNhanVat, TraKhoa(maManhMoi, bm.ManhMoiMoKhoa)));
            foreach (var ku in nvNhap.KyUc ?? new())
                uow.Them(VuAnNhapMapper.TaoKyUc(ku, nvThucThe.MaNhanVat, TraKhoa(maManhMoi, ku.ManhMoiDieuKien)));
        }
        await uow.SaveChangesAsync(ct);

        // 5. Dòng thời gian
        foreach (var sk in nhap.DongThoiGian ?? new())
            uow.Them(VuAnNhapMapper.TaoSuKien(sk, vuAn.MaVuAn, TraKhoa(maNhanVat, sk.NhanVat), TraKhoa(maDiaDiem, sk.DiaDiem)));
        await uow.SaveChangesAsync(ct);

        // 6. Hung thủ (validator đã bảo đảm đúng một hung thủ)
        var hungThu = nhanVats.First(x => x.Nhap.LaHungThu).ThucThe;
        vuAn.MaHungThu = hungThu.MaNhanVat;
        await uow.SaveChangesAsync(ct);

        return vuAn.MaVuAn;
    }

    /// <summary>ma_tam → khóa thật; "" → null. ma_tam không tồn tại → lỗi (validator đã chặn trước).</summary>
    private static int? TraKhoa(Dictionary<string, int> bang, string? maTam)
    {
        var ma = VuAnNhapMapper.ChuanHoa(maTam);
        if (ma.Length == 0) return null;
        return bang.TryGetValue(ma, out var khoa)
            ? khoa
            : throw new NghiepVuException($"Mã tạm \"{ma}\" không tồn tại trong bản nháp.");
    }

    // =====================================================================
    // Tiện ích
    // =====================================================================

    private TaiKhoanDTO YeuCauBienKich() => _phien.YeuCauVaiTro(VaiTroTen.BienKich);

    private static async Task<BanNhapVuAn> LayBanNhapCuaToiAsync(IUnitOfWork uow, int maBanNhap, TaiKhoanDTO toi, CancellationToken ct)
    {
        var banNhap = await uow.BanNhap.LayTheoIdAsync(maBanNhap, ct)
                      ?? throw new KhongTimThayException("Không tìm thấy bản nháp.");
        if (banNhap.MaNguoiYeuCau != toi.MaTaiKhoan)
            throw new KhongDuQuyenException("Bạn chỉ được thao tác trên bản nháp do chính mình yêu cầu.");
        return banNhap;
    }

    private static void YeuCauChoDuyet(BanNhapVuAn banNhap)
    {
        if (banNhap.TrangThai != TrangThaiBanNhap.ChoDuyet)
        {
            var trangThai = banNhap.TrangThai == TrangThaiBanNhap.DaDuyet ? "đã được duyệt" : "đã bị từ chối";
            throw new NghiepVuException($"Bản nháp {trangThai}, không thể thay đổi nữa.");
        }
    }

    private static BanNhapVuAnDTO SangDTO(BanNhapVuAn b)
    {
        // Tên vụ án đọc từ JSON để hiển thị danh sách (JSON hỏng thì để trống).
        var tenVuAn = JsonVuAnNhap.ThuDoc(b.NoiDungJson, out var nhap, out _) && nhap is not null ? nhap.TenVuAn : "";
        return new BanNhapVuAnDTO
        {
            MaBanNhap = b.MaBanNhap,
            MaNguoiYeuCau = b.MaNguoiYeuCau,
            TenNguoiYeuCau = b.NguoiYeuCau?.HoTen ?? "",
            YeuCauDauVao = b.YeuCauDauVao,
            NoiDungJson = b.NoiDungJson,
            KetQuaKiemTra = b.KetQuaKiemTra,
            TrangThai = b.TrangThai,
            MaNguoiDuyet = b.MaNguoiDuyet,
            GhiChuDuyet = b.GhiChuDuyet,
            MaVuAnTao = b.MaVuAnTao,
            NgayTao = b.NgayTao,
            NgayDuyet = b.NgayDuyet,
            TenVuAn = tenVuAn,
            KiemTra = JsonVuAnNhap.DocKetQuaKiemTra(b.KetQuaKiemTra),
        };
    }
}
