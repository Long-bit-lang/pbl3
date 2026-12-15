namespace HoSoMat.DAL.Entities;

public class TinNhan
{
    public long MaTinNhan { get; set; }
    public int MaPhien { get; set; }
    /// <summary>NguoiChoi | NPC.</summary>
    public string NguoiGui { get; set; } = "NguoiChoi";
    public string NoiDung { get; set; } = "";
    public int? MaManhMoiDinhKem { get; set; }
    public DateTime ThoiGian { get; set; } = DateTime.Now;

    public PhienThamVan PhienThamVan { get; set; } = null!;
    public ManhMoi? ManhMoiDinhKem { get; set; }
}
