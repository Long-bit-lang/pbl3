using HoSoMat.BLL.Abstractions;
using HoSoMat.BLL.Exceptions;
using HoSoMat.DAL.Entities;
using HoSoMat.DAL.Repositories;
using HoSoMat.DTO;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace HoSoMat.BLL.Services;

/// <summary>
/// Nghiệp vụ chơi game (UC03–UC11) – dùng được cho mọi vai trò (Biên kịch, Quản trị "kế thừa" Người chơi):
/// sảnh vụ án, hiện trường, thẩm vấn – đối chất, sổ tay, gợi ý, kết luận, lịch sử và bảng xếp hạng.
/// Luật thắng/thua, việc tiết lộ manh mối và điểm số do mã nguồn quyết định; agent AI chỉ sinh lời thoại,
/// gợi ý, nhận xét và luôn có phương án dự phòng khi AI tắt, hết hạn mức hoặc lỗi.
/// Tệp này: sảnh, bắt đầu/bỏ cuộc, hiện trường, khám phá, sổ tay (kèm ghi chú), lịch sử, bảng xếp hạng.
/// Xem thêm GameService.ThamVan.cs (UC06–UC07) và GameService.KetLuan.cs (UC09–UC10).
/// </summary>
public partial class GameService
{
    private readonly IUnitOfWorkFactory _uowFactory;
    private readonly PhienLamViec _phien;
    private readonly IDieuTraService _dieuTra;
    private readonly INhatKyAgentService _nhatKy;
    private readonly INpcAgent _npcAgent;
    private readonly IAssistantAgent _troLyAgent;
    private readonly IJudgeAgent _thamPhanAgent;
    private readonly GioiHanYeuCauAI _gioiHanAI;
    // Nhật ký của máy chủ: chi tiết lỗi AI/CSDL ghi ở đây chứ không đưa vào thông báo cho người chơi
    // (khác _nhatKy là nhật ký gọi agent và cấu hình AI trong CSDL).
    private readonly ILogger<GameService> _nhatKyMayChu;

    public GameService(
        IUnitOfWorkFactory uowFactory,
        PhienLamViec phien,
        IDieuTraService dieuTra,
        INhatKyAgentService nhatKy,
        INpcAgent npcAgent,
        IAssistantAgent troLyAgent,
        IJudgeAgent thamPhanAgent,
        GioiHanYeuCauAI gioiHanAI,
        ILogger<GameService>? nhatKyMayChu = null)
    {
        _uowFactory = uowFactory ?? throw new ArgumentNullException(nameof(uowFactory));
        _phien = phien ?? throw new ArgumentNullException(nameof(phien));
        _dieuTra = dieuTra ?? throw new ArgumentNullException(nameof(dieuTra));
        _nhatKy = nhatKy ?? throw new ArgumentNullException(nameof(nhatKy));
        _npcAgent = npcAgent ?? throw new ArgumentNullException(nameof(npcAgent));
        _troLyAgent = troLyAgent ?? throw new ArgumentNullException(nameof(troLyAgent));
        _thamPhanAgent = thamPhanAgent ?? throw new ArgumentNullException(nameof(thamPhanAgent));
        _gioiHanAI = gioiHanAI ?? throw new ArgumentNullException(nameof(gioiHanAI));
        // Tùy chọn: desktop không đăng ký logging (DI dùng giá trị mặc định null), kiểm thử tạo service trực tiếp.
        _nhatKyMayChu = nhatKyMayChu ?? NullLogger<GameService>.Instance;
    }

    // =====================================================================
    // UC03 – Sảnh vụ án
    // =====================================================================

    /// <summary>Các vụ án đã xuất bản kèm trạng thái của người chơi hiện tại (không chứa đáp án).</summary>
    public async Task<List<VuAnTomTatDTO>> LayDanhSachVuAnAsync(CancellationToken ct = default)
    {
        var toi = NguoiDungHienTai();
        await using var uow = _uowFactory.Tao();
        var vuAns = await uow.VuAn.LayDaXuatBanAsync(ct);
        var luotCuaToi = await uow.LuotChoi.LayTheoTaiKhoanAsync(toi.MaTaiKhoan, ct);

        var ketQua = new List<VuAnTomTatDTO>();
        foreach (var vuAn in vuAns.OrderByDescending(v => v.NgayTao).ThenByDescending(v => v.MaVuAn))
        {
            var cacLuot = luotCuaToi.Where(l => l.MaVuAn == vuAn.MaVuAn).ToList();
            var luotDangChoi = cacLuot.Where(l => l.TrangThai == TrangThaiLuotChoi.DangChoi)
                                      .OrderByDescending(l => l.BatDau)
                                      .FirstOrDefault();

            // Ưu tiên: đang chơi > đã phá được > từng thua/bỏ cuộc > chưa chơi.
            string trangThaiCuaToi =
                luotDangChoi is not null ? TrangThaiCuaNguoiChoi.DangChoi
                : cacLuot.Any(l => l.TrangThai == TrangThaiLuotChoi.Thang) ? TrangThaiCuaNguoiChoi.DaPha
                : cacLuot.Count > 0 ? TrangThaiCuaNguoiChoi.ThatBai
                : TrangThaiCuaNguoiChoi.ChuaChoi;

            ketQua.Add(new VuAnTomTatDTO
            {
                MaVuAn = vuAn.MaVuAn,
                TenVuAn = vuAn.TenVuAn,
                TomTat = vuAn.TomTat,
                DoKho = vuAn.DoKho,
                TrangThai = vuAn.TrangThai,
                SoNghiPham = vuAn.NhanVats.Count(n => !n.LaNanNhan),
                TenNguoiTao = vuAn.NguoiTao?.HoTen ?? "",
                NgayTao = vuAn.NgayTao,
                TrangThaiCuaToi = trangThaiCuaToi,
                MaLuotChoiDangChoi = luotDangChoi?.MaLuotChoi,
                DiemCaoNhat = cacLuot.Max(l => l.Diem)
            });
        }
        return ketQua;
    }

    // =====================================================================
    // UC04 – Bắt đầu / tiếp tục, bỏ cuộc
    // =====================================================================

    /// <summary>
    /// Có lượt DangChoi với vụ án thì trả về để chơi tiếp; không thì tạo lượt mới. Chỉ vụ án đã xuất bản,
    /// riêng Biên kịch được chơi thử vụ án Nhap/An do chính mình tạo. Hai thẻ hay hai thiết bị cùng bấm "Bắt đầu" thì
    /// chỉ mục UX_LuotChoi_DangChoi chỉ nhận một lượt; yêu cầu ghi sau dùng lượt vừa được tạo.
    /// </summary>
    public async Task<LuotChoiDTO> BatDauHoacTiepTucAsync(int maVuAn, CancellationToken ct = default)
    {
        var toi = NguoiDungHienTai();
        await using var uow = _uowFactory.Tao();
        var vuAn = await uow.VuAn.LayTheoIdAsync(maVuAn, ct)
                   ?? throw new KhongTimThayException("Không tìm thấy vụ án.");

        bool laChoiThu = toi.TenVaiTro == VaiTroTen.BienKich && vuAn.MaNguoiTao == toi.MaTaiKhoan;
        if (vuAn.TrangThai != TrangThaiVuAn.XuatBan && !laChoiThu)
            throw new NghiepVuException("Vụ án này chưa được xuất bản hoặc đã bị ẩn.");

        var dangChoi = await uow.LuotChoi.LayDangChoiAsync(toi.MaTaiKhoan, maVuAn, ct);
        if (dangChoi is not null)
            return AnhXaLuotChoi(dangChoi, vuAn.TenVuAn);

        var luot = new LuotChoi
        {
            MaTaiKhoan = toi.MaTaiKhoan,
            MaVuAn = maVuAn,
            BatDau = DateTime.Now,
            TrangThai = TrangThaiLuotChoi.DangChoi,
            SoGoiYDaDung = 0
        };
        uow.Them(luot);
        try
        {
            await uow.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Thẻ hoặc thiết bị khác vừa tạo lượt DangChoi cho vụ án này (chỉ mục UX_LuotChoi_DangChoi từ chối lượt thứ
            // hai): chơi tiếp lượt đó. Truy vấn thẳng CSDL, không đọc bản chưa lưu; không có lượt nào thì là lỗi ghi khác.
            try
            {
                dangChoi = await uow.LuotChoi.LayDangChoiAsync(toi.MaTaiKhoan, maVuAn, ct);
            }
            catch (Exception loiDoc) when (loiDoc is not OperationCanceledException)
            {
                // Đọc lại cũng lỗi (vd mất kết nối CSDL): ném lỗi ghi gốc bên dưới, không để lỗi phụ che mất nó.
            }
            if (dangChoi is null)
                throw;
            return AnhXaLuotChoi(dangChoi, vuAn.TenVuAn);
        }
        return AnhXaLuotChoi(luot, vuAn.TenVuAn);
    }

    /// <summary>Bỏ cuộc: lượt chơi chuyển sang trạng thái Bo, ghi thời điểm kết thúc (không tính điểm).</summary>
    public async Task BoCuocAsync(int maLuotChoi, CancellationToken ct = default)
    {
        var toi = NguoiDungHienTai();
        await using var uow = _uowFactory.Tao();
        await TaiLuotChoiDangChoiAsync(uow, toi, maLuotChoi, ct);
        if (!await uow.LuotChoi.KetThucAsync(maLuotChoi, TrangThaiLuotChoi.Bo, DateTime.Now, null, ct))
            throw new LuotChoiDaKetThucException(LuotVuaKetThuc);
    }

    /// <summary>Lượt chơi vừa kết thúc bởi một yêu cầu khác (thẻ trình duyệt hoặc cửa sổ khác).</summary>
    internal const string LuotVuaKetThuc =
        "Lượt chơi vừa kết thúc ở một thẻ hoặc cửa sổ khác. Hãy xem kết quả trong Lịch sử.";

    // =====================================================================
    // UC05 – Hiện trường, khám phá địa điểm, thu thập manh mối
    // =====================================================================

    /// <summary>Thông tin màn hình hiện trường: bối cảnh, địa điểm, nhân vật (công khai) và tiến độ.</summary>
    public async Task<HienTruongDTO> LayHienTruongAsync(int maLuotChoi, CancellationToken ct = default)
    {
        var toi = NguoiDungHienTai();
        await using var uow = _uowFactory.Tao();
        var luot = await DieuTraService.TaiLuotChoiAsync(uow, toi.MaTaiKhoan, maLuotChoi, ct);
        var vuAn = await DieuTraService.TaiVuAnAsync(uow, luot, ct);

        var diaDiems = await uow.VuAn.LayDiaDiemTheoVuAnAsync(vuAn.MaVuAn, ct);
        var nhanVats = await uow.VuAn.LayNhanVatTheoVuAnAsync(vuAn.MaVuAn, ct);
        var thaiDos = await uow.LuotChoi.LayTatCaThaiDoAsync(maLuotChoi, ct);
        var daThamVan = (await uow.ThamVan.LayNhanVatDaThamVanAsync(maLuotChoi, ct)).ToHashSet();
        var daThu = await uow.LuotChoi.LayMaManhMoiDaThuAsync(maLuotChoi, ct);

        return new HienTruongDTO
        {
            LuotChoi = AnhXaLuotChoi(luot, vuAn.TenVuAn),
            TenVuAn = vuAn.TenVuAn,
            TomTat = vuAn.TomTat,
            BoiCanh = vuAn.BoiCanh,
            DiaDiems = diaDiems.OrderBy(d => d.MaDiaDiem).Select(AnhXaDiaDiem).ToList(),
            // Nạn nhân vẫn hiển thị (LaNanNhan = true) nhưng không thẩm vấn được.
            NhanVats = nhanVats.OrderBy(n => n.LaNanNhan ? 0 : 1)
                               .ThenBy(n => n.MaNhanVat)
                               .Select(n => DieuTraService.AnhXaNhanVatCongKhai(n, thaiDos, daThamVan))
                               .ToList(),
            SoManhMoiDaThu = daThu.Count,
            SoGoiYConLai = Math.Max(0, LuatChoi.SoGoiYToiDa - luot.SoGoiYDaDung)
        };
    }

    /// <summary>
    /// Xem một địa điểm: mô tả và các vật có thể xem xét (manh mối đặt tại đó). Mô tả chi tiết của vật
    /// chỉ hiện khi đã thu thập; không cho biết vật nào là manh mối bắt buộc.
    /// </summary>
    public async Task<KhamPhaDiaDiemDTO> KhamPhaDiaDiemAsync(int maLuotChoi, int maDiaDiem, CancellationToken ct = default)
    {
        var toi = NguoiDungHienTai();
        await using var uow = _uowFactory.Tao();
        var luot = await DieuTraService.TaiLuotChoiAsync(uow, toi.MaTaiKhoan, maLuotChoi, ct);

        var diaDiem = await uow.VuAn.LayDiaDiemAsync(maDiaDiem, ct);
        if (diaDiem is null || diaDiem.MaVuAn != luot.MaVuAn)
            throw new KhongTimThayException("Không tìm thấy địa điểm này trong vụ án.");

        var manhMois = await uow.VuAn.LayManhMoiTheoDiaDiemAsync(maDiaDiem, ct);
        var daThu = await uow.LuotChoi.LayMaManhMoiDaThuAsync(maLuotChoi, ct);

        return new KhamPhaDiaDiemDTO
        {
            DiaDiem = AnhXaDiaDiem(diaDiem),
            VatThes = manhMois.Where(m => m.MaVuAn == luot.MaVuAn)
                              .OrderBy(m => m.MaManhMoi)
                              .Select(m => new VatTheDTO
                              {
                                  MaManhMoi = m.MaManhMoi,
                                  Ten = m.TenManhMoi,
                                  Loai = m.Loai,
                                  DaThuThap = daThu.Contains(m.MaManhMoi),
                                  MoTa = daThu.Contains(m.MaManhMoi) ? m.MoTa : null
                              })
                              .ToList()
        };
    }

    /// <summary>
    /// Thu thập một manh mối tìm thấy ở hiện trường (có MaDiaDiem) – NguonThu = KhamPha.
    /// Đã thu rồi thì trả về bản ghi cũ, không tạo bản ghi trùng (TC06).
    /// </summary>
    public async Task<ManhMoiDaThuDTO> ThuThapManhMoiAsync(int maLuotChoi, int maManhMoi, CancellationToken ct = default)
    {
        var toi = NguoiDungHienTai();
        await using var uow = _uowFactory.Tao();
        var luot = await TaiLuotChoiDangChoiAsync(uow, toi, maLuotChoi, ct);

        var manhMoi = await uow.VuAn.LayManhMoiAsync(maManhMoi, ct);
        if (manhMoi is null || manhMoi.MaVuAn != luot.MaVuAn || manhMoi.MaDiaDiem is null)
            throw new KhongTimThayException("Không tìm thấy vật chứng này tại hiện trường.");

        var banGhiCu = (await uow.LuotChoi.LayManhMoiDaThuAsync(maLuotChoi, ct))
                       .FirstOrDefault(x => x.MaManhMoi == maManhMoi);
        if (banGhiCu is not null)
            return DieuTraService.AnhXaManhMoiDaThu(banGhiCu);

        var banGhi = new ManhMoiDaThu
        {
            MaLuotChoi = maLuotChoi,
            MaManhMoi = maManhMoi,
            NguonThu = NguonThuManhMoi.KhamPha,
            ThoiGian = DateTime.Now
        };
        uow.Them(banGhi);
        await uow.SaveChangesAsync(ct);
        return DieuTraService.AnhXaManhMoiDaThu(manhMoi, banGhi.NguonThu, banGhi.ThoiGian);
    }

    // =====================================================================
    // UC08 – Sổ tay điều tra; UC11 – lịch sử, bảng xếp hạng
    // =====================================================================

    /// <summary>
    /// Sổ tay: manh mối đã thu (không có cờ bắt buộc), nghi phạm đã/chưa thẩm vấn, số câu hỏi, số gợi ý,
    /// gợi ý đã nhận và ghi chú riêng.
    /// </summary>
    public async Task<SoTayDTO> LaySoTayAsync(int maLuotChoi, CancellationToken ct = default)
    {
        var toi = NguoiDungHienTai();
        // Dùng chung nghiệp vụ với công cụ xem_so_tay (DieuTraService kiểm tra chủ sở hữu lượt chơi).
        return await _dieuTra.XemSoTayAsync(new NguCanhCongCu(toi.MaTaiKhoan, maLuotChoi), ct);
    }

    /// <summary>
    /// Lưu ghi chú riêng của lượt chơi (ghi đè; chỉ có khoảng trắng = xóa). Vẫn ghi được sau khi lượt chơi kết thúc.
    /// </summary>
    public async Task LuuGhiChuAsync(int maLuotChoi, string? noiDung, CancellationToken ct = default)
    {
        var toi = NguoiDungHienTai();
        var ghiChu = string.IsNullOrWhiteSpace(noiDung) ? null : noiDung;
        if (ghiChu?.Length > LuatChoi.DoDaiGhiChuToiDa)
            throw new NghiepVuException($"Ghi chú quá dài (tối đa {LuatChoi.DoDaiGhiChuToiDa} ký tự).");

        await using var uow = _uowFactory.Tao();
        var luot = await DieuTraService.TaiLuotChoiAsync(uow, toi.MaTaiKhoan, maLuotChoi, ct);
        luot.GhiChu = ghiChu;
        await uow.SaveChangesAsync(ct);
    }

    /// <summary>Các lượt chơi của tôi, mới nhất trước.</summary>
    public async Task<List<LuotChoiDTO>> LayLichSuAsync(CancellationToken ct = default)
    {
        var toi = NguoiDungHienTai();
        await using var uow = _uowFactory.Tao();
        var cacLuot = await uow.LuotChoi.LayTheoTaiKhoanAsync(toi.MaTaiKhoan, ct);
        return cacLuot.OrderByDescending(l => l.BatDau)
                      .ThenByDescending(l => l.MaLuotChoi)
                      .Select(l => AnhXaLuotChoi(l))
                      .ToList();
    }

    /// <summary>
    /// Bảng xếp hạng từ view vw_BangXepHang (tổng điểm giảm dần, rồi số vụ đã phá). Chỉ liệt kê tài khoản đã
    /// từng chơi; người bằng điểm và bằng số vụ đã phá thì đồng hạng. Theo view: điểm và số vụ đã phá tính theo
    /// lượt kết luận đầu tiên của mỗi vụ án (chơi lại không cộng thêm); lượt tác giả chơi vụ của mình không tính.
    /// </summary>
    public async Task<List<BangXepHangDTO>> LayBangXepHangAsync(int soLuong = 50, CancellationToken ct = default)
    {
        NguoiDungHienTai();
        soLuong = Math.Clamp(soLuong, 1, 500);

        await using var uow = _uowFactory.Tao();
        var dongs = (await uow.BangXepHang.LayAsync(soLuong, ct))
                    .OrderByDescending(d => d.TongDiem)
                    .ThenByDescending(d => d.SoVuDaPha)
                    .ThenBy(d => d.HoTen)
                    .ToList();

        var ketQua = new List<BangXepHangDTO>(dongs.Count);
        for (int i = 0; i < dongs.Count; i++)
        {
            var d = dongs[i];
            bool dongHang = i > 0 && d.TongDiem == dongs[i - 1].TongDiem && d.SoVuDaPha == dongs[i - 1].SoVuDaPha;
            ketQua.Add(new BangXepHangDTO
            {
                Hang = dongHang ? ketQua[i - 1].Hang : i + 1,
                MaTaiKhoan = d.MaTaiKhoan,
                HoTen = d.HoTen,
                SoVuDaPha = d.SoVuDaPha,
                SoLuotChoi = d.SoLuotChoi,
                TongDiem = d.TongDiem
            });
        }
        return ketQua;
    }

    // =====================================================================
    // Tiện ích chung
    // =====================================================================

    /// <summary>Mọi vai trò đều chơi được (Biên kịch, Quản trị "kế thừa" Người chơi) – chỉ cần đã đăng nhập.</summary>
    private TaiKhoanDTO NguoiDungHienTai()
        => _phien.YeuCauVaiTro(VaiTroTen.NguoiChoi, VaiTroTen.BienKich, VaiTroTen.QuanTri);

    /// <summary>Lượt chơi của tôi và đang ở trạng thái DangChoi.</summary>
    private static async Task<LuotChoi> TaiLuotChoiDangChoiAsync(IUnitOfWork uow, TaiKhoanDTO toi, int maLuotChoi,
        CancellationToken ct)
    {
        var luot = await DieuTraService.TaiLuotChoiAsync(uow, toi.MaTaiKhoan, maLuotChoi, ct);
        if (luot.TrangThai != TrangThaiLuotChoi.DangChoi)
            throw new LuotChoiDaKetThucException();
        return luot;
    }

    private static LuotChoiDTO AnhXaLuotChoi(LuotChoi l, string? tenVuAn = null) => new()
    {
        MaLuotChoi = l.MaLuotChoi,
        MaTaiKhoan = l.MaTaiKhoan,
        MaVuAn = l.MaVuAn,
        TenVuAn = tenVuAn ?? l.VuAn?.TenVuAn ?? "",
        BatDau = l.BatDau,
        KetThuc = l.KetThuc,
        TrangThai = l.TrangThai,
        SoGoiYDaDung = l.SoGoiYDaDung,
        Diem = l.Diem
    };

    private static DiaDiemDTO AnhXaDiaDiem(DiaDiem d) => new()
    {
        MaDiaDiem = d.MaDiaDiem,
        MaVuAn = d.MaVuAn,
        TenDiaDiem = d.TenDiaDiem,
        MoTa = d.MoTa,
        HinhAnh = d.HinhAnh
    };
}
