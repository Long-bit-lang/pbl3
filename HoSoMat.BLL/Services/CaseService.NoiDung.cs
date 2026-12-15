using HoSoMat.BLL.Exceptions;
using HoSoMat.BLL.Validators;
using HoSoMat.DAL.Entities;
using HoSoMat.DAL.Repositories;
using HoSoMat.DTO;

namespace HoSoMat.BLL.Services;

/// <summary>
/// CaseService – nội dung con của vụ án (UC14, UC15): nhân vật, bí mật, ký ức, địa điểm, manh mối, dòng thời gian.
/// Mọi tham chiếu (manh mối mở khóa, địa điểm, nhân vật nguồn...) phải thuộc cùng vụ án.
/// Các luật tổng thể (đúng một hung thủ, bí mật mức 3 có manh mối mở khóa...) được CaseValidator kiểm tra
/// khi xuất bản nên trong lúc soạn biên kịch có thể lưu vụ án ở trạng thái dở dang; riêng vụ án đang xuất bản
/// thì mọi thay đổi phải giữ vụ án hợp lệ (LuuNoiDungAsync).
/// </summary>
public partial class CaseService
{
    // =====================================================================
    // UC14 – Nhân vật
    // =====================================================================

    public async Task<NhanVatDTO> ThemNhanVatAsync(NhanVatDTO dto, CancellationToken ct = default)
    {
        var toi = YeuCauBienKich();
        ArgumentNullException.ThrowIfNull(dto);

        await using var uow = _uowFactory.Tao();
        var vuAn = await LayVuAnSoHuuAsync(uow, dto.MaVuAn, toi, ct);

        var nhanVat = new NhanVat { MaVuAn = vuAn.MaVuAn };
        GanNhanVat(nhanVat, dto);
        uow.Them(nhanVat);
        await LuuNoiDungAsync(uow, vuAn, ct);
        return VuAnNhapMapper.SangNhanVatDTO(nhanVat);
    }

    /// <summary>Cập nhật thông tin nhân vật (không đổi bí mật/ký ức – dùng các phương thức riêng).</summary>
    public async Task CapNhatNhanVatAsync(NhanVatDTO dto, CancellationToken ct = default)
    {
        var toi = YeuCauBienKich();
        ArgumentNullException.ThrowIfNull(dto);

        await using var uow = _uowFactory.Tao();
        var (nhanVat, vuAn) = await LayNhanVatSoHuuAsync(uow, dto.MaNhanVat, toi, ct);
        if (dto.LaNanNhan && vuAn.MaHungThu == nhanVat.MaNhanVat)
            throw new NghiepVuException($"{nhanVat.HoTen} đang là hung thủ nên không thể đánh dấu là nạn nhân.");

        GanNhanVat(nhanVat, dto);
        await LuuNoiDungAsync(uow, vuAn, ct);
    }

    /// <summary>
    /// Xóa nhân vật cùng bí mật, ký ức và câu dự phòng riêng. Từ chối nếu vụ án đã có người chơi khác tác giả hoặc
    /// nhân vật đang được tham chiếu; lượt chơi thử của chính tác giả được xóa cùng.
    /// </summary>
    public async Task XoaNhanVatAsync(int maNhanVat, CancellationToken ct = default)
    {
        var toi = YeuCauBienKich();
        await using var uow = _uowFactory.Tao();
        var (nhanVat, vuAn) = await LayNhanVatSoHuuAsync(uow, maNhanVat, toi, ct);

        if (vuAn.MaHungThu == maNhanVat)
            throw new NghiepVuException($"{nhanVat.HoTen} đang được chọn làm hung thủ. Hãy chọn hung thủ khác trước khi xóa.");
        if (await uow.VuAn.CoLuotChoiCuaNguoiKhacAsync(vuAn.MaVuAn, vuAn.MaNguoiTao, ct))
            throw new NghiepVuException("Vụ án đã có người chơi (có lịch sử thẩm vấn, kết luận) nên không thể xóa nhân vật.");

        var manhMoiNguon = await uow.VuAn.LayManhMoiTheoNguonNhanVatAsync(maNhanVat, ct);
        if (manhMoiNguon.Count > 0)
            throw new NghiepVuException($"Không thể xóa {nhanVat.HoTen} vì đang là nhân vật cung cấp các manh mối: " +
                                        $"{string.Join(", ", manhMoiNguon.Select(m => m.TenManhMoi))}.");

        var suKiens = (await uow.VuAn.LayDongThoiGianAsync(vuAn.MaVuAn, null, ct))
            .Where(s => s.MaNhanVat == maNhanVat).ToList();
        if (suKiens.Count > 0)
            throw new NghiepVuException($"Không thể xóa {nhanVat.HoTen} vì nhân vật xuất hiện trong {suKiens.Count} sự kiện " +
                                        "của dòng thời gian. Hãy sửa hoặc xóa các sự kiện đó trước.");

        // Xóa lượt chơi thử (phiên thẩm vấn... tham chiếu nhân vật) và phần thuộc riêng nhân vật trong một giao dịch.
        await using var giaoDich = await uow.BatDauGiaoDichAsync(ct);
        await uow.VuAn.XoaLuotChoiAsync(vuAn.MaVuAn, vuAn.MaNguoiTao, ct);

        // Phần thuộc riêng nhân vật: bí mật, ký ức, câu trả lời dự phòng riêng.
        uow.XoaNhieu(await uow.VuAn.LayBiMatTheoNhanVatAsync(maNhanVat, ct));
        uow.XoaNhieu(await uow.VuAn.LayKyUcTheoNhanVatAsync(maNhanVat, ct));
        var cauDuPhong = new Dictionary<int, CauTraLoiDuPhong>();
        foreach (var tinhHuong in CacTinhHuongDuPhong)
            foreach (var cau in await uow.CauTraLoiDuPhong.LayAsync(maNhanVat, tinhHuong, ct))
                if (cau.MaNhanVat == maNhanVat)
                    cauDuPhong[cau.MaCau] = cau;
        uow.XoaNhieu(cauDuPhong.Values);

        uow.Xoa(nhanVat);
        await LuuNoiDungAsync(uow, vuAn, ct);
        await giaoDich.XacNhanAsync(ct);
    }

    private static readonly string[] CacTinhHuongDuPhong =
    {
        TinhHuongDuPhong.ChaoHoi, TinhHuongDuPhong.KhongBiet, TinhHuongDuPhong.TucGian, TinhHuongDuPhong.MatKetNoi,
    };

    private static void GanNhanVat(NhanVat nhanVat, NhanVatDTO dto)
    {
        nhanVat.HoTen = ChuoiBatBuoc(dto.HoTen, "Họ tên", CaseValidator.DoDaiHoTen);
        nhanVat.NgheNghiep = ChuoiTuyChon(dto.NgheNghiep, "Nghề nghiệp", CaseValidator.DoDaiNgheNghiep);
        nhanVat.QuanHeNanNhan = ChuoiTuyChon(dto.QuanHeNanNhan, "Quan hệ với nạn nhân", CaseValidator.DoDaiQuanHeNanNhan);
        nhanVat.TinhCach = ChuoiBatBuoc(dto.TinhCach, "Tính cách", CaseValidator.DoDaiTinhCach);
        nhanVat.CachNoiChuyen = ChuoiBatBuoc(dto.CachNoiChuyen, "Cách nói chuyện", CaseValidator.DoDaiCachNoiChuyen);
        nhanVat.HinhAnh = ChuoiTuyChon(dto.HinhAnh, "Đường dẫn hình ảnh", CaseValidator.DoDaiHinhAnh);
        nhanVat.LaNanNhan = dto.LaNanNhan;

        // Tuổi: null hoặc 0 = không rõ.
        if (dto.Tuoi is int tuoi && tuoi != 0)
        {
            if (tuoi < 1 || tuoi > CaseValidator.TuoiToiDa)
                throw new NghiepVuException($"Tuổi phải từ 1 đến {CaseValidator.TuoiToiDa}.");
            nhanVat.Tuoi = (byte)tuoi;
        }
        else
        {
            nhanVat.Tuoi = null;
        }
    }

    // =====================================================================
    // UC14 – Bí mật
    // =====================================================================

    public async Task<BiMatDTO> ThemBiMatAsync(BiMatDTO dto, CancellationToken ct = default)
    {
        var toi = YeuCauBienKich();
        ArgumentNullException.ThrowIfNull(dto);

        await using var uow = _uowFactory.Tao();
        var (nhanVat, vuAn) = await LayNhanVatSoHuuAsync(uow, dto.MaNhanVat, toi, ct);
        var biMat = new BiMat { MaNhanVat = nhanVat.MaNhanVat };
        await GanBiMatAsync(uow, biMat, dto, vuAn.MaVuAn, ct);
        uow.Them(biMat);
        await LuuNoiDungAsync(uow, vuAn, ct);
        return VuAnNhapMapper.SangBiMatDTO(biMat);
    }

    public async Task CapNhatBiMatAsync(BiMatDTO dto, CancellationToken ct = default)
    {
        var toi = YeuCauBienKich();
        ArgumentNullException.ThrowIfNull(dto);

        await using var uow = _uowFactory.Tao();
        var biMat = await uow.VuAn.LayBiMatAsync(dto.MaBiMat, ct) ?? throw new KhongTimThayException("Không tìm thấy bí mật.");
        var (_, vuAn) = await LayNhanVatSoHuuAsync(uow, biMat.MaNhanVat, toi, ct);
        await GanBiMatAsync(uow, biMat, dto, vuAn.MaVuAn, ct);
        await LuuNoiDungAsync(uow, vuAn, ct);
    }

    public async Task XoaBiMatAsync(int maBiMat, CancellationToken ct = default)
    {
        var toi = YeuCauBienKich();
        await using var uow = _uowFactory.Tao();
        var biMat = await uow.VuAn.LayBiMatAsync(maBiMat, ct) ?? throw new KhongTimThayException("Không tìm thấy bí mật.");
        var (_, vuAn) = await LayNhanVatSoHuuAsync(uow, biMat.MaNhanVat, toi, ct);
        uow.Xoa(biMat);
        await LuuNoiDungAsync(uow, vuAn, ct);
    }

    private static async Task GanBiMatAsync(IUnitOfWork uow, BiMat biMat, BiMatDTO dto, int maVuAn, CancellationToken ct)
    {
        biMat.NoiDung = ChuoiBatBuoc(dto.NoiDung, "Nội dung bí mật", null);
        if (dto.MucDo < 1 || dto.MucDo > 3)
            throw new NghiepVuException("Mức độ bí mật phải từ 1 đến 3.");
        biMat.MucDo = (byte)dto.MucDo;
        await LayManhMoiCungVuAnAsync(uow, dto.MaManhMoiMoKhoa, maVuAn, "Manh mối mở khóa", ct);
        biMat.MaManhMoiMoKhoa = dto.MaManhMoiMoKhoa;
    }

    // =====================================================================
    // UC14 – Ký ức
    // =====================================================================

    public async Task<KyUcDTO> ThemKyUcAsync(KyUcDTO dto, CancellationToken ct = default)
    {
        var toi = YeuCauBienKich();
        ArgumentNullException.ThrowIfNull(dto);

        await using var uow = _uowFactory.Tao();
        var (nhanVat, vuAn) = await LayNhanVatSoHuuAsync(uow, dto.MaNhanVat, toi, ct);
        var kyUc = new KyUc { MaNhanVat = nhanVat.MaNhanVat };
        await GanKyUcAsync(uow, kyUc, dto, vuAn.MaVuAn, ct);
        uow.Them(kyUc);
        await LuuNoiDungAsync(uow, vuAn, ct);
        return VuAnNhapMapper.SangKyUcDTO(kyUc);
    }

    public async Task CapNhatKyUcAsync(KyUcDTO dto, CancellationToken ct = default)
    {
        var toi = YeuCauBienKich();
        ArgumentNullException.ThrowIfNull(dto);

        await using var uow = _uowFactory.Tao();
        var kyUc = await uow.VuAn.LayKyUcAsync(dto.MaKyUc, ct) ?? throw new KhongTimThayException("Không tìm thấy ký ức.");
        var (_, vuAn) = await LayNhanVatSoHuuAsync(uow, kyUc.MaNhanVat, toi, ct);
        await GanKyUcAsync(uow, kyUc, dto, vuAn.MaVuAn, ct);
        await LuuNoiDungAsync(uow, vuAn, ct);
    }

    public async Task XoaKyUcAsync(int maKyUc, CancellationToken ct = default)
    {
        var toi = YeuCauBienKich();
        await using var uow = _uowFactory.Tao();
        var kyUc = await uow.VuAn.LayKyUcAsync(maKyUc, ct) ?? throw new KhongTimThayException("Không tìm thấy ký ức.");
        var (_, vuAn) = await LayNhanVatSoHuuAsync(uow, kyUc.MaNhanVat, toi, ct);
        uow.Xoa(kyUc);
        await LuuNoiDungAsync(uow, vuAn, ct);
    }

    private static async Task GanKyUcAsync(IUnitOfWork uow, KyUc kyUc, KyUcDTO dto, int maVuAn, CancellationToken ct)
    {
        kyUc.ChuDe = ChuoiBatBuoc(dto.ChuDe, "Chủ đề ký ức", CaseValidator.DoDaiChuDeKyUc);
        kyUc.NoiDung = ChuoiBatBuoc(dto.NoiDung, "Nội dung ký ức", null);
        kyUc.LaSuThat = dto.LaSuThat;
        await LayManhMoiCungVuAnAsync(uow, dto.MaManhMoiDieuKien, maVuAn, "Manh mối điều kiện", ct);
        kyUc.MaManhMoiDieuKien = dto.MaManhMoiDieuKien;
    }

    // =====================================================================
    // UC15 – Địa điểm
    // =====================================================================

    public async Task<DiaDiemDTO> ThemDiaDiemAsync(DiaDiemDTO dto, CancellationToken ct = default)
    {
        var toi = YeuCauBienKich();
        ArgumentNullException.ThrowIfNull(dto);

        await using var uow = _uowFactory.Tao();
        var vuAn = await LayVuAnSoHuuAsync(uow, dto.MaVuAn, toi, ct);
        var diaDiem = new DiaDiem { MaVuAn = vuAn.MaVuAn };
        GanDiaDiem(diaDiem, dto);
        uow.Them(diaDiem);
        await LuuNoiDungAsync(uow, vuAn, ct);
        return VuAnNhapMapper.SangDiaDiemDTO(diaDiem);
    }

    public async Task CapNhatDiaDiemAsync(DiaDiemDTO dto, CancellationToken ct = default)
    {
        var toi = YeuCauBienKich();
        ArgumentNullException.ThrowIfNull(dto);

        await using var uow = _uowFactory.Tao();
        var diaDiem = await uow.VuAn.LayDiaDiemAsync(dto.MaDiaDiem, ct) ?? throw new KhongTimThayException("Không tìm thấy địa điểm.");
        var vuAn = await LayVuAnSoHuuAsync(uow, diaDiem.MaVuAn, toi, ct);
        GanDiaDiem(diaDiem, dto);
        await LuuNoiDungAsync(uow, vuAn, ct);
    }

    /// <summary>Từ chối nếu còn manh mối ở địa điểm hoặc sự kiện trong dòng thời gian diễn ra tại đây.</summary>
    public async Task XoaDiaDiemAsync(int maDiaDiem, CancellationToken ct = default)
    {
        var toi = YeuCauBienKich();
        await using var uow = _uowFactory.Tao();
        var diaDiem = await uow.VuAn.LayDiaDiemAsync(maDiaDiem, ct) ?? throw new KhongTimThayException("Không tìm thấy địa điểm.");
        var vuAn = await LayVuAnSoHuuAsync(uow, diaDiem.MaVuAn, toi, ct);

        var manhMois = await uow.VuAn.LayManhMoiTheoDiaDiemAsync(maDiaDiem, ct);
        if (manhMois.Count > 0)
            throw new NghiepVuException($"Không thể xóa \"{diaDiem.TenDiaDiem}\" vì còn các manh mối được tìm thấy ở đây: " +
                                        $"{string.Join(", ", manhMois.Select(m => m.TenManhMoi))}.");

        var soSuKien = (await uow.VuAn.LayDongThoiGianAsync(diaDiem.MaVuAn, null, ct)).Count(s => s.MaDiaDiem == maDiaDiem);
        if (soSuKien > 0)
            throw new NghiepVuException($"Không thể xóa \"{diaDiem.TenDiaDiem}\" vì có {soSuKien} sự kiện trong dòng thời gian " +
                                        "diễn ra tại đây. Hãy sửa hoặc xóa các sự kiện đó trước.");

        uow.Xoa(diaDiem);
        await LuuNoiDungAsync(uow, vuAn, ct);
    }

    private static void GanDiaDiem(DiaDiem diaDiem, DiaDiemDTO dto)
    {
        diaDiem.TenDiaDiem = ChuoiBatBuoc(dto.TenDiaDiem, "Tên địa điểm", CaseValidator.DoDaiTenDiaDiem);
        diaDiem.MoTa = ChuoiTuyChon(dto.MoTa, "Mô tả địa điểm", null);
        diaDiem.HinhAnh = ChuoiTuyChon(dto.HinhAnh, "Đường dẫn hình ảnh", CaseValidator.DoDaiHinhAnh);
    }

    // =====================================================================
    // UC15 – Manh mối
    // =====================================================================

    public async Task<ManhMoiDTO> ThemManhMoiAsync(ManhMoiDTO dto, CancellationToken ct = default)
    {
        var toi = YeuCauBienKich();
        ArgumentNullException.ThrowIfNull(dto);

        await using var uow = _uowFactory.Tao();
        var vuAn = await LayVuAnSoHuuAsync(uow, dto.MaVuAn, toi, ct);
        var manhMoi = new ManhMoi { MaVuAn = vuAn.MaVuAn };
        var (diaDiem, nguon) = await GanManhMoiAsync(uow, manhMoi, dto, ct);
        uow.Them(manhMoi);
        await LuuNoiDungAsync(uow, vuAn, ct);
        return VuAnNhapMapper.SangManhMoiDTO(manhMoi, diaDiem?.TenDiaDiem, nguon?.HoTen);
    }

    public async Task CapNhatManhMoiAsync(ManhMoiDTO dto, CancellationToken ct = default)
    {
        var toi = YeuCauBienKich();
        ArgumentNullException.ThrowIfNull(dto);

        await using var uow = _uowFactory.Tao();
        var manhMoi = await uow.VuAn.LayManhMoiAsync(dto.MaManhMoi, ct) ?? throw new KhongTimThayException("Không tìm thấy manh mối.");
        var vuAn = await LayVuAnSoHuuAsync(uow, manhMoi.MaVuAn, toi, ct);
        await GanManhMoiAsync(uow, manhMoi, dto, ct);
        await LuuNoiDungAsync(uow, vuAn, ct);
    }

    /// <summary>
    /// Từ chối nếu manh mối đang mở khóa bí mật/ký ức, hoặc người chơi khác tác giả đã thu thập hay đính kèm tin nhắn.
    /// Lượt chơi thử của chính tác giả không giữ chân manh mối: manh mối được gỡ khỏi các lượt đó.
    /// </summary>
    public async Task XoaManhMoiAsync(int maManhMoi, CancellationToken ct = default)
    {
        var toi = YeuCauBienKich();
        await using var uow = _uowFactory.Tao();
        var manhMoi = await uow.VuAn.LayManhMoiAsync(maManhMoi, ct) ?? throw new KhongTimThayException("Không tìm thấy manh mối.");
        var vuAn = await LayVuAnSoHuuAsync(uow, manhMoi.MaVuAn, toi, ct);

        // Cùng một giao dịch: bị từ chối thì phần gỡ khỏi lượt chơi thử được hoàn tác.
        await using var giaoDich = await uow.BatDauGiaoDichAsync(ct);
        await uow.VuAn.GoManhMoiKhoiLuotChoiAsync(maManhMoi, vuAn.MaNguoiTao, ct);
        if (await uow.VuAn.ManhMoiDangDuocDungAsync(maManhMoi, ct))
            throw new NghiepVuException($"Không thể xóa manh mối \"{manhMoi.TenManhMoi}\" vì đang được dùng để mở khóa bí mật/ký ức " +
                                        "hoặc người chơi đã thu thập. Hãy gỡ liên kết ở bí mật/ký ức trước " +
                                        "(nếu vụ án đã có người chơi thì không thể xóa).");

        uow.Xoa(manhMoi);
        await LuuNoiDungAsync(uow, vuAn, ct);
        await giaoDich.XacNhanAsync(ct);
    }

    /// <summary>Gán dữ liệu manh mối; trả về địa điểm và nhân vật nguồn (để lấy tên).</summary>
    private static async Task<(DiaDiem? DiaDiem, NhanVat? Nguon)> GanManhMoiAsync(
        IUnitOfWork uow, ManhMoi manhMoi, ManhMoiDTO dto, CancellationToken ct)
    {
        manhMoi.TenManhMoi = ChuoiBatBuoc(dto.TenManhMoi, "Tên manh mối", CaseValidator.DoDaiTenManhMoi);
        manhMoi.MoTa = ChuoiBatBuoc(dto.MoTa, "Mô tả manh mối", null);
        var loai = (dto.Loai ?? "").Trim();
        if (!LoaiManhMoi.TatCa.Contains(loai))
            throw new NghiepVuException("Loại manh mối phải là Vật chứng (VatChung), Lời khai (LoiKhai) hoặc Tài liệu (TaiLieu).");
        manhMoi.Loai = loai;

        // Ràng buộc CK_ManhMoi_Nguon: phải có địa điểm tìm thấy hoặc nhân vật cung cấp.
        if (dto.MaDiaDiem is null && dto.MaNhanVatNguon is null)
            throw new NghiepVuException("Manh mối phải có nguồn: địa điểm tìm thấy hoặc nhân vật cung cấp (lời khai).");
        var diaDiem = await LayDiaDiemCungVuAnAsync(uow, dto.MaDiaDiem, manhMoi.MaVuAn, ct);
        var nguon = await LayNhanVatCungVuAnAsync(uow, dto.MaNhanVatNguon, manhMoi.MaVuAn, "Nhân vật nguồn", ct);
        if (diaDiem is null && nguon is { LaNanNhan: true })
            throw new NghiepVuException($"{nguon.HoTen} là nạn nhân nên không thể khai manh mối. Hãy chọn địa điểm " +
                                        "tìm thấy hoặc nhân vật khác.");
        manhMoi.MaDiaDiem = dto.MaDiaDiem;
        manhMoi.MaNhanVatNguon = dto.MaNhanVatNguon;
        manhMoi.LaBatBuoc = dto.LaBatBuoc;
        return (diaDiem, nguon);
    }

    // =====================================================================
    // UC15 – Dòng thời gian
    // =====================================================================

    public async Task<SuKienDTO> ThemSuKienAsync(SuKienDTO dto, CancellationToken ct = default)
    {
        var toi = YeuCauBienKich();
        ArgumentNullException.ThrowIfNull(dto);

        await using var uow = _uowFactory.Tao();
        var vuAn = await LayVuAnSoHuuAsync(uow, dto.MaVuAn, toi, ct);
        var suKien = new DongThoiGian { MaVuAn = vuAn.MaVuAn };
        var (nhanVat, diaDiem) = await GanSuKienAsync(uow, suKien, dto, ct);
        uow.Them(suKien);
        await LuuNoiDungAsync(uow, vuAn, ct);
        return VuAnNhapMapper.SangSuKienDTO(suKien, nhanVat?.HoTen, diaDiem?.TenDiaDiem);
    }

    public async Task CapNhatSuKienAsync(SuKienDTO dto, CancellationToken ct = default)
    {
        var toi = YeuCauBienKich();
        ArgumentNullException.ThrowIfNull(dto);

        await using var uow = _uowFactory.Tao();
        var suKien = await uow.VuAn.LaySuKienAsync(dto.MaSuKien, ct) ?? throw new KhongTimThayException("Không tìm thấy sự kiện.");
        var vuAn = await LayVuAnSoHuuAsync(uow, suKien.MaVuAn, toi, ct);
        await GanSuKienAsync(uow, suKien, dto, ct);
        await LuuNoiDungAsync(uow, vuAn, ct);
    }

    public async Task XoaSuKienAsync(int maSuKien, CancellationToken ct = default)
    {
        var toi = YeuCauBienKich();
        await using var uow = _uowFactory.Tao();
        var suKien = await uow.VuAn.LaySuKienAsync(maSuKien, ct) ?? throw new KhongTimThayException("Không tìm thấy sự kiện.");
        var vuAn = await LayVuAnSoHuuAsync(uow, suKien.MaVuAn, toi, ct);
        uow.Xoa(suKien);
        await LuuNoiDungAsync(uow, vuAn, ct);
    }

    private static async Task<(NhanVat? NhanVat, DiaDiem? DiaDiem)> GanSuKienAsync(
        IUnitOfWork uow, DongThoiGian suKien, SuKienDTO dto, CancellationToken ct)
    {
        suKien.MoTa = ChuoiBatBuoc(dto.MoTa, "Mô tả sự kiện", CaseValidator.DoDaiMoTaSuKien);
        // Cột TIME(0): bỏ phần giây lẻ.
        suKien.ThoiDiem = new TimeOnly(dto.ThoiDiem.Hour, dto.ThoiDiem.Minute, dto.ThoiDiem.Second);
        suKien.LaSuThat = dto.LaSuThat;
        var nhanVat = await LayNhanVatCungVuAnAsync(uow, dto.MaNhanVat, suKien.MaVuAn, "Nhân vật của sự kiện", ct);
        var diaDiem = await LayDiaDiemCungVuAnAsync(uow, dto.MaDiaDiem, suKien.MaVuAn, ct);
        suKien.MaNhanVat = dto.MaNhanVat;
        suKien.MaDiaDiem = dto.MaDiaDiem;
        return (nhanVat, diaDiem);
    }

    // =====================================================================
    // Kiểm tra quyền sở hữu và tham chiếu cùng vụ án
    // =====================================================================

    /// <summary>Lấy nhân vật và vụ án chứa nó; kiểm tra tôi là người tạo vụ án.</summary>
    private static async Task<(NhanVat NhanVat, VuAn VuAn)> LayNhanVatSoHuuAsync(
        IUnitOfWork uow, int maNhanVat, TaiKhoanDTO toi, CancellationToken ct)
    {
        var nhanVat = await uow.VuAn.LayNhanVatAsync(maNhanVat, ct) ?? throw new KhongTimThayException("Không tìm thấy nhân vật.");
        var vuAn = await LayVuAnSoHuuAsync(uow, nhanVat.MaVuAn, toi, ct);
        return (nhanVat, vuAn);
    }

    private static async Task LayManhMoiCungVuAnAsync(IUnitOfWork uow, int? maManhMoi, int maVuAn, string tenTruong, CancellationToken ct)
    {
        if (maManhMoi is not int ma) return;
        var manhMoi = await uow.VuAn.LayManhMoiAsync(ma, ct);
        if (manhMoi is null || manhMoi.MaVuAn != maVuAn)
            throw new NghiepVuException($"{tenTruong} phải là một manh mối của cùng vụ án.");
    }

    private static async Task<DiaDiem?> LayDiaDiemCungVuAnAsync(IUnitOfWork uow, int? maDiaDiem, int maVuAn, CancellationToken ct)
    {
        if (maDiaDiem is not int ma) return null;
        var diaDiem = await uow.VuAn.LayDiaDiemAsync(ma, ct);
        if (diaDiem is null || diaDiem.MaVuAn != maVuAn)
            throw new NghiepVuException("Địa điểm phải thuộc cùng vụ án.");
        return diaDiem;
    }

    private static async Task<NhanVat?> LayNhanVatCungVuAnAsync(IUnitOfWork uow, int? maNhanVat, int maVuAn, string tenTruong, CancellationToken ct)
    {
        if (maNhanVat is not int ma) return null;
        var nhanVat = await uow.VuAn.LayNhanVatAsync(ma, ct);
        if (nhanVat is null || nhanVat.MaVuAn != maVuAn)
            throw new NghiepVuException($"{tenTruong} phải là một nhân vật của cùng vụ án.");
        return nhanVat;
    }
}
