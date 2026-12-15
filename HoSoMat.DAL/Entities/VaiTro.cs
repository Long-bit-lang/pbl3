namespace HoSoMat.DAL.Entities;

public class VaiTro
{
    public int MaVaiTro { get; set; }
    public string TenVaiTro { get; set; } = "";
    public string? MoTa { get; set; }

    public ICollection<TaiKhoan> TaiKhoans { get; set; } = new List<TaiKhoan>();
}
