namespace HoSoMat.DAL.Entities;

public class KyUc
{
    public int MaKyUc { get; set; }
    public int MaNhanVat { get; set; }
    public string ChuDe { get; set; } = "";
    public string NoiDung { get; set; } = "";
    /// <summary>false: lời khai giả.</summary>
    public bool LaSuThat { get; set; } = true;
    /// <summary>Chỉ truy cập được khi người chơi đã có manh mối này.</summary>
    public int? MaManhMoiDieuKien { get; set; }

    public NhanVat NhanVat { get; set; } = null!;
    public ManhMoi? ManhMoiDieuKien { get; set; }
}
