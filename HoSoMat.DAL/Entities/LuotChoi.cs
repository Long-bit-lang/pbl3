namespace HoSoMat.DAL.Entities;

public class LuotChoi
{
    public int MaLuotChoi { get; set; }
    public int MaTaiKhoan { get; set; }
    public int MaVuAn { get; set; }
    public DateTime BatDau { get; set; } = DateTime.Now;
    public DateTime? KetThuc { get; set; }
    /// <summary>DangChoi | Thang | Thua | Bo.</summary>
    public string TrangThai { get; set; } = "DangChoi";
    public byte SoGoiYDaDung { get; set; }
    public int? Diem { get; set; }

    public TaiKhoan TaiKhoan { get; set; } = null!;
    public VuAn VuAn { get; set; } = null!;
    public KetLuan? KetLuan { get; set; }
    public ICollection<PhienThamVan> PhienThamVans { get; set; } = new List<PhienThamVan>();
    public ICollection<ManhMoiDaThu> ManhMoiDaThus { get; set; } = new List<ManhMoiDaThu>();
    public ICollection<ThaiDoNPC> ThaiDoNPCs { get; set; } = new List<ThaiDoNPC>();
}
