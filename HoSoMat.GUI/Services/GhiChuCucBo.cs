using System.IO;
using System.Text;

namespace HoSoMat.GUI.Services;

/// <summary>
/// Ghi chú riêng của người chơi cho từng lượt chơi, lưu trên máy (không vào CSDL):
/// %AppData%/HoSoMat/ghichu_{maTaiKhoan}_{maLuotChoi}.txt
/// </summary>
public sealed class GhiChuCucBo
{
    private readonly string _thuMuc;

    public GhiChuCucBo(string? thuMuc = null)
        => _thuMuc = thuMuc
                     ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "HoSoMat");

    /// <summary>Trả về ghi chú đã lưu, chưa có thì trả về chuỗi rỗng.</summary>
    public string Doc(int maTaiKhoan, int maLuotChoi)
    {
        var tep = DuongDan(maTaiKhoan, maLuotChoi);
        return File.Exists(tep) ? File.ReadAllText(tep, Encoding.UTF8) : "";
    }

    /// <summary>Lưu ghi chú (ghi đè); chuỗi rỗng thì xóa tệp.</summary>
    public void Luu(int maTaiKhoan, int maLuotChoi, string? noiDung)
    {
        var tep = DuongDan(maTaiKhoan, maLuotChoi);
        if (string.IsNullOrEmpty(noiDung))
        {
            if (File.Exists(tep)) File.Delete(tep);
            return;
        }
        Directory.CreateDirectory(_thuMuc);
        File.WriteAllText(tep, noiDung, Encoding.UTF8);
    }

    private string DuongDan(int maTaiKhoan, int maLuotChoi)
        => Path.Combine(_thuMuc, $"ghichu_{maTaiKhoan}_{maLuotChoi}.txt");
}
