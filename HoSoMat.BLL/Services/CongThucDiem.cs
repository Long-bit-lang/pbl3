using HoSoMat.DTO;

namespace HoSoMat.BLL.Services;

/// <summary>
/// Công thức tính điểm khi kết luận vụ án (báo cáo mục 3.6). Các hàm thuần, không truy cập CSDL
/// nên có thể kiểm thử trực tiếp (TC15). Hệ số lấy từ <see cref="LuatChoi"/>.
/// </summary>
public static class CongThucDiem
{
    /// <summary>
    /// Điểm = 500 × (đúng hung thủ) + 200 × (đủ manh mối bắt buộc) + 3 × DiemLapLuan
    ///        − 50 × số gợi ý đã dùng − min(2 × max(0, số phút chơi − 30), 200); không nhỏ hơn 0.
    /// </summary>
    /// <param name="diemLapLuan">Điểm lập luận 0–100 (giá trị ngoài khoảng được kẹp lại).</param>
    /// <param name="soGoiY">Số gợi ý đã dùng.</param>
    /// <param name="soPhutChoi">Thời gian chơi (phút); chỉ phạt phần phút trọn vẹn vượt quá 30 phút.</param>
    public static int Tinh(bool dungHungThu, bool duManhMoi, int diemLapLuan, int soGoiY, double soPhutChoi)
    {
        int lapLuan = Math.Clamp(diemLapLuan, 0, 100);
        int goiY = Math.Max(0, soGoiY);
        double phut = double.IsNaN(soPhutChoi) ? 0 : Math.Max(0, soPhutChoi);
        double soPhutVuot = Math.Floor(Math.Max(0, phut - LuatChoi.SoPhutKhongPhat));

        double diem = (dungHungThu ? LuatChoi.DiemDungHungThu : 0)
                      + (duManhMoi ? LuatChoi.DiemDuManhMoi : 0)
                      + LuatChoi.HeSoDiemLapLuan * lapLuan
                      - LuatChoi.PhatMoiGoiY * (double)goiY
                      - Math.Min(LuatChoi.PhatThoiGianToiDa, LuatChoi.PhatMoiPhut * soPhutVuot);

        return diem <= 0 ? 0 : (int)diem;
    }

    /// <summary>
    /// Điểm lập luận dự phòng (UC10 – luồng 4a, khi agent thẩm phán lỗi):
    /// 100 × (số manh mối bắt buộc được nhắc tới trong lập luận) / (số manh mối bắt buộc).
    /// "Nhắc tới" = so khớp từ khóa của tên manh mối, không phân biệt dấu (<see cref="XuLyChuoi.CoNhacToi"/>).
    /// Vụ án không có manh mối bắt buộc → 0.
    /// </summary>
    public static int TinhDiemLapLuanDuPhong(string? lapLuan, IReadOnlyCollection<string> tenManhMoiBatBuoc)
    {
        ArgumentNullException.ThrowIfNull(tenManhMoiBatBuoc);
        if (tenManhMoiBatBuoc.Count == 0) return 0;

        int soNhacToi = tenManhMoiBatBuoc.Count(ten => XuLyChuoi.CoNhacToi(lapLuan, ten));
        return (int)Math.Round(100.0 * soNhacToi / tenManhMoiBatBuoc.Count, MidpointRounding.AwayFromZero);
    }
}
