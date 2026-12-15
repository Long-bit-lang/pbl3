namespace HoSoMat.DAL.Entities;

public class PhienThamVan
{
    public int MaPhien { get; set; }
    public int MaLuotChoi { get; set; }
    public int MaNhanVat { get; set; }
    public DateTime BatDau { get; set; } = DateTime.Now;
    public DateTime? KetThuc { get; set; }

    public LuotChoi LuotChoi { get; set; } = null!;
    public NhanVat NhanVat { get; set; } = null!;
    public ICollection<TinNhan> TinNhans { get; set; } = new List<TinNhan>();
}
