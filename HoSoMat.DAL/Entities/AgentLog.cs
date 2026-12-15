namespace HoSoMat.DAL.Entities;

public class AgentLog
{
    public long MaLog { get; set; }
    public string LoaiAgent { get; set; } = "";
    public int MaTaiKhoan { get; set; }
    public int? MaLuotChoi { get; set; }
    public string Model { get; set; } = "";
    /// <summary>NULL: lượt gọi mô hình; khác NULL: lượt gọi công cụ.</summary>
    public string? TenTool { get; set; }
    public string? DauVao { get; set; }
    public string? KetQua { get; set; }
    public int? TokenVao { get; set; }
    public int? TokenRa { get; set; }
    public int? ThoiGianMs { get; set; }
    public bool CoLoi { get; set; }
    public DateTime ThoiDiem { get; set; } = DateTime.Now;

    public TaiKhoan TaiKhoan { get; set; } = null!;
    public LuotChoi? LuotChoi { get; set; }
}
