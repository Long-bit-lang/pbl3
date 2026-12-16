using HoSoMat.DTO;

namespace HoSoMat.Web.Components.Pages.QuanTri;

/// <summary>Một ngày trên biểu đồ cột: chiều cao (px), nhãn số (chỉ ở cột cao nhất và cột mới nhất), chữ khi rê chuột.</summary>
public sealed record NhatKyAgentCot(string NhanNgay, int Cao, string? NhanSo, string GoiY);

/// <summary>Một biểu đồ cột (một đại lượng, một trục) và câu tóm tắt nó cho trình đọc màn hình.</summary>
public sealed record NhatKyAgentChuoi(string TieuDe, string MoTa, IReadOnlyList<NhatKyAgentCot> Cot);

/// <summary>
/// Số liệu tab "Thống kê theo ngày" của một lần lọc (mọi agent, không theo bộ lọc agent, chỉ lỗi, từ khóa): bốn ô tổng,
/// hai biểu đồ và bảng từng ngày, tính một lần khi tải.
/// </summary>
public sealed class NhatKyAgentThongKe
{
    /// <summary>Chiều cao (px) của cột cao nhất.</summary>
    public const int CaoCotToiDa = 110;

    public NhatKyAgentThongKe(DateTime tu, DateTime den, IReadOnlyList<ThongKeNgayDTO> ngay)
    {
        Ngay = ngay;
        Khoang = $"Thống kê từ {tu:dd/MM/yyyy} đến {den:dd/MM/yyyy}, tính trên mọi agent "
                 + "(không áp dụng bộ lọc agent, chỉ lỗi, từ khóa).";
        LuotMoHinh = ngay.Sum(d => d.SoLuotGoiMoHinh);
        LuotCongCu = ngay.Sum(d => d.SoLuotGoiTool);
        Token = ngay.Sum(d => d.TongTokenVao + d.TongTokenRa);
        SoLoi = ngay.Sum(d => d.SoLoi);
        BieuDoLuot = DungBieuDo(tu, den, ngay, "Lượt gọi mô hình mỗi ngày", "lượt", d => d.SoLuotGoiMoHinh,
            (d, v) => $"{d.Ngay:dd/MM/yyyy}: {v:N0} lượt gọi mô hình");
        BieuDoToken = DungBieuDo(tu, den, ngay, "Tổng token mỗi ngày (vào + ra)", "token",
            d => d.TongTokenVao + d.TongTokenRa,
            (d, v) => $"{d.Ngay:dd/MM/yyyy}: {v:N0} token (vào {d.TongTokenVao:N0}, ra {d.TongTokenRa:N0})");
    }

    /// <summary>Dòng khoảng ngày trên đầu tab.</summary>
    public string Khoang { get; }

    /// <summary>Mỗi ngày một dòng (kể cả ngày không có lượt gọi), cũ trước.</summary>
    public IReadOnlyList<ThongKeNgayDTO> Ngay { get; }

    public int LuotMoHinh { get; }
    public int LuotCongCu { get; }
    public long Token { get; }
    public int SoLoi { get; }
    public bool CoLuotGoi => LuotMoHinh + LuotCongCu > 0;
    public NhatKyAgentChuoi BieuDoLuot { get; }
    public NhatKyAgentChuoi BieuDoToken { get; }

    /// <summary>Nhãn số trên cột, rút gọn cho không rộng hơn cột: 12.345 → "12,3k", 2.500.000 → "2,5tr".</summary>
    public static string RutGon(long giaTri) => giaTri switch
    {
        >= 1_000_000 => $"{giaTri / 1_000_000.0:0.#}tr",
        >= 10_000 => $"{giaTri / 1000.0:0.#}k",
        _ => giaTri.ToString("N0"),
    };

    private static NhatKyAgentChuoi DungBieuDo(DateTime tu, DateTime den, IReadOnlyList<ThongKeNgayDTO> ngay,
        string tieuDe, string donVi, Func<ThongKeNgayDTO, long> giaTri, Func<ThongKeNgayDTO, long, string> goiY)
    {
        var so = ngay.Select(giaTri).ToList();
        var lonNhat = so.DefaultIfEmpty().Max();
        var cot = ngay.Select((d, i) => new NhatKyAgentCot(
            d.Ngay.ToString("dd/MM"),
            so[i] <= 0 ? 0 : (int)Math.Max(2, Math.Round(CaoCotToiDa * (double)so[i] / lonNhat)),
            so[i] > 0 && (so[i] == lonNhat || i == so.Count - 1) ? RutGon(so[i]) : null,
            goiY(d, so[i]))).ToList();
        var moTa = $"{tieuDe} (biểu đồ cột), từ {tu:dd/MM/yyyy} đến {den:dd/MM/yyyy}: "
                   + (lonNhat == 0
                       ? "mọi ngày đều bằng 0."
                       : $"cao nhất {lonNhat:N0} {donVi}, ngày cuối {so[^1]:N0} {donVi}.")
                   + " Số liệu từng ngày ở bảng bên dưới.";
        return new NhatKyAgentChuoi(tieuDe, moTa, cot);
    }
}
