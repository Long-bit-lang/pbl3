namespace HoSoMat.DAL.Entities;

public class CauTraLoiDuPhong
{
    public int MaCau { get; set; }
    /// <summary>NULL: dùng chung cho mọi nhân vật.</summary>
    public int? MaNhanVat { get; set; }
    /// <summary>ChaoHoi | KhongBiet | TucGian | MatKetNoi.</summary>
    public string TinhHuong { get; set; } = "";
    public string NoiDung { get; set; } = "";

    public NhanVat? NhanVat { get; set; }
}
