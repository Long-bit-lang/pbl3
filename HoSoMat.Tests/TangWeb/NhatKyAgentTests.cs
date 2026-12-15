using System.Globalization;
using HoSoMat.DTO;
using HoSoMat.Web.Components.Pages.QuanTri;

namespace HoSoMat.Tests.TangWeb;

/// <summary>
/// Trang Nhật ký agent: định dạng dòng đang chọn (tóm tắt, JSON thụt lề) và số liệu tab Thống kê theo ngày (ô tổng, chiều
/// cao và nhãn cột, câu tóm tắt biểu đồ). Chạy với văn hóa vi-VN như ứng dụng web.
/// </summary>
public class NhatKyAgentTests : IDisposable
{
    private readonly CultureInfo _vanHoaCu = CultureInfo.CurrentCulture;

    public NhatKyAgentTests() => CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("vi-VN");

    public void Dispose() => CultureInfo.CurrentCulture = _vanHoaCu;

    private static readonly DateTime Ngay1 = new(2026, 12, 10);

    private static List<ThongKeNgayDTO> TaoNgay(params (int MoHinh, int CongCu, long Vao, long Ra, int Loi)[] ds)
        => ds.Select((d, i) => new ThongKeNgayDTO
        {
            Ngay = Ngay1.AddDays(i),
            SoLuotGoiMoHinh = d.MoHinh,
            SoLuotGoiTool = d.CongCu,
            TongTokenVao = d.Vao,
            TongTokenRa = d.Ra,
            SoLoi = d.Loi,
            TiLeLoi = d.MoHinh + d.CongCu == 0 ? 0 : (double)d.Loi / (d.MoHinh + d.CongCu),
        }).ToList();

    private static NhatKyAgentThongKe TaoThongKe(List<ThongKeNgayDTO> ngay)
        => new(ngay[0].Ngay, ngay[^1].Ngay, ngay);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  \n ")]
    public void DinhDang_Trong_HienChuTrong(string? noiDung)
        => Assert.Equal("(trống)", NhatKyAgentChiTiet.DinhDang(noiDung));

    [Fact]
    public void DinhDang_JsonHopLe_ThutLeVaGiuNguyenTiengViet()
    {
        var ketQua = NhatKyAgentChiTiet.DinhDang("{\"cau_hoi\":\"Ông ở đâu lúc 21h?\",\"so\":3,\"ds\":[1,2]}");

        Assert.Equal("""
            {
              "cau_hoi": "Ông ở đâu lúc 21h?",
              "so": 3,
              "ds": [
                1,
                2
              ]
            }
            """.ReplaceLineEndings(), ketQua.ReplaceLineEndings());
    }

    [Theory]
    [InlineData("Thưa thám tử, tối hôm đó tôi ở dưới bếp.")]
    [InlineData("{\"cau_hoi\": \"bị cắt giữa chừng…(đã lược bớt)")]
    [InlineData("<b>chữ đậm</b><script>alert(1)</script>")]
    public void DinhDang_KhongPhaiJson_GiuNguyen(string noiDung)
        => Assert.Equal(noiDung, NhatKyAgentChiTiet.DinhDang(noiDung));

    [Fact]
    public void Tu_TomTatDong_VaDinhDangMotLan()
    {
        var goiMoHinh = NhatKyAgentChiTiet.Tu(new AgentLogDTO
        {
            ThoiDiem = new DateTime(2026, 12, 16, 14, 3, 22),
            TenDangNhap = "nguoichoi",
            LoaiAgent = LoaiAgent.NPC,
            Model = "qwen3:8b",
            MaLuotChoi = 12,
            DauVao = "[1,2]",
        });
        var goiCongCu = NhatKyAgentChiTiet.Tu(new AgentLogDTO
        {
            ThoiDiem = new DateTime(2026, 12, 1, 8, 0, 5),
            TenDangNhap = "bienkich",
            LoaiAgent = LoaiAgent.BienKich,
            Model = "claude-opus-5-5",
            TenTool = "luu_ban_nhap",
            KetQua = "xong",
        });

        Assert.Equal("16/12/2026 14:03:22 · nguoichoi · Nghi phạm · gọi mô hình · qwen3:8b · lượt chơi #12", goiMoHinh.TomTat);
        Assert.Equal("[\n  1,\n  2\n]", goiMoHinh.DauVao.ReplaceLineEndings("\n"));
        Assert.Equal("(trống)", goiMoHinh.KetQua);
        Assert.Equal("01/12/2026 08:00:05 · bienkich · Biên kịch · luu_ban_nhap · claude-opus-5-5", goiCongCu.TomTat);
        Assert.Equal("(trống)", goiCongCu.DauVao);
        Assert.Equal("xong", goiCongCu.KetQua);
    }

    [Theory]
    [InlineData(0, "0")]
    [InlineData(9_999, "9.999")]
    [InlineData(10_000, "10k")]
    [InlineData(12_345, "12,3k")]
    [InlineData(999_949, "999,9k")]
    [InlineData(1_000_000, "1tr")]
    [InlineData(2_540_000, "2,5tr")]
    public void RutGon_NhanSoVuaCot(long giaTri, string nhan)
        => Assert.Equal(nhan, NhatKyAgentThongKe.RutGon(giaTri));

    [Fact]
    public void ThongKe_OTongVaDongKhoangNgay()
    {
        var tk = TaoThongKe(TaoNgay((3, 5, 1000, 200, 1), (0, 0, 0, 0, 0), (7, 2, 30_000, 4_000, 2)));

        Assert.Equal(10, tk.LuotMoHinh);
        Assert.Equal(7, tk.LuotCongCu);
        Assert.Equal(35_200, tk.Token);
        Assert.Equal(3, tk.SoLoi);
        Assert.True(tk.CoLuotGoi);
        Assert.Equal("Thống kê từ 10/12/2026 đến 12/12/2026, tính trên mọi agent "
                     + "(không áp dụng bộ lọc agent, chỉ lỗi, từ khóa).", tk.Khoang);
        Assert.Equal(3, tk.Ngay.Count);
    }

    [Fact]
    public void BieuDo_ChieuCaoTheoTiLe_NhanChiOCotCaoNhatVaCotMoiNhat()
    {
        var tk = TaoThongKe(TaoNgay((0, 1, 0, 0, 0), (1, 0, 0, 0, 0), (200, 0, 0, 0, 0), (200, 0, 0, 0, 0), (50, 0, 0, 0, 0)));

        var cot = tk.BieuDoLuot.Cot;
        Assert.Equal(["10/12", "11/12", "12/12", "13/12", "14/12"], cot.Select(c => c.NhanNgay));
        // 0 thì không có cột; khác 0 thì ít nhất 2px; cột cao nhất 110px.
        Assert.Equal([0, 2, 110, 110, 28], cot.Select(c => c.Cao));
        Assert.Equal([null, null, "200", "200", "50"], cot.Select(c => c.NhanSo));
        Assert.Equal("12/12/2026: 200 lượt gọi mô hình", cot[2].GoiY);
        Assert.Equal("Lượt gọi mô hình mỗi ngày", tk.BieuDoLuot.TieuDe);
        Assert.Equal("Lượt gọi mô hình mỗi ngày (biểu đồ cột), từ 10/12/2026 đến 14/12/2026: cao nhất 200 lượt, "
                     + "ngày cuối 50 lượt. Số liệu từng ngày ở bảng bên dưới.", tk.BieuDoLuot.MoTa);
    }

    [Fact]
    public void BieuDoToken_CongVaoRa_RutGonNhan()
    {
        var tk = TaoThongKe(TaoNgay((1, 0, 10_000, 2_345, 0), (1, 0, 900, 100, 0)));

        var cot = tk.BieuDoToken.Cot;
        Assert.Equal([110, 9], cot.Select(c => c.Cao));
        Assert.Equal(["12,3k", "1.000"], cot.Select(c => c.NhanSo));
        Assert.Equal("10/12/2026: 12.345 token (vào 10.000, ra 2.345)", cot[0].GoiY);
        Assert.Equal("Tổng token mỗi ngày (vào + ra) (biểu đồ cột), từ 10/12/2026 đến 11/12/2026: cao nhất 12.345 token, "
                     + "ngày cuối 1.000 token. Số liệu từng ngày ở bảng bên dưới.", tk.BieuDoToken.MoTa);
    }

    [Fact]
    public void KhongCoLuotGoi_KhongCotKhongNhan()
    {
        var tk = TaoThongKe(TaoNgay((0, 0, 0, 0, 0), (0, 0, 0, 0, 0)));

        Assert.False(tk.CoLuotGoi);
        Assert.All(tk.BieuDoLuot.Cot.Concat(tk.BieuDoToken.Cot), c => Assert.True(c.Cao == 0 && c.NhanSo is null));
        Assert.EndsWith(": mọi ngày đều bằng 0. Số liệu từng ngày ở bảng bên dưới.", tk.BieuDoLuot.MoTa);
    }
}
