using System.Globalization;
using HoSoMat.DTO;

namespace HoSoMat.Web.Components.Pages.BienKich;

/// <summary>
/// Một nút trên cây nội dung vụ án. Khóa ("tt", "g:dd", "nv:3"...) không đổi qua các lần đọc lại vụ án, nên trang
/// chọn lại và mở rộng lại đúng nút sau khi dựng lại cây.
/// </summary>
public sealed class QuanLyVuAnNut(string khoa, string ten, Func<QuanLyVuAnMuc> taoForm, string? ghiChu = null)
{
    public string Khoa => khoa;
    public string Ten => ten;

    /// <summary>Ghi chú nhỏ sau tên ("hung thủ", "mức 3"...); null nếu không có.</summary>
    public string? GhiChu => ghiChu;

    public QuanLyVuAnNut? Cha { get; private set; }
    public List<QuanLyVuAnNut> Con { get; } = [];

    /// <summary>Form mới dựng từ dữ liệu đã đọc (gọi lại để bỏ thay đổi chưa lưu).</summary>
    public QuanLyVuAnMuc TaoForm() => taoForm();

    public IEnumerable<QuanLyVuAnNut> VaConChau() => Con.SelectMany(c => c.VaConChau()).Prepend(this);

    private QuanLyVuAnNut Them(QuanLyVuAnNut con)
    {
        con.Cha = this;
        Con.Add(con);
        return con;
    }

    /// <summary>
    /// Cây của vụ án, theo thứ tự: Thông tin chung, Địa điểm, Nhân vật (mỗi người có nhóm Bí mật và Ký ức), Manh mối,
    /// Dòng thời gian; mục con theo thứ tự của DTO. Form của mục kèm các nút "+ Thêm …" như bản desktop.
    /// </summary>
    public static List<QuanLyVuAnNut> DungCay(VuAnDTO v)
    {
        var ma = v.MaVuAn;
        var cay = new List<QuanLyVuAnNut> { new("tt", "Thông tin chung", () => new QuanLyVuAnMucThongTin(v)) };

        var themDiaDiem = new QuanLyVuAnThem("+ Thêm địa điểm", () => new QuanLyVuAnMucDiaDiem(ma, null));
        var nhomDiaDiem = new QuanLyVuAnNut("g:dd", $"Địa điểm ({v.DiaDiems.Count})", () => new QuanLyVuAnMucNhom(
            "Địa điểm", "Những nơi người chơi khám phá để tìm manh mối.", v.DiaDiems.Count) { DsThem = [themDiaDiem] });
        foreach (var d in v.DiaDiems)
            nhomDiaDiem.Them(new($"dd:{d.MaDiaDiem}", d.TenDiaDiem,
                () => new QuanLyVuAnMucDiaDiem(ma, d) { DsThem = [themDiaDiem] }));
        cay.Add(nhomDiaDiem);

        var themNhanVat = new QuanLyVuAnThem("+ Thêm nhân vật", () => new QuanLyVuAnMucNhanVat(ma, null));
        var nhomNhanVat = new QuanLyVuAnNut("g:nv", $"Nhân vật ({v.NhanVats.Count})", () => new QuanLyVuAnMucNhom(
            "Nhân vật", "Nạn nhân và các nghi phạm. Cần đúng một nạn nhân; hung thủ chọn ở \"Thông tin chung\".",
            v.NhanVats.Count) { DsThem = [themNhanVat] });
        foreach (var nv in v.NhanVats)
        {
            var maNv = nv.MaNhanVat;
            var themBiMat = new QuanLyVuAnThem("+ Thêm bí mật", () => new QuanLyVuAnMucBiMat(maNv, null));
            var themKyUc = new QuanLyVuAnThem("+ Thêm ký ức", () => new QuanLyVuAnMucKyUc(maNv, null));
            var ghiChu = v.MaHungThu == maNv ? "hung thủ" : nv.LaNanNhan ? "nạn nhân" : null;
            var nutNv = nhomNhanVat.Them(new($"nv:{maNv}", nv.HoTen,
                () => new QuanLyVuAnMucNhanVat(ma, nv) { DsThem = [themBiMat, themKyUc, themNhanVat] }, ghiChu));

            var nhomBiMat = nutNv.Them(new($"g:bm:{maNv}", $"Bí mật ({nv.BiMats.Count})", () => new QuanLyVuAnMucNhom(
                $"Bí mật của {nv.HoTen}", "Điều nhân vật giấu kín. Bí mật mức 3 bắt buộc có manh mối mở khóa.",
                nv.BiMats.Count) { DsThem = [themBiMat] }));
            foreach (var bm in nv.BiMats)
                nhomBiMat.Them(new($"bm:{bm.MaBiMat}", RutGon(bm.NoiDung),
                    () => new QuanLyVuAnMucBiMat(maNv, bm) { DsThem = [themBiMat] }, $"mức {bm.MucDo}"));

            var nhomKyUc = nutNv.Them(new($"g:ku:{maNv}", $"Ký ức ({nv.KyUcs.Count})", () => new QuanLyVuAnMucNhom(
                $"Ký ức của {nv.HoTen}",
                "Điều nhân vật biết hoặc khai. Hung thủ cần ít nhất một lời khai giả nhắc tới thời gian.",
                nv.KyUcs.Count) { DsThem = [themKyUc] }));
            foreach (var ku in nv.KyUcs)
                nhomKyUc.Them(new($"ku:{ku.MaKyUc}", ku.ChuDe,
                    () => new QuanLyVuAnMucKyUc(maNv, ku) { DsThem = [themKyUc] }, ku.LaSuThat ? null : "khai giả"));
        }
        cay.Add(nhomNhanVat);

        var themManhMoi = new QuanLyVuAnThem("+ Thêm manh mối", () => new QuanLyVuAnMucManhMoi(ma, null));
        var nhomManhMoi = new QuanLyVuAnNut("g:mm", $"Manh mối ({v.ManhMois.Count})", () => new QuanLyVuAnMucNhom(
            "Manh mối", "Vật chứng, tài liệu, lời khai. Cần ít nhất 2 manh mối bắt buộc.", v.ManhMois.Count)
            { DsThem = [themManhMoi] });
        foreach (var m in v.ManhMois)
            nhomManhMoi.Them(new($"mm:{m.MaManhMoi}", m.TenManhMoi,
                () => new QuanLyVuAnMucManhMoi(ma, m) { DsThem = [themManhMoi] }, m.LaBatBuoc ? "bắt buộc" : null));
        cay.Add(nhomManhMoi);

        var themSuKien = new QuanLyVuAnThem("+ Thêm sự kiện", () => new QuanLyVuAnMucSuKien(ma, null));
        var nhomSuKien = new QuanLyVuAnNut("g:sk", $"Dòng thời gian ({v.DongThoiGians.Count})", () => new QuanLyVuAnMucNhom(
            "Dòng thời gian", "Diễn biến thật và theo lời khai. Một người không thể ở hai nơi cùng lúc.",
            v.DongThoiGians.Count) { DsThem = [themSuKien] });
        foreach (var s in v.DongThoiGians)
            // Hai dấu cách giữa giờ và mô tả như bản desktop; dấu đầu không ngắt để HTML không gộp làm một.
            nhomSuKien.Them(new($"sk:{s.MaSuKien}",
                $"{s.ThoiDiem.ToString("HH:mm", CultureInfo.InvariantCulture)}  {RutGon(s.MoTa)}",
                () => new QuanLyVuAnMucSuKien(ma, s) { DsThem = [themSuKien] }, s.LaSuThat ? null : "theo lời khai"));
        cay.Add(nhomSuKien);

        return cay;
    }

    /// <summary>Gộp thành một dòng; dài hơn 40 ký tự thì giữ 39 ký tự đầu và thêm "…".</summary>
    public static string RutGon(string chuoi)
    {
        var motDong = chuoi.ReplaceLineEndings(" ");
        return motDong.Length <= 40 ? motDong : motDong[..39] + "…";
    }
}
