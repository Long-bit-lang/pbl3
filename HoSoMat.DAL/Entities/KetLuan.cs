namespace HoSoMat.DAL.Entities;

public class KetLuan
{
    public int MaKetLuan { get; set; }
    /// <summary>UNIQUE – mỗi lượt chơi một kết luận.</summary>
    public int MaLuotChoi { get; set; }
    public int MaNhanVatBiBuocToi { get; set; }
    public string LapLuan { get; set; } = "";
    /// <summary>Do BLL xác định, không phụ thuộc AI.</summary>
    public bool DungHungThu { get; set; }
    /// <summary>0–100, do agent thẩm phán chấm (hoặc tính dự phòng).</summary>
    public byte? DiemLapLuan { get; set; }
    public string? NhanXetAI { get; set; }
    public DateTime ThoiGian { get; set; } = DateTime.Now;

    public LuotChoi LuotChoi { get; set; } = null!;
    public NhanVat NhanVatBiBuocToi { get; set; } = null!;
}
