namespace HoSoMat.DAL.Entities;

public class DongThoiGian
{
    public int MaSuKien { get; set; }
    public int MaVuAn { get; set; }
    public TimeOnly ThoiDiem { get; set; }
    public string MoTa { get; set; } = "";
    public int? MaNhanVat { get; set; }
    public int? MaDiaDiem { get; set; }
    /// <summary>true: dòng thời gian thật; false: theo lời khai.</summary>
    public bool LaSuThat { get; set; } = true;

    public VuAn VuAn { get; set; } = null!;
    public NhanVat? NhanVat { get; set; }
    public DiaDiem? DiaDiem { get; set; }
}
