namespace HoSoMat.DAL.Entities;

public class NhanVat
{
    public int MaNhanVat { get; set; }
    public int MaVuAn { get; set; }
    public string HoTen { get; set; } = "";
    public byte? Tuoi { get; set; }
    public string? NgheNghiep { get; set; }
    public string? QuanHeNanNhan { get; set; }
    public string TinhCach { get; set; } = "";
    public string CachNoiChuyen { get; set; } = "";
    public bool LaNanNhan { get; set; }
    public string? HinhAnh { get; set; }

    public VuAn VuAn { get; set; } = null!;
    public ICollection<BiMat> BiMats { get; set; } = new List<BiMat>();
    public ICollection<KyUc> KyUcs { get; set; } = new List<KyUc>();
}
