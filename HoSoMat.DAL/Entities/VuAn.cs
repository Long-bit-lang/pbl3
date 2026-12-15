namespace HoSoMat.DAL.Entities;

public class VuAn
{
    public int MaVuAn { get; set; }
    public string TenVuAn { get; set; } = "";
    public string TomTat { get; set; } = "";
    public string BoiCanh { get; set; } = "";
    public byte DoKho { get; set; } = 3;
    /// <summary>Hung thủ – không bao giờ đưa vào prompt của NPC.</summary>
    public int? MaHungThu { get; set; }
    public string? DongCo { get; set; }
    public string TrangThai { get; set; } = "Nhap";
    public int MaNguoiTao { get; set; }
    public DateTime NgayTao { get; set; } = DateTime.Now;

    public NhanVat? HungThu { get; set; }
    public TaiKhoan NguoiTao { get; set; } = null!;
    public ICollection<DiaDiem> DiaDiems { get; set; } = new List<DiaDiem>();
    public ICollection<NhanVat> NhanVats { get; set; } = new List<NhanVat>();
    public ICollection<ManhMoi> ManhMois { get; set; } = new List<ManhMoi>();
    public ICollection<DongThoiGian> DongThoiGians { get; set; } = new List<DongThoiGian>();
    public ICollection<LuotChoi> LuotChois { get; set; } = new List<LuotChoi>();
}
