namespace HoSoMat.DAL.Entities;

/// <summary>Khóa chính kép (MaLuotChoi, MaManhMoi).</summary>
public class ManhMoiDaThu
{
    public int MaLuotChoi { get; set; }
    public int MaManhMoi { get; set; }
    /// <summary>KhamPha | ThamVan | GoiY.</summary>
    public string NguonThu { get; set; } = "KhamPha";
    public DateTime ThoiGian { get; set; } = DateTime.Now;

    public LuotChoi LuotChoi { get; set; } = null!;
    public ManhMoi ManhMoi { get; set; } = null!;
}
