using HoSoMat.BLL.Abstractions;
using HoSoMat.BLL.Exceptions;
using HoSoMat.DAL.Entities;
using HoSoMat.DAL.Repositories;
using HoSoMat.DTO;

namespace HoSoMat.BLL.Services;

/// <summary>
/// Nghiệp vụ phục vụ các công cụ (tool) của agent – "người gác cổng" của dữ liệu bí mật.
/// Mọi luật (ký ức nào được nói, manh mối nào được khai, giới hạn thái độ...) được kiểm tra tại đây;
/// agent chỉ nhận những gì người chơi được phép biết ở thời điểm đó. Không bao giờ trả về hung thủ,
/// bí mật chưa bị lộ, ký ức chưa mở khóa hay việc manh mối nào là bắt buộc – ngoại trừ hồ sơ kết luận
/// cho agent thẩm phán, chỉ đọc được sau khi người chơi đã kết luận.
/// </summary>
public class DieuTraService : IDieuTraService
{
    /// <summary>Thái độ khi nhân vật mới gặp thám tử (trùng giá trị mặc định của bảng ThaiDoNPC).</summary>
    internal const byte TinTuongMacDinh = 50;
    internal const byte CangThangMacDinh = 20;

    private const int SoKyUcToiDa = 12;
    private const int MucThayDoiThaiDoToiDa = 10;
    private const int DoDaiNhanXetToiDa = 2000;
    private const string ThongDiepTuChoiTietLo =
        "Hệ thống từ chối: chưa đủ điều kiện để khai manh mối này. Hãy tiếp tục giữ lời khai cũ.";

    private readonly IUnitOfWorkFactory _uowFactory;

    public DieuTraService(IUnitOfWorkFactory uowFactory)
    {
        _uowFactory = uowFactory ?? throw new ArgumentNullException(nameof(uowFactory));
    }

    // =====================================================================
    // Agent nghi phạm
    // =====================================================================

    /// <inheritdoc />
    public async Task<HoSoNpcDTO> LayHoSoNpcAsync(NguCanhCongCu nguCanh, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(nguCanh);
        await using var uow = _uowFactory.Tao();
        var luot = await TaiLuotChoiAsync(uow, nguCanh.MaTaiKhoan, nguCanh.MaLuotChoi, ct);
        var nhanVat = await TaiNghiPhamAsync(uow, luot, nguCanh.MaNhanVat, ct);
        var vuAn = await TaiVuAnAsync(uow, luot, ct);

        var thaiDo = await uow.LuotChoi.LayThaiDoAsync(luot.MaLuotChoi, nhanVat.MaNhanVat, ct);
        var kyUcs = await uow.VuAn.LayKyUcTheoNhanVatAsync(nhanVat.MaNhanVat, ct);
        var lichSu = await uow.ThamVan.LayTinNhanGanNhatAsync(
            luot.MaLuotChoi, nhanVat.MaNhanVat, LuatChoi.SoTinNhanLichSu, ct);

        return new HoSoNpcDTO
        {
            MaNhanVat = nhanVat.MaNhanVat,
            HoTen = nhanVat.HoTen,
            Tuoi = nhanVat.Tuoi,
            NgheNghiep = nhanVat.NgheNghiep,
            QuanHeNanNhan = nhanVat.QuanHeNanNhan,
            TinhCach = nhanVat.TinhCach,
            CachNoiChuyen = nhanVat.CachNoiChuyen,
            TenVuAn = vuAn.TenVuAn,
            BoiCanh = vuAn.BoiCanh,
            DoTinTuong = thaiDo?.DoTinTuong ?? TinTuongMacDinh,
            DoCangThang = thaiDo?.DoCangThang ?? CangThangMacDinh,
            // Chủ đề có lời khai giả = chủ đề nhân vật muốn lảng tránh (chỉ tên chủ đề, không kèm sự thật).
            ChuDeNhayCam = kyUcs.Where(k => !k.LaSuThat)
                                .Select(k => k.ChuDe.Trim())
                                .Where(c => c.Length > 0)
                                .Distinct()
                                .ToList(),
            LichSu = lichSu.Select(AnhXaTinNhan).ToList()
        };
    }

    /// <inheritdoc />
    public async Task<List<KyUcTruyCapDTO>> TraCuuKyUcAsync(NguCanhCongCu nguCanh, string chuDe, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(nguCanh);
        await using var uow = _uowFactory.Tao();
        var luot = await TaiLuotChoiAsync(uow, nguCanh.MaTaiKhoan, nguCanh.MaLuotChoi, ct);
        var nhanVat = await TaiNghiPhamAsync(uow, luot, nguCanh.MaNhanVat, ct);

        var daThu = await uow.LuotChoi.LayMaManhMoiDaThuAsync(luot.MaLuotChoi, ct);
        var kyUcs = await uow.VuAn.LayKyUcTheoNhanVatAsync(nhanVat.MaNhanVat, ct);

        // BẢO MẬT: chỉ ký ức không có điều kiện, hoặc người chơi đã thu manh mối điều kiện.
        var duocPhep = kyUcs.Where(k => k.MaManhMoiDieuKien is not int dieuKien || daThu.Contains(dieuKien))
                            .ToList();

        // Lượt 1 so khớp giữ dấu (chính xác hơn: "tối" ≠ "tôi"); không khớp gì thì lượt 2 so khớp bỏ dấu.
        var khop = ChamDiemKyUc(duocPhep, chuDe, boDau: false);
        if (khop.Count == 0) khop = ChamDiemKyUc(duocPhep, chuDe, boDau: true);

        // Cùng điểm thì ký ức vừa mở khóa nhờ bằng chứng đứng trước (để nhân vật nhận ra mình đã bị lộ).
        IEnumerable<KyUc> ketQua = khop.Count > 0
            ? khop.OrderByDescending(x => x.Diem)
                  .ThenByDescending(x => x.KyUc.MaManhMoiDieuKien.HasValue)
                  .ThenBy(x => x.KyUc.MaKyUc)
                  .Select(x => x.KyUc)
            : duocPhep.OrderByDescending(k => k.MaManhMoiDieuKien.HasValue)
                      .ThenBy(k => k.MaKyUc); // không khớp chủ đề nào: trả mọi ký ức được phép

        return ketQua.Take(SoKyUcToiDa).Select(AnhXaKyUc).ToList();
    }

    /// <summary>
    /// Điểm khớp của từng ký ức với chủ đề cần tra: mỗi từ chung với ChuDe được 2 điểm, với NoiDung được 1 điểm.
    /// Chỉ trả về ký ức có điểm &gt; 0.
    /// </summary>
    private static List<(KyUc KyUc, int Diem)> ChamDiemKyUc(List<KyUc> kyUcs, string? chuDe, bool boDau)
    {
        var ketQua = new List<(KyUc KyUc, int Diem)>();
        var tuCanTra = XuLyChuoi.TachTuKhoa(chuDe, boDau).Distinct().ToList();
        if (tuCanTra.Count == 0) return ketQua;

        foreach (var kyUc in kyUcs)
        {
            var tuChuDe = XuLyChuoi.TachTuKhoa(kyUc.ChuDe, boDau).ToHashSet();
            var tuNoiDung = XuLyChuoi.TachTuKhoa(kyUc.NoiDung, boDau).ToHashSet();
            int diem = 2 * XuLyChuoi.DemTuChung(tuCanTra, tuChuDe) + XuLyChuoi.DemTuChung(tuCanTra, tuNoiDung);
            if (diem > 0) ketQua.Add((kyUc, diem));
        }
        return ketQua;
    }

    /// <inheritdoc />
    public async Task<BangChungDTO?> XemBangChungAsync(NguCanhCongCu nguCanh, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(nguCanh);
        await using var uow = _uowFactory.Tao();
        var luot = await TaiLuotChoiAsync(uow, nguCanh.MaTaiKhoan, nguCanh.MaLuotChoi, ct);
        var nhanVat = await TaiNghiPhamAsync(uow, luot, nguCanh.MaNhanVat, ct);
        if (nguCanh.MaManhMoiDinhKem is not int maBangChung) return null;

        // Bằng chứng phải là manh mối người chơi đã có trong sổ tay của lượt chơi này.
        var daThu = await uow.LuotChoi.LayMaManhMoiDaThuAsync(luot.MaLuotChoi, ct);
        var manhMoi = await uow.VuAn.LayManhMoiAsync(maBangChung, ct);
        if (manhMoi is null || manhMoi.MaVuAn != luot.MaVuAn || !daThu.Contains(maBangChung))
            throw new NghiepVuException("Bằng chứng đính kèm không có trong sổ tay của thám tử.");

        var biMatBiLo = (await uow.VuAn.LayBiMatTheoNhanVatAsync(nhanVat.MaNhanVat, ct))
                        .Where(b => b.MaManhMoiMoKhoa == maBangChung)
                        .OrderBy(b => b.MaBiMat)
                        .ToList();
        var kyUcMoKhoa = (await uow.VuAn.LayKyUcTheoNhanVatAsync(nhanVat.MaNhanVat, ct))
                         .Where(k => k.MaManhMoiDieuKien == maBangChung)
                         .OrderBy(k => k.MaKyUc)
                         .ToList();

        var ketQua = new BangChungDTO
        {
            MaManhMoi = manhMoi.MaManhMoi,
            TenManhMoi = manhMoi.TenManhMoi,
            MoTa = manhMoi.MoTa,
            Loai = manhMoi.Loai,
            // Liên quan = bằng chứng mở khóa bí mật hoặc ký ức của chính nhân vật này.
            LienQuanDenNhanVat = biMatBiLo.Count > 0 || kyUcMoKhoa.Count > 0
        };

        // Chỉ khi bằng chứng liên quan mới cho agent biết phần bị lộ.
        if (ketQua.LienQuanDenNhanVat)
        {
            ketQua.BiMatBiLo = biMatBiLo.Select(b => b.NoiDung).ToList();
            ketQua.KyUcMoKhoa = kyUcMoKhoa.Select(AnhXaKyUc).ToList();
            ketQua.ManhMoiCoTheKhai = await TinhManhMoiCoTheKhaiAsync(uow, luot, nhanVat.MaNhanVat, daThu, ct);
        }
        return ketQua;
    }

    /// <inheritdoc />
    public async Task<KetQuaTietLoDTO> TietLoManhMoiAsync(NguCanhCongCu nguCanh, int maManhMoi, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(nguCanh);
        await using var uow = _uowFactory.Tao();
        var luot = await TaiLuotChoiAsync(uow, nguCanh.MaTaiKhoan, nguCanh.MaLuotChoi, ct);
        var nhanVat = await TaiNghiPhamAsync(uow, luot, nguCanh.MaNhanVat, ct);

        if (luot.TrangThai != TrangThaiLuotChoi.DangChoi)
            return TuChoi("Lượt chơi đã kết thúc, không thể khai thêm manh mối.");

        // Đã có trong sổ tay: không ghi trùng.
        var daThu = await uow.LuotChoi.LayMaManhMoiDaThuAsync(luot.MaLuotChoi, ct);
        if (daThu.Contains(maManhMoi))
        {
            var banGhiCu = (await uow.LuotChoi.LayManhMoiDaThuAsync(luot.MaLuotChoi, ct))
                           .FirstOrDefault(x => x.MaManhMoi == maManhMoi);
            return new KetQuaTietLoDTO
            {
                ThanhCong = true,
                ThongDiep = "Thám tử đã biết điều này.",
                ManhMoi = banGhiCu is null ? null : AnhXaManhMoiDaThu(banGhiCu)
            };
        }

        // TC10: chưa đủ điều kiện → từ chối, KHÔNG ghi ManhMoiDaThu.
        if (!await DuocPhepTietLoCoreAsync(uow, luot, nhanVat.MaNhanVat, maManhMoi, daThu, ct))
            return TuChoi(ThongDiepTuChoiTietLo);

        var manhMoi = await uow.VuAn.LayManhMoiAsync(maManhMoi, ct)
                      ?? throw new KhongTimThayException("Không tìm thấy manh mối.");
        var banGhi = new ManhMoiDaThu
        {
            MaLuotChoi = luot.MaLuotChoi,
            MaManhMoi = maManhMoi,
            NguonThu = NguonThuManhMoi.ThamVan,
            ThoiGian = DateTime.Now
        };
        uow.Them(banGhi);
        await uow.SaveChangesAsync(ct);

        return new KetQuaTietLoDTO
        {
            ThanhCong = true,
            ThongDiep = $"Đã ghi manh mối \"{manhMoi.TenManhMoi}\" vào sổ tay của thám tử.",
            ManhMoi = AnhXaManhMoiDaThu(manhMoi, banGhi.NguonThu, banGhi.ThoiGian)
        };

        static KetQuaTietLoDTO TuChoi(string lyDo) => new() { ThanhCong = false, ThongDiep = lyDo };
    }

    /// <inheritdoc />
    public async Task<bool> DuocPhepTietLoAsync(int maLuotChoi, int maNhanVat, int maManhMoi, CancellationToken ct = default)
    {
        await using var uow = _uowFactory.Tao();
        var luot = await uow.LuotChoi.LayTheoIdAsync(maLuotChoi, ct)
                   ?? throw new KhongTimThayException("Không tìm thấy lượt chơi.");
        var daThu = await uow.LuotChoi.LayMaManhMoiDaThuAsync(maLuotChoi, ct);
        return await DuocPhepTietLoCoreAsync(uow, luot, maNhanVat, maManhMoi, daThu, ct);
    }

    /// <inheritdoc />
    public async Task<List<ManhMoiCoTheKhaiDTO>> LayManhMoiCoTheKhaiAsync(NguCanhCongCu nguCanh, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(nguCanh);
        await using var uow = _uowFactory.Tao();
        var luot = await TaiLuotChoiAsync(uow, nguCanh.MaTaiKhoan, nguCanh.MaLuotChoi, ct);
        var nhanVat = await TaiNghiPhamAsync(uow, luot, nguCanh.MaNhanVat, ct);
        var daThu = await uow.LuotChoi.LayMaManhMoiDaThuAsync(luot.MaLuotChoi, ct);
        return await TinhManhMoiCoTheKhaiAsync(uow, luot, nhanVat.MaNhanVat, daThu, ct);
    }

    /// <inheritdoc />
    public async Task<ThaiDoDTO> CapNhatThaiDoAsync(NguCanhCongCu nguCanh, int tinTuong, int cangThang, string lyDo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(nguCanh);
        await using var uow = _uowFactory.Tao();
        var luot = await TaiLuotChoiAsync(uow, nguCanh.MaTaiKhoan, nguCanh.MaLuotChoi, ct);
        var nhanVat = await TaiNghiPhamAsync(uow, luot, nguCanh.MaNhanVat, ct);

        if (Math.Abs(tinTuong) > MucThayDoiThaiDoToiDa || Math.Abs(cangThang) > MucThayDoiThaiDoToiDa)
            throw new NghiepVuException(
                $"Mỗi lần chỉ được thay đổi độ tin tưởng và độ căng thẳng trong khoảng −{MucThayDoiThaiDoToiDa} đến {MucThayDoiThaiDoToiDa}.");
        if (luot.TrangThai != TrangThaiLuotChoi.DangChoi)
            throw new NghiepVuException("Lượt chơi đã kết thúc, không thể cập nhật thái độ.");

        // Cộng dồn và giữ trong khoảng 0–100 (lyDo đã được AgentRunner ghi vào AgentLog).
        var thaiDo = await LayHoacTaoThaiDoAsync(uow, luot.MaLuotChoi, nhanVat.MaNhanVat, ct);
        thaiDo.DoTinTuong = KepThaiDo(thaiDo.DoTinTuong + tinTuong);
        thaiDo.DoCangThang = KepThaiDo(thaiDo.DoCangThang + cangThang);
        thaiDo.CapNhatLuc = DateTime.Now;
        await uow.SaveChangesAsync(ct);

        return new ThaiDoDTO { DoTinTuong = thaiDo.DoTinTuong, DoCangThang = thaiDo.DoCangThang };
    }

    // =====================================================================
    // Agent trợ lý
    // =====================================================================

    /// <inheritdoc />
    public async Task<HoSoTroLyDTO> LayHoSoTroLyAsync(NguCanhCongCu nguCanh, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(nguCanh);
        await using var uow = _uowFactory.Tao();
        var luot = await TaiLuotChoiAsync(uow, nguCanh.MaTaiKhoan, nguCanh.MaLuotChoi, ct);
        var vuAn = await TaiVuAnAsync(uow, luot, ct);
        return new HoSoTroLyDTO
        {
            TenVuAn = vuAn.TenVuAn,
            TomTat = vuAn.TomTat,
            BoiCanh = vuAn.BoiCanh,
            SoGoiYDaDung = luot.SoGoiYDaDung
        };
    }

    /// <inheritdoc />
    public async Task<SoTayDTO> XemSoTayAsync(NguCanhCongCu nguCanh, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(nguCanh);
        await using var uow = _uowFactory.Tao();
        var luot = await TaiLuotChoiAsync(uow, nguCanh.MaTaiKhoan, nguCanh.MaLuotChoi, ct);

        var daThu = await uow.LuotChoi.LayManhMoiDaThuAsync(luot.MaLuotChoi, ct);
        var nhanVats = await uow.VuAn.LayNhanVatTheoVuAnAsync(luot.MaVuAn, ct);
        var thaiDos = await uow.LuotChoi.LayTatCaThaiDoAsync(luot.MaLuotChoi, ct);
        var daThamVan = (await uow.ThamVan.LayNhanVatDaThamVanAsync(luot.MaLuotChoi, ct)).ToHashSet();
        int soCauHoi = await uow.ThamVan.DemCauHoiAsync(luot.MaLuotChoi, ct);
        var goiYs = await uow.LuotChoi.LayGoiYDaNhanAsync(luot.MaLuotChoi, ct);

        return new SoTayDTO
        {
            ManhMois = daThu.OrderBy(m => m.ThoiGian).Select(AnhXaManhMoiDaThu).ToList(),
            // Mọi nghi phạm (thông tin công khai) kèm cờ DaThamVan – không gồm nạn nhân.
            NhanVats = nhanVats.Where(n => !n.LaNanNhan)
                               .OrderBy(n => n.MaNhanVat)
                               .Select(n => AnhXaNhanVatCongKhai(n, thaiDos, daThamVan))
                               .ToList(),
            SoCauHoiDaHoi = soCauHoi,
            SoGoiYDaDung = luot.SoGoiYDaDung,
            SoGoiYConLai = Math.Max(0, LuatChoi.SoGoiYToiDa - luot.SoGoiYDaDung),
            GhiChu = luot.GhiChu ?? "",
            GoiYs = goiYs.Select(g => new GoiYDaNhanDTO
            {
                CapDo = g.CapDo,
                NoiDung = g.NoiDung,
                LaDuPhong = g.LaDuPhong,
                ThoiGian = g.ThoiGian
            }).ToList()
        };
    }

    /// <inheritdoc />
    public async Task<ManhMoiConThieuDTO> XemManhMoiConThieuAsync(NguCanhCongCu nguCanh, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(nguCanh);
        await using var uow = _uowFactory.Tao();
        var luot = await TaiLuotChoiAsync(uow, nguCanh.MaTaiKhoan, nguCanh.MaLuotChoi, ct);
        var daThu = await uow.LuotChoi.LayMaManhMoiDaThuAsync(luot.MaLuotChoi, ct);

        // Chỉ SỐ LƯỢNG và LOẠI – không lộ tên/nội dung manh mối bắt buộc.
        var conThieu = (await uow.VuAn.LayManhMoiTheoVuAnAsync(luot.MaVuAn, ct))
                       .Where(m => m.LaBatBuoc && !daThu.Contains(m.MaManhMoi))
                       .ToList();
        return new ManhMoiConThieuDTO
        {
            SoLuongConThieu = conThieu.Count,
            TheoLoai = conThieu.GroupBy(m => m.Loai).ToDictionary(g => g.Key, g => g.Count())
        };
    }

    // =====================================================================
    // Agent thẩm phán
    // =====================================================================

    /// <inheritdoc />
    public async Task<HoSoKetLuanDTO> DocHoSoKetLuanAsync(NguCanhCongCu nguCanh, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(nguCanh);
        await using var uow = _uowFactory.Tao();
        var luot = await TaiLuotChoiAsync(uow, nguCanh.MaTaiKhoan, nguCanh.MaLuotChoi, ct);

        // Đáp án chỉ được đọc SAU KHI người chơi đã kết luận.
        var ketLuan = await uow.LuotChoi.LayKetLuanAsync(luot.MaLuotChoi, ct)
                      ?? throw new NghiepVuException("Người chơi chưa đưa ra kết luận nên chưa thể đọc hồ sơ.");
        var vuAn = await TaiVuAnAsync(uow, luot, ct);
        var nghiPham = ketLuan.NhanVatBiBuocToi ?? await uow.VuAn.LayNhanVatAsync(ketLuan.MaNhanVatBiBuocToi, ct);
        var hungThu = vuAn.MaHungThu is int maHungThu ? await uow.VuAn.LayNhanVatAsync(maHungThu, ct) : null;
        var daThu = await uow.LuotChoi.LayManhMoiDaThuAsync(luot.MaLuotChoi, ct);
        var manhMoiBatBuoc = (await uow.VuAn.LayManhMoiTheoVuAnAsync(vuAn.MaVuAn, ct))
                             .Where(m => m.LaBatBuoc)
                             .OrderBy(m => m.MaManhMoi)
                             .Select(m => m.TenManhMoi)
                             .ToList();
        var dongThoiGian = await uow.VuAn.LayDongThoiGianAsync(vuAn.MaVuAn, true, ct);

        return new HoSoKetLuanDTO
        {
            TenVuAn = vuAn.TenVuAn,
            TenNghiPhamBiBuocToi = nghiPham?.HoTen ?? "",
            LapLuan = ketLuan.LapLuan,
            DungHungThu = ketLuan.DungHungThu,
            TenHungThu = hungThu?.HoTen ?? "(vụ án chưa xác định hung thủ)",
            DongCo = vuAn.DongCo,
            DongThoiGianThat = dongThoiGian.Where(s => s.LaSuThat)
                                           .OrderBy(s => s.ThoiDiem)
                                           .Select(AnhXaSuKien)
                                           .ToList(),
            ManhMoiDaThu = daThu.OrderBy(m => m.ThoiGian).Select(AnhXaManhMoiDaThu).ToList(),
            ManhMoiBatBuoc = manhMoiBatBuoc
        };
    }

    /// <inheritdoc />
    public async Task LuuDanhGiaAsync(NguCanhCongCu nguCanh, int diem, string nhanXet, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(nguCanh);
        await using var uow = _uowFactory.Tao();
        var luot = await TaiLuotChoiAsync(uow, nguCanh.MaTaiKhoan, nguCanh.MaLuotChoi, ct);

        if (diem is < 0 or > 100)
            throw new NghiepVuException("Điểm lập luận phải nằm trong khoảng 0–100.");
        var noiDung = (nhanXet ?? "").Trim();
        if (noiDung.Length == 0)
            throw new NghiepVuException("Nhận xét không được để trống.");
        if (noiDung.Length > DoDaiNhanXetToiDa)
            throw new NghiepVuException($"Nhận xét tối đa {DoDaiNhanXetToiDa} ký tự.");
        if (luot.TrangThai != TrangThaiLuotChoi.DangChoi)
            throw new NghiepVuException("Lượt chơi đã kết thúc, không thể chấm lại lập luận.");

        var ketLuan = await uow.LuotChoi.LayKetLuanAsync(luot.MaLuotChoi, ct)
                      ?? throw new NghiepVuException("Lượt chơi chưa có kết luận để chấm điểm.");
        ketLuan.DiemLapLuan = (byte)diem;
        ketLuan.NhanXetAI = noiDung;
        await uow.SaveChangesAsync(ct);
    }

    // =====================================================================
    // Luật tiết lộ manh mối lời khai
    // =====================================================================

    /// <summary>
    /// Manh mối tồn tại, cùng vụ án, là lời khai của chính nhân vật này và nhân vật đã "bị mở khóa"
    /// (xem <see cref="NhanVatDaBiMoKhoaAsync"/>).
    /// </summary>
    private static async Task<bool> DuocPhepTietLoCoreAsync(IUnitOfWork uow, LuotChoi luot, int maNhanVat, int maManhMoi,
        HashSet<int> daThu, CancellationToken ct)
    {
        var manhMoi = await uow.VuAn.LayManhMoiAsync(maManhMoi, ct);
        if (manhMoi is null || manhMoi.MaVuAn != luot.MaVuAn || manhMoi.MaNhanVatNguon != maNhanVat)
            return false;
        return await NhanVatDaBiMoKhoaAsync(uow, luot.MaLuotChoi, maNhanVat, daThu, ct);
    }

    /// <summary>
    /// Nhân vật chịu khai khi: người chơi đã có manh mối mở khóa một bí mật của nhân vật, hoặc manh mối điều kiện
    /// của một ký ức thật của nhân vật, hoặc độ tin tưởng ≥ <see cref="LuatChoi.NguongTinTuongTietLo"/>.
    /// </summary>
    private static async Task<bool> NhanVatDaBiMoKhoaAsync(IUnitOfWork uow, int maLuotChoi, int maNhanVat,
        HashSet<int> daThu, CancellationToken ct)
    {
        var biMats = await uow.VuAn.LayBiMatTheoNhanVatAsync(maNhanVat, ct);
        if (biMats.Any(b => b.MaManhMoiMoKhoa is int ma && daThu.Contains(ma)))
            return true;

        var kyUcs = await uow.VuAn.LayKyUcTheoNhanVatAsync(maNhanVat, ct);
        if (kyUcs.Any(k => k.LaSuThat && k.MaManhMoiDieuKien is int ma && daThu.Contains(ma)))
            return true;

        var thaiDo = await uow.LuotChoi.LayThaiDoAsync(maLuotChoi, maNhanVat, ct);
        return (thaiDo?.DoTinTuong ?? TinTuongMacDinh) >= LuatChoi.NguongTinTuongTietLo;
    }

    /// <summary>Manh mối lời khai của nhân vật chưa nằm trong sổ tay và nhân vật hiện đủ điều kiện khai.</summary>
    private static async Task<List<ManhMoiCoTheKhaiDTO>> TinhManhMoiCoTheKhaiAsync(IUnitOfWork uow, LuotChoi luot,
        int maNhanVat, HashSet<int> daThu, CancellationToken ct)
    {
        var loiKhai = (await uow.VuAn.LayManhMoiTheoNguonNhanVatAsync(maNhanVat, ct))
                      .Where(m => m.MaVuAn == luot.MaVuAn && !daThu.Contains(m.MaManhMoi))
                      .OrderBy(m => m.MaManhMoi)
                      .ToList();
        if (loiKhai.Count == 0 || !await NhanVatDaBiMoKhoaAsync(uow, luot.MaLuotChoi, maNhanVat, daThu, ct))
            return new List<ManhMoiCoTheKhaiDTO>();

        return loiKhai.Select(m => new ManhMoiCoTheKhaiDTO
        {
            MaManhMoi = m.MaManhMoi,
            TenManhMoi = m.TenManhMoi,
            MoTa = m.MoTa
        }).ToList();
    }

    // =====================================================================
    // Tiện ích dùng chung với GameService (internal)
    // =====================================================================

    /// <summary>Tải lượt chơi và kiểm tra chủ sở hữu.</summary>
    internal static async Task<LuotChoi> TaiLuotChoiAsync(IUnitOfWork uow, int maTaiKhoan, int maLuotChoi, CancellationToken ct)
    {
        var luot = await uow.LuotChoi.LayTheoIdAsync(maLuotChoi, ct)
                   ?? throw new KhongTimThayException("Không tìm thấy lượt chơi.");
        if (luot.MaTaiKhoan != maTaiKhoan)
            throw new KhongDuQuyenException("Bạn không có quyền truy cập lượt chơi này.");
        return luot;
    }

    /// <summary>Nhân vật bắt buộc có, thuộc vụ án của lượt chơi và không phải nạn nhân.</summary>
    internal static async Task<NhanVat> TaiNghiPhamAsync(IUnitOfWork uow, LuotChoi luot, int? maNhanVat, CancellationToken ct,
        string thongDiepNanNhan = "Không thể thẩm vấn nạn nhân.")
    {
        if (maNhanVat is not int ma)
            throw new NghiepVuException("Chưa chọn nhân vật.");
        var nhanVat = await uow.VuAn.LayNhanVatAsync(ma, ct);
        if (nhanVat is null || nhanVat.MaVuAn != luot.MaVuAn)
            throw new KhongTimThayException("Không tìm thấy nhân vật này trong vụ án.");
        if (nhanVat.LaNanNhan)
            throw new NghiepVuException(thongDiepNanNhan);
        return nhanVat;
    }

    /// <summary>Vụ án của lượt chơi (repository đã kèm VuAn; dự phòng tải lại nếu thiếu).</summary>
    internal static async Task<VuAn> TaiVuAnAsync(IUnitOfWork uow, LuotChoi luot, CancellationToken ct)
        => luot.VuAn
           ?? await uow.VuAn.LayTheoIdAsync(luot.MaVuAn, ct)
           ?? throw new KhongTimThayException("Không tìm thấy vụ án của lượt chơi.");

    /// <summary>Thái độ hiện tại của nhân vật trong lượt chơi; chưa có thì tạo mới (50/20) – chưa SaveChanges.</summary>
    internal static async Task<ThaiDoNPC> LayHoacTaoThaiDoAsync(IUnitOfWork uow, int maLuotChoi, int maNhanVat, CancellationToken ct)
    {
        var thaiDo = await uow.LuotChoi.LayThaiDoAsync(maLuotChoi, maNhanVat, ct);
        if (thaiDo is null)
        {
            thaiDo = new ThaiDoNPC
            {
                MaLuotChoi = maLuotChoi,
                MaNhanVat = maNhanVat,
                DoTinTuong = TinTuongMacDinh,
                DoCangThang = CangThangMacDinh,
                CapNhatLuc = DateTime.Now
            };
            uow.Them(thaiDo);
        }
        return thaiDo;
    }

    /// <summary>Giữ chỉ số thái độ trong khoảng 0–100.</summary>
    internal static byte KepThaiDo(int giaTri) => (byte)Math.Clamp(giaTri, 0, 100);

    // ----- Ánh xạ entity → DTO (không bao giờ mang cờ LaBatBuoc, hung thủ hay bí mật) -----

    internal static KyUcTruyCapDTO AnhXaKyUc(KyUc k) => new()
    {
        ChuDe = k.ChuDe,
        NoiDung = k.NoiDung,
        LaSuThat = k.LaSuThat,
        LaKyUcMoKhoa = k.MaManhMoiDieuKien.HasValue
    };

    /// <summary>Bản ghi ManhMoiDaThu (repository đã kèm ManhMoi, DiaDiem, NhanVatNguon).</summary>
    internal static ManhMoiDaThuDTO AnhXaManhMoiDaThu(ManhMoiDaThu banGhi)
        => AnhXaManhMoiDaThu(banGhi.ManhMoi, banGhi.NguonThu, banGhi.ThoiGian);

    internal static ManhMoiDaThuDTO AnhXaManhMoiDaThu(ManhMoi manhMoi, string nguonThu, DateTime thoiGian)
    {
        // Manh mối khai qua thẩm vấn: nguồn là nhân vật; còn lại ưu tiên địa điểm tìm thấy.
        string? tenNguon = nguonThu == NguonThuManhMoi.ThamVan
            ? manhMoi.NhanVatNguon?.HoTen ?? manhMoi.DiaDiem?.TenDiaDiem
            : manhMoi.DiaDiem?.TenDiaDiem ?? manhMoi.NhanVatNguon?.HoTen;
        return new ManhMoiDaThuDTO
        {
            MaManhMoi = manhMoi.MaManhMoi,
            TenManhMoi = manhMoi.TenManhMoi,
            MoTa = manhMoi.MoTa,
            Loai = manhMoi.Loai,
            NguonThu = nguonThu,
            ThoiGian = thoiGian,
            TenNguon = tenNguon ?? ""
        };
    }

    internal static NhanVatCongKhaiDTO AnhXaNhanVatCongKhai(NhanVat n, IEnumerable<ThaiDoNPC> thaiDos, ICollection<int> daThamVan)
    {
        var thaiDo = thaiDos.FirstOrDefault(t => t.MaNhanVat == n.MaNhanVat);
        return new NhanVatCongKhaiDTO
        {
            MaNhanVat = n.MaNhanVat,
            HoTen = n.HoTen,
            Tuoi = n.Tuoi,
            NgheNghiep = n.NgheNghiep,
            QuanHeNanNhan = n.QuanHeNanNhan,
            LaNanNhan = n.LaNanNhan,
            HinhAnh = n.HinhAnh,
            DoTinTuong = thaiDo?.DoTinTuong ?? TinTuongMacDinh,
            DoCangThang = thaiDo?.DoCangThang ?? CangThangMacDinh,
            DaThamVan = daThamVan.Contains(n.MaNhanVat)
        };
    }

    internal static TinNhanDTO AnhXaTinNhan(TinNhan t) => new()
    {
        MaTinNhan = t.MaTinNhan,
        MaPhien = t.MaPhien,
        NguoiGui = t.NguoiGui,
        NoiDung = t.NoiDung,
        MaManhMoiDinhKem = t.MaManhMoiDinhKem,
        TenManhMoiDinhKem = t.ManhMoiDinhKem?.TenManhMoi,
        ThoiGian = t.ThoiGian
    };

    internal static SuKienDTO AnhXaSuKien(DongThoiGian s) => new()
    {
        MaSuKien = s.MaSuKien,
        MaVuAn = s.MaVuAn,
        ThoiDiem = s.ThoiDiem,
        MoTa = s.MoTa,
        MaNhanVat = s.MaNhanVat,
        TenNhanVat = s.NhanVat?.HoTen,
        MaDiaDiem = s.MaDiaDiem,
        TenDiaDiem = s.DiaDiem?.TenDiaDiem,
        LaSuThat = s.LaSuThat
    };
}
