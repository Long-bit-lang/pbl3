namespace HoSoMat.DAL.Entities;

public class DiaDiem
{
    public int MaDiaDiem { get; set; }
    public int MaVuAn { get; set; }
    public string TenDiaDiem { get; set; } = "";
    public string? MoTa { get; set; }
    public string? HinhAnh { get; set; }

    public VuAn VuAn { get; set; } = null!;
    public ICollection<ManhMoi> ManhMois { get; set; } = new List<ManhMoi>();
}
