namespace HoSoMat.DAL.Entities;

/// <summary>Gợi ý người chơi đã trả điểm để nhận trong một lượt chơi. Khóa chính kép (MaLuotChoi, CapDo).</summary>
public class GoiYDaNhan
{
    public int MaLuotChoi { get; set; }
    /// <summary>Lần gợi ý thứ mấy của lượt chơi (1..LuatChoi.SoGoiYToiDa).</summary>
    public byte CapDo { get; set; }
    public string NoiDung { get; set; } = "";
    /// <summary>true: gợi ý dự phòng sinh bằng mã (AI tắt, hết lượt hoặc lỗi).</summary>
    public bool LaDuPhong { get; set; }
    public DateTime ThoiGian { get; set; } = DateTime.Now;

    public LuotChoi LuotChoi { get; set; } = null!;
}
