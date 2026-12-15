namespace HoSoMat.DAL.Entities;

/// <summary>Khóa chính kép (MaLuotChoi, MaNhanVat).</summary>
public class ThaiDoNPC
{
    public int MaLuotChoi { get; set; }
    public int MaNhanVat { get; set; }
    /// <summary>0–100, mặc định 50.</summary>
    public byte DoTinTuong { get; set; } = 50;
    /// <summary>0–100, mặc định 20.</summary>
    public byte DoCangThang { get; set; } = 20;
    public DateTime CapNhatLuc { get; set; } = DateTime.Now;

    public LuotChoi LuotChoi { get; set; } = null!;
    public NhanVat NhanVat { get; set; } = null!;
}
