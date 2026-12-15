using System.Globalization;
using HoSoMat.DAL.Entities;
using HoSoMat.DTO;

namespace HoSoMat.BLL.Validators;

/// <summary>
/// Chuyển đổi giữa thực thể <see cref="VuAn"/>, <see cref="VuAnDTO"/> (dữ liệu có khóa thật) và
/// <see cref="VuAnNhapDTO"/> (dạng JSON bản nháp, tham chiếu bằng ma_tam).
/// Quy ước ma_tam khi chuyển từ CSDL: "NV{MaNhanVat}", "DD{MaDiaDiem}", "MM{MaManhMoi}"; chuỗi rỗng = null.
/// Chiều ngược lại (bản nháp → thực thể có khóa thật) cần CSDL sinh khóa nên do DraftService.DuyetAsync thực hiện,
/// dùng các hàm <c>Tao...</c> ở cuối tệp.
/// </summary>
public static class VuAnNhapMapper
{
    public static string MaTamNhanVat(int maNhanVat) => $"NV{maNhanVat}";
    public static string MaTamDiaDiem(int maDiaDiem) => $"DD{maDiaDiem}";
    public static string MaTamManhMoi(int maManhMoi) => $"MM{maManhMoi}";

    // =====================================================================
    // Thực thể → DTO (đầy đủ, dành cho Biên kịch)
    // =====================================================================

    /// <summary>Thực thể vụ án (nên nạp bằng LayDayDuAsync) → VuAnDTO đầy đủ, kèm tên tham chiếu.</summary>
    public static VuAnDTO SangVuAnDTO(VuAn vuAn)
    {
        ArgumentNullException.ThrowIfNull(vuAn);
        var diaDiems = vuAn.DiaDiems.OrderBy(d => d.MaDiaDiem).ToList();
        var nhanVats = vuAn.NhanVats.OrderBy(n => n.MaNhanVat).ToList();
        var tenDiaDiem = diaDiems.ToDictionary(d => d.MaDiaDiem, d => d.TenDiaDiem);
        var tenNhanVat = nhanVats.ToDictionary(n => n.MaNhanVat, n => n.HoTen);

        return new VuAnDTO
        {
            MaVuAn = vuAn.MaVuAn,
            TenVuAn = vuAn.TenVuAn,
            TomTat = vuAn.TomTat,
            BoiCanh = vuAn.BoiCanh,
            DoKho = vuAn.DoKho,
            MaHungThu = vuAn.MaHungThu,
            DongCo = vuAn.DongCo,
            TrangThai = vuAn.TrangThai,
            MaNguoiTao = vuAn.MaNguoiTao,
            TenNguoiTao = vuAn.NguoiTao?.HoTen ?? "",
            NgayTao = vuAn.NgayTao,
            DiaDiems = diaDiems.Select(SangDiaDiemDTO).ToList(),
            NhanVats = nhanVats.Select(SangNhanVatDTO).ToList(),
            ManhMois = vuAn.ManhMois.OrderBy(m => m.MaManhMoi)
                .Select(m => SangManhMoiDTO(m, TraTen(tenDiaDiem, m.MaDiaDiem), TraTen(tenNhanVat, m.MaNhanVatNguon)))
                .ToList(),
            DongThoiGians = vuAn.DongThoiGians.OrderBy(s => s.ThoiDiem).ThenBy(s => s.MaSuKien)
                .Select(s => SangSuKienDTO(s, TraTen(tenNhanVat, s.MaNhanVat), TraTen(tenDiaDiem, s.MaDiaDiem)))
                .ToList(),
        };
    }

    public static DiaDiemDTO SangDiaDiemDTO(DiaDiem d) => new()
    {
        MaDiaDiem = d.MaDiaDiem,
        MaVuAn = d.MaVuAn,
        TenDiaDiem = d.TenDiaDiem,
        MoTa = d.MoTa,
        HinhAnh = d.HinhAnh,
    };

    public static NhanVatDTO SangNhanVatDTO(NhanVat n) => new()
    {
        MaNhanVat = n.MaNhanVat,
        MaVuAn = n.MaVuAn,
        HoTen = n.HoTen,
        Tuoi = n.Tuoi,
        NgheNghiep = n.NgheNghiep,
        QuanHeNanNhan = n.QuanHeNanNhan,
        TinhCach = n.TinhCach,
        CachNoiChuyen = n.CachNoiChuyen,
        LaNanNhan = n.LaNanNhan,
        HinhAnh = n.HinhAnh,
        BiMats = n.BiMats.OrderBy(b => b.MaBiMat).Select(SangBiMatDTO).ToList(),
        KyUcs = n.KyUcs.OrderBy(k => k.MaKyUc).Select(SangKyUcDTO).ToList(),
    };

    public static BiMatDTO SangBiMatDTO(BiMat b) => new()
    {
        MaBiMat = b.MaBiMat,
        MaNhanVat = b.MaNhanVat,
        NoiDung = b.NoiDung,
        MucDo = b.MucDo,
        MaManhMoiMoKhoa = b.MaManhMoiMoKhoa,
    };

    public static KyUcDTO SangKyUcDTO(KyUc k) => new()
    {
        MaKyUc = k.MaKyUc,
        MaNhanVat = k.MaNhanVat,
        ChuDe = k.ChuDe,
        NoiDung = k.NoiDung,
        LaSuThat = k.LaSuThat,
        MaManhMoiDieuKien = k.MaManhMoiDieuKien,
    };

    /// <summary>Tên địa điểm/nhân vật nguồn lấy từ tham số, nếu null thì từ thuộc tính điều hướng (nếu đã nạp).</summary>
    public static ManhMoiDTO SangManhMoiDTO(ManhMoi m, string? tenDiaDiem = null, string? tenNhanVatNguon = null) => new()
    {
        MaManhMoi = m.MaManhMoi,
        MaVuAn = m.MaVuAn,
        TenManhMoi = m.TenManhMoi,
        MoTa = m.MoTa,
        Loai = m.Loai,
        MaDiaDiem = m.MaDiaDiem,
        TenDiaDiem = tenDiaDiem ?? m.DiaDiem?.TenDiaDiem,
        MaNhanVatNguon = m.MaNhanVatNguon,
        TenNhanVatNguon = tenNhanVatNguon ?? m.NhanVatNguon?.HoTen,
        LaBatBuoc = m.LaBatBuoc,
    };

    public static SuKienDTO SangSuKienDTO(DongThoiGian s, string? tenNhanVat = null, string? tenDiaDiem = null) => new()
    {
        MaSuKien = s.MaSuKien,
        MaVuAn = s.MaVuAn,
        ThoiDiem = s.ThoiDiem,
        MoTa = s.MoTa,
        MaNhanVat = s.MaNhanVat,
        TenNhanVat = tenNhanVat ?? s.NhanVat?.HoTen,
        MaDiaDiem = s.MaDiaDiem,
        TenDiaDiem = tenDiaDiem ?? s.DiaDiem?.TenDiaDiem,
        LaSuThat = s.LaSuThat,
    };

    // =====================================================================
    // Thực thể / VuAnDTO → VuAnNhapDTO (để chạy CaseValidator hoặc xuất JSON)
    // =====================================================================

    public static VuAnNhapDTO SangVuAnNhap(VuAn vuAn) => SangVuAnNhap(SangVuAnDTO(vuAn));

    public static VuAnNhapDTO SangVuAnNhap(VuAnDTO vuAn)
    {
        ArgumentNullException.ThrowIfNull(vuAn);
        return new VuAnNhapDTO
        {
            TenVuAn = vuAn.TenVuAn ?? "",
            TomTat = vuAn.TomTat ?? "",
            BoiCanh = vuAn.BoiCanh ?? "",
            DoKho = vuAn.DoKho,
            DongCo = vuAn.DongCo ?? "",
            DiaDiem = vuAn.DiaDiems.Select(d => new DiaDiemNhapDTO
            {
                MaTam = MaTamDiaDiem(d.MaDiaDiem),
                TenDiaDiem = d.TenDiaDiem ?? "",
                MoTa = d.MoTa ?? "",
            }).ToList(),
            NhanVat = vuAn.NhanVats.Select(n => new NhanVatNhapDTO
            {
                MaTam = MaTamNhanVat(n.MaNhanVat),
                HoTen = n.HoTen ?? "",
                Tuoi = n.Tuoi ?? 0,
                NgheNghiep = n.NgheNghiep ?? "",
                QuanHeNanNhan = n.QuanHeNanNhan ?? "",
                TinhCach = n.TinhCach ?? "",
                CachNoiChuyen = n.CachNoiChuyen ?? "",
                LaNanNhan = n.LaNanNhan,
                LaHungThu = vuAn.MaHungThu == n.MaNhanVat,
                BiMat = n.BiMats.Select(b => new BiMatNhapDTO
                {
                    NoiDung = b.NoiDung ?? "",
                    MucDo = b.MucDo,
                    ManhMoiMoKhoa = b.MaManhMoiMoKhoa is int mk ? MaTamManhMoi(mk) : "",
                }).ToList(),
                KyUc = n.KyUcs.Select(k => new KyUcNhapDTO
                {
                    ChuDe = k.ChuDe ?? "",
                    NoiDung = k.NoiDung ?? "",
                    LaSuThat = k.LaSuThat,
                    ManhMoiDieuKien = k.MaManhMoiDieuKien is int dk ? MaTamManhMoi(dk) : "",
                }).ToList(),
            }).ToList(),
            ManhMoi = vuAn.ManhMois.Select(m => new ManhMoiNhapDTO
            {
                MaTam = MaTamManhMoi(m.MaManhMoi),
                TenManhMoi = m.TenManhMoi ?? "",
                MoTa = m.MoTa ?? "",
                Loai = m.Loai ?? "",
                DiaDiem = m.MaDiaDiem is int dd ? MaTamDiaDiem(dd) : "",
                NhanVatNguon = m.MaNhanVatNguon is int nv ? MaTamNhanVat(nv) : "",
                LaBatBuoc = m.LaBatBuoc,
            }).ToList(),
            DongThoiGian = vuAn.DongThoiGians.Select(s => new SuKienNhapDTO
            {
                ThoiDiem = s.ThoiDiem.ToString("HH:mm", CultureInfo.InvariantCulture),
                MoTa = s.MoTa ?? "",
                NhanVat = s.MaNhanVat is int nv ? MaTamNhanVat(nv) : "",
                DiaDiem = s.MaDiaDiem is int dd ? MaTamDiaDiem(dd) : "",
                LaSuThat = s.LaSuThat,
            }).ToList(),
        };
    }

    // =====================================================================
    // VuAnNhapDTO → thực thể (khóa ngoại do DraftService gán sau khi CSDL sinh khóa)
    // =====================================================================

    /// <summary>Chuỗi rỗng/khoảng trắng → null, ngược lại cắt khoảng trắng hai đầu.</summary>
    public static string? RongThanhNull(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    /// <summary>Cắt khoảng trắng; null → "".</summary>
    public static string ChuanHoa(string? s) => (s ?? "").Trim();

    public static VuAn TaoVuAn(VuAnNhapDTO nhap, int maNguoiTao) => new()
    {
        TenVuAn = ChuanHoa(nhap.TenVuAn),
        TomTat = ChuanHoa(nhap.TomTat),
        BoiCanh = ChuanHoa(nhap.BoiCanh),
        DoKho = (byte)Math.Clamp(nhap.DoKho, 1, 5),
        DongCo = RongThanhNull(nhap.DongCo),
        TrangThai = TrangThaiVuAn.Nhap,
        MaNguoiTao = maNguoiTao,
        MaHungThu = null, // gán ở bước cuối vì liên kết vòng VuAn ↔ NhanVat
        NgayTao = DateTime.Now,
    };

    public static DiaDiem TaoDiaDiem(DiaDiemNhapDTO nhap, int maVuAn) => new()
    {
        MaVuAn = maVuAn,
        TenDiaDiem = ChuanHoa(nhap.TenDiaDiem),
        MoTa = RongThanhNull(nhap.MoTa),
    };

    public static NhanVat TaoNhanVat(NhanVatNhapDTO nhap, int maVuAn) => new()
    {
        MaVuAn = maVuAn,
        HoTen = ChuanHoa(nhap.HoTen),
        Tuoi = nhap.Tuoi > 0 && nhap.Tuoi <= byte.MaxValue ? (byte)nhap.Tuoi : null, // 0 = không rõ
        NgheNghiep = RongThanhNull(nhap.NgheNghiep),
        QuanHeNanNhan = RongThanhNull(nhap.QuanHeNanNhan),
        TinhCach = ChuanHoa(nhap.TinhCach),
        CachNoiChuyen = ChuanHoa(nhap.CachNoiChuyen),
        LaNanNhan = nhap.LaNanNhan,
    };

    public static ManhMoi TaoManhMoi(ManhMoiNhapDTO nhap, int maVuAn, int? maDiaDiem, int? maNhanVatNguon) => new()
    {
        MaVuAn = maVuAn,
        TenManhMoi = ChuanHoa(nhap.TenManhMoi),
        MoTa = ChuanHoa(nhap.MoTa),
        Loai = ChuanHoa(nhap.Loai),
        MaDiaDiem = maDiaDiem,
        MaNhanVatNguon = maNhanVatNguon,
        LaBatBuoc = nhap.LaBatBuoc,
    };

    public static BiMat TaoBiMat(BiMatNhapDTO nhap, int maNhanVat, int? maManhMoiMoKhoa) => new()
    {
        MaNhanVat = maNhanVat,
        NoiDung = ChuanHoa(nhap.NoiDung),
        MucDo = (byte)Math.Clamp(nhap.MucDo, 1, 3),
        MaManhMoiMoKhoa = maManhMoiMoKhoa,
    };

    public static KyUc TaoKyUc(KyUcNhapDTO nhap, int maNhanVat, int? maManhMoiDieuKien) => new()
    {
        MaNhanVat = maNhanVat,
        ChuDe = ChuanHoa(nhap.ChuDe),
        NoiDung = ChuanHoa(nhap.NoiDung),
        LaSuThat = nhap.LaSuThat,
        MaManhMoiDieuKien = maManhMoiDieuKien,
    };

    /// <summary>Ném FormatException nếu thời điểm sai định dạng (bản nháp đã qua CaseValidator thì không xảy ra).</summary>
    public static DongThoiGian TaoSuKien(SuKienNhapDTO nhap, int maVuAn, int? maNhanVat, int? maDiaDiem)
    {
        if (!CaseValidator.ThuDocThoiDiem(nhap.ThoiDiem, out var thoiDiem))
            throw new FormatException($"Thời điểm \"{nhap.ThoiDiem}\" không đúng định dạng HH:mm.");
        return new DongThoiGian
        {
            MaVuAn = maVuAn,
            ThoiDiem = thoiDiem,
            MoTa = ChuanHoa(nhap.MoTa),
            MaNhanVat = maNhanVat,
            MaDiaDiem = maDiaDiem,
            LaSuThat = nhap.LaSuThat,
        };
    }

    private static string? TraTen(Dictionary<int, string> bang, int? ma)
        => ma is int m && bang.TryGetValue(m, out var ten) ? ten : null;
}
