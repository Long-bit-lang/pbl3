namespace HoSoMat.DAL.Entities;

public class BiMat
{
    public int MaBiMat { get; set; }
    public int MaNhanVat { get; set; }
    public string NoiDung { get; set; } = "";
    /// <summary>1–3.</summary>
    public byte MucDo { get; set; } = 1;
    public int? MaManhMoiMoKhoa { get; set; }

    public NhanVat NhanVat { get; set; } = null!;
    public ManhMoi? ManhMoiMoKhoa { get; set; }
}
