namespace HoSoMat.DAL.Entities;

public class ManhMoi
{
    public int MaManhMoi { get; set; }
    public int MaVuAn { get; set; }
    public string TenManhMoi { get; set; } = "";
    public string MoTa { get; set; } = "";
    /// <summary>VatChung | LoiKhai | TaiLieu.</summary>
    public string Loai { get; set; } = "VatChung";
    /// <summary>Tìm thấy ở địa điểm (CHECK: MaDiaDiem hoặc MaNhanVatNguon phải khác NULL).</summary>
    public int? MaDiaDiem { get; set; }
    /// <summary>Hoặc lấy được từ lời khai nhân vật.</summary>
    public int? MaNhanVatNguon { get; set; }
    public bool LaBatBuoc { get; set; }

    public VuAn VuAn { get; set; } = null!;
    public DiaDiem? DiaDiem { get; set; }
    public NhanVat? NhanVatNguon { get; set; }
}
