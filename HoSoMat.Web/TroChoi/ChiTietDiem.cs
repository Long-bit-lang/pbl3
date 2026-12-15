using HoSoMat.DTO;

namespace HoSoMat.Web.TroChoi;

/// <summary>
/// Chi tiết điểm của trang kết quả: diễn giải điểm đã lưu của lượt chơi theo công thức điểm (<see cref="LuatChoi"/>).
/// </summary>
/// <param name="CacDong">Đúng hung thủ, đủ manh mối, lập luận, phạt gợi ý, phạt thời gian.</param>
/// <param name="Tong">Tổng các dòng, có thể âm (điểm đã lưu không xuống dưới 0).</param>
/// <param name="GhiChu">Ghi chú dưới tổng điểm, null khi không cần.</param>
public sealed record ChiTietDiem(IReadOnlyList<ChiTietDiem.Dong> CacDong, int Tong, string? GhiChu)
{
    /// <summary>Một dòng: giá trị có dấu ("+500", "−50" với dấu trừ U+2212); dòng phạt khác 0 thì LaPhat.</summary>
    public sealed record Dong(string Ten, string GiaTri, bool LaPhat);

    /// <summary>
    /// Tính lại từng phần của điểm. DuManhMoi được BLL tính theo dữ liệu hiện tại của vụ án nên tổng có thể lệch
    /// điểm đã lưu; khi đó có ghi chú.
    /// </summary>
    public static ChiTietDiem Tinh(KetQuaVuAnDTO kq)
    {
        var hungThu = kq.DungHungThu ? LuatChoi.DiemDungHungThu : 0;
        var manhMoi = kq.DuManhMoi ? LuatChoi.DiemDuManhMoi : 0;
        var lapLuan = LuatChoi.HeSoDiemLapLuan * kq.DiemLapLuan;
        var phatGoiY = LuatChoi.PhatMoiGoiY * kq.SoGoiYDaDung;
        var truocPhatThoiGian = hungThu + manhMoi + lapLuan - phatGoiY;
        var phatThoiGian = (int)Math.Min(LuatChoi.PhatThoiGianToiDa,
            LuatChoi.PhatMoiPhut * Math.Floor(Math.Max(0, kq.SoPhutChoi - LuatChoi.SoPhutKhongPhat)));

        // SoPhutChoi đã làm tròn 1 chữ số nên số phút vượt có thể lệch 1 so với lúc chấm: theo điểm đã lưu.
        var phatThucTe = truocPhatThoiGian - kq.Diem;
        if (kq.Diem > 0 && phatThucTe >= 0 && phatThucTe <= LuatChoi.PhatThoiGianToiDa
            && Math.Abs(phatThucTe - phatThoiGian) <= LuatChoi.PhatMoiPhut)
            phatThoiGian = phatThucTe;

        var tong = truocPhatThoiGian - phatThoiGian;
        var ghiChu = Math.Max(0, tong) != kq.Diem
            ? "Chi tiết được tính lại theo dữ liệu hiện tại của vụ án nên có thể lệch với điểm đã lưu."
            : tong < 0 ? "Điểm không xuống dưới 0." : null;

        return new ChiTietDiem(
        [
            new Dong("Đúng hung thủ", $"+{hungThu}", false),
            new Dong("Đủ manh mối quan trọng", $"+{manhMoi}", false),
            new Dong($"Lập luận ({kq.DiemLapLuan}/100 × {LuatChoi.HeSoDiemLapLuan})", $"+{lapLuan}", false),
            new Dong($"Phạt gợi ý ({kq.SoGoiYDaDung} lần)", $"−{phatGoiY}", phatGoiY > 0),
            new Dong($"Phạt thời gian (quá {LuatChoi.SoPhutKhongPhat} phút, tối đa {LuatChoi.PhatThoiGianToiDa})",
                $"−{phatThoiGian}", phatThoiGian > 0),
        ], tong, ghiChu);
    }
}
