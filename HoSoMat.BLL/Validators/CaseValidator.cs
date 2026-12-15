using System.Globalization;
using System.Text.RegularExpressions;
using HoSoMat.DTO;

namespace HoSoMat.BLL.Validators;

/// <summary>
/// Kiểm tra tính nhất quán của một vụ án (báo cáo mục 3.5.5). Hàm thuần: không truy cập CSDL, không trạng thái
/// nên dùng được dạng singleton. Áp dụng cho cả bản nháp do AI sinh lẫn vụ án biên kịch tự soạn
/// (vụ án trong CSDL được chuyển sang <see cref="VuAnNhapDTO"/> bằng <see cref="VuAnNhapMapper"/>).
/// Các luật:
/// (1) đúng một hung thủ, đúng một nạn nhân, hung thủ không phải nạn nhân;
/// (2) ít nhất 2 manh mối bắt buộc, mọi manh mối có nguồn lấy được (địa điểm, hoặc nhân vật không phải nạn nhân);
/// (3) mỗi bí mật mức 3 có manh mối mở khóa tồn tại trong vụ án;
/// (4) trong dòng thời gian thật, một nhân vật không ở hai địa điểm khác nhau tại cùng thời điểm;
/// (5) hung thủ có ít nhất một lời khai giả nhắc tới thời gian;
/// (6) độ dài các trường văn bản trong giới hạn CSDL.
/// Ngoài ra: ma_tam tồn tại và không trùng, loại manh mối hợp lệ, thời điểm "HH:mm", độ khó 1–5, mức độ 1–3.
/// </summary>
public class CaseValidator
{
    // ----- Giới hạn độ dài theo database/schema.sql (dùng chung với CaseService) -----
    public const int DoDaiTenVuAn = 150;
    public const int DoDaiTomTat = 500;
    public const int DoDaiDongCo = 500;
    public const int DoDaiTenDiaDiem = 100;
    public const int DoDaiHinhAnh = 255;
    public const int DoDaiHoTen = 100;
    public const int DoDaiNgheNghiep = 100;
    public const int DoDaiQuanHeNanNhan = 200;
    public const int DoDaiTinhCach = 500;
    public const int DoDaiCachNoiChuyen = 500;
    public const int DoDaiTenManhMoi = 150;
    public const int DoDaiChuDeKyUc = 100;
    public const int DoDaiMoTaSuKien = 500;
    public const int TuoiToiDa = 150;

    public const int SoNghiPhamToiThieu = 3;
    public const int SoNghiPhamToiDa = 5;
    public const int SoManhMoiBatBuocToiThieu = 2;

    /// <summary>Định dạng thời điểm chấp nhận trong JSON ("21:15"; cho phép "9:05").</summary>
    private static readonly string[] DinhDangThoiDiem = { "HH:mm", "H:mm" };

    // Luật 5: lời khai nhắc tới giờ giấc, vd "21h", "21h15", "9 giờ", "21:15".
    private static readonly Regex MauGio = new(@"\d{1,2}\s*(h|giờ|:)\s*\d{0,2}",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly string[] TuChiThoiGian = { "tối", "đêm", "sáng", "chiều", "trưa", "lúc" };

    /// <summary>Kiểm tra toàn bộ vụ án. HopLe = không có lỗi (cảnh báo không chặn việc duyệt/xuất bản).</summary>
    public KetQuaKiemTraDTO KiemTra(VuAnNhapDTO? vuAn)
    {
        var kq = new KetQuaKiemTraDTO();
        if (vuAn is null)
        {
            kq.Loi.Add("Không có nội dung vụ án để kiểm tra.");
            kq.HopLe = false;
            return kq;
        }

        var nhanVats = vuAn.NhanVat ?? new List<NhanVatNhapDTO>();
        var diaDiems = vuAn.DiaDiem ?? new List<DiaDiemNhapDTO>();
        var manhMois = vuAn.ManhMoi ?? new List<ManhMoiNhapDTO>();
        var suKiens = vuAn.DongThoiGian ?? new List<SuKienNhapDTO>();

        KiemTraThongTinChung(vuAn, kq);

        // Tập ma_tam hợp lệ của từng loại (dùng để kiểm tra tham chiếu)
        var maNhanVat = KiemTraMaTam(nhanVats.Select(n => n?.MaTam), "nhân vật", kq);
        var maDiaDiem = KiemTraMaTam(diaDiems.Select(d => d?.MaTam), "địa điểm", kq);
        var maManhMoi = KiemTraMaTam(manhMois.Select(m => m?.MaTam), "manh mối", kq);

        KiemTraDiaDiem(diaDiems, kq);
        KiemTraNhanVat(nhanVats, maManhMoi, kq);
        var maNanNhan = nhanVats.Where(n => n is not null && n.LaNanNhan).Select(n => (n.MaTam ?? "").Trim())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        KiemTraManhMoi(manhMois, maDiaDiem, maNhanVat, maNanNhan, kq);
        KiemTraDongThoiGian(suKiens, maDiaDiem, maNhanVat, nhanVats, diaDiems, kq);
        KiemTraHungThuVaNanNhan(nhanVats, kq);

        kq.HopLe = kq.Loi.Count == 0;
        return kq;
    }

    // =====================================================================
    // Thông tin chung + luật 6 (độ dài)
    // =====================================================================

    private static void KiemTraThongTinChung(VuAnNhapDTO vuAn, KetQuaKiemTraDTO kq)
    {
        KiemTraChuoi(vuAn.TenVuAn, "Tên vụ án", DoDaiTenVuAn, batBuoc: true, kq);
        KiemTraChuoi(vuAn.TomTat, "Tóm tắt vụ án", DoDaiTomTat, batBuoc: true, kq);
        KiemTraChuoi(vuAn.BoiCanh, "Bối cảnh vụ án", null, batBuoc: true, kq);
        KiemTraChuoi(vuAn.DongCo, "Động cơ", DoDaiDongCo, batBuoc: false, kq);
        if (string.IsNullOrWhiteSpace(vuAn.DongCo))
            kq.CanhBao.Add("Vụ án chưa ghi động cơ gây án.");

        if (vuAn.DoKho < 1 || vuAn.DoKho > 5)
            kq.Loi.Add($"Độ khó phải từ 1 đến 5 (hiện là {vuAn.DoKho}).");
    }

    /// <summary>ma_tam không rỗng và không trùng trong cùng loại. Trả về tập ma_tam (đã chuẩn hóa).</summary>
    private static HashSet<string> KiemTraMaTam(IEnumerable<string?> cacMa, string tenLoai, KetQuaKiemTraDTO kq)
    {
        var tap = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var thuTu = 0;
        foreach (var ma in cacMa)
        {
            thuTu++;
            var maChuan = (ma ?? "").Trim();
            if (maChuan.Length == 0)
                kq.Loi.Add($"Thiếu ma_tam của {tenLoai} thứ {thuTu}.");
            else if (!tap.Add(maChuan))
                kq.Loi.Add($"Mã tạm \"{maChuan}\" bị trùng giữa các {tenLoai}.");
        }
        return tap;
    }

    private static void KiemTraDiaDiem(List<DiaDiemNhapDTO> diaDiems, KetQuaKiemTraDTO kq)
    {
        if (diaDiems.Count == 0)
            kq.CanhBao.Add("Vụ án chưa có địa điểm nào để người chơi khám phá.");

        for (var i = 0; i < diaDiems.Count; i++)
        {
            var dd = diaDiems[i];
            if (dd is null) { kq.Loi.Add($"Địa điểm thứ {i + 1} trống."); continue; }
            var nhan = $"Địa điểm {NhanDoiTuong(dd.MaTam, dd.TenDiaDiem, i)}";
            KiemTraChuoi(dd.TenDiaDiem, $"{nhan}: tên địa điểm", DoDaiTenDiaDiem, batBuoc: true, kq);
        }
    }

    private static void KiemTraNhanVat(List<NhanVatNhapDTO> nhanVats, HashSet<string> maManhMoi, KetQuaKiemTraDTO kq)
    {
        for (var i = 0; i < nhanVats.Count; i++)
        {
            var nv = nhanVats[i];
            if (nv is null) { kq.Loi.Add($"Nhân vật thứ {i + 1} trống."); continue; }
            var nhan = $"Nhân vật {NhanDoiTuong(nv.MaTam, nv.HoTen, i)}";

            KiemTraChuoi(nv.HoTen, $"{nhan}: họ tên", DoDaiHoTen, batBuoc: true, kq);
            KiemTraChuoi(nv.NgheNghiep, $"{nhan}: nghề nghiệp", DoDaiNgheNghiep, batBuoc: false, kq);
            KiemTraChuoi(nv.QuanHeNanNhan, $"{nhan}: quan hệ với nạn nhân", DoDaiQuanHeNanNhan, batBuoc: false, kq);
            KiemTraChuoi(nv.TinhCach, $"{nhan}: tính cách", DoDaiTinhCach, batBuoc: true, kq);
            KiemTraChuoi(nv.CachNoiChuyen, $"{nhan}: cách nói chuyện", DoDaiCachNoiChuyen, batBuoc: true, kq);
            if (nv.Tuoi < 0 || nv.Tuoi > TuoiToiDa)
                kq.Loi.Add($"{nhan}: tuổi phải từ 1 đến {TuoiToiDa} (0 = không rõ), hiện là {nv.Tuoi}.");

            // Bí mật: mức độ 1–3; luật 3 – bí mật mức 3 phải có manh mối mở khóa tồn tại.
            var biMats = nv.BiMat ?? new List<BiMatNhapDTO>();
            for (var j = 0; j < biMats.Count; j++)
            {
                var bm = biMats[j];
                var nhanBm = $"{nhan}, bí mật thứ {j + 1}";
                if (bm is null) { kq.Loi.Add($"{nhanBm} trống."); continue; }

                KiemTraChuoi(bm.NoiDung, $"{nhanBm}: nội dung", null, batBuoc: true, kq);
                if (bm.MucDo < 1 || bm.MucDo > 3)
                    kq.Loi.Add($"{nhanBm}: mức độ phải từ 1 đến 3 (hiện là {bm.MucDo}).");

                var maMoKhoa = (bm.ManhMoiMoKhoa ?? "").Trim();
                if (maMoKhoa.Length > 0 && !maManhMoi.Contains(maMoKhoa))
                    kq.Loi.Add($"{nhanBm}: manh mối mở khóa \"{maMoKhoa}\" không tồn tại.");
                else if (bm.MucDo == 3 && maMoKhoa.Length == 0)
                    kq.Loi.Add($"{nhanBm}: bí mật mức 3 bắt buộc phải có manh mối mở khóa.");
            }

            var kyUcs = nv.KyUc ?? new List<KyUcNhapDTO>();
            for (var j = 0; j < kyUcs.Count; j++)
            {
                var ku = kyUcs[j];
                var nhanKu = $"{nhan}, ký ức thứ {j + 1}";
                if (ku is null) { kq.Loi.Add($"{nhanKu} trống."); continue; }

                KiemTraChuoi(ku.ChuDe, $"{nhanKu}: chủ đề", DoDaiChuDeKyUc, batBuoc: true, kq);
                KiemTraChuoi(ku.NoiDung, $"{nhanKu}: nội dung", null, batBuoc: true, kq);
                var maDieuKien = (ku.ManhMoiDieuKien ?? "").Trim();
                if (maDieuKien.Length > 0 && !maManhMoi.Contains(maDieuKien))
                    kq.Loi.Add($"{nhanKu}: manh mối điều kiện \"{maDieuKien}\" không tồn tại.");
            }
        }
    }

    // =====================================================================
    // Luật 2 – manh mối
    // =====================================================================

    private static void KiemTraManhMoi(List<ManhMoiNhapDTO> manhMois, HashSet<string> maDiaDiem,
        HashSet<string> maNhanVat, HashSet<string> maNanNhan, KetQuaKiemTraDTO kq)
    {
        var soBatBuoc = 0;
        for (var i = 0; i < manhMois.Count; i++)
        {
            var mm = manhMois[i];
            if (mm is null) { kq.Loi.Add($"Manh mối thứ {i + 1} trống."); continue; }
            var nhan = $"Manh mối {NhanDoiTuong(mm.MaTam, mm.TenManhMoi, i)}";
            if (mm.LaBatBuoc) soBatBuoc++;

            KiemTraChuoi(mm.TenManhMoi, $"{nhan}: tên manh mối", DoDaiTenManhMoi, batBuoc: true, kq);
            KiemTraChuoi(mm.MoTa, $"{nhan}: mô tả", null, batBuoc: true, kq);

            var loai = (mm.Loai ?? "").Trim();
            if (!LoaiManhMoi.TatCa.Contains(loai))
                kq.Loi.Add($"{nhan}: loại \"{loai}\" không hợp lệ (chỉ nhận {string.Join(", ", LoaiManhMoi.TatCa)}).");

            var dd = (mm.DiaDiem ?? "").Trim();
            var nguon = (mm.NhanVatNguon ?? "").Trim();
            if (dd.Length == 0 && nguon.Length == 0)
                kq.Loi.Add($"{nhan}: chưa có nguồn (phải có địa điểm tìm thấy hoặc nhân vật cung cấp).");
            if (dd.Length > 0 && !maDiaDiem.Contains(dd))
                kq.Loi.Add($"{nhan}: địa điểm \"{dd}\" không tồn tại.");
            if (nguon.Length > 0 && !maNhanVat.Contains(nguon))
                kq.Loi.Add($"{nhan}: nhân vật nguồn \"{nguon}\" không tồn tại.");
            else if (dd.Length == 0 && nguon.Length > 0 && maNanNhan.Contains(nguon))
                kq.Loi.Add($"{nhan}: nhân vật nguồn là nạn nhân (không thể thẩm vấn) và không có địa điểm tìm thấy " +
                           "nên người chơi không bao giờ lấy được.");

            if (loai == LoaiManhMoi.LoiKhai && nguon.Length == 0)
                kq.CanhBao.Add($"{nhan}: manh mối lời khai nên có nhân vật cung cấp.");
        }

        if (soBatBuoc < SoManhMoiBatBuocToiThieu)
            kq.Loi.Add($"Cần ít nhất {SoManhMoiBatBuocToiThieu} manh mối bắt buộc (hiện có {soBatBuoc}).");
    }

    // =====================================================================
    // Luật 4 – dòng thời gian
    // =====================================================================

    private static void KiemTraDongThoiGian(List<SuKienNhapDTO> suKiens, HashSet<string> maDiaDiem,
        HashSet<string> maNhanVat, List<NhanVatNhapDTO> nhanVats, List<DiaDiemNhapDTO> diaDiems, KetQuaKiemTraDTO kq)
    {
        if (!suKiens.Any(s => s is not null && s.LaSuThat))
            kq.CanhBao.Add("Vụ án chưa có sự kiện nào trong dòng thời gian thật.");

        // (nhân vật, thời điểm) -> các địa điểm trong dòng thời gian thật
        var viTri = new Dictionary<(string NhanVat, TimeOnly ThoiDiem), HashSet<string>>();

        for (var i = 0; i < suKiens.Count; i++)
        {
            var sk = suKiens[i];
            var nhan = $"Sự kiện thứ {i + 1}";
            if (sk is null) { kq.Loi.Add($"{nhan} trống."); continue; }

            KiemTraChuoi(sk.MoTa, $"{nhan}: mô tả", DoDaiMoTaSuKien, batBuoc: true, kq);

            var hopLeThoiGian = ThuDocThoiDiem(sk.ThoiDiem, out var thoiDiem);
            if (!hopLeThoiGian)
                kq.Loi.Add($"{nhan}: thời điểm \"{sk.ThoiDiem}\" không đúng định dạng HH:mm (vd 21:15).");

            var nv = (sk.NhanVat ?? "").Trim();
            var dd = (sk.DiaDiem ?? "").Trim();
            var nvHopLe = nv.Length > 0 && maNhanVat.Contains(nv);
            var ddHopLe = dd.Length > 0 && maDiaDiem.Contains(dd);
            if (nv.Length > 0 && !nvHopLe)
                kq.Loi.Add($"{nhan}: nhân vật \"{nv}\" không tồn tại.");
            if (dd.Length > 0 && !ddHopLe)
                kq.Loi.Add($"{nhan}: địa điểm \"{dd}\" không tồn tại.");

            if (sk.LaSuThat && hopLeThoiGian && nvHopLe && ddHopLe)
            {
                var khoa = (nv.ToUpperInvariant(), thoiDiem);
                if (!viTri.TryGetValue(khoa, out var tap))
                    viTri[khoa] = tap = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                tap.Add(dd);
            }
        }

        foreach (var (khoa, cacDiaDiem) in viTri)
        {
            if (cacDiaDiem.Count < 2) continue;
            var tenNv = nhanVats.FirstOrDefault(n => n is not null &&
                string.Equals((n.MaTam ?? "").Trim(), khoa.NhanVat, StringComparison.OrdinalIgnoreCase))?.HoTen ?? khoa.NhanVat;
            var tenDds = cacDiaDiem.Select(ma => diaDiems.FirstOrDefault(d => d is not null &&
                string.Equals((d.MaTam ?? "").Trim(), ma, StringComparison.OrdinalIgnoreCase))?.TenDiaDiem ?? ma);
            kq.Loi.Add($"Dòng thời gian thật: {tenNv} xuất hiện ở nhiều địa điểm ({string.Join(", ", tenDds)}) " +
                       $"cùng lúc {khoa.ThoiDiem.ToString("HH:mm", CultureInfo.InvariantCulture)}.");
        }
    }

    // =====================================================================
    // Luật 1 và luật 5 – hung thủ, nạn nhân, nghi phạm
    // =====================================================================

    private static void KiemTraHungThuVaNanNhan(List<NhanVatNhapDTO> nhanVats, KetQuaKiemTraDTO kq)
    {
        var cacNv = nhanVats.Where(n => n is not null).ToList();
        var hungThus = cacNv.Where(n => n.LaHungThu).ToList();
        var nanNhans = cacNv.Where(n => n.LaNanNhan).ToList();

        if (hungThus.Count != 1)
            kq.Loi.Add($"Vụ án phải có đúng một hung thủ (hiện có {hungThus.Count}" +
                       (hungThus.Count > 1 ? $": {string.Join(", ", hungThus.Select(h => h.HoTen))}" : "") + ").");
        if (nanNhans.Count != 1)
            kq.Loi.Add($"Vụ án phải có đúng một nạn nhân (hiện có {nanNhans.Count}).");

        foreach (var ht in hungThus.Where(h => h.LaNanNhan))
            kq.Loi.Add($"Hung thủ {ht.HoTen} không được đồng thời là nạn nhân.");

        // Luật 5: hung thủ phải có ít nhất một lời khai giả nhắc tới thời gian (để người chơi bắt mâu thuẫn).
        if (hungThus.Count == 1)
        {
            var ht = hungThus[0];
            var coLoiKhaiGia = (ht.KyUc ?? new List<KyUcNhapDTO>())
                .Any(k => k is not null && !k.LaSuThat && (NhacToiThoiGian(k.NoiDung) || NhacToiThoiGian(k.ChuDe)));
            if (!coLoiKhaiGia)
                kq.Loi.Add($"Hung thủ {ht.HoTen} cần có ít nhất một lời khai giả (ký ức la_su_that = false) " +
                           "nhắc tới thời gian gây án, vd \"lúc 21h\", \"tối qua\".");
        }

        // Số nghi phạm (không tính nạn nhân) lệch khỏi 3–5 chỉ là cảnh báo.
        var soNghiPham = cacNv.Count(n => !n.LaNanNhan);
        if (soNghiPham < SoNghiPhamToiThieu || soNghiPham > SoNghiPhamToiDa)
            kq.CanhBao.Add($"Nên có từ {SoNghiPhamToiThieu} đến {SoNghiPhamToiDa} nghi phạm (hiện có {soNghiPham}).");
    }

    /// <summary>Luật 5: chuỗi có nhắc tới giờ giấc ("21h", "21:15", "9 giờ") hoặc buổi ("tối", "đêm", "lúc"...).</summary>
    public static bool NhacToiThoiGian(string? noiDung)
    {
        if (string.IsNullOrWhiteSpace(noiDung)) return false;
        if (MauGio.IsMatch(noiDung)) return true;
        return TuChiThoiGian.Any(tu => noiDung.Contains(tu, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Đọc thời điểm dạng "HH:mm" (chấp nhận "H:mm").</summary>
    public static bool ThuDocThoiDiem(string? chuoi, out TimeOnly thoiDiem)
        => TimeOnly.TryParseExact((chuoi ?? "").Trim(), DinhDangThoiDiem, CultureInfo.InvariantCulture,
            DateTimeStyles.None, out thoiDiem);

    // =====================================================================
    // Tiện ích
    // =====================================================================

    /// <summary>Kiểm tra bắt buộc + độ dài tối đa (null = không giới hạn, NVARCHAR(MAX)).</summary>
    private static void KiemTraChuoi(string? giaTri, string tenTruong, int? doDaiToiDa, bool batBuoc, KetQuaKiemTraDTO kq)
    {
        var s = (giaTri ?? "").Trim();
        if (batBuoc && s.Length == 0)
            kq.Loi.Add($"{tenTruong} không được để trống.");
        else if (doDaiToiDa is int max && s.Length > max)
            kq.Loi.Add($"{tenTruong} dài {s.Length} ký tự, vượt quá giới hạn {max} ký tự.");
    }

    /// <summary>Nhãn dễ đọc cho thông báo lỗi, vd "NV2 (Trần Minh Quân)".</summary>
    private static string NhanDoiTuong(string? maTam, string? ten, int chiSo)
    {
        var ma = (maTam ?? "").Trim();
        var t = (ten ?? "").Trim();
        if (ma.Length == 0) ma = $"#{chiSo + 1}";
        return t.Length == 0 ? ma : $"{ma} ({t})";
    }
}
