namespace HoSoMat.DAL.Entities;

public class BanNhapVuAn
{
    public int MaBanNhap { get; set; }
    public int MaNguoiYeuCau { get; set; }
    public string YeuCauDauVao { get; set; } = "";
    /// <summary>CHECK ISJSON(NoiDungJson) = 1 (trên SQL Server).</summary>
    public string NoiDungJson { get; set; } = "{}";
    public string? KetQuaKiemTra { get; set; }
    /// <summary>ChoDuyet | DaDuyet | TuChoi.</summary>
    public string TrangThai { get; set; } = "ChoDuyet";
    public int? MaNguoiDuyet { get; set; }
    public string? GhiChuDuyet { get; set; }
    public int? MaVuAnTao { get; set; }
    public DateTime NgayTao { get; set; } = DateTime.Now;
    public DateTime? NgayDuyet { get; set; }

    public TaiKhoan NguoiYeuCau { get; set; } = null!;
    public TaiKhoan? NguoiDuyet { get; set; }
    public VuAn? VuAnTao { get; set; }
}
