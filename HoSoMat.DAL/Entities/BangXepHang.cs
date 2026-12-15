namespace HoSoMat.DAL.Entities;

/// <summary>Kết quả của view vw_BangXepHang (entity không khóa, chỉ đọc).</summary>
public class BangXepHang
{
    public int MaTaiKhoan { get; set; }
    public string HoTen { get; set; } = "";
    public int SoVuDaPha { get; set; }
    public int SoLuotChoi { get; set; }
    public int TongDiem { get; set; }
}
