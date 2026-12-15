using HoSoMat.BLL.Exceptions;
using HoSoMat.BLL.Validators;
using HoSoMat.DAL.Entities;
using HoSoMat.DAL.Repositories;
using HoSoMat.DTO;

namespace HoSoMat.BLL.Services;

/// <summary>
/// Quản lý vụ án của Biên kịch (UC13–UC15): chỉ vai trò BienKich, chỉ thao tác trên vụ án do chính mình tạo.
/// Vụ án đang xuất bản: mọi thay đổi nội dung phải giữ vụ án hợp lệ (xem <see cref="LuuNoiDungAsync"/>).
/// Tệp này: thông tin chung của vụ án, kiểm tra tính nhất quán, đổi trạng thái xuất bản.
/// Xem CaseService.NoiDung.cs cho thêm/sửa/xóa nhân vật, bí mật, ký ức, địa điểm, manh mối, dòng thời gian.
/// </summary>
public partial class CaseService
{
    private readonly IUnitOfWorkFactory _uowFactory;
    private readonly PhienLamViec _phien;
    private readonly CaseValidator _validator;

    public CaseService(IUnitOfWorkFactory uowFactory, PhienLamViec phien, CaseValidator validator)
    {
        _uowFactory = uowFactory ?? throw new ArgumentNullException(nameof(uowFactory));
        _phien = phien ?? throw new ArgumentNullException(nameof(phien));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
    }

    // =====================================================================
    // UC13 – Quản lý vụ án
    // =====================================================================

    /// <summary>Danh sách vụ án do tôi tạo (mọi trạng thái), mới nhất trước. Kèm danh sách nhân vật (không kèm bí mật/ký ức).</summary>
    public async Task<List<VuAnDTO>> LayVuAnCuaToiAsync(CancellationToken ct = default)
    {
        var toi = YeuCauBienKich();
        await using var uow = _uowFactory.Tao();
        var vuAns = await uow.VuAn.LayTheoNguoiTaoAsync(toi.MaTaiKhoan, ct);
        return vuAns.Select(VuAnNhapMapper.SangVuAnDTO).ToList();
    }

    /// <summary>Toàn bộ nội dung vụ án (kể cả đáp án) – chỉ chủ sở hữu.</summary>
    public async Task<VuAnDTO> LayChiTietAsync(int maVuAn, CancellationToken ct = default)
    {
        var toi = YeuCauBienKich();
        await using var uow = _uowFactory.Tao();
        var vuAn = await uow.VuAn.LayDayDuAsync(maVuAn, ct) ?? throw KhongThayVuAn();
        KiemTraChuSoHuu(vuAn, toi);
        return VuAnNhapMapper.SangVuAnDTO(vuAn);
    }

    /// <summary>
    /// Tạo vụ án mới (chỉ thông tin chung, TrangThai = Nhap, chưa có hung thủ).
    /// Nhân vật, manh mối... thêm sau bằng các phương thức Them*Async.
    /// </summary>
    public async Task<VuAnDTO> TaoVuAnAsync(VuAnDTO vuAnMoi, CancellationToken ct = default)
    {
        var toi = YeuCauBienKich();
        ArgumentNullException.ThrowIfNull(vuAnMoi);

        var vuAn = new VuAn
        {
            MaNguoiTao = toi.MaTaiKhoan,
            TrangThai = TrangThaiVuAn.Nhap,
            NgayTao = DateTime.Now,
        };
        GanThongTinChung(vuAn, vuAnMoi);

        await using var uow = _uowFactory.Tao();
        uow.Them(vuAn);
        await uow.SaveChangesAsync(ct);

        var ketQua = VuAnNhapMapper.SangVuAnDTO(vuAn);
        ketQua.TenNguoiTao = toi.HoTen;
        return ketQua;
    }

    /// <summary>Cập nhật thông tin chung, hung thủ và động cơ (không đổi trạng thái – dùng DoiTrangThaiAsync).</summary>
    public async Task CapNhatVuAnAsync(VuAnDTO vuAnDto, CancellationToken ct = default)
    {
        var toi = YeuCauBienKich();
        ArgumentNullException.ThrowIfNull(vuAnDto);

        await using var uow = _uowFactory.Tao();
        var vuAn = await LayVuAnSoHuuAsync(uow, vuAnDto.MaVuAn, toi, ct);
        GanThongTinChung(vuAn, vuAnDto);

        // Hung thủ phải là nhân vật của chính vụ án này và không phải nạn nhân.
        if (vuAnDto.MaHungThu is int maHungThu)
        {
            var hungThu = await uow.VuAn.LayNhanVatAsync(maHungThu, ct);
            if (hungThu is null || hungThu.MaVuAn != vuAn.MaVuAn)
                throw new NghiepVuException("Hung thủ phải là một nhân vật của vụ án này.");
            if (hungThu.LaNanNhan)
                throw new NghiepVuException($"{hungThu.HoTen} là nạn nhân nên không thể là hung thủ.");
        }
        else if (vuAn.TrangThai == TrangThaiVuAn.XuatBan)
        {
            throw new NghiepVuException("Vụ án đang xuất bản phải có hung thủ. Hãy chuyển về trạng thái Nháp trước khi bỏ chọn hung thủ.");
        }
        vuAn.MaHungThu = vuAnDto.MaHungThu;

        await LuuNoiDungAsync(uow, vuAn, ct);
    }

    /// <summary>
    /// Xóa vụ án cùng toàn bộ nội dung. Từ chối nếu đã có người chơi khác tác giả (gợi ý chuyển sang trạng thái Ẩn);
    /// lượt chơi thử của chính tác giả được xóa cùng vụ án.
    /// </summary>
    public async Task XoaVuAnAsync(int maVuAn, CancellationToken ct = default)
    {
        var toi = YeuCauBienKich();
        await using var uow = _uowFactory.Tao();
        var vuAn = await LayVuAnSoHuuAsync(uow, maVuAn, toi, ct);

        if (await uow.VuAn.CoLuotChoiCuaNguoiKhacAsync(maVuAn, vuAn.MaNguoiTao, ct))
            throw new NghiepVuException(
                $"Vụ án \"{vuAn.TenVuAn}\" đã có người chơi nên không thể xóa (sẽ mất lịch sử và điểm của họ). " +
                "Hãy chuyển vụ án sang trạng thái \"Ẩn\" thay vì xóa.");

        // XoaLuotChoiAsync và XoaDayDuAsync (gỡ liên kết hung thủ) thực thi ngay nên đặt trong giao dịch
        // để lỗi giữa chừng được hoàn tác.
        await using var giaoDich = await uow.BatDauGiaoDichAsync(ct);
        await uow.VuAn.XoaLuotChoiAsync(maVuAn, vuAn.MaNguoiTao, ct);
        await uow.VuAn.XoaDayDuAsync(maVuAn, ct);
        await uow.SaveChangesAsync(ct);
        await giaoDich.XacNhanAsync(ct);
    }

    // =====================================================================
    // Kiểm tra tính nhất quán và xuất bản
    // =====================================================================

    /// <summary>Chạy CaseValidator trên vụ án đang lưu trong CSDL.</summary>
    public async Task<KetQuaKiemTraDTO> KiemTraAsync(int maVuAn, CancellationToken ct = default)
    {
        var toi = YeuCauBienKich();
        await using var uow = _uowFactory.Tao();
        var vuAn = await uow.VuAn.LayDayDuAsync(maVuAn, ct) ?? throw KhongThayVuAn();
        KiemTraChuSoHuu(vuAn, toi);
        return _validator.KiemTra(VuAnNhapMapper.SangVuAnNhap(vuAn));
    }

    /// <summary>Đổi trạng thái Nhap / XuatBan / An. Chỉ xuất bản được khi vụ án qua mọi luật kiểm tra.</summary>
    public async Task DoiTrangThaiAsync(int maVuAn, string trangThaiMoi, CancellationToken ct = default)
    {
        var toi = YeuCauBienKich();
        var trangThai = (trangThaiMoi ?? "").Trim();
        if (!TrangThaiVuAn.TatCa.Contains(trangThai))
            throw new NghiepVuException($"Trạng thái \"{trangThaiMoi}\" không hợp lệ (chỉ nhận Nhap, XuatBan, An).");

        await using var uow = _uowFactory.Tao();
        var vuAn = await uow.VuAn.LayDayDuAsync(maVuAn, ct) ?? throw KhongThayVuAn();
        KiemTraChuSoHuu(vuAn, toi);
        if (vuAn.TrangThai == trangThai)
            return;

        if (trangThai == TrangThaiVuAn.XuatBan)
        {
            var kq = _validator.KiemTra(VuAnNhapMapper.SangVuAnNhap(vuAn));
            if (!kq.HopLe)
                throw new NghiepVuException("Vụ án chưa thể xuất bản vì còn lỗi:\n- " + string.Join("\n- ", kq.Loi));
        }

        vuAn.TrangThai = trangThai;
        await uow.SaveChangesAsync(ct);
    }

    // =====================================================================
    // Tiện ích dùng chung cho các tệp partial
    // =====================================================================

    /// <summary>
    /// Lưu một thay đổi nội dung vụ án (thêm/sửa/xóa). Vụ án đang xuất bản (người chơi đang thấy) được kiểm tra
    /// lại toàn bộ sau khi lưu, trong cùng giao dịch: còn LỖI thì hoàn tác và từ chối; cảnh báo được cho qua.
    /// </summary>
    private async Task LuuNoiDungAsync(IUnitOfWork uow, VuAn vuAn, CancellationToken ct)
    {
        if (vuAn.TrangThai != TrangThaiVuAn.XuatBan)
        {
            await uow.SaveChangesAsync(ct);
            return;
        }

        // Nơi gọi đã mở giao dịch thì đây là giao dịch lồng: lỗi ném ra ngoài để giao dịch ngoài hoàn tác.
        await using var giaoDich = await uow.BatDauGiaoDichAsync(ct);
        await uow.SaveChangesAsync(ct);
        var sauKhiSua = await uow.VuAn.LayDayDuKhongTheoDoiAsync(vuAn.MaVuAn, ct) ?? throw KhongThayVuAn();
        var kq = _validator.KiemTra(VuAnNhapMapper.SangVuAnNhap(sauKhiSua));
        if (!kq.HopLe)
            throw new NghiepVuException("Vụ án đang xuất bản: thay đổi này làm vụ án không hợp lệ (" +
                string.Join("; ", kq.Loi.Select(loi => loi.TrimEnd('.'))) + "). Hãy chuyển về Nháp trước khi sửa.");
        await giaoDich.XacNhanAsync(ct);
    }

    /// <summary>Kiểm tra quyền ở đầu mỗi phương thức public: chỉ Biên kịch.</summary>
    private TaiKhoanDTO YeuCauBienKich() => _phien.YeuCauVaiTro(VaiTroTen.BienKich);

    private static KhongTimThayException KhongThayVuAn() => new("Không tìm thấy vụ án.");

    private static void KiemTraChuSoHuu(VuAn vuAn, TaiKhoanDTO toi)
    {
        if (vuAn.MaNguoiTao != toi.MaTaiKhoan)
            throw new KhongDuQuyenException("Bạn chỉ được chỉnh sửa vụ án do chính mình tạo.");
    }

    /// <summary>Lấy bản ghi VuAn (không kèm bảng con) và kiểm tra chủ sở hữu.</summary>
    private static async Task<VuAn> LayVuAnSoHuuAsync(IUnitOfWork uow, int maVuAn, TaiKhoanDTO toi, CancellationToken ct)
    {
        var vuAn = await uow.VuAn.LayTheoIdAsync(maVuAn, ct) ?? throw KhongThayVuAn();
        KiemTraChuSoHuu(vuAn, toi);
        return vuAn;
    }

    private static void GanThongTinChung(VuAn vuAn, VuAnDTO dto)
    {
        vuAn.TenVuAn = ChuoiBatBuoc(dto.TenVuAn, "Tên vụ án", CaseValidator.DoDaiTenVuAn);
        vuAn.TomTat = ChuoiBatBuoc(dto.TomTat, "Tóm tắt", CaseValidator.DoDaiTomTat);
        vuAn.BoiCanh = ChuoiBatBuoc(dto.BoiCanh, "Bối cảnh", null);
        vuAn.DongCo = ChuoiTuyChon(dto.DongCo, "Động cơ", CaseValidator.DoDaiDongCo);
        if (dto.DoKho < 1 || dto.DoKho > 5)
            throw new NghiepVuException("Độ khó phải từ 1 đến 5.");
        vuAn.DoKho = (byte)dto.DoKho;
    }

    /// <summary>Chuỗi bắt buộc: cắt khoảng trắng, không rỗng, không vượt độ dài tối đa (null = không giới hạn).</summary>
    private static string ChuoiBatBuoc(string? giaTri, string tenTruong, int? doDaiToiDa)
    {
        var s = (giaTri ?? "").Trim();
        if (s.Length == 0)
            throw new NghiepVuException($"{tenTruong} không được để trống.");
        if (doDaiToiDa is int max && s.Length > max)
            throw new NghiepVuException($"{tenTruong} tối đa {max} ký tự (hiện có {s.Length}).");
        return s;
    }

    /// <summary>Chuỗi tùy chọn: rỗng → null; kiểm tra độ dài tối đa.</summary>
    private static string? ChuoiTuyChon(string? giaTri, string tenTruong, int? doDaiToiDa)
    {
        var s = (giaTri ?? "").Trim();
        if (s.Length == 0)
            return null;
        if (doDaiToiDa is int max && s.Length > max)
            throw new NghiepVuException($"{tenTruong} tối đa {max} ký tự (hiện có {s.Length}).");
        return s;
    }
}
